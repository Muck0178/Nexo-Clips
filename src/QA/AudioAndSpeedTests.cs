#if QA
using System.Globalization;
using System.Runtime.InteropServices;

namespace NexoClips;

internal static class AudioAndSpeedTests
{
    internal static async Task Run(string tones, string output, Action<string> log)
    {
        var path = Path.Combine(output, $"Mixed-{Guid.NewGuid():N}.mp4");
        await DeliveryCopy.Tool("ffmpeg.exe", default, ["-v", "error", "-i", tones,
            .. ClipAudio.CaptureOptions("[0:a:0]anull[a0];[0:a:1]anull[a1];"), "-map", "0:v:0", "-c:v", "copy", path]);
        var layout = await ClipAudio.Inspect(path, default);
        if (!layout.HasDefaultMix || layout.Pc != 1 || layout.Mic != 2) throw new Exception("Default mix or isolated tracks not identified");
        async Task<float[]> Samples(string file, int track)
        {
            var raw = Path.Combine(output, $"{Guid.NewGuid():N}.pcm");
            try
            {
                await DeliveryCopy.Tool("ffmpeg.exe", default, "-v", "error", "-i", file, "-map", $"0:a:{track}",
                    "-t", "1", "-ar", "48000", "-ac", "1", "-c:a", "pcm_f32le", "-f", "f32le", raw);
                return MemoryMarshal.Cast<byte,float>(await File.ReadAllBytesAsync(raw)).ToArray();
            }
            finally { File.Delete(raw); }
        }
        static double Frequency(float[] samples, int freq)
        {
            double x = 0, y = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double phase = 2 * Math.PI * freq * i / 48000;
                x += samples[i] * Math.Cos(phase);
                y += samples[i] * Math.Sin(phase);
            }
            return Math.Sqrt(x*x+y*y) / Math.Max(1, samples.Length);
        }
        var mixed = await Samples(path, 0);
        var pc = await Samples(path, layout.Pc);
        var mic = await Samples(path, layout.Mic);
        if (Frequency(mixed, 440) < .025 || Frequency(mixed, 880) < .025 ||
            Frequency(pc, 880) > .003 || Frequency(mic, 440) > .003)
            throw new Exception("Default and isolated audio levels incorrect");
        var raw = MemoryMarshal.AsBytes(mic.AsSpan()).ToArray();
        int midpoint = raw.Length / 8 * 4;
        Sound.ApplyMute(raw, midpoint, true);
        if (raw.AsSpan(0, midpoint).IndexOfAnyExcept((byte)0) < 0 || raw.AsSpan(midpoint).IndexOfAnyExcept((byte)0) >= 0)
            throw new Exception("Mute may only silence samples after the change");
        log("Stereo default mix contains both existing test frequencies; PC and Mic remain isolated, mute preserves earlier samples OK");

        var source = new FileInfo(path);
        LibraryService.StoreMarkers(source, [300, 1450]);
        SpeedSection[] sections = [new(100, 550, 50), new(1100, 1800, 200)];
        var edited = await MainWindow.ExportCut(source, 100, 2150, 0, default, microphone:100, speed:sections);
        var length = await DeliveryCopy.Tool("ffprobe.exe", default, "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", edited);
        var seconds = double.Parse(length, CultureInfo.InvariantCulture);
        var voice = await Samples(edited, 0);
        if (Math.Abs(seconds - 2.15) > .12 || !LibraryService.Markers(new FileInfo(edited)).SequenceEqual(new long[]{400,1625}) ||
            Frequency(voice, 880) < .025 || Frequency(voice, 440) > .003 || !File.Exists(path))
            throw new Exception($"Speed export: {seconds}, expected 2.15 seconds, only mic pitch, retimed markers and preserved source");
        log(FormattableString.Invariant($"Slow, normal and fast sections with isolated mic, retained pitch and shifted markers OK ({seconds:0.000}s)"));
    }
}
#endif
