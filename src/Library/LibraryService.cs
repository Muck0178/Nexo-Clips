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
    readonly Dictionary<string, BitmapImage> images = new();
    readonly LinkedList<string> order = new();
    static readonly SemaphoreSlim slots = new(2);
    static string Disk(string key) => Path.Combine(Config.Root, "thumbs", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key))) + ".jpg");
    void Cache(string key, BitmapImage bmp)
    {
        images[key] = bmp;
        order.Remove(key);
        order.AddFirst(key);
        if (order.Count > 100)
        {
            images.Remove(order.Last!.Value);
            order.RemoveLast();
        }
    }
    internal async Task<BitmapImage?> Preview(FileInfo f, CancellationToken token)
    {
        string key = Identity(f);
        if (images.TryGetValue(key, out var cached))
        {
            Cache(key, cached);
            return cached;
        }
        await slots.WaitAsync(token);
        try
        {
            token.ThrowIfCancellationRequested();
            if (images.TryGetValue(key, out var ready)) return ready;
            var path = Disk(key);
            if (File.Exists(path))
            {
                try
                {
                    var hit = await Task.Run(() => LoadPhoto(new FileInfo(path)));
                    Cache(key, hit);
                    return hit;
                }
                catch { File.Delete(path); }
            }
            if (Category(f) == "Fotos")
            {
                var photo = await Task.Run(() => LoadPhoto(f, 480));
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
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, data.GetBuffer().AsMemory(0, (int)data.Length), token);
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
            images.Remove(key);
            order.Remove(key);
            File.Delete(Disk(key));
        }
    }
}