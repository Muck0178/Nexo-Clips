global using static NexoClips.LibraryService;
using System.Threading;
using System.Windows.Media.Imaging;
namespace NexoClips;

sealed class LibraryService
{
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
        string key = f.FullName + "|" + f.LastWriteTimeUtc.Ticks + "|" + f.Length;
        if (images.TryGetValue(key, out var cached))
        {
            Cache(key, cached);
            return cached;
        }
        await slots.WaitAsync(token);
        try
        {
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
            await File.WriteAllBytesAsync(path, data.ToArray(), token);
            return bmp;
        }
        catch (Exception) { return null; }
        finally { slots.Release(); }
    }
    internal static string Category(FileInfo f) => f.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ? "Fotos" : (f.Name.StartsWith("Grabación - ") || f.Name.StartsWith("Recording - ")) ? "Grabaciones" : "Clips";
    internal static FileInfo[] Files(string folder, string category = "Todos", int count = 100)
    {
        if (!Directory.Exists(folder))
            return [];
        return new DirectoryInfo(folder).EnumerateFiles().Where(f => (f.Extension.ToLowerInvariant() is ".mp4" or ".mkv" or ".png") && !f.Name.Contains(".tmp.") && (category == "Todos" || Category(f) == category)).OrderByDescending(f => f.LastWriteTime).Take(count).ToArray();
    }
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
        foreach (var key in images.Keys.Where(x => x.StartsWith(file.FullName + "|", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            images.Remove(key);
            order.Remove(key);
            File.Delete(Disk(key));
        }
    }
}