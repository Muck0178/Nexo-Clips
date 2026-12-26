using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

namespace NexoClips;

public partial class MainWindow
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr order, int x, int y, int width, int height, uint flags);

    Window? gameOverlay;
    Action? refreshOverlay;
    IntPtr previousGame;

    void OverlaySettings()
    {
        var c = Card();
        var test = Btn(Local("Abrir menú", "Open overlay"), ToggleOverlay, true);
        test.IsEnabled = cfg.OverlayEnabled;
        Row(c, Local("Menú en el juego", "In-game overlay"), Flag(cfg.OverlayEnabled, enabled =>
        {
            cfg.OverlayEnabled = enabled;
            Commit(true);
            Keys();
        }), Local("Para juegos en ventana o sin bordes. Esc vuelve al juego.", "For windowed or borderless games. Press Esc to return to the game."));
        Row(c, Local("Abrir o cerrar", "Open or close"), BindButton(5));
        Row(c, Local("Opacidad del fondo (%)", "Background opacity (%)"),
            Choice(new[] { 80, 85, 90, 92, 95, 100 }, Math.Clamp(cfg.OverlayOpacity, 80, 100),
                value => { cfg.OverlayOpacity = value; Commit(); }, 108),
            Local("Los textos y los controles conservan su contraste.", "Text and controls keep their full contrast."));
        Row(c, Local("Probar el menú", "Try the overlay"), test,
            Local("Controla la captura y revisa tus últimos archivos.", "Control capture and review your latest files."));
    }

    void CloseOverlay(bool restore)
    {
        if (gameOverlay is not { } overlay) return;
        var previous = previousGame;
        gameOverlay = null;
        overlay.Close();
        if (restore && previous != 0) SetForegroundWindow(previous);
    }

    void ToggleOverlay()
    {
        if (gameOverlay != null) { CloseOverlay(true); return; }
        if (!cfg.OverlayEnabled || UpdateBlocked || selecting || editing != 0 || !IsEnabled) return;
        try { ShowOverlay(); }
        catch (Exception ex)
        {
            CloseOverlay(false);
            Log.Write("Overlay", ex);
            Popup(Alert.Failure, ex.Message);
        }
    }

    void ShowOverlay()
    {
        previousGame = GetForegroundWindow();
        var screen = Screen.FromHandle(previousGame != 0 ? previousGame : hwnd);
        var bounds = screen.WorkingArea;
        int gap = cfg.Compact ? 10 : 14;
        var root = new StackPanel();
        var background = ((SolidColorBrush)ColorOf("#151617")).Color;
        background.A = (byte)Math.Round(Math.Clamp(cfg.OverlayOpacity, 80, 100) * 2.55);
        var glass = new SolidColorBrush(background);
        glass.Freeze();
        var surface = new Border
        {
            Width = cfg.Compact ? 608 : 648, Padding = new(gap),
            Background = glass, BorderBrush = ColorOf("#383A3C"),
            BorderThickness = new(1), CornerRadius = new(6), Child = root
        };
        var overlay = gameOverlay = new Window
        {
            Title = "Nexo Clips · Overlay", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.Manual,
            SizeToContent = SizeToContent.WidthAndHeight, UseLayoutRounding = true, FontFamily = FontFamily,
            FontSize = 13, AllowsTransparency = true, Background = Brushes.Transparent, Foreground = Foreground,
            Content = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = surface }
        };
        overlay.Resources.MergedDictionaries.Add(Resources);
        var lifetime = new CancellationTokenSource();
        var token = lifetime.Token;
        overlay.Closed += (_, _) =>
        {
            StopHover();
            lifetime.Cancel();
            lifetime.Dispose();
            refreshOverlay = null;
            gameOverlay = null;
            overlay.Resources.MergedDictionaries.Clear();
        };
        overlay.Deactivated += (_, _) =>
        {
            if (gameOverlay == overlay) CloseOverlay(false);
        };
        overlay.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; CloseOverlay(true); }
        };
        void Perform(Action action, bool returnToGame = true)
        {
            if (gameOverlay != overlay || UpdateBlocked) return;
            CloseOverlay(returnToGame);
            action();
        }

        var exit = Btn("Esc  ×", () => CloseOverlay(true));
        exit.ToolTip = Local("Volver al juego", "Return to game");
        AutomationProperties.SetName(exit, (string)exit.ToolTip);
        AutomationProperties.SetAcceleratorKey(exit, "Esc");
        var head = Line(Glyph("\uE7F4", 17, accent), T(Local("Captura en juego", "In-game capture"), 18, "White", true));
        var mic = Btn("", ToggleMicrophone);
        var headerActions = Line(mic, exit);
        exit.Margin = new(0);

        var source = T("", 14, "White", true);
        source.TextWrapping = TextWrapping.NoWrap;
        source.TextTrimming = TextTrimming.CharacterEllipsis;
        var sourceLabels = new StackPanel { Children = { head, source } };
        source.Margin = new(2, 6, 0, 0);
        var replayStatus = T("", 12, dim, true);
        var movieStatus = Mono("", 12, accent);
        var movieBadge = new Border
        {
            Child = movieStatus, Background = ColorOf("#634718"), BorderBrush = ColorOf(accent),
            BorderThickness = new(1), CornerRadius = new(3), Padding = new(6, 4, 6, 4),
            Margin = new(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        };
        var states = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { replayStatus, movieBadge } };
        sourceLabels.Margin = new(0, 0, 12, 0);
        var rightHeader = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { headerActions, states } };
        states.HorizontalAlignment = HorizontalAlignment.Right;
        states.Margin = new(0, 6, 0, 0);
        var bar = new Border
        {
            Child = Pair(sourceLabels, rightHeader), Background = ColorOf("#202123"), BorderBrush = ColorOf("#383A3C"),
            BorderThickness = new(1), CornerRadius = new(4), Padding = new(10, 8, 10, 8), Margin = new(0, 0, 0, 11)
        };
        root.Children.Add(bar);

        var strip = new Grid { Margin = new(-3, 0, -3, 0) };
        foreach (double share in new[] { 1.35, 1.0, 1.08, 1.0 })
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
        root.Children.Add(strip);
        (Button button, TextBlock glyph, TextBlock caption) Command(int id, string icon, string name, Action action)
        {
            var control = CaptureAction(id, icon, name, () => Perform(action));
            control.button.Margin = new(3, 0, 3, 0);
            control.button.Padding = new(8, cfg.Compact ? 6 : 9, 8, cfg.Compact ? 6 : 9);
            return control;
        }
        var clips = Command(2, "\uE777", "", Toggle);
        var write = Command(1, "\uE74E", Local("Guardar clip", "Save clip"), Save);
        var record = Command(3, "\uE7C8", "", Record);
        var photo = Command(4, "\uE722", Local("Foto de región", "Screenshot"), Photo);
        var markerName = Local("Añadir marcador", "Add marker");
        var markerKey = Shortcut(cfg.MarkerKey);
        var marker = Btn("", () => Perform(AddMarker));
        var markerCaption = new StackPanel { Children = { T(markerName, 11), Mono(CompactShortcut(markerKey), 10, dim) } };
        marker.Content = markerCaption;
        AutomationProperties.SetName(marker, markerName);
        AutomationProperties.SetAcceleratorKey(marker, markerKey);
        marker.FontSize = 10;
        marker.Padding = new(5, 4, 5, 4);
        marker.Margin = new(3, 4, 3, 0);
        var recordGroup = new DockPanel();
        DockPanel.SetDock(marker, Dock.Bottom);
        recordGroup.Children.Add(marker);
        recordGroup.Children.Add(record.button);
        Grid.SetColumn(recordGroup, 2);
        Grid.SetColumn(photo.button, 3);
        Grid.SetColumn(write.button, 0);
        Grid.SetColumn(clips.button, 1);
        write.button.TabIndex = 3;
        clips.button.TabIndex = 4;
        record.button.TabIndex = 5;
        marker.TabIndex = 6;
        photo.button.TabIndex = 7;
        strip.Children.Add(clips.button);
        strip.Children.Add(write.button);
        strip.Children.Add(recordGroup);
        strip.Children.Add(photo.button);
        refreshOverlay = () =>
        {
            RefreshMicControl(mic);
            var p = PreviewProfile() ?? Current;
            var sourceName = movie != null ? movieSource : CaptureName(p);
            source.Text = sourceName + $"  ·  {(movie != null ? manualProfile?.Fps ?? p.Fps : p.Fps)} FPS";
            source.ToolTip = source.Text;
            replayStatus.Text = ReplayStatus();
            replayStatus.Foreground = ColorOf(rec != null ? accent : dim);
            movieStatus.Text = MovieStatus();
            movieBadge.Visibility = movie != null || finishing ? Visibility.Visible : Visibility.Collapsed;
            write.button.IsEnabled = rec?.Duration >= 1 && !busy;
            clips.button.IsEnabled = !busy;
            record.button.IsEnabled = !finishing;
            SetCaptureAction(clips.button, clips.glyph, clips.caption, ReplayAction(), "\uE777", !write.button.IsEnabled && !armed);
            SetCaptureAction(write.button, write.glyph, write.caption, Local("Guardar clip", "Save clip"), "\uE74E", write.button.IsEnabled);
            SetCaptureAction(record.button, record.glyph, record.caption, MovieAction(), movie != null ? "\uE71A" : "\uE7C8", movie != null);
            marker.Visibility = movie == null ? Visibility.Collapsed : Visibility.Visible;
        };
        refreshOverlay();
        var libraryButton = Btn(Local("Biblioteca  →", "Library  →"), () => Perform(() => { Restore(); ShowPage(4); }, false));
        var recent = Pair(T(Local("Archivos recientes", "Recent captures"), 14, "White", true), libraryButton);
        libraryButton.Margin = new(0);
        recent.Margin = new(0, gap, 0, 7);
        root.Children.Add(recent);
        var gallery = new UniformGrid { Columns = 3, Rows = 1, Margin = new(-3, 0, -3, 0) };
        var hint = T(Local("Cargando…", "Loading…"), 13, dim);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        root.Children.Add(new Grid { Height = cfg.Compact ? 85 : 99, Children = { hint, gallery } });

        var handle = new WindowInteropHelper(overlay).EnsureHandle();
        // A separate top-level window, no game hooks. Windows may not support exclusion.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            SetWindowDisplayAffinity(handle, 0x11);
        SetWindowPos(handle, -1, bounds.Left + 4, bounds.Top + 4, 0, 0, 0x11);
        void Center()
        {
            var dpi = VisualTreeHelper.GetDpi(overlay);
            overlay.MaxWidth = Math.Max(1, bounds.Width / dpi.DpiScaleX - 16);
            overlay.MaxHeight = Math.Max(1, bounds.Height / dpi.DpiScaleY - 16);
            int x = bounds.Left + (bounds.Width - (int)(overlay.ActualWidth * dpi.DpiScaleX)) / 2;
            int y = bounds.Top + (bounds.Height - (int)(overlay.ActualHeight * dpi.DpiScaleY)) / 2;
            SetWindowPos(handle, -1, x, y, 0, 0, 0x11);
        }
        overlay.SizeChanged += (_, _) => Center();
        overlay.DpiChanged += (_, _) => Center();
        overlay.Show();
        overlay.Activate();
        Center();
        if (!token.IsCancellationRequested)
            _ = LoadRecentOverlay(cfg.Folder, overlay, gallery, hint, token);
    }

    async Task LoadRecentOverlay(string folder, Window overlay, UniformGrid gallery, TextBlock hint, CancellationToken token)
    {
        try
        {
            var files = await Task.Run(() => LibraryService.Files(folder, count: 3), token);
            token.ThrowIfCancellationRequested();
            hint.Text = files.Length == 0 ? Local("Aún no hay capturas.", "No captures yet.") : "";
            var loads = new List<Task>();
            foreach (var file in files)
            {
                var image = new Image { Stretch = Stretch.UniformToFill };
                var frame = new Grid { Height = cfg.Compact ? 54 : 67, Background = ColorOf("#151617"), ClipToBounds = true, Children = { image } };
                var caption = T(Path.GetFileNameWithoutExtension(file.Name), 12);
                caption.Margin = new(5, 4, 5, 0);
                caption.TextTrimming = TextTrimming.CharacterEllipsis;
                caption.TextWrapping = TextWrapping.NoWrap;
                var b = Btn("", () =>
                {
                    if (gameOverlay != overlay || UpdateBlocked) return;
                    CloseOverlay(false);
                    Restore();
                    ShowPage(4);
                    PlayClip(file);
                });
                b.Content = new StackPanel { Children = { frame, caption } };
                b.Margin = new(3, 0, 3, 0);
                b.Padding = new(4);
                b.BorderBrush = ColorOf("#383A3C");
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.ToolTip = Local("Abrir en Nexo Clips", "Open in Nexo Clips");
                AutomationProperties.SetName(b, file.Name);
                if (Category(file) != "Fotos")
                {
                    var play = Glyph("\uE768", 15, "White");
                    frame.Children.Add(new Border { Background = ColorOf("#202123"), Child = play, Padding = new(6),
                        CornerRadius = new(3), VerticalAlignment = VerticalAlignment.Bottom,
                        HorizontalAlignment = HorizontalAlignment.Left, Margin = new(5) });
                    if (cfg.HoverPreview) EnableHover(b, frame, file, overlay);
                }
                gallery.Children.Add(b);
                loads.Add(Preview(file, image, token));
            }
            await Task.WhenAll(loads);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log.Write("Overlay", ex); hint.Text = Local("Biblioteca no disponible", "Library unavailable"); }
    }
}
