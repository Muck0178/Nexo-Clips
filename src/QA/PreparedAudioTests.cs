#if QA
using System.Threading;

namespace NexoClips;

internal static class PreparedAudioTests
{
    internal static async Task Run(string source, string output, bool replayOnly = false)
    {
        string log = Path.Combine(output, "benchmark.txt");
        File.WriteAllText(log, "");
        void Report(string line) => File.AppendAllText(log, line + Environment.NewLine);
        using var token = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        Task<string> Hash(string file) => DeliveryCopy.Tool("ffmpeg.exe", token.Token, "-v", "error", "-i", file,
            "-map", "0", "-c", "copy", "-f", "streamhash", "-hash", "sha256", "-");
        var clock = new Stopwatch();
        if (!replayOnly)
        {
            var profile = new Profile { Desktop = 100, Mic = 100 };
            var duration = await MediaJob.Duration(Path.Combine(source, "video.ts"));
            clock.Start();
            string baseline = await Recorder.FinalizeMedia(source, profile, [100, 100]);
            Report($"Recording baseline, encoded during finalization: {clock.Elapsed.TotalSeconds:F2}s");
            clock.Restart();
            using var stage = new PreparedAudio(source, [2, 1], [100, 100], () => duration + 5);
            while (!stage.Finished && stage.Frames < Math.Floor(duration * 48000) - 4800 && clock.Elapsed < TimeSpan.FromMinutes(3))
                await Task.Delay(100);
            if (stage.Finished || stage.Frames < Math.Floor(duration * 48000) - 4800)
                throw new Exception("Background AAC did not reach the stop point. Prepared frames: " + stage.Frames);
            Report($"Background AAC preparation: {clock.Elapsed.TotalSeconds:F2}s");
            clock.Restart();
            string prepared = await Recorder.FinalizeMedia(source, profile, [100, 100], preparation: stage);
            Report($"Recording stop with prepared AAC: {clock.Elapsed.TotalSeconds:F2}s");
            if (!stage.Reused) throw new Exception("The prepared AAC did not reach the final file");
            if (await Hash(baseline) != await Hash(prepared) || !(await ClipAudio.Inspect(prepared, token.Token)).HasDefaultMix)
                throw new Exception("Prepared video/audio packets differ from the original mux");
            Report("Recording: identical encoded video and AAC payloads for all four streams");
            await CheckGrowing(source, output, token.Token, Report);
            if (duration < 60) return;
        }

        var replay = new Recorder(new Profile { Name = "Synthetic 300s replay", Desktop = 100, Mic = 100, Seconds = 300,
            Fps = 30, Rate = 4, Codec = "CPU H.264" }, test: true, paceSynthetic: false);
        try
        {
            var wait = Stopwatch.StartNew();
            while (replay.Duration < 300 && wait.Elapsed < TimeSpan.FromSeconds(80))
                await Task.Delay(100);
            if (replay.Duration < 300) throw new Exception(replay.Error ?? "Could not fill the five-minute replay");
        }
        finally { replay.Dispose(); }
        replay.SeedSyntheticReplayAudio(source);

        string? replayHash = null;
        foreach (var profilePass in new[] { false, true, true, false })
        {
            clock.Restart();
            var result = await replay.Save(output, optimizeAudio: profilePass);
            Report($"Replay {(profilePass ? "interleaved" : "two WAV inputs")} {clock.Elapsed.TotalSeconds:F3}s");
            if (!(await ClipAudio.Inspect(result, token.Token)).HasDefaultMix || Math.Abs(await MediaJob.Duration(result) - 300) > 2)
                throw new Exception("The replay changed duration or audio layout");
            string hash = await Hash(result);
            replayHash ??= hash;
            if (replayHash != hash) throw new Exception("Interleaved replay preparation changed the encoded packets");
        }
    }

    static async Task CheckGrowing(string source, string output, CancellationToken token, Action<string> report)
    {
        var folder = Directory.CreateDirectory(Path.Combine(output, "growing-" + Guid.NewGuid().ToString("N"))).FullName;
        var video = Path.Combine(folder, "video.ts");
        const int seconds = 30;
        await DeliveryCopy.Tool("ffmpeg.exe", token, "-v", "error", "-i", Path.Combine(source, "video.ts"), "-t", "30",
            "-map", "0:v:0", "-c", "copy", "-f", "mpegts", video);
        double duration = await MediaJob.Duration(video, token);
        var channels = new[] { 2, 1 };
        var files = channels.Select((channel, i) =>
        {
            using var input = File.OpenRead(Path.Combine(source, i + ".raw"));
            var bytes = new byte[(seconds + 1) * 48000 * channel * sizeof(float)];
            input.ReadExactly(bytes);
            return bytes.AsMemory();
        }).ToArray();
        using var pc = new FileStream(Path.Combine(folder, "0.raw"), FileMode.Create, FileAccess.Write, FileShare.Read);
        using var mic = new FileStream(Path.Combine(folder, "1.raw"), FileMode.Create, FileAccess.Write, FileShare.Read);
        const int lag = 5;
        int samples = (int)(duration * 48000);
        var outputs = new[] { pc, mic };
        for (int i = 0; i < 2; i++)
        {
            await outputs[i].WriteAsync(files[i][..((samples - lag * 48000) * channels[i] * sizeof(float))], token);
            await outputs[i].FlushAsync(token);
        }
        using var stage = new PreparedAudio(folder, channels, [100, 100], () => duration);
        var wait = Stopwatch.StartNew();
        while (!stage.Finished && stage.Frames < samples - lag * 48000 - 100 && wait.Elapsed < TimeSpan.FromSeconds(20))
            await Task.Delay(50, token);
        if (stage.Finished || stage.Frames < samples - lag * 48000 - 100 || stage.Frames > samples - lag * 48000)
            throw new Exception("The preparation did not wait for the last five seconds of PCM");
        for (int i = 0; i < 2; i++)
        {
            int stride = channels[i] * sizeof(float);
            await outputs[i].WriteAsync(files[i][((samples - lag * 48000) * stride)..(samples * stride)], token);
            await outputs[i].DisposeAsync();
        }
        var profile = new Profile { Desktop = 100, Mic = 100 };
        var actual = await Recorder.FinalizeMedia(folder, profile, [100, 100], preparation: stage);
        var reference = await Recorder.FinalizeMedia(folder, profile, [100, 100]);
        if (!stage.Reused) throw new Exception("Recording with live PCM did not use its prepared audio");
        Task<string> Decode(string path) => DeliveryCopy.Tool("ffmpeg.exe", token, "-v", "error", "-i", path, "-map", "0:a",
            "-c:a", "pcm_f32le", "-f", "framemd5", "-");
        if (await Decode(actual) != await Decode(reference))
            throw new Exception("The recovered tail or AAC sample alignment differs after remux");
        report("Growing PCM: five-second tail retained with identical decoded audio samples and timestamps");
        var mkv = await Recorder.FinalizeMedia(folder, profile with { Container = "mkv" }, [100, 100], live: true);
        if (!mkv.EndsWith(".mkv") || !(await ClipAudio.Inspect(mkv, token)).HasDefaultMix)
            throw new Exception("MKV finalization lost its three audio tracks");
        report("MKV retains the default mix and both isolated audio tracks through the original mux");
    }
}
#endif
