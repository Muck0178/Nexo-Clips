using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;
namespace NexoClips;

enum Alert
{
    Detected, Recording, MovieSaved, PhotoSaved, Marker, Saving, Saved, Active, Off, Wait, Failure, Preview
}

sealed partial class ClipToast : Window
{
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetStyle(IntPtr handle, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetStyle(IntPtr handle, int index, IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr handle, IntPtr order, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr handle, uint affinity);
    readonly DispatcherTimer expire = new();
    readonly LinkedList<(Alert kind, string detail, Screen screen, Config config)> queue = new();
    (Alert kind, string text)? active;
#if QA
 internal Alert? CurrentKind=>active?.kind;
 internal int Queued=>queue.Count;
#endif
    public void Enqueue(Alert kind, string detail, Screen screen, Config config)
    {
        static bool Replaceable(Alert value) => value is Alert.Preview or Alert.Detected or Alert.Active or Alert.Off or Alert.Wait or Alert.Recording;
        static bool Replay(Alert value) => value is Alert.Active or Alert.Off or Alert.Wait;
        if (Replay(kind) || kind is Alert.Detected or Alert.Recording)
        {
            for (var item = queue.First; item != null;)
            {
                var next = item.Next;
                if (Replay(kind) ? Replay(item.Value.kind) : item.Value.kind == kind) queue.Remove(item);
                item = next;
            }
        }
        if (queue.Last != null ? queue.Last.Value.kind == kind && queue.Last.Value.detail == detail : active == (kind, detail))
            return;
        if (active is { } current && (kind is Alert.Failure or Alert.Marker || Replaceable(kind) && kind != Alert.Preview)
            && Replaceable(current.kind))
        {
            Present(kind, detail, screen, config, immediate: true);
            return;
        }
        if (!IsVisible)
        {
            Present(kind, detail, screen, config);
            return;
        }
        if (kind == Alert.Failure)
            queue.AddFirst((kind, detail, screen, config));
        else
            queue.AddLast((kind, detail, screen, config));
    }
    public void EndClipSave()
    {
        if (active?.kind == Alert.Saving)
            Advance();
    }
    void Advance()
    {
        var next = queue.First;
        Dismiss();
        if (next == null)
            return;
        var x = next.Value;
        queue.RemoveFirst();
        Present(x.kind, x.detail, x.screen, x.config);
    }
    readonly ScaleTransform time = new(1, 1);
    readonly TranslateTransform slide = new();
    readonly Border shell = new();
    IntPtr handle;
    public ClipToast()
    {
        Title = Local("Aviso de Nexo Clips", "Nexo Clips notification");
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        Topmost = true;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        IsHitTestVisible = false;
        Width = 362;
        Height = 92;
        WindowStartupLocation = WindowStartupLocation.Manual;
        shell.CornerRadius = new(4);
        shell.Background = Paint("#D11A1B1C");
        shell.BorderBrush = Paint("#474849");
        shell.BorderThickness = new(1);
        shell.RenderTransform = slide;
        Content = shell;
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            // Tool window, click-through and never activated.
            SetStyle(handle, -20, GetStyle(handle, -20) | 0x080000A0);
            SetWindowDisplayAffinity(handle, 0x11);
        };
        expire.Tick += (_, _) => Advance();
        Closed += (_, _) => expire.Stop();
    }
    static Brush Paint(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    static TextBlock Label(string text, double size, Brush color, FontWeight weight) => new()
    {
        Text = text,
        Foreground = color,
        FontSize = size,
        FontWeight = weight,
        TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = TextWrapping.NoWrap,
        FontFamily = new("Segoe UI")
    };
    public void Clear()
    {
        queue.Clear();
        Dismiss();
    }
    public void Dismiss()
    {
        active = null;
        expire.Stop();
        Hide();
        shell.BeginAnimation(OpacityProperty, null);
        time.BeginAnimation(ScaleTransform.ScaleXProperty, null);
    }
    public void Present(Alert kind, string detail, Screen screen, Config config, bool immediate = false)
    {
        active = (kind, detail);
        expire.Stop();
        var (title, glyph, tint) = kind switch
        {
            Alert.Recording => (Local("Grabación iniciada", "Recording started"), "\uE7C8", "#F3B449"),
            Alert.MovieSaved => (Local("Grabación guardada", "Recording saved"), "\uE73E", "#F3B449"),
            Alert.Marker => (Local("Marcador añadido", "Marker added"), "\uE7C1", "#F3B449"),
            Alert.PhotoSaved => (Local("Foto guardada", "Screenshot saved"), "\uE73E", "#F3B449"),
            Alert.Detected => (Local("Juego detectado", "Game detected"), "\uE7FC", "#F3B449"),
            Alert.Active => (Local("Clips activados", "Clips enabled"), "\uE768", "#F3B449"),
            Alert.Off => (Local("Clips desactivados", "Clips disabled"), "\uE71A", "#C0C1C2"),
            Alert.Wait => (Local("Clips en espera", "Clips on standby"), "\uE823", "#F3B449"),
            Alert.Failure => (Local("Aviso de captura", "Capture alert"), "\uE7BA", "#F3B449"),
            Alert.Preview => (Local("Notificación de prueba", "Test notification"), "\uE73E", "#F3B449"),
            Alert.Saving => (Strings.Texto14, "\uE823", "#F3B449"),
            _ => (Local("Clip guardado", "Clip saved"), "\uE73E", "#F3B449")
        };
        var color = Paint(kind == Alert.Off ? tint : Appearance.Accent(config));
        var grid = new Grid { Margin = new(15, 0, 15, 0) };
        grid.ColumnDefinitions.Add(new()
        {
            Width = new(56)
        });
        grid.ColumnDefinitions.Add(new());
        var icon = Label(glyph, 21, color, FontWeights.Normal);
        icon.FontFamily = new("Segoe MDL2 Assets");
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        grid.Children.Add(new Border { Background = Paint("#303133"), CornerRadius = new(4), Height = 42, Width = 42, Child = icon, HorizontalAlignment = HorizontalAlignment.Left });
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(Label("NEXO CLIPS", 10, color, FontWeights.Bold));
        labels.Children.Add(Label(title, 17, Brushes.White, FontWeights.SemiBold));
        var message = Label(detail.ReplaceLineEndings(" "), 13, Paint("#C7C9CA"), FontWeights.Normal);
        message.TextWrapping = TextWrapping.Wrap;
        message.TextTrimming = TextTrimming.None;
        message.LineHeight = 18;
        message.MaxHeight = 36;
        message.Measure(new Size(272, 36));
        Height = 76 + message.DesiredSize.Height;
        labels.Children.Add(message);
        double zoom = config.ToastSize == "Grande" ? 1.2 : config.ToastSize == "Pequeño" ? .85 : 1;
        Width = 362 * zoom;
        Height *= zoom;
        grid.LayoutTransform = new ScaleTransform(zoom, zoom);
        shell.Background = Paint($"#{(int)(Math.Clamp(config.ToastOpacity, 30, 100) * 2.55):X2}1A1B1C");
        Grid.SetColumn(labels, 1);
        grid.Children.Add(labels);
        var line = new Border { Background = color, Height = 2, Margin = new(0, 0, 0, 1), VerticalAlignment = VerticalAlignment.Bottom, RenderTransform = time };
        Grid.SetColumnSpan(line, 2);
        grid.Children.Add(line);
        shell.Child = grid;
        var area = screen.WorkingArea;
        bool right = config.Corner.EndsWith("derecha"), bottom = config.Corner.StartsWith("Abajo");
        if (handle == 0)
            new WindowInteropHelper(this).EnsureHandle();
        if (!IsVisible || Screen.FromHandle(handle).DeviceName != screen.DeviceName)
            SetWindowPos(handle, -1, area.Left + 16, area.Top + 16, 0, 0, 0x11);
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int w = (int)Math.Round(Width * scale), h = (int)Math.Round(Height * scale), gap = (int)(20 * scale);
        int x = right ? area.Right - w - gap : area.Left + gap, y = bottom ? area.Bottom - h - gap : area.Top + gap;
        SetWindowPos(handle, -1, x, y, w, h, 0x10);
        double seconds = Math.Clamp(config.ToastSeconds, 1, 12);
        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(immediate ? 1 : 0, TimeSpan.Zero));
        if (!immediate)
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(115)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromSeconds(seconds - .2)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromSeconds(seconds)));
        bool progress = kind == Alert.Saving;
        shell.BeginAnimation(OpacityProperty, progress ? null : fade);
        slide.BeginAnimation(TranslateTransform.XProperty, immediate ? null : new DoubleAnimation(right ? 18 : -18, 0, TimeSpan.FromMilliseconds(150)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        time.BeginAnimation(ScaleTransform.ScaleXProperty, progress ? null : new DoubleAnimation(1, 0, TimeSpan.FromSeconds(seconds)));
        if (!IsVisible)
            Show();
        SetWindowPos(handle, -1, x, y, w, h, 0x10);
        if (!progress)
        {
            expire.Interval = TimeSpan.FromSeconds(seconds);
            expire.Start();
        }
    }
}

