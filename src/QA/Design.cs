#if QA
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NexoClips;

public partial class MainWindow
{
    static void VisualSnapshot(FrameworkElement content, string path)
    {
        content.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),
            (int)Math.Ceiling(content.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(content);
        WriteDesignImage(bitmap, path);
    }

    static void WriteDesignImage(BitmapSource bitmap, string path)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        png.Save(file);
    }

    internal async Task CheckDesign(string output)
    {
        static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is T item) yield return item;
                foreach (var nested in Find<T>(child)) yield return nested;
            }
        }

        timer.Stop();
        cfg.Folder = Directory.CreateDirectory(Path.Combine(output, Path.GetRandomFileName())).FullName;
        cfg.Notify = false;
        cfg.Compact = false;
        cfg.Theme = "Graphite";
        cfg.Accent = "Amber";
        cfg.Language = "en";
        UiLanguage.Spanish = false;
        cfg.OverlayEnabled = true;
        cfg.SaveKey = new Config().SaveKey;
        cfg.ToggleKey = new Config().ToggleKey;
        cfg.Profiles = [new Profile { Codec = "CPU H.264", Seconds = 10, Fps = 30, Rate = 4, Desktop = 0, Delay = 1 }];
        cfg.Selected = 0;
        ApplyAppearance();
        BuildTransport();
        armed = true;
        running = Current;
        rec = new Recorder(Current, true);
        try
        {
            for (int i = 0; i < 80 && rec.Duration < 2; i++) await Task.Delay(100);
            var sample = await rec.Snapshot();
            var recorder = rec;
            var saveTask = SaveAsync(2);
            Trigger(2);
            bool saveWasProtected = busy && armed && rec == recorder && !toggle.IsEnabled;
            await saveTask;
            if (!saveWasProtected) throw new Exception("Toggle interrupted the synthetic clip save");
            var clip = Directory.GetFiles(cfg.Folder, "*.mp4").Single();
            File.Move(clip, Path.Combine(cfg.Folder, "Synthetic clip.mp4"));
            WriteDesignImage(sample, Path.Combine(cfg.Folder, "Synthetic region.png"));
            File.Copy(Path.Combine(cfg.Folder, "Synthetic clip.mp4"), Path.Combine(cfg.Folder, "Recording - Synthetic.mp4"));

            async Task Studio(string filename, int width, bool showSample)
            {
                int height = width == 980 ? 685 : 710;
                Height = height;
                ShowPage(0);
                Notice.Text = Local("Fuente de prueba sintética", "Synthetic test source");
                var root = (FrameworkElement)Content;
                var size = new Size(width, height);
                root.Measure(size);
                root.Arrange(new Rect(new Point(), size));
                if (showSample)
                {
                    previewImage!.Source = sample;
                    previewPlaceholder!.Visibility = Visibility.Collapsed;
                }
                for (int i = 0; i < 40 && Find<Image>(Body).Count(image => image.Source != null) < (showSample ? 4 : 3); i++)
                    await Task.Delay(100);
                if (Find<Image>(Body).Count(image => image.Source != null) < (showSample ? 4 : 3))
                    throw new Exception("Studio thumbnails are missing");
                root.UpdateLayout();
                var buttons = Find<Button>(Nav).Concat(Find<Button>(NavSupport)).ToArray();
                if (buttons.Length != titles.Length || buttons.Any(button => string.IsNullOrEmpty(AutomationProperties.GetName(button))) ||
                    Sidebar.ActualWidth != (width < 1120 || cfg.Compact ? 64 : 172))
                    throw new Exception("Sidebar links, accessible names or responsive width changed");
                if (Transport.ActualWidth > Workspace.ActualWidth - Sidebar.ActualWidth - 30)
                    throw new Exception("Capture controls extend beyond the workspace");
                VisualSnapshot(root, Path.Combine(output, filename));
            }

            await Studio("studio-en.png", 1240, true);
            await Studio("studio-en-narrow.png", 980, true);

            async Task Overlay(string filename, string primary, string? state = null)
            {
                ToggleOverlay();
                try
                {
                    if (gameOverlay is not { } menu) throw new Exception("Overlay did not open");
                    if (!menu.AllowsTransparency ||
                        ((Viewbox)menu.Content).Child is not Border shell ||
                        ((SolidColorBrush)shell.Background).Color.A is < 230 or > 240)
                        throw new Exception("Only the overlay shell should have the configured translucent background");
                    for (int i = 0; i < 40 && Find<Image>(menu).Count(image => image.Source != null) < 3; i++)
                        await Task.Delay(100);
                    if (Find<Image>(menu).Count(image => image.Source != null) != 3)
                        throw new Exception("Overlay thumbnails are missing");
                    var action = Find<Button>(menu).Single(button => AutomationProperties.GetName(button) == primary);
                    if (!action.IsEnabled || !Equals(action.BorderBrush, ColorOf(accent)))
                        throw new Exception("Primary action did not follow the capture state");
                    if (state != null)
                    {
                        var labels = Find<TextBlock>(menu).ToArray();
                        if (!labels.Any(label => label.Text == state) || !labels.Any(label => label.Text.StartsWith("REC  ", StringComparison.Ordinal)))
                            throw new Exception("Overlay recording source or timer is missing");
                    }
                    VisualSnapshot((FrameworkElement)menu.Content, Path.Combine(output, filename));
                }
                finally { CloseOverlay(false); }
            }

            await Overlay("overlay-en.png", "Save clip");
            Stop();
            armed = false;
            cfg.Compact = true;
            cfg.Theme = "Slate";
            cfg.Accent = "Mint";
            cfg.Language = "es";
            cfg.ToggleKey = "Ctrl + Shift + Alt + Win + PageDown";
            UiLanguage.Spanish = true;
            ApplyAppearance();
            BuildTransport();
            await Studio("studio-es-980.png", 980, false);
            manualProfile = Current with { Fps = 24, Mic = 50 };
            movieSource = "Ventana de prueba sintética";
            movie = new Recorder(manualProfile, true, destination: cfg.Folder);
            ToggleMicrophone();
            await Overlay("overlay-es-rec.png", "Detener grabación", "Ventana de prueba sintética  ·  24 FPS");
        }
        finally
        {
            busy = false;
            armed = false;
            movie?.Dispose();
            movie = null;
            Stop();
        }
    }
}
#endif
