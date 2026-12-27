using System.Threading;

namespace NexoClips;

// PCM remains the recovery source. The optional AAC sidecar is used only
// after both input writers and the encoder have completed successfully.
internal sealed class PreparedAudio : IDisposable
{
    readonly CancellationTokenSource stop = new();
    readonly TaskCompletionSource<long> end = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly Task<bool> work;
    readonly string path;
    long written;
    internal int Count { get; }
    internal long Frames => Interlocked.Read(ref written);
    internal bool Finished => work.IsCompleted;
    internal bool Reused { get; set; }
    int disposed;

    internal PreparedAudio(string folder, int[] channels, int[] gains, Func<double> elapsed)
    {
        path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".audio.m4a");
        Count = channels.Length;
        work = Task.Run(() => Encode(folder, channels, gains, elapsed));
    }

    async Task<bool> Encode(string folder, int[] channels, int[] gains, Func<double> elapsed)
    {
        try
        {
            MediaSpace.Require(folder, 64L * 1024 * 1024);
            var options = new ProcessStartInfo(Tools.Path("ffmpeg.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                RedirectStandardInput = true,
                ArgumentList = { "-nostdin", "-v", "error", "-filter_complex_threads", "2", "-progress", "pipe:1", "-stats_period", "1" }
            };
            void Add(params string[] args) { foreach (string arg in args) options.ArgumentList.Add(arg); }
            Add("-f", "f32le", "-ar", "48000", "-ac", channels.Sum().ToString(), "-i", "pipe:0");
            if (channels.Length == 2)
                Add(ClipAudio.CaptureOptions(ClipAudio.InterleavedGraph(0, gains[0], gains[1])));
            else
                Add("-map", "0:a:0", "-af", $"volume={gains[0]}/100", "-c:a", "aac", "-b:a", "192k");
            Add("-abort_on", "empty_output_stream", path);
            using var process = Process.Start(options)!;
            try { process.PriorityClass = ProcessPriorityClass.BelowNormal; }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                try { if (!process.HasExited) process.Kill(); } catch { }
                throw;
            }
            await MediaJob.Complete(process, 86400, async token =>
            {
                using var pipe = process.StandardInput.BaseStream;
                await Feed(pipe, folder, channels, elapsed, token);
            }, cancel: stop.Token);
            return new FileInfo(path).Length > 0;
        }
        catch (Exception ex)
        {
            if (!stop.IsCancellationRequested) Log.Write("Audio preparation", ex);
            return false;
        }
    }

    async Task Feed(Stream pipe, string folder, int[] channels, Func<double> elapsed, CancellationToken token)
    {
        const int chunk = 4096;
        var tracks = new List<FileStream>();
        try
        {
            for (int i = 0; i < Count; i++)
                tracks.Add(new FileStream(Path.Combine(folder, i + ".raw"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
                    64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan));
            var data = channels.Select(channel => new byte[chunk * channel * sizeof(float)]).ToArray();
            var combined = Count == 2 ? new byte[chunk * 3 * sizeof(float)] : data[0];
            long frames = 0;
            while (true)
            {
                bool finished = end.Task.IsCompletedSuccessfully;
                long target = finished ? end.Task.Result : (long)(Math.Max(0, elapsed() - 5) * 48000);
                if (frames > target && finished) throw new IOException("Prepared audio extends past the video");
                if (!finished)
                    for (int i = 0; i < Count; i++)
                        target = Math.Min(target, tracks[i].Length / (channels[i] * sizeof(float)));
                int count = (int)Math.Min(chunk, Math.Max(0, target - frames));
                if (count == 0)
                {
                    if (finished) return;
                    await Task.Delay(250, token);
                    continue;
                }
                for (int i = 0; i < Count; i++)
                {
                    var pcm = tracks[i];
                    var buffer = data[i];
                    int stride = channels[i] * sizeof(float);
                    int size = count * stride;
                    int readable = (int)Math.Min(size, (pcm.Length - pcm.Position) / stride * stride);
                    if (readable > 0) await pcm.ReadExactlyAsync(buffer.AsMemory(0, readable), token);
                    if (readable < size) buffer.AsSpan(readable, size - readable).Clear();
                }
                if (Count == 2)
                    ClipAudio.Interleave(data[0].AsSpan(0, count * 8), data[1].AsSpan(0, count * 4), combined);
                await pipe.WriteAsync(combined.AsMemory(0, count * (Count == 2 ? 3 : channels[0]) * sizeof(float)), token);
                frames += count;
                Interlocked.Exchange(ref written, frames);
            }
        }
        finally { foreach (var track in tracks) track.Dispose(); }
    }

    internal async Task<string?> Finish(double duration)
    {
        long samples = (long)Math.Round(duration * 48000);
        long processed = Frames;
        if (processed < samples - 48000 * 15 || processed > samples)
        {
            Log.Write("Prepared audio", $"Time range: {processed} frames for {samples} expected");
            return null;
        }
        end.TrySetResult(samples);
        try
        {
            using var closing = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            closing.CancelAfter(TimeSpan.FromSeconds(12));
            if (!await work.WaitAsync(closing.Token)) return null;
            double measured = await MediaJob.Duration(path, closing.Token);
            if (Math.Abs(measured - duration) > .05)
            {
                Log.Write("Prepared audio", FormattableString.Invariant($"Duration: {measured:F3}s for {duration:F3}s expected"));
                return null;
            }
            var layout = await ClipAudio.Inspect(path, closing.Token).WaitAsync(closing.Token);
            if (layout.Count == (Count == 2 ? 3 : Count) && (Count != 2 || layout.HasDefaultMix)) return path;
            Log.Write("Prepared audio", $"Track layout: {layout.Count} tracks, mix={layout.HasDefaultMix}");
            return null;
        }
        catch (Exception ex) { Log.Write("Prepared audio", ex); return null; }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        stop.Cancel();
        _ = work.ContinueWith(_ => DeleteSidecar(), TaskScheduler.Default);
    }

    internal async Task DiscardAsync()
    {
        Dispose();
        try { await work.WaitAsync(TimeSpan.FromSeconds(2)); DeleteSidecar(); }
        catch (Exception ex) { Log.Write("Discard prepared audio", ex); }
    }

    void DeleteSidecar()
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