public partial class MainWindow
{
    ClipToast? toast;

    Screen? captureScreen;
    void Popup(Alert type, string detail, Screen? screen = null, bool clipSave = false)
    {
        if (type != Alert.Saving) _ = Task.Run(() => Log.Write(type.ToString(), detail));
        if (type != Alert.Preview && (!cfg.Notify || !(type switch
        {
            Alert.Saving or Alert.Saved or Alert.MovieSaved or Alert.PhotoSaved or Alert.Marker => cfg.NotifySaved,
            Alert.Failure => cfg.NotifyError,
            _ => cfg.NotifyState
        })))
        {
            if (clipSave && type != Alert.Saving) toast?.EndClipSave();
            return;
        }
        try
        {
            var display = screen ?? (tracked != 0 ? Screen.FromHandle(tracked) : captureScreen) ?? Screen.FromHandle(hwnd);
            toast ??= new();
            if (clipSave) toast.Present(type, detail, display, cfg, immediate: true);
            else toast.Enqueue(type, detail, display, cfg);
            if (type != Alert.Saving) PlayEffect(type);
        }
        catch (Exception ex) { Notice.Text = Local("No se pudo mostrar el aviso. ", "Could not show notification. ") + ex.Message; }
    }
    void NotificationSettings(bool hudOnly)
    {
        if (hudOnly)
        {
            var h = Card();
            Row(h, Local("Indicador en pantalla", "On-screen indicator"), Choice(new[] { "Desactivado", "Discreto", "Normal", "Completo" }, cfg.Hud, v => { cfg.Hud = v; Commit(true); }));
            if (cfg.Hud != "Desactivado")
            {
                var replaySample = new CaptureBadge();
                var videoSample = new CaptureBadge();
                void Preview()
                {
                    replaySample.Display(cfg, false, "00:00:28", $"General  ·  {Current.Seconds} s");
                    videoSample.Display(cfg, true, "00:03:52", "General");
                    replaySample.Opacity = videoSample.Opacity = Math.Clamp(cfg.HudOpacity / 100d, .3, 1);
                }
                Preview();
                Row(h, Local("Vista previa", "Preview"), Line(replaySample, videoSample),
                    Local("Clips a la izquierda, grabación a la derecha.", "Replay on the left, recording on the right."));
                Row(h, Local("Esquina", "Corner"), Choice(new[] { "Arriba a la izquierda", "Arriba a la derecha", "Abajo a la izquierda", "Abajo a la derecha" }, cfg.HudCorner, v => { cfg.HudCorner = v; Commit(); }, 212));
                Row(h, Local("Tamaño (%)", "Size (%)"), Choice(new[] { 75, 100, 125, 150 }, cfg.HudSize, v => { cfg.HudSize = v; Preview(); Commit(); }));
                Row(h, Local("Opacidad (%)", "Opacity (%)"), Choice(Enumerable.Range(30, 71), cfg.HudOpacity, v => { cfg.HudOpacity = v; Preview(); Commit(); }));
                Row(h, Local("Solo al grabar", "Only while recording"), Flag(cfg.MovieOnly, v => { cfg.MovieOnly = v; Commit(); }));
                Row(h, Local("Atenuar tras 10 s", "Dim after 10 s"), Flag(cfg.DimHud, v => { cfg.DimHud = v; Commit(); }));
                Row(h, Local("Parpadeo", "Blink"), Flag(cfg.Blink, v => { cfg.Blink = v; Commit(); }));
            }
            return;
        }
        var c = Card();
        Row(c, Strings.Texto70, Flag(cfg.Notify, on => { cfg.Notify = on; if (!on) toast?.Clear(); Commit(true); }), Local("Se muestran encima del juego sin quitarle el foco.", "Appears over the game without taking focus."));
        if (!cfg.Notify)
            return;
        Row(c, DisplayOption("Tamaño"), Choice(new[] { "Pequeño", "Normal", "Grande" }, cfg.ToastSize, v => { cfg.ToastSize = v; Commit(); }));
        Row(c, Local("Opacidad (%)", "Opacity (%)"), Choice(Enumerable.Range(30, 71), cfg.ToastOpacity, v => { cfg.ToastOpacity = v; Commit(); }));
        Row(c, Strings.Texto71, Choice(new[] { "Arriba a la izquierda", "Arriba a la derecha", "Abajo a la izquierda", "Abajo a la derecha" }, cfg.Corner, v => { cfg.Corner = v; Commit(); }, 212));
        Row(c, Strings.Texto72, Choice(new[] { 1, 2, 3, 4, 5, 7, 10 }, cfg.ToastSeconds, v => { cfg.ToastSeconds = v; Commit(); }, 108));
        Row(c, Strings.Texto73, Flag(cfg.NotifySaved, v => { cfg.NotifySaved = v; if (!v) toast?.EndClipSave(); Commit(); }));
        Row(c, Strings.Texto74, Flag(cfg.NotifyState, v => { cfg.NotifyState = v; Commit(); }));
        Row(c, Strings.Texto75, Flag(cfg.NotifyError, v => { cfg.NotifyError = v; Commit(); }));
        Row(c, Local("Sonido al activar", "Activation sound"), Flag(cfg.ToneStart, v => { cfg.ToneStart = v; Commit(); }));
        Row(c, Local("Sonido al guardar", "Save sound"), Flag(cfg.ToneSave, v => { cfg.ToneSave = v; Commit(); }));
        Row(c, Local("Sonido de error", "Error sound"), Flag(cfg.ToneError, v => { cfg.ToneError = v; Commit(); }));
        Row(c, Local("Volumen (%)", "Volume (%)"), Choice(Enumerable.Range(0, 101), cfg.ToneVolume, v => { cfg.ToneVolume = v; Commit(); }), Local("Reinicia la captura tras activar sonidos. Se silencian si no es posible excluirlos.", "Restart capture after enabling sounds. Alerts are muted if they cannot be excluded."));
        Row(c, Strings.Texto76, Btn(Strings.Texto77, () => Popup(Alert.Preview, Strings.Texto78, Screen.FromHandle(hwnd)), true));
    }
}
