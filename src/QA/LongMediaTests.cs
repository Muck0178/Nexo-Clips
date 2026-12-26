#if QA
using System.Runtime.InteropServices;
using System.Threading;

namespace NexoClips;

internal static class LongMediaTests
{
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle file, uint operation,
        IntPtr input, uint inputSize, IntPtr output, uint outputSize, out uint bytes, IntPtr overlapped);

    static void AudioFixture(string path, int channels, int frequency)
    {
        using var track = File.Create(path);
        _ = DeviceIoControl(track.SafeFileHandle, 0x900C4, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
        var samples = new float[48000 * channels];
        for (int i = 0; i < 48000; i++)
            for (int channel = 0; channel < channels; channel++)
                samples[i * channels + channel] = .12f * (float)Math.Sin(i * frequency * 2 * Math.PI / 48000);
        var bytes = MemoryMarshal.AsBytes(samples.AsSpan());
        track.SetLength(4800L * bytes.Length);
        track.Write(bytes);
        track.Position = track.Length - bytes.Length;
        track.Write(bytes);
    }

    internal static async Task Run(string output)
    {
        var log = Path.Combine(output, "long-media.txt");
        File.WriteAllText(log, "");
        void Report(string line) => File.AppendAllText(log, line + Environment.NewLine);
        var input = Directory.CreateDirectory(Path.Combine(output, ".nexo-" + Guid.NewGuid().ToString("N"))).FullName;
        var video = Path.Combine(input, "video.ts");
        var pc = Path.Combine(input, "0.raw");
        var mic = Path.Combine(input, "1.raw");
        var journal = Path.Combine(input, "markers.txt");
        using var test = new CancellationTokenSource(TimeSpan.FromMinutes(6));
        await DeliveryCopy.Tool("ffmpeg.exe", test.Token, "-v", "error", "-f", "lavfi", "-i", "color=black:s=64x36:r=45",
            "-t", "4800", "-threads", "4", "-c:v", "libx264", "-preset", "ultrafast", "-g", "45", "-f", "mpegts", video);
        AudioFixture(pc, 2, 440);
        File.WriteAllText(journal, "4750000");
        var profile = new Profile { Desktop = 100, Mic = 100 };
        try
        {
            await Recorder.FinalizeMedia(input, profile, [100, 100]);
            throw new Exception("A missing isolated track was silently replaced");
        }
        catch (FileNotFoundException)
        {
            if (!File.Exists(video) || !File.Exists(pc) || !File.Exists(journal))
                throw new Exception("A failed recovery removed its source files");
            Report("Missing expected track: failure preserved TS, PCM and markers");
        }
        AudioFixture(mic, 1, 880);
        using var replay = new Recorder(new Profile { Name = "Long synthetic replay", Desktop = 100, Mic = 100, Codec = "CPU H.264", Rate = 4, Fps = 30, Seconds = 300 },
            test: true, paceSynthetic: false);
        for (var wait = Stopwatch.StartNew(); replay.Duration < 300 && wait.Elapsed < TimeSpan.FromSeconds(90);)
            await Task.Delay(250, test.Token);
        if (replay.Duration < 300) throw new Exception(replay.Error ?? "The synthetic replay did not fill");
        var clock = Stopwatch.StartNew();
        var recovery = Recorder.FinalizeMedia(input, profile, [100, 100]);
        var savingReplay = replay.Save(output);
        await Task.WhenAll(recovery, savingReplay);
        var result = await recovery;
        var replayFile = await savingReplay;
        if (Math.Abs(await MediaJob.Duration(replayFile) - 300) > 2 ||
            !(await ClipAudio.Inspect(replayFile, test.Token)).HasDefaultMix)
            throw new Exception("The parallel replay save did not retain 300 seconds and its audio tracks");
        Report("Saved five minutes through the replay pipe while finalizing the recording");
        const double length = 4800;
        if (Math.Abs(await MediaJob.Duration(result) - length) > 1 || !(await ClipAudio.Inspect(result, test.Token)).HasDefaultMix ||
            !LibraryService.Markers(new FileInfo(result)).SequenceEqual(new long[] { 4750000 }))
            throw new Exception("The recovered 80-minute recording is incomplete");
        Report($"80-minute, 45 fps recovery with full PCM files, default mix, isolated tracks and late marker: {clock.Elapsed.TotalSeconds:F1}s");
        async Task CheckSignal(string offset, int track, int wanted, int unwanted)
        {
            var sample = Path.Combine(output, "probe.pcm");
            try
            {
                await DeliveryCopy.Tool("ffmpeg.exe", test.Token, "-v", "error", "-ss", offset, "-i", result,
                    "-map", $"0:a:{track}", "-t", "0.5", "-ac", "1", "-ar", "48000", "-f", "f32le", sample);
                var values = MemoryMarshal.Cast<byte, float>(File.ReadAllBytes(sample)).ToArray();
                double Energy(int frequency)
                {
                    double sine = 0, cosine = 0;
                    for (int i = 0; i < values.Length; i++)
                    {
                        double phase = i * frequency * 2 * Math.PI / 48000;
                        sine += values[i] * Math.Sin(phase);
                        cosine += values[i] * Math.Cos(phase);
                    }
                    return Math.Sqrt(sine * sine + cosine * cosine) / Math.Max(values.Length, 1);
                }
                if (values.Length < 20000 || Energy(wanted) < .025 || (unwanted > 0 && Energy(unwanted) > .006))
                    throw new Exception($"Incorrect tone at {offset} on stream {track}");
            }
            finally { File.Delete(sample); }
        }
        foreach (var offset in new[] { "0.25", "4799.25" })
        {
            await CheckSignal(offset, 0, 440, 0);
            await CheckSignal(offset, 0, 880, 0);
            await CheckSignal(offset, 1, 440, 880);
            await CheckSignal(offset, 2, 880, 440);
        }
        Report("Verified both nonzero source tones in the default mix and isolation at the start and end");

        string cut = await MainWindow.ExportCut(new FileInfo(result), 4500000, 4800000, 100, test.Token, fast: true);
        await MediaJob.VerifyVideoEnd(cut, 300);
        if (!File.Exists(result)) throw new Exception("Five-minute export changed the original");
        Report("Five-minute clip export valid and original retained");
        try
        {
            await MediaJob.VerifyVideoEnd(cut, 4800);
            throw new Exception("Truncated final file accepted");
        }
        catch (InvalidDataException) { Report("Truncated MP4 correctly rejected"); }

        var stalled = new ProcessStartInfo(Tools.Path("ffmpeg.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            ArgumentList = { "-nostdin", "-v", "error", "-re", "-f", "lavfi", "-i", "color=black:s=64x36:r=2", "-t", "30", "-f", "null", "-" }
        };
        using var process = Process.Start(stalled)!;
        try
        {
            await MediaJob.Complete(process, 30, stallLimit: TimeSpan.FromMilliseconds(400));
            throw new Exception("The watchdog accepted a silent process");
        }
        catch (TimeoutException)
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            if (!File.Exists(video) || !File.Exists(pc) || !File.Exists(mic)) throw new Exception("Recovery files were removed");
            Report("A stalled FFmpeg child was killed and the recovery files remained");
        }
    }
}
#endif
