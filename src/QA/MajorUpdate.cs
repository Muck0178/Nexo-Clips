#if QA
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NexoClips;

public partial class MainWindow
{
    async Task CheckMajorUpdate(string dir, Action<string> report)
    {
        static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is T item) yield return item;
                foreach (var nested in Find<T>(child)) yield return nested;
            }
        }
        static void Snapshot(FrameworkElement root, string path)
        {
            root.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(path);
            png.Save(file);
        }
        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        settingsTab = 5;
        ShowPage(5);
        Click(Find<Button>(Body).Single(x => x.Content as string == "Slate"));
        Click(Find<Button>(Body).Single(x => x.ToolTip as string == "Mint"));
        Find<ComboBox>(Body).First().SelectedIndex = 0;
        await Task.Delay(120);
        var saved = Config.Read();
        if (saved.Theme != "Slate" || saved.Accent != "Mint" || !saved.Compact || ColorOf(accent).ToString() != "#FF62D5AC")
            throw new Exception("Appearance persistence");
        Snapshot((FrameworkElement)Content, Path.Combine(dir,"appearance.png"));
        settingsTab = 6;
        ShowPage(5);
        var enable = Find<ComboBox>(Body).Single();
        enable.SelectedIndex = 1;
        ToggleOverlay();
        if (gameOverlay != null || shortcuts.ContainsKey(5) || !shortcuts.ContainsKey(6)) throw new Exception("Disabled overlay");
        Find<ComboBox>(Body).Single().SelectedIndex = 0;
        var bind = BindButton(5);
        Click(bind);
        ApplyChord(0x7A, ModifierKeys.Control | ModifierKeys.Shift);
        if (Config.Read().OverlayKey != "Ctrl + Shift + F11" || !shortcuts.ContainsKey(5))
            throw new Exception("Overlay rebinding");
        // Exercise the native WM_HOTKEY route with Nexo hidden.
        ToTray();
        bool handled = false;
        Hook(hwnd, 0x312, 5, 0, ref handled);
        await Task.Delay(850);
        if (!handled || gameOverlay is not { IsVisible: true } menu || IsVisible || !menu.Topmost)
            throw new Exception("Tray overlay");
        Snapshot((FrameworkElement)menu.Content, Path.Combine(dir,"overlay.png"));
        if (Find<Button>(menu).Count(x=>x.ToolTip as string == "Open in Nexo Clips") != 3)
            throw new Exception("Recent captures missing");
        Click(Find<Button>(menu).Single(x => x.Content as string == "Esc   ×"));
        if (gameOverlay != null || refreshOverlay != null) throw new Exception("Overlay cleanup");
        // Save through the overlay using the synthetic recorder, never the desktop.
        timer.Stop();
        try
        {
            running = new Profile { Name = "OverlayTest", Desktop = 0, Mic = 0, Seconds = 2, Rate = 4 };
            armed = true;
            rec = new Recorder(running, true);
            await Task.Delay(2700);
            ToggleOverlay();
            await Task.Delay(230);
            if (gameOverlay == null) throw new Exception("Overlay did not reopen");
            var saveClip = Find<Button>(gameOverlay).Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Save clip");
            if (!saveClip.IsEnabled) throw new Exception("Overlay clip action disabled");
            Click(saveClip);
            for (int i=0; i<100 && busy; i++) await Task.Delay(100);
            if (busy || gameOverlay != null || !Directory.EnumerateFiles(dir, "OverlayTest *.mp4").Any())
                throw new Exception("Overlay did not save: " + Notice.Text);
            report("Saved a synthetic clip through the overlay OK");
            movie = new Recorder(new Profile { Name = "MarkerTest", Desktop = 0, Mic = 0, Rate = 4 }, true, destination: dir);
            await Task.Delay(1200);
            Trigger(6);
            ToggleOverlay();
            await Task.Delay(550);
            Click(Find<Button>(gameOverlay!).Single(b => (b.Content as string)?.StartsWith("Add marker") == true));
            await Task.Delay(800);
            await EndMovieAsync();
            var recorded = new DirectoryInfo(dir).GetFiles("*MarkerTest*.mp4").Single();
            var moments = Markers(recorded);
            if (moments.Length != 2 || moments[1] <= moments[0]) throw new Exception("Missing recording markers");
            report("Hotkey and overlay recording markers OK");
        }
        finally { armed = false; Stop(); timer.Start(); }
        Restore();
        report("Themes, accent, density, disable, rebind, tray overlay and recent captures OK");
        settingsTab = 5;
        ShowPage(5);
        Click(Find<Button>(Body).Single(x => x.Content as string == "Reset appearance"));
        searchText = ".mp4";
        ShowPage(4);
        await Task.Delay(850);
        Activate();
        var tile = Find<Button>(Body).First(b => b.Content is StackPanel && (b.ToolTip as string)?.EndsWith(".mp4") == true);
        var image = Find<Image>(tile).Single();
        if (image.Source == null) throw new Exception("Visible thumbnail missing");
        void MouseEvent(RoutedEvent action) => tile.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = action });
        MouseEvent(Mouse.MouseEnterEvent);
        await Task.Delay(60);
        MouseEvent(Mouse.MouseLeaveEvent);
        await Task.Delay(320);
        if (hover != null) throw new Exception("Hover debounce");
        MouseEvent(Mouse.MouseEnterEvent);
        for (int i=0; i<35 && Find<Image>(tile).Count()<2; i++) await Task.Delay(100);
        if (!Find<Image>(tile).Any(i => i.Source is WriteableBitmap)) throw new Exception("Hover video failed");
        MouseEvent(Mouse.MouseLeaveEvent);
        await Task.Delay(250);
        if (hover != null || Find<Image>(tile).Count()!=1 || image.Source==null) throw new Exception("Hover restoration");
        MouseEvent(Mouse.MouseEnterEvent);
        await Task.Delay(550);
        searchText = "";
        ShowPage(4);
        await Task.Delay(400);
        if (hover != null || hoverDecoder.CurrentCount != 1) throw new Exception("Decoder still running");
        report("Hover debounce, FFmpeg frames, restoration and navigation cleanup OK");
    }
}
#endif
