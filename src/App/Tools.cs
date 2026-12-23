using IO = System.IO.Path;
namespace NexoClips;

static class Tools
{
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> found = new();
    internal static string Path(string name)
    {
        if (name is not ("ffmpeg.exe" or "ffprobe.exe"))
            throw new ArgumentException(nameof(name));
        if (found.TryGetValue(name, out var hit) && File.Exists(hit)) return hit;
        foreach (string entry in new[] { AppContext.BaseDirectory }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')))
        {
            var dir = entry.Trim().Trim('"');
            if (!IO.IsPathFullyQualified(dir))
                continue;
            var candidate = IO.GetFullPath(IO.Combine(dir, name));
            if (File.Exists(candidate))
                return found[name] = candidate;
        }
        throw new FileNotFoundException(Local("Instala ", "Install ") + name + Local(" junto a NexoClips.exe.", " next to NexoClips.exe."));
    }
}
