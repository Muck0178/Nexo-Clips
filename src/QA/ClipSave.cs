#if QA
using System.Text.Json;
using System.Windows.Media;

namespace NexoClips;

public partial class MainWindow
{
    internal async Task CheckClipSaveFeedback(string output, System.Windows.Forms.Screen display, List<string> checks)
    {
        var folder = Directory.CreateDirectory(Path.Combine(output, Path.GetRandomFileName())).FullName;
        cfg.Folder = folder;
        cfg.Webhook = "";
        cfg.Notify = cfg.NotifySaved = cfg.NotifyError = cfg.NotifyState = true;
        cfg.ToneStart = cfg.ToneSave = cfg.ToneError = false;
        cfg.ToastSeconds = 1;
        running = new Profile { Name = "Feedback", Codec = "CPU H.264", Desktop = 0, Mic = 0, Seconds = 4, Delay = 2 };
        rec = new Recorder(running, true);
        armed = true;
        var clock = new Stopwatch();
        var progress = new TaskCompletionSource<long>();
        var completed = new TaskCompletionSource<long>();
        void Rendered(object? sender, EventArgs args)
        {
            if (toast?.CurrentKind == Alert.Saving) progress.TrySetResult(clock.ElapsedMilliseconds);
            if (toast?.CurrentKind == Alert.Saved) completed.TrySetResult(clock.ElapsedMilliseconds);
        }
        CompositionTarget.Rendering += Rendered;
        try
        {
            for (int attempt = 0; attempt < 50 && rec.Duration < 1; attempt++) await Task.Delay(100);
            Popup(Alert.Preview, "Previous notification", display);
            clock.Start();
            Trigger(1);
            if (!busy || toast?.CurrentKind != Alert.Saving || !Notice.Text.Contains("2"))
                throw new Exception("Save did not immediately replace the previous alert with the configured delay");
            Popup(Alert.Detected, "New capture state", display);
            var first = await progress.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await Task.Delay(1150);
            if (toast?.CurrentKind != Alert.Saving || Directory.GetFiles(folder, "*.mp4").Length != 0)
                throw new Exception("Progress expired or the clip was saved before the requested delay");
            var last = await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var file = Directory.GetFiles(folder, "*.mp4").Single();
            if (last < 2000 || toast?.Queued != 1 || new FileInfo(file).Length == 0)
                throw new Exception("Success did not replace progress or lost a new queued alert");
            checks.Add($"Trigger(1) to WPF render: progress {first} ms, success {last} ms with 2000 ms configured delay");

            running.Delay = 0;
            progress = new();
            completed = new();
            clock.Restart();
            Trigger(1);
            first = await progress.Task.WaitAsync(TimeSpan.FromSeconds(3));
            last = await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            checks.Add($"Trigger(1) to WPF render: progress {first} ms, success {last} ms with no configured delay");

            cfg.Folder = file;
            await SaveAsync();
            if (toast?.CurrentKind != Alert.Failure) throw new Exception("Save error waited behind a previous alert");

            cfg.NotifyError = false;
            await SaveAsync();
            if (toast?.CurrentKind is Alert.Saving or Alert.Failure) throw new Exception("Muted errors left progress or an error visible");
            cfg.NotifySaved = false;
            cfg.NotifyError = true;
            cfg.Folder = folder;
            await SaveAsync();
            if (toast?.CurrentKind is Alert.Saving or Alert.Saved) throw new Exception("Muted save still displayed a notice");
            checks.Add("Immediate save/error, configured delay, new queued alert, and notification preferences OK");
        }
        finally
        {
            CompositionTarget.Rendering -= Rendered;
            armed = false;
            Stop();
            toast?.Clear();
        }
    }

    internal static async Task CheckClipSaveBenchmark(string output)
    {
        var log = Path.Combine(output, "save.txt");
        File.WriteAllText(log, "");
        var profile = new Profile
        {
            Name = "Synthetic replay", Codec = "NVENC H.264", Fps = 45, Rate = 22,
            Seconds = 60, Desktop = 100, Mic = 80, Container = "mp4"
        };
        using var recorder = new Recorder(profile, true);
        for (var timeout = Stopwatch.StartNew(); recorder.Duration < profile.Seconds && timeout.Elapsed < TimeSpan.FromSeconds(80);)
            await Task.Delay(200);
        if (recorder.Duration < profile.Seconds) throw new Exception(recorder.Error ?? "Replay did not fill");
        for (int i = 0; i < 3; i++)
        {
            var clock = Stopwatch.StartNew();
            var path = await recorder.Save(output);
            clock.Stop();
            var probe = new ProcessStartInfo(Tools.Path("ffprobe.exe")) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var arg in new[] { "-v", "error", "-show_streams", "-show_format", "-of", "json", path })
                probe.ArgumentList.Add(arg);
            using var process = Process.Start(probe)!;
            var json = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            using var result = JsonDocument.Parse(json);
            var streams = result.RootElement.GetProperty("streams").EnumerateArray().ToArray();
            var duration = double.Parse(result.RootElement.GetProperty("format").GetProperty("duration").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
            if (process.ExitCode != 0 || streams.Count(s => s.GetProperty("codec_type").GetString() == "video") != 1 ||
                streams.Count(s => s.GetProperty("codec_type").GetString() == "audio") != 3 || duration < 59 || duration > 62)
                throw new Exception("Expected about 60 seconds, one video stream, a mix and two isolated audio tracks: " + json);
            File.AppendAllText(log, FormattableString.Invariant($"Save {i + 1}: {clock.Elapsed.TotalMilliseconds:F0} ms, {duration:F3} s, {new FileInfo(path).Length} bytes, a mix and two isolated audio tracks\n"));
        }
    }
}
#endif
