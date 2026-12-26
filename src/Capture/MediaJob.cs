using System.Globalization;
using System.Threading;

namespace NexoClips;

internal static class MediaJob
{
    internal const string Progress = "-progress pipe:1 -stats_period 1 ";

    internal static async Task<double> Duration(string path, CancellationToken cancel = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        string raw = await DeliveryCopy.Tool("ffprobe.exe", timeout.Token, "-v", "error",
            "-show_entries", "format=duration", "-of", "csv=p=0", path).WaitAsync(timeout.Token);
        if (!double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) ||
            !double.IsFinite(seconds) || seconds <= 0)
            throw new InvalidDataException(Local("No se pudo medir la duración del video. Se conservan los archivos de recuperación.",
                "Could not measure the video duration. Recovery files are kept."));
        return seconds;
    }

    internal static async Task VerifyVideoEnd(string path, double expected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        // Short MP4s do not need an indexed seek. Seeking to zero can skip the
        // first/only GOP when the capture has a nonzero edit-list offset.
        string[] interval = expected <= 12 ? [] :
            ["-read_intervals", (expected - 12).ToString("0.###", CultureInfo.InvariantCulture) + "%"];
        var packets = await DeliveryCopy.Tool("ffprobe.exe", timeout.Token, ["-v", "error",
            "-select_streams", "v:0", .. interval, "-show_entries", "format=start_time:packet=pts_time",
            "-of", "compact=p=1:nk=0", path]).WaitAsync(timeout.Token);
        double start = 0, end = double.NegativeInfinity;
        foreach (var packet in packets.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var field in packet.TrimEnd().Split('|'))
            {
                int equals = field.IndexOf('=');
                if (equals < 0 || !double.TryParse(field.AsSpan(equals + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double timestamp) ||
                    !double.IsFinite(timestamp)) continue;
                if (field.StartsWith("pts_time=", StringComparison.Ordinal)) end = Math.Max(end, timestamp);
                else if (field.StartsWith("start_time=", StringComparison.Ordinal)) start = timestamp;
            }
        }
        double observed = end - start;
        if (!double.IsFinite(observed) || observed < expected - Math.Min(2, Math.Max(.3, expected * .05)))
        {
            Log.Write("Validate video", FormattableString.Invariant($"Expected {expected:F3}s, last video packet {end:F3}s, output start {start:F3}s"));
            throw new InvalidDataException(Local("El video final está incompleto. Se conservan los archivos de recuperación.",
                "The output video is incomplete. Recovery files are kept."));
        }
    }

    internal static async Task<string> Errors(Process process, CancellationToken token = default)
    {
        string? line;
        var tail = new Queue<string>(12);
        while ((line = await process.StandardError.ReadLineAsync(token)) != null)
        {
            if (line.Length == 0) continue;
            if (tail.Count == 12) tail.Dequeue();
            tail.Enqueue(line.Length <= 400 ? line : line[..400]);
        }
        return string.Join(Environment.NewLine, tail);
    }

    internal static async Task Complete(Process process, double duration, Func<CancellationToken, Task>? input = null,
        IProgress<int>? progress = null, TimeSpan? stallLimit = null, CancellationToken cancel = default, int deadlineFactor = 1)
    {
        // MPEG-TS input can block a pipe when FFmpeg stops reading. A stall kills
        // the child and releases the writer as well as the output readers.
        var noProgress = stallLimit ?? TimeSpan.FromMinutes(2);
        using var stall = new CancellationTokenSource(noProgress);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(duration * deadlineFactor + 900, 240, 86400)));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(stall.Token, deadline.Token, cancel);
        var token = stop.Token;
        void Kill()
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        }
        using var cancellation = token.Register(Kill);
        async Task ReadProgress()
        {
            long time = 0, size = 0;
            int shown = -1;
            while (await process.StandardOutput.ReadLineAsync(token) is { } line)
            {
                int split = line.IndexOf('=');
                if (split < 0 || !long.TryParse(line.AsSpan(split + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out long value)) continue;
                if (line.StartsWith("out_time_us=", StringComparison.Ordinal) && value > time)
                {
                    time = value;
                    stall.CancelAfter(noProgress);
                    int percent = (int)Math.Clamp(time / (duration * 10000), 0, 99);
                    if (percent != shown) { shown = percent; progress?.Report(percent); }
                }
                else if (line.StartsWith("total_size=", StringComparison.Ordinal) && value > size)
                {
                    size = value;
                    stall.CancelAfter(noProgress);
                }
            }
        }
        async Task<Exception?> WriteInput()
        {
            try { if (input != null) await input(token); }
            catch (IOException ex) { return ex; }
            return null;
        }
        var reading = ReadProgress();
        var errors = Errors(process, token);
        var writing = WriteInput();
        try
        {
            await Task.WhenAll(process.WaitForExitAsync(token), reading, errors, writing).WaitAsync(token);
            if (process.ExitCode != 0 || writing.Result != null)
                throw new IOException(string.IsNullOrWhiteSpace(errors.Result)
                    ? Local("FFmpeg no produjo un archivo válido.", "FFmpeg did not produce a valid file.") : errors.Result, writing.Result);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            Kill();
            try { await writing.WaitAsync(TimeSpan.FromSeconds(5)); } catch (OperationCanceledException) { } catch (TimeoutException) { }
            cancel.ThrowIfCancellationRequested();
            throw new TimeoutException(Local("FFmpeg no terminó a tiempo.", "FFmpeg did not finish in time."));
        }
        finally { Kill(); }
    }
}
