using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NexoClips;

public partial class MainWindow
{
    Action? loadVisibleTiles;
    CancellationTokenSource? hover;
    readonly SemaphoreSlim hoverDecoder = new(1, 1);

    void StopHover()
    {
        hover?.Cancel();
        hover = null;
    }

    void EnableHover(Button tile, Grid frame, FileInfo file, Window? overlay = null)
    {
        CancellationTokenSource? active = null;
        tile.MouseEnter += async (_, _) =>
        {
            if (!cfg.HoverPreview || UpdateBlocked) return;
            if (overlay == null ? !IsActive || page != 4 || viewingMedia : !overlay.IsActive) return;
            StopHover();
            using var session = new CancellationTokenSource();
            active = hover = session;
            try
            {
                await Task.Delay(280, session.Token);
                await hoverDecoder.WaitAsync(session.Token);
                try { await HoverVideo(frame, file, session.Token); }
                finally { hoverDecoder.Release(); }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!session.IsCancellationRequested) Log.Write("Hover", ex); }
            finally
            {
                if (hover == session) hover = null;
                if (active == session) active = null;
            }
        };
        tile.MouseLeave += (_, _) => active?.Cancel();
        tile.Unloaded += (_, _) => active?.Cancel();
    }

    static async Task HoverVideo(Grid frame, FileInfo file, CancellationToken token)
    {
        const int width = 352, height = 198, fps = 10;
        // Keep the normal thumbnail underneath, including when the decoder fails.
        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
        var video = new Image { Source = bitmap, Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
        var pixels = new byte[width * height * 4];
        var start = new ProcessStartInfo(Tools.Path("ffmpeg.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            ArgumentList = { "-nostdin", "-v", "quiet", "-threads", "2", "-filter_threads", "1",
                "-i", file.FullName, "-map", "0:v:0", "-an", "-sn", "-dn", "-t", "6",
                "-vf", $"fps={fps},scale={width}:{height}:force_original_aspect_ratio=decrease:flags=fast_bilinear,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2",
                "-pix_fmt", "bgra", "-threads", "1", "-f", "rawvideo", "pipe:1" }
        };
        using var ff = Process.Start(start)!;
        void Stop()
        {
            try { if (!ff.HasExited) ff.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception ex) { Log.Write("Hover", ex); }
        }
        using var cancel = token.Register(Stop);
        try
        {
            var pipe = ff.StandardOutput.BaseStream;
            await Task.Run(async () =>
            {
                while (!token.IsCancellationRequested)
                {
                    long stamp = Stopwatch.GetTimestamp();
                    try { await pipe.ReadExactlyAsync(pixels, token); }
                    catch (EndOfStreamException) { break; }
                    await frame.Dispatcher.InvokeAsync(() =>
                    {
                        token.ThrowIfCancellationRequested();
                        bitmap.WritePixels(new(0, 0, width, height), pixels, width * 4, 0);
                        if (video.Parent == null) frame.Children.Insert(2, video);
                    }, DispatcherPriority.Background, token);
                    int delay = 1000 / fps - (int)Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
                    if (delay > 0) await Task.Delay(delay, token);
                }
            }, token);
        }
        finally
        {
            frame.Children.Remove(video);
            Stop();
            await ff.WaitForExitAsync();
        }
    }
}
