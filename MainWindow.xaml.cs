using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Input;
using Forms = System.Windows.Forms;
using Microsoft.Win32;
namespace NexoClips;

public partial class MainWindow : Window
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int len);
    readonly Config cfg = Config.Read();
    readonly Forms.NotifyIcon tray = new() { Text = "Nexo Clips", Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    readonly string[] titles = ["Estudio", "Video", "Audio", "Perfiles", "Biblioteca", "Ajustes", "Discord"];
    int page;
    bool armed
    {
        get => capture.State is not (CaptureState.Idle or CaptureState.Failed); set => capture.State = value ? CaptureState.Starting : CaptureState.Idle;
    }
    bool busy
    {
        get => capture.Transfer == CaptureState.Saving; set => capture.Transfer = value ? CaptureState.Saving : CaptureState.Idle;
    }
    bool pendingActive
    {
        get => capture.State == CaptureState.Starting; set
        {
            if (value)
                capture.State = CaptureState.Starting;
            else if (armed)
                capture.State = CaptureState.Active;
        }
    }
    bool waiting
    {
        get => capture.State == CaptureState.Waiting; set
        {
            if (value)
                capture.State = CaptureState.Waiting;
            else if (waiting)
                capture.State = CaptureState.Starting;
        }
    }
    readonly CaptureService capture = new();
    Recorder? rec
    {
        get => capture.Recorder; set => capture.Recorder = value;
    }
    Profile Current => cfg.Profiles[cfg.Selected];
    Profile? running
    {
        get => capture.Running; set => capture.Running = value;
    }
    IntPtr hwnd;
    Button toggle = null!, save = null!, recordButton = null!, photoButton = null!;
    TextBlock counter = null!, summary = null!, estimate = null!;
    Border fill = null!;
    long started;
    const string accent = "#F3B449", dim = "#B5B8BB";
    static Brush ColorOf(string color) => (Brush)new BrushConverter().ConvertFromString(color)!;
    static TextBlock T(string text, double size = 13, string color = "#EFEFEF", bool bold = false) => new() { Text = text, FontSize = size, Foreground = ColorOf(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    static Button Btn(string name, Action action, bool primary = false)
    {
        var b = new Button { Content = name };
        if (primary)
        {
            b.Background = ColorOf(accent);
            b.Foreground = ColorOf("#1B1B1B");
        }
        b.Click += (_, _) => { try { action(); } catch (Exception e) { Msg(e.Message); } };
        return b;
    }
    static void Msg(string s) => MessageBox.Show(s, "Nexo Clips", MessageBoxButton.OK, MessageBoxImage.Information);
    static StackPanel Line(params UIElement[] items)
    {
        var l = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (FrameworkElement item in items)
        {
            item.Margin = new Thickness(0, 0, 10, 0);
            l.Children.Add(item);
        }
        return l;
    }
    static DockPanel Pair(UIElement left, UIElement right)
    {
        var d = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        d.Children.Add(right);
        d.Children.Add(left);
        return d;
    }
    StackPanel Card()
    {
        var s = new StackPanel();
        Body.Children.Add(new Border { CornerRadius = new(3), BorderThickness = new(1), BorderBrush = ColorOf("#383A3D"), Background = ColorOf("#202123"), Padding = new(17, 10, 17, 10), Margin = new(0, 0, 0, 14), Child = s });
        return s;
    }
    static void Row(StackPanel s, string label, FrameworkElement control, string hint = "")
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 12, 0) };
        stack.Children.Add(T(label, 13, "#EFEFEF", true));
        if (hint != "")
            stack.Children.Add(hint.Contains(@":\") ? Mono(hint, 12, dim) : T(hint, 12, dim));
        var r = Pair(stack, control);
        r.Margin = new(0, 5, 0, 5);
        s.Children.Add(r);
    }
    static ComboBox Choice<TValue>(IEnumerable<TValue> values, TValue value, Action<TValue> set, double width = 188)
    {
        var c = new ComboBox { Width = width, ItemsSource = values.ToArray(), SelectedItem = value, VerticalAlignment = VerticalAlignment.Center };
        if (typeof(TValue) == typeof(int))
            c.FontFamily = new("Consolas");
        c.SelectionChanged += (_, _) => { if (c.SelectedItem is TValue v) set(v); };
        return c;
    }
    static ComboBox Flag(bool value, Action<bool> set) => Choice(new[] { "Sí", "No" }, value ? "Sí" : "No", v => set(v == "Sí"), 108);
    public MainWindow()
    {
        Loaded += (_, _) => { if (BackgroundClose && Config.Warning != null) { Tell(Config.Warning); Popup(Alert.Failure, Config.Warning); } };
        Loaded += (_, _) => { if (BackgroundClose) _ = SafeRun("Inicio", InspectTools); };
        Loaded += (_, _) => { _ = SafeRun("Reproductor", WarmPlayer); if (BackgroundClose) Intro(); };
        InitializeComponent();
        BuildTransport();
        PreviewKeyDown += RecordKey;
        Deactivated += (_, _) => CancelKey();
        SourceInitialized += (_, _) =>
        {
            hwnd = new WindowInteropHelper(this).Handle;
            int dark = 1;
            DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
            keys.hwnd = hwnd;
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            Keys();
        };
        tray.DoubleClick += (_, _) => Restore();
        var menu = tray.ContextMenuStrip = new Forms.ContextMenuStrip();
        menu.Items.Add("Abrir Nexo Clips", null, (_, _) => Restore());
        menu.Items.Add("Guardar clip", null, (_, _) => Save());
        menu.Items.Add("Activar / detener", null, (_, _) => Toggle());
        menu.Items.Add("Grabar / detener", null, (_, _) => Record());
        menu.Items.Add("Foto de región", null, (_, _) => Photo());
        menu.Items.Add("Salir", null, (_, _) => Quit());
        keyTimer.Tick += (_, _) => GameKeys();
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && cfg.Tray) ToTray(); };
        Closing += (_, e) =>
        {
            Remember();
            if (BackgroundClose && !exiting)
            {
                e.Cancel = true;
                _ = Dispatcher.InvokeAsync(ToTray);
                return;
            }
            if (export != null)
            {
                e.Cancel = true;
                if (MessageBox.Show(this, "¿Cancelar la exportación en curso?", "Nexo Clips", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    export.Cancel();
                return;
            }
            if (busy || finishing || selecting)
            {
                e.Cancel = true;
                Tell(Strings.Texto1);
                return;
            }
            if (movie != null)
            {
                e.Cancel = true;
                closeAfter = true;
                EndMovie();
                return;
            }
            if (pending > 0 && MessageBox.Show("Hay envíos a Discord en curso. ¿Cancelarlos y salir?", "Nexo Clips", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                closeAfter = false;
                return;
            }
            CancelUploads();
        };
        Closed += (_, _) => { timer.Stop(); hud?.Close(); toast?.Close(); ClosePlayer(); DisposeEngine(); Stop(); tray.Dispose(); Unbind(); };
        timer.Tick += (_, _) => Tick();
        timer.Start();
        ShowPage(0);
        Notice.Text = "General captura el monitor. Selecciona un juego para capturar solo su ventana.";
    }
    void Restore()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        tray.Visible = false;
    }
    IntPtr Hook(IntPtr h, int msg, IntPtr id, IntPtr l, ref bool handled)
    {
        if (msg == 0xFF && editing == 0 && !selecting && !IsActive)
            keys.KeyboardInput(l, i => Dispatcher.InvokeAsync(() => Trigger(i, "Entrada directa")));
        if (msg == 0x312 && editing == 0)
        {
            handled = true;
            if (selecting)
                return IntPtr.Zero;
            Trigger((int)id);
        }
        return IntPtr.Zero;
    }
    int editing;
    Button? recording;
    readonly HotkeyService keys = new();
    bool rawEnabled => keys.rawEnabled;
    bool[] held => keys.held;
    bool[] rawHeld => keys.rawHeld;
    Dictionary<int, (int key, int mods)> shortcuts => keys.shortcuts;
    void RawMode(bool state) => keys.RawMode(state);
    bool Register(int id, string chord) => keys.Register(id, chord);
    void Unbind()
    {
        RawMode(false);
        Array.Clear(rawHeld);
        keyTimer.Stop();
        shortcuts.Clear();
        for (int i = 1; i <= 5; i++)
            UnregisterHotKey(hwnd, i);
    }
    void Keys()
    {
        Unbind();
        var failed = Enumerable.Range(1, 5).Where(i => !Register(i, BindingFor(i))).Select(BindingFor).ToArray();
        if (cfg.GameKeys)
        {
            RawMode(true);
            keyTimer.Start();
        }
        if (failed.Length > 0)
            Notice.Text = "Atajos ocupados · " + string.Join(", ", failed);
        else
            Notice.Text = "Atajos globales disponibles.";
    }
    string BindingFor(int id) => id switch { 1 => cfg.SaveKey, 2 => cfg.ToggleKey, 3 => cfg.RecordKey, 4 => cfg.PhotoKey, _ => cfg.SecondKey };
    Button BindButton(int id)
    {
        var b = Btn(Shortcut(BindingFor(id)), () => { });
        b.MinWidth = 185;
        b.FontFamily = new("Consolas");
        b.Click += (_, _) =>
        {
            int previous = editing;
            CancelKey();
            if (previous == id)
                return;
            Unbind();
            editing = id;
            recording = b;
            b.Content = "Pulsa las teclas…";
            b.Focus();
            Tell(Strings.Texto2);
        };
        return b;
    }
    void CancelKey()
    {
        if (editing == 0)
            return;
        recording!.Content = Shortcut(BindingFor(editing));
        editing = 0;
        recording = null;
        Keys();
    }
    void RecordKey(object sender, KeyEventArgs e)
    {
        if (editing == 0)
            return;
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            CancelKey();
            return;
        }
        if (e.IsRepeat || key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;
        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0)
            return;
        ApplyChord(vk, Keyboard.Modifiers);
    }
    void ApplyChord(int vk, ModifierKeys mods)
    {
        string chord = HotkeyService.ApplyChord(vk, mods);
        if (Enumerable.Range(1, 5).Any(i => i != editing && BindingFor(i) == chord))
        {
            Tell(Strings.Texto3);
            return;
        }
        if (!Register(editing, chord))
        {
            Tell(Strings.Texto4);
            return;
        }
        UnregisterHotKey(hwnd, editing);
        if (editing == 1)
            cfg.SaveKey = chord;
        else if (editing == 2)
            cfg.ToggleKey = chord;
        else if (editing == 3)
            cfg.RecordKey = chord;
        else if (editing == 4)
            cfg.PhotoKey = chord;
        else
            cfg.SecondKey = chord;
        BuildTransport();
        CancelKey();
        Commit();
    }
    void Tell(string s)
    {
        Notice.Text = s;

    }
    void Commit(bool refresh = false)
    {
        try
        {
            cfg.Write();
            Tell(Strings.Texto5);
        }
        catch (Exception e) { Tell(e.Message); }
        nextScan = 0;
        if (armed)
        {
            Sync();
            if (rec == null)
                Tell(Strings.Texto6);
        }
        if (refresh)
        {
            if (welcome != 0)
                Guide();
            else
                ShowPage(page);
        }
        Update();
    }
    IntPtr tracked;
    int processId;
    bool StillOpen()
    {
        if (tracked == 0)
            return false;
        GetWindowThreadProcessId(tracked, out int id);
        return id != 0 && id == processId;
    }
    void Stop()
    {
        resetPreview?.Invoke();
        pendingActive = false;
        capture.Stop();
        tracked = 0;
        processId = 0;
    }
    Profile? cpuFallback;
    void Sync()
    {
        if (retryAt > Environment.TickCount64)
            return;
        var target = Target();
        if (cpuFallback != null && target == cpuFallback)
            target = target with
            {
                Codec = "CPU H.264"
            };
        var expected = pinned?.Handle ?? (automatic != null && automatic.Exe == target?.Exe ? automatic.Handle : tracked);
        if (!capture.Sync(target, tracked, expected, StillOpen()))
            return;
        Stop();
        if (target == null)
        {
            Waiting();
            Update();
            return;
        }
        try
        {
            if (target.Exe != "")
            {
                (tracked, processId) = ResolveWindow(target);
                if (tracked == 0)
                {
                    Waiting();
                    Update();
                    return;
                }
            }
            captureScreen = tracked != 0 ? Forms.Screen.FromHandle(tracked) : Forms.Screen.AllScreens.ElementAtOrDefault(target.Monitor);
            pendingActive = true;
            capture.Start(target, tracked, processId, Tones);
            started = Environment.TickCount64;
            Tell(tracked == 0 ? "Capturando el monitor " + (target.Monitor + 1) : "Capturando solo " + target.Exe + ".exe · Puedes cambiar de ventana.");
            Update();
        }
        catch (Exception ex) { Log.Write("MainWindow.xaml.cs", ex); Fail(ex.Message); }
    }

    void Waiting()
    {
        if (waiting)
            return;
        waiting = true;
        string detail = Current.Exe == "" ? "Esperando un juego registrado." : "Esperando " + Current.Exe + ".exe";
        Tell(detail);
        Popup(Alert.Wait, detail);
    }
    void Fail(string reason)
    {
        armed = false;
        waiting = false;
        Stop();
        capture.State = CaptureState.Failed;
        Popup(Alert.Failure, Strings.Texto7 + reason.Trim());
        Log.Write("Captura", reason);
        Update();
        Tell(Strings.Texto8 + reason.Trim()[..Math.Min(reason.Trim().Length, 165)] + " · Consulta el registro en Ajustes.");
    }
    void Toggle()
    {
        cpuFallback = null;
        retryAt = 0;
        retries = 0;
        armed = !armed;
        if (armed)
        {
            captureScreen = null;
            Sync();
            if (armed && rec == null)
                Waiting();
        }
        else
        {
            waiting = false;
            Popup(Alert.Off, Strings.Texto9);
            Stop();
            Tell(Strings.Texto10);
        }
        Update();
    }
    void Tick()
    {
        MonitorMovie();
        Detect();
        RefreshHud();
        if (cfg.RefreshFrame && showingStudio && IsVisible && WindowState != WindowState.Minimized && snapshotButton?.IsEnabled == true && !loadingFrame && Environment.TickCount64 >= nextFrame)
        {
            nextFrame = Environment.TickCount64 + 5000;
            snapshotButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        if (tracked != 0 && !StillOpen())
        {
            Stop();
            Tell(Strings.Texto11);
        }
        else if (rec?.Error is string err)
        {
            if (Recover(err))
                return;
            if (running != null && !running.Codec.StartsWith("CPU") && Environment.TickCount64 - started < 8000)
            {
                cpuFallback = running;
                Log.Write("GPU", err);
                Stop();
                Sync();
                Popup(Alert.Failure, Strings.Texto12);
                return;
            }
            Fail(err);
        }
        else if (rec?.AudioError is string audio)
            Fail(audio);
        else if (rec != null && rec.Duration == 0 && Environment.TickCount64 - started > 12000)
            Fail("No llegaron imágenes. Revisa el monitor y el codificador.");
        if (armed)
        {
            if (Environment.TickCount64 < retryAt)
                return;
            if (rec != null && rec.Duration > 0 && Environment.TickCount64 - started > 10000)
                retries = 0;
            Sync();
            if (rec == null && armed)
                Waiting();
            else if (pendingActive && rec != null && rec.Duration > 0)
            {
                if (retries > 0)
                    Status("Captura recuperada · " + (alternate ? "Windows Graphics Capture" : "DXGI"));
                waiting = false;
                pendingActive = false;
                string source = tracked != 0 ? running!.Name : "Monitor " + (running!.Monitor + 1);
                if (Environment.TickCount64 >= detectedUntil)
                    Popup(Alert.Active, $"{source}  ·  {running.Seconds} s  ·  Guardar con {Shortcut(cfg.SaveKey)}");
            }
        }
        if (IsVisible && WindowState != WindowState.Minimized && (armed || movie != null))
            Update();
    }
    void Save() => _ = SafeRun("Save", () => SaveAsync());
    async Task SaveAsync(int? seconds = null)
    {
        if (busy)
            return;
        var r = rec;
        if (r == null)
        {
            var msg = armed && Environment.TickCount64 < retryAt ? "Reconectando el monitor." : armed ? "Esperando la ventana del juego." : "Activa la captura con " + Shortcut(cfg.ToggleKey) + ".";
            Tell(msg);
            Popup(Alert.Failure, msg);
            return;
        }
        var display = tracked != 0 ? Forms.Screen.FromHandle(tracked) : captureScreen;
        var name = running!.Name;
        busy = true;
        Update();
        try
        {
            int delay = running!.Delay;
            if (delay > 0)
            {
                Tell($"Incluyendo {delay} s adicionales…");
                await Task.Delay(delay * 1000);
            }
            if (rec != r)
            {
                Tell(Strings.Texto13);
                Popup(Alert.Failure, Notice.Text, display);
                return;
            }
            Tell(Strings.Texto14);
            var folder = cfg.Folder;
            string path = await Task.Run(() => r.Save(folder, seconds));
            Saved(path, MediaKind.Clip);
            Popup(Alert.Saved, $"{Math.Max(1, Math.Round(r.SavedSeconds))} s  ·  {name}  ·  {new FileInfo(path).Length / 1048576d:N1} MB", display);

        }
        catch (Exception e) { Tell(Strings.Texto15 + e.Message); Popup(Alert.Failure, Notice.Text, display); }
        finally { busy = false; Update(); }
    }
    void ProfilePicker(StackPanel s)
    {
        Row(s, Strings.Texto16, Choice(cfg.Profiles.Select(x => x.Name), Current.Name, x => { pinned = null; cfg.Selected = cfg.Profiles.FindIndex(p => p.Name == x); Commit(true); }), "Los cambios se guardan automáticamente.");
    }
    void Preset(int index)
    {
        Current.Size = new[] { "720p", "1080p", "Nativa" }[index];
        Current.Fps = 60;
        Current.Rate = new[] { 10, 18, 30 }[index];
        Commit(true);
    }
    void Settings(int i)
    {
        var p = Current;
        ProfilePicker(Card());
        var c = Card();
        ComboBox Pick<V>(V[] values, V value, Action<V> set) => Choice(values, value, x => { set(x); Commit(true); });
        if (i == 1)
        {
            Row(c, "Calidad", Line(Btn("Ligero", () => Preset(0)), Btn("Equilibrado", () => Preset(1)), Btn("Alta calidad", () => Preset(2))), "60 FPS · 720p, 1080p o nativa");
            c.Children.Add(Mono(Ram(p), 13, accent));
            Row(c, Strings.Texto17, Line(Choice(new[] { 10, 15, 30, 45, 60, 90, 120, 180, 300 }, p.Seconds, x => { p.Seconds = x; Commit(true); }, 120), Mono("s", 13, dim)), "Tiempo que se guarda al pulsar el atajo.");
            if (p.Exe == "")
                Row(c, Strings.Texto18, Flag(cfg.OnlyGames, x => { cfg.OnlyGames = x; Commit(); }));
            if (p.Exe != "")
                Row(c, Strings.Texto19, T(p.Exe + ".exe", 14, accent), "Se mantiene al cambiar de aplicación.");
            else
                Row(c, Strings.Texto20, Pick(Enumerable.Range(1, Math.Max(1, Forms.Screen.AllScreens.Length)).ToArray(), p.Monitor + 1, x => p.Monitor = x - 1), "Orden de salida de DirectX");
            Row(c, Strings.Texto21, Pick(Hardware.Codecs, p.Codec, x => p.Codec = x), "NVENC utiliza la GPU de NVIDIA.");
            Row(c, Strings.Texto22, Pick(["Nativa", "720p", "900p", "1080p", "1440p", "2160p"], p.Size, x => p.Size = x), "Nativa evita el escalado por CPU.");
            Row(c, Strings.Texto23, Pick([24, 30, 45, 60, 90, 120, 144], p.Fps, x => p.Fps = x));
            Row(c, Strings.Texto24, Pick([4, 6, 8, 10, 12, 16, 18, 20, 22, 25, 30, 40, 50, 60, 80, 100], p.Rate, x => p.Rate = x));
            Row(c, Strings.Texto25, Pick(["Rápido", "Equilibrado", "Calidad"], p.Speed, x => p.Speed = x));
            Row(c, Strings.Texto26, Pick(["mp4", "mkv"], p.Container, x => p.Container = x));
            Row(c, Strings.Texto27, Flag(p.Cursor, x => { p.Cursor = x; Commit(); }));
            Row(c, Strings.Texto28, Pick([0, 1, 2, 3, 5], p.Delay, x => p.Delay = x), "Se incluyen dentro de la duración elegida en Inicio.");
        }
        else
        {
            DevicePanel(c, p);
            Row(c, Strings.Texto29, Flag(p.Separate, x => { p.Separate = x; Commit(); }), "Juego o sistema y micrófono en pistas independientes.");
            Row(c, Strings.Texto30, Choice(Enumerable.Range(-300, 601), p.OffsetMs, x => { p.OffsetMs = x; Commit(); }), "Valores positivos retrasan el audio.");
            c = Card();
            c.Children.Add(T(Strings.Texto31, 16, "White", true));
            foreach (bool mic in new[] { false, true })
            {
                int v = mic ? p.Mic : p.Desktop;
                var label = Mono(v + " %", 14, accent);
                label.Width = 54;
                var slider = new Slider { Minimum = 0, Maximum = 100, TickFrequency = 5, IsSnapToTickEnabled = true, Value = v, Width = 175, VerticalAlignment = VerticalAlignment.Center };
                slider.ValueChanged += (_, _) => label.Text = slider.Value + " %";
                void Apply()
                {
                    if (mic)
                        p.Mic = (int)slider.Value;
                    else
                        p.Desktop = (int)slider.Value;
                    Commit();
                }
                slider.PreviewMouseLeftButtonUp += (_, _) => Apply();
                slider.KeyUp += (_, _) => Apply();
                Row(c, mic ? "Micrófono" : p.Exe == "" ? "Sonido del sistema" : "Sonido del juego", Line(slider, label), mic ? "Sube el volumen para incluir tu voz." : p.Exe != "" ? "Solo el juego y sus subprocesos" : "Audio de la salida seleccionada");
            }
            c.Children.Add(T(p.Exe != "" ? "El nivel 0 desactiva la fuente. El micrófono se añade solo si lo activas." : "El nivel 0 desactiva la fuente. La salida incluye todas las aplicaciones que suenen por ese dispositivo.", 13, dim));
        }
    }

#if QA
 public async Task CheckPages(bool sample){
  if(sample){
   cfg.Folder=Path.Combine(Path.GetTempPath(),"NexoStudioTests");
   cfg.Profiles=[new Profile{Seconds=30,Fps=60,Rate=18}];cfg.Selected=0;
   cfg.OnlyGames=false;cfg.Auto=false;cfg.Notify=false;cfg.Webhook="";
   rec=new Recorder(Current,true);running=Current with{};armed=true;
   started=Environment.TickCount64;await Task.Delay(2600);
   Notice.Text="Vista previa de prueba   /   Fuente sintética";
  }
  for(int i=0;i<titles.Length;i++){
   ShowPage(i);
   if(sample&&i==0)snapshotButton?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(i is 0 or 4)await Task.Delay(1100);
   var root=(FrameworkElement)Content;
   root.Measure(new Size(1080,710));root.Arrange(new Rect(0,0,1080,710));root.UpdateLayout();
   var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1080,710,96,96,PixelFormats.Pbgra32);
   bmp.Render(root);
   var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
   png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
   using var f=File.Create(Path.Combine(Path.GetTempPath(),(sample?"nexo-demo":"nexo-page")+i+".png"));png.Save(f);
  }
 }

#endif
    void Games()
    {
        var c = Card();
        Row(c, Strings.Texto32, Flag(cfg.Auto, x => { cfg.Auto = x; if (x) { cfg.Selected = 0; pinned = null; } Commit(true); }), "Con General, fija el juego detectado aunque cambies de ventana.");
        if (Current.Exe != "" || pinned != null)
            Row(c, Strings.Texto33, Btn(Strings.Texto34, () => { pinned = null; cfg.Selected = 0; cfg.Auto = true; Commit(true); }), "Un perfil seleccionado manualmente tiene prioridad.");
        Row(c, Strings.Texto35, Line(Btn(Strings.Texto36, PickWindow), Btn(Strings.Texto37, () => Pin(null))), pinned?.Title ?? "La selección manual tiene prioridad.");
        Row(c, Strings.Texto38, Btn(Strings.Texto39, () =>
        {
            var dialog = new OpenFileDialog { Filter = "Aplicación (*.exe)|*.exe" };
            if (dialog.ShowDialog() != true)
                return;
            var exe = Path.GetFileNameWithoutExtension(dialog.FileName);
            if (cfg.Profiles.Any(x => x.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase) || x.Name.Equals(exe, StringComparison.OrdinalIgnoreCase)))
            {
                Msg(Strings.Texto40);
                return;
            }
            cfg.Profiles.Add(Current with
            {
                Name = exe,
                Exe = exe,
                ExePath = dialog.FileName
            });
            pinned = null;
            cfg.Selected = cfg.Profiles.Count - 1;
            Commit(true);
        }, true), "El nuevo perfil copia los ajustes del seleccionado.");
        var list = Card();
        foreach (var p in cfg.Profiles.ToArray())
        {
            var buttons = Line(Btn(Current == p ? "Seleccionado" : "Seleccionar", () => { pinned = null; cfg.Selected = cfg.Profiles.IndexOf(p); Commit(true); }, Current == p), Btn(Strings.Texto41, () => { pinned = null; cfg.Selected = cfg.Profiles.IndexOf(p); Commit(); ShowPage(1); }));
            if (p.Exe != "")
                buttons.Children.Add(Btn(Strings.Texto42, () =>
                {
                    if (MessageBox.Show("¿Quitar el perfil de " + p.Name + "? Los clips se conservarán.", "Nexo Clips", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                        return;
                    var old = Current;
                    cfg.Profiles.Remove(p);
                    pinned = null;
                    cfg.Selected = Math.Max(0, cfg.Profiles.IndexOf(old));
                    Commit(true);
                }));
            Row(list, p.Name, buttons, p.Exe == "" ? "Perfil base" : p.Exe + ".exe");
        }
    }
    static void Open(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    int settingsTab;
    void Preferences()
    {
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 14) };
        Body.Children.Add(tabs);
        string[] sections = ["General", "Atajos", "Notificaciones", "HUD", "Avanzado"];
        for (int i = 0; i < sections.Length; i++)
        {
            int tab = i;
            var button = Btn(sections[i], () => { settingsTab = tab; ShowPage(5); }, settingsTab == i);
            button.Margin = new(0, 0, 6, 0);
            tabs.Children.Add(button);
        }
        if (settingsTab is 2 or 3)
        {
            NotificationSettings(settingsTab == 3);
            return;
        }
        var c = Card();
        if (settingsTab == 0)
        {
            Row(c, "Carpeta de guardado", Btn("Cambiar carpeta", ChooseFolder), cfg.Folder);
            Row(c, "Iniciar con Windows", Flag(cfg.AutoStart, Login));
            Row(c, "Abrir en segundo plano", Flag(cfg.StartHidden, x => { cfg.StartHidden = x; Commit(); }));
            Row(c, Strings.Texto57, Flag(cfg.Tray, x => { cfg.Tray = x; Commit(); }));
            Row(c, "Salir de la aplicación", Btn(Strings.Texto56, Quit), "La X oculta Nexo en la bandeja y mantiene la captura activa.");

            return;
        }
        if (settingsTab == 1)
        {
            c.Children.Add(T(Strings.Texto43, 16, "White", true));
            c.Children.Add(T(Strings.Texto44, 13, dim));
            diagnostic = Mono(lastAction, 13, accent);
            Row(c, Strings.Texto45, diagnostic);
            Row(c, Strings.Texto46, BindButton(1));
            Row(c, "Segundo clip", Line(Choice(new[] { 5, 10, 15, 20, 30, 45, 60, 90, 120, 180, 300 }, cfg.SecondSeconds, v => { cfg.SecondSeconds = v; Commit(); }, 85), Mono("s"), BindButton(5)), "Se guarda hasta el tiempo disponible.");
            Row(c, Strings.Texto47, BindButton(2));
            Row(c, Strings.Texto48, BindButton(3));
            Row(c, Strings.Texto49, BindButton(4));
            return;
        }
        Row(c, Strings.Texto50, Choice(new[] { 0, 1, 2, 5, 10, 20, 50, 100, 200, 500 }, cfg.LimitGB, x => { cfg.LimitGB = x; Commit(); }), "0 desactiva el límite.");
        Row(c, Strings.Texto51, Flag(cfg.CleanOld, x => { cfg.CleanOld = x; Commit(); }));
        Row(c, Strings.Texto54, Flag(cfg.GameKeys, x => { cfg.GameKeys = x; Commit(); Keys(); }), "Usa la entrada directa de Windows para los atajos cuando juegas.");
        Row(c, Strings.Texto58, Btn(Strings.Texto59, () => Open(Directory.CreateDirectory(Log.Folder).FullName)), "Se conservan los últimos 14 días.");
        SystemPanel();
    }
}
