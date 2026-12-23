global using static NexoClips.LibraryService;
using System.Threading;
using System.Windows.Media.Imaging;
namespace NexoClips;

sealed partial class LibraryService
{
    // UI-thread cache. A replacement at the same path gets a new identity.
    readonly Dictionary<string, string> lengths = new();
    static string Identity(FileInfo f) => f.FullName + "|" + f.LastWriteTimeUtc.Ticks + "|" + f.Length;
    internal string? Duration(FileInfo f) => lengths.GetValueOrDefault(Identity(f));
    internal void RememberDuration(FileInfo f, string label)
    {
        if (lengths.Count >= 1024) lengths.Remove(lengths.Keys.First());
        lengths[Identity(f)] = label;
    }
    internal int Count => images.Count;
    const long MemoryLimit = 24 * 1024 * 1024;
    readonly Dictionary<string, (BitmapImage image, LinkedListNode<string> node, long cost)> images = new();
    readonly LinkedList<string> order = new();
    internal long CachedBytes { get; private set; }
    static readonly SemaphoreSlim slots = new(2);
    static string Disk(string key) => Path.Combine(Config.Root, "thumbs", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key))) + ".jpg");

    void RemoveImage(string key)
    {
        if (!images.Remove(key, out var item)) return;
        CachedBytes -= item.cost;
        order.Remove(item.node);
    }

    internal void TrimMemory(long limit)
    {
        while (order.Last != null && (CachedBytes > limit || images.Count > 100))
            RemoveImage(order.Last.Value);
    }

    BitmapImage? Cached(string key)
    {
        if (!images.TryGetValue(key, out var item)) return null;
        order.Remove(item.node);
        order.AddFirst(item.node);
        return item.image;
    }

    void Cache(string key, BitmapImage bmp)
    {
        long cost = (long)bmp.PixelWidth * bmp.PixelHeight * Math.Max(4, (bmp.Format.BitsPerPixel + 7) / 8);
        if (cost > MemoryLimit) return;
        RemoveImage(key);
        images[key] = (bmp, order.AddFirst(key), cost);
        CachedBytes += cost;
        TrimMemory(MemoryLimit);
    }

    int writes;
    void MaintainDiskCache(string directory)
    {
        if (writes++ % 64 != 0) return;
        _ = Task.Run(() =>
        {
            try
            {
                long retained = 0;
                foreach (var f in new DirectoryInfo(directory).EnumerateFiles("*.jpg")
                    .Where(f => f.Name.Length == 68 && f.Name.Take(64).All(Uri.IsHexDigit))
                    .OrderByDescending(f => f.LastWriteTimeUtc))
                {
                    retained += f.Length;
                    if (retained > 128L * 1024 * 1024)
                        try { f.Delete(); } catch (IOException) { }
                }
            }
            catch (Exception ex) { Log.Write("Thumbnail cleanup", ex); }
        });
    }

    internal async Task<BitmapImage?> Preview(FileInfo f, CancellationToken token)
    {
        string key = Identity(f);
        if (Cached(key) is { } cached) return cached;
        await slots.WaitAsync(token);
        try
        {
            token.ThrowIfCancellationRequested();
            if (Cached(key) is { } ready) return ready;
            var path = Disk(key);
            if (File.Exists(path))
            {
                try
                {
                    var hit = await Task.Run(() => LoadPhoto(new FileInfo(path)));
                    if (token.IsCancellationRequested) return null;
                    Cache(key, hit);
                    return hit;
                }
                catch { File.Delete(path); }
            }
            if (Category(f) == "Fotos")
            {
                var photo = await Task.Run(() => LoadPhoto(f, 480));
                if (token.IsCancellationRequested) return null;
                Cache(key, photo);
                return photo;
            }

            using var ff = Process.Start(new ProcessStartInfo(Tools.Path("ffmpeg.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList = { "-v", "error", "-nostdin", "-threads", "2", "-ss", "0.1", "-i", f.FullName, "-frames:v", "1", "-vf", "scale=480:-2", "-f", "image2pipe", "-c:v", "mjpeg", "pipe:1" }
            })!;
            using var cancel = token.Register(() => { try { ff.Kill(); } catch { } });
            using var data = new MemoryStream();
            var errors = ff.StandardError.ReadToEndAsync();
            await ff.StandardOutput.BaseStream.CopyToAsync(data, token);
            await ff.WaitForExitAsync(token);
            await errors;
            if (token.IsCancellationRequested || data.Length == 0)
                return null;
            data.Position = 0;
            BitmapImage bmp = new();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = data;
            bmp.EndInit();
            bmp.Freeze();
            Cache(key, bmp);
            try
            {
                string folder = Path.GetDirectoryName(path)!;
                Directory.CreateDirectory(folder);
                await File.WriteAllBytesAsync(path, data.GetBuffer().AsMemory(0, (int)data.Length));
                MaintainDiskCache(folder);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException) { }
            return bmp;
        }
        catch (Exception) { return null; }
        finally { slots.Release(); }
    }
    internal static IEnumerable<FileInfo> MediaFiles(string folder, string category)
    {
        if (!Directory.Exists(folder)) yield break;
        foreach (var f in new DirectoryInfo(folder).EnumerateFiles())
        {
            if (f.Extension.ToLowerInvariant() is not (".mp4" or ".mkv" or ".png") ||
                f.Name.Contains(".tmp.", StringComparison.OrdinalIgnoreCase)) continue;
            if (category == "Todos" || Category(f) == category) yield return f;
        }
    }
    internal static FileInfo[] Files(string folder, string category = "Todos", int count = 100) =>
        MediaFiles(folder, category).OrderByDescending(f => f.LastWriteTimeUtc).Take(count).ToArray();
    internal static BitmapImage LoadPhoto(FileInfo f, int width = 0)
    {
        using var data = f.OpenRead();
        BitmapImage image = new();
        image.BeginInit();
        image.StreamSource = data;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = width;
        image.EndInit();
        image.Freeze();
        return image;
    }
    internal void Forget(FileInfo file)
    {
        foreach (var key in lengths.Keys.Where(x => x.StartsWith(file.FullName + "|", StringComparison.OrdinalIgnoreCase)).ToArray())
            lengths.Remove(key);
        if (!File.Exists(file.FullName)) RemoveKind(file.FullName);
        foreach (var key in images.Keys.Where(x => x.StartsWith(file.FullName + "|", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            RemoveImage(key);
            File.Delete(Disk(key));
        }
    }
}