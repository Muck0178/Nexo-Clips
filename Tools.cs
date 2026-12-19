using IO = System.IO.Path;
namespace NexoClips;

static class Tools
{
    internal static string Path(string name)
    {
        if (name is not ("ffmpeg.exe" or "ffprobe.exe"))
            throw new ArgumentException(nameof(name));
        foreach (string entry in new[] { AppContext.BaseDirectory }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')))
        {
            var dir = entry.Trim().Trim('"');
            if (!IO.IsPathFullyQualified(dir))
                continue;
            var candidate = IO.GetFullPath(IO.Combine(dir, name));
            if (File.Exists(candidate))
                return candidate;
        }
        throw new FileNotFoundException(Local("Instala ", "Install ") + name + Local(" junto a NexoClips.exe.", " next to NexoClips.exe."));
    }
}
