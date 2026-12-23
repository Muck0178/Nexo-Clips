#if QA
namespace NexoClips;

partial class Recorder
{
    internal static async Task Benchmark(string log)
    {
        var p = new Profile { Codec = "CPU H.264", Seconds = 6, Fps = 30, Rate = 20, Desktop = 0, Mic = 0 };
        using var recorder = new Recorder(p, true);
        for (int i = 0; i < 150 && recorder.Duration < 5.4 && recorder.Error == null; i++) await Task.Delay(80);
        await Task.Delay(3100);
        if (recorder.Error != null || recorder.Duration < 5) throw new Exception(recorder.Error ?? "Buffer incomplete");
        lock (recorder.ring)
        {
            long reserved = recorder.ring.Sum(s => (long)s.data.Capacity) + recorder.current.Capacity;
            if (reserved < recorder.Bytes) throw new Exception("Invalid segment allocation");
            File.AppendAllText(log, $"{Updates.Current} synthetic 640x360 / CPU H.264 / 30 fps / 20 Mbps / {recorder.Duration:F2} s / payload={recorder.Bytes} / reserved={reserved} / segments={recorder.ring.Count}\n");
        }
        File.AppendAllText(log, await recorder.Save(Path.GetDirectoryName(log)!));
    }
}
#endif
