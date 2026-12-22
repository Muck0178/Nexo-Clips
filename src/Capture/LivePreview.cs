using System.Runtime.InteropServices;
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

    void StopPreview()
    {
        var process = previewProcess;
        previewProcess = null;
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
        if (previewSource == source) return;
        if (previewProcess != null) StopPreview();
        if (Environment.TickCount64 < previewRetry) return;
        _ = PreviewFrames(source, previewImage);
    }

    async Task PreviewFrames(string source, Image image)
    {
        const int width = 640, height = 360;
        using var process = new Process();
        previewProcess = process;
        previewSource = source;
        try
        {
            string filter = $"gfxcapture={source}:max_framerate=12:width={width}:height={height}:resize_mode=scale_aspect:output_fmt=bgra";
            process.StartInfo = new(Tools.Path("ffmpeg.exe"),
                $"-nostdin -v error -f lavfi -i {filter} -vf hwdownload,format=bgra -c:v rawvideo -threads 1 -pix_fmt bgra -f rawvideo pipe:1")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            if (!process.Start()) throw new IOException("FFmpeg");
            var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
            var pixels = new byte[width * height * 4];
            var stream = process.StandardOutput.BaseStream;
            // Read off the UI thread with at most one frame pending on the dispatcher.
            await Task.Run(async () =>
            {
                while (true)
                {
                    await stream.ReadExactlyAsync(pixels);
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
                previewRetry = Environment.TickCount64 + 10000;
            }
        }
        finally
        {
            if (previewProcess == process) StopPreview();
        }
    }
}
