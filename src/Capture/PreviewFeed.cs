using System.Threading;

namespace NexoClips;

partial class Recorder
{
    // Pull at the decoder's pace. No queues or writes on the encoder thread.
    internal async Task FeedPreview(Stream pipe, CancellationToken token)
    {
        using (pipe)
        {
            var buffer = new byte[VideoSegment.BlockSize];
            if (movieDir != null)
            {
                string path = Path.Combine(movieDir, "video.ts");
                while (!File.Exists(path)) await Task.Delay(50, token);
                await using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.Asynchronous);
                // Join an existing recording at the next random access point.
                if (file.Length > buffer.Length) file.Position = file.Length / 188 * 188;
                while (!token.IsCancellationRequested && !stopping)
                {
                    int n = await file.ReadAsync(buffer, token);
                    if (n == 0) await Task.Delay(32, token);
                    else await pipe.WriteAsync(buffer.AsMemory(0, n), token);
                }
                return;
            }
            long sequence = -1;
            int offset = 0;
            while (!token.IsCancellationRequested && !stopping)
            {
                int count;
                lock (ring)
                {
                    // Readers take only a bounded copy under the ring lock. If the
                    // decoder stalls beyond retention, restart on the newest GOP.
                    var segment = sequence == current.Sequence ? current :
                        sequence < 0 ? null : ring.FirstOrDefault(p => p.data.Sequence == sequence).data;
                    if (segment == null || (offset == segment.Length && segment != current))
                    {
                        segment = segment == null ? current :
                            ring.FirstOrDefault(p => p.data.Sequence == sequence + 1).data ?? current;
                        sequence = segment.Sequence;
                        offset = 0;
                    }
                    count = segment.CopyTo(offset, buffer);
                    offset += count;
                }
                if (count > 0) await pipe.WriteAsync(buffer.AsMemory(0, count), token);
                else await Task.Delay(32, token);
            }
        }
    }
}
