namespace NexoClips;

static class Hardware
{
    public static readonly string[] Codecs = ["NVENC H.264", "NVENC HEVC", "CPU H.264", "AMD H.264 (experimental)", "AMD HEVC (experimental)", "Intel H.264 (experimental)", "Intel HEVC (experimental)"];
    public static readonly string Default = Detect();
    static string Detect()
    {
        try
        {
            using var root = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            var names = string.Join(" ", root!.GetSubKeyNames().Where(x => int.TryParse(x, out _)).Select(x => { using var key = root.OpenSubKey(x); return key?.GetValue("DriverDesc") as string; })).ToUpperInvariant();
            if (names.Contains("NVIDIA"))
                return Codecs[0];
            if (names.Contains("AMD") || names.Contains("RADEON"))
                return Codecs[3];
            if (names.Contains("INTEL"))
                return Codecs[5];
        }
        catch { }
        return Codecs[2];
    }
    public static string Encoder(string name) => name.StartsWith("CPU") ? "libx264" : (name.Contains("HEVC") ? "hevc" : "h264") + (name.StartsWith("AMD") ? "_amf" : name.StartsWith("Intel") ? "_qsv" : "_nvenc");
}
