using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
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
        var root = new StackPanel { Width = 680, Margin = new(21, 16, 21, 18) };
        var surface = new Border { Background = ColorOf("#151617"), BorderBrush = ColorOf("#545556"),
            BorderThickness = new(1), Child = root };
        var overlay = gameOverlay = new Window
        {
            Title = "Nexo Clips · Overlay", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.Manual,
            SizeToContent = SizeToContent.WidthAndHeight, UseLayoutRounding = true, FontFamily = FontFamily,
            FontSize = 13, Background = surface.Background, Foreground = Foreground,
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

        var exit = Btn("Esc   ×", () => CloseOverlay(true));
        exit.ToolTip = Local("Volver al juego", "Return to game");
        var head = Line(T("NEXO", 19, accent, true), T("CLIPS", 19, "White", true), Mono(Shortcut(cfg.OverlayKey), 12, dim));
        root.Children.Add(Pair(head, exit));
        var source = T("", 15, "White", true);
        source.TextWrapping = TextWrapping.NoWrap;
        source.TextTrimming = TextTrimming.CharacterEllipsis;
        var status = Mono("", 13, accent);
        var bar = Pair(source, status);
        bar.Margin = new(0, 16, 0, 12);
        root.Children.Add(bar);
        var strip = new UniformGrid { Columns = 4, Margin = new(-4, 0, -4, 0) };
        root.Children.Add(strip);
        Button Command(int id, string icon, string name, Action action)
        {
            var b = Btn("", () => Perform(action));
            var symbol = Glyph(icon, 21, accent);
            var title = T(name, 14, "White", true);
            title.Margin = new(0, 9, 0, 4);
            var key = Mono(Shortcut(BindingFor(id)), 12, dim);
            b.Content = new StackPanel { Children = { symbol, title, key } };
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Padding = new(14, 12, 10, 12);
            b.Margin = new(4, 0, 4, 0);
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            strip.Children.Add(b);
            return b;
        }
        var clips = Command(2, "\uE777", "", Toggle);
        var write = Command(1, "\uE74E", Local("Guardar clip", "Save clip"), Save);
        var record = Command(3, "\uE7C8", "", Record);
        Command(4, "\uE722", Local("Foto de región", "Screenshot"), Photo);
        var marker = Btn(Local("Añadir marcador", "Add marker") + "   ·   " + Shortcut(cfg.MarkerKey), () => Perform(AddMarker));
        void TitleFor(Button button, string label)
        {
            ((TextBlock)((StackPanel)button.Content).Children[1]).Text = label;
            System.Windows.Automation.AutomationProperties.SetName(button, label);
        }
        refreshOverlay = () =>
        {
            var p = PreviewProfile() ?? Current;
            source.Text = (p.Exe == "" ? "Monitor " + (p.Monitor + 1) : p.Name) + $"   /   {p.Fps} FPS";
            status.Text = (rec != null ? "CLIPS  ON" : armed ? Local("EN ESPERA", "STANDBY") : "CLIPS  OFF") +
                (movie != null ? "     REC  " + movie.Elapsed.ToString(@"hh\:mm\:ss") : finishing ? Local("    FINALIZANDO", "    FINALIZING") : "");
            TitleFor(clips, armed ? Local("Desactivar clips", "Disable clips") : Local("Activar clips", "Enable clips"));
            TitleFor(record, movie != null ? Local("Detener", "Stop recording") : Local("Grabar", "Record"));
            write.IsEnabled = rec?.Duration >= 1 && !busy;
            clips.IsEnabled = !busy;
            record.IsEnabled = !finishing;
            marker.Visibility = movie == null ? Visibility.Collapsed : Visibility.Visible;
            write.Background = ColorOf(write.IsEnabled ? "#634718" : "#303235");
        };
        refreshOverlay();
        var libraryButton = Btn(Local("Biblioteca  →", "Library  →"), () => Perform(() => { Restore(); ShowPage(4); }, false));
        var recent = Pair(Section(Local("RECIENTES", "RECENT CAPTURES")), Line(marker, libraryButton));
        recent.Margin = new(0, 17, 0, 9);
        root.Children.Add(recent);
        var gallery = new UniformGrid { Columns = 3, Rows = 1, Margin = new(-4, 0, -4, 0) };
        var hint = T(Local("Cargando…", "Loading…"), 13, dim);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        root.Children.Add(new Grid { Height = 157, Children = { hint, gallery } });

        var handle = new WindowInteropHelper(overlay).EnsureHandle();
        // A separate top-level window, no game hooks. Windows may not support exclusion.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            SetWindowDisplayAffinity(handle, 0x11);
        SetWindowPos(handle, -1, bounds.Left + 4, bounds.Top + 4, 0, 0, 0x11);
        void Center()
        {
            var dpi = VisualTreeHelper.GetDpi(overlay);
            overlay.MaxWidth = bounds.Width / dpi.DpiScaleX;
            overlay.MaxHeight = bounds.Height / dpi.DpiScaleY;
            int x = bounds.Left + (bounds.Width - (int)(overlay.ActualWidth * dpi.DpiScaleX)) / 2;
            int y = bounds.Top + (bounds.Height - (int)(overlay.ActualHeight * dpi.DpiScaleY)) / 2;
            SetWindowPos(handle, -1, x, y, 0, 0, 0x11);
        }
        overlay.SizeChanged += (_, _) => Center();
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
                var frame = new Grid { Height = 116, Background = Brushes.Black, Children = { image } };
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
                b.Margin = new(4, 0, 4, 0);
                b.Padding = new(4);
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.ToolTip = Local("Abrir en Nexo Clips", "Open in Nexo Clips");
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
