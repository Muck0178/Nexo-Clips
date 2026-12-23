using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace NexoClips;

public partial class MainWindow
{
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    Image? previewImage;
    StackPanel? previewPlaceholder;
    Process? previewProcess;
    string? previewSource;
    long previewRetry;
    Recorder? previewFeed;
    WeakReference<Recorder>? incompatibleFeed;
    CancellationTokenSource? previewLifetime;

    void StopPreview()
    {
        var process = previewProcess;
        previewProcess = null;
        previewFeed = null;
        previewLifetime?.Cancel();
        previewLifetime = null;
        previewSource = null;
        resetPreview?.Invoke();
        if (process == null) return;
        try { if (!process.HasExited) process.Kill(); }
        catch (InvalidOperationException) { }
        catch (Exception ex) { Log.Write("Preview", ex); }
    }

    Profile? PreviewProfile() => running ?? (movie != null ? manualProfile : Target());

    void SyncPreview()
    {
        if (UpdateBlocked || !BackgroundClose || !cfg.ShowPreview || !showingStudio || previewImage == null || !IsVisible ||
            WindowState == WindowState.Minimized || hwnd == 0)
        {
            if (previewProcess != null) StopPreview();
            return;
        }
        var p = PreviewProfile();
        if (p == null) { StopPreview(); return; }
        string source;
        if (p.Exe != "")
        {
            IntPtr window;
            if (running != null) window = StillOpen() ? tracked : 0;
            else if (movie != null)
            {
                GetWindowThreadProcessId(movieWindow, out int id);
                window = id == moviePid ? movieWindow : 0;
            }
            else window = ResolveWindow(p).window;
            if (window == 0 || IsIconic(window)) { StopPreview(); return; }
            source = $"hwnd={window.ToInt64()}";
        }
        else source = $"monitor_idx={p.Monitor}";
        source += $":capture_cursor={(p.Cursor ? 1 : 0)}";
        var feed = rec ?? movie;
        if (feed != null && incompatibleFeed != null && incompatibleFeed.TryGetTarget(out var failed) && failed == feed)
            feed = null;
        if (previewSource == source && previewFeed == feed) return;
        if (previewProcess != null) StopPreview();
        if (Environment.TickCount64 < previewRetry) return;
        _ = PreviewFrames(source, previewImage, feed);
    }

    async Task PreviewFrames(string source, Image image, Recorder? feed)
    {
        const int width = 640, height = 360;
        using var lifetime = new CancellationTokenSource();
        var token = lifetime.Token;
        using var process = new Process();
        previewLifetime = lifetime;
        previewFeed = feed;
        previewProcess = process;
        previewSource = source;
        try
        {
            string filter = $"gfxcapture={source}:max_framerate=12:width={width}:height={height}:resize_mode=scale_aspect:output_fmt=bgra";
            string input = feed == null
                ? $"-f lavfi -i {filter} -vf hwdownload,format=bgra"
                : "-hwaccel d3d11va -hwaccel_output_format d3d11 -threads 1 -probesize 32768 -analyzeduration 1 -f mpegts -i pipe:0 " +
                  "-vf fps=12,hwdownload,format=nv12,scale=640:360:force_original_aspect_ratio=decrease:flags=fast_bilinear,pad=640:360:(ow-iw)/2:(oh-ih)/2,format=bgra";
            process.StartInfo = new(Tools.Path("ffmpeg.exe"),
                $"-nostdin -v error -filter_threads 1 {input} -an -c:v rawvideo -threads 1 -pix_fmt bgra -f rawvideo pipe:1")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardInput = feed != null };
            if (!process.Start()) throw new IOException("FFmpeg");
            if (feed != null)
            {
                var sink = process.StandardInput.BaseStream;
                _ = Task.Run(async () =>
                {
                    try { await feed.FeedPreview(sink, token); }
                    catch (Exception ex) when (token.IsCancellationRequested) { _ = ex; }
                    catch (Exception ex) { Log.Write("Preview feed", ex); }
                });
            }
            var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
            var pixels = new byte[width * height * 4];
            var stream = process.StandardOutput.BaseStream;
            // Read off the UI thread with at most one frame pending on the dispatcher.
            await Task.Run(async () =>
            {
                bool first = true;
                while (true)
                {
                    if (first && feed != null)
                        await stream.ReadExactlyAsync(pixels, token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token);
                    else await stream.ReadExactlyAsync(pixels, token);
                    first = false;
                    bool displayed = await Dispatcher.InvokeAsync(() =>
                    {
                        if (process != previewProcess) return false;
                        bitmap.WritePixels(new(0, 0, width, height), pixels, width * 4, 0);
                        if (image.Source == null)
                        {
                            image.Source = bitmap;
                            if (previewPlaceholder != null) previewPlaceholder.Visibility = Visibility.Collapsed;
                        }
                        return true;
                    }, System.Windows.Threading.DispatcherPriority.Background);
                    if (!displayed) return;
                }
            });
        }
        catch (Exception ex)
        {
            if (previewProcess == process)
            {
                Log.Write("Preview", ex);
                if (feed != null)
                {
                    incompatibleFeed = new(feed);
                    StopPreview();
                    SyncPreview();
                }
                else previewRetry = Environment.TickCount64 + 10000;
            }
        }
        finally
        {
            if (previewProcess == process) StopPreview();
        }
    }
}
