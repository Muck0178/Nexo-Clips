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
    static string[] titles => [Local("Estudio", "Studio"), "Video", "Audio", Local("Perfiles", "Profiles"), Local("Biblioteca", "Library"), Local("Ajustes", "Settings"), "Discord", Local("Reportar error", "Report a bug")];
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
    TextBlock summary = null!;
    long started;
    const string accent = "#F3B449", dim = "#B5B8BB";
    static readonly Dictionary<string, Brush> palette = new();
    static Brush ColorOf(string color)
    {
        color = themeColors.GetValueOrDefault(color, color);
        if (palette.TryGetValue(color, out var brush)) return brush;
        brush = (Brush)new BrushConverter().ConvertFromString(color)!;
        brush.Freeze();
        return palette[color] = brush;
    }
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
        Body.Children.Add(new Border { CornerRadius = new(6), BorderThickness = new(1), BorderBrush = ColorOf("#383A3D"), Background = ColorOf("#202123"), Padding = new(16, cfg.Compact ? 7 : 12, 16, cfg.Compact ? 7 : 12), Margin = new(0, 0, 0, cfg.Compact ? 8 : 13), Child = s });
        return s;
    }
    static void Row(StackPanel s, string label, FrameworkElement control, string hint = "")
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 12, 0) };
        stack.Children.Add(T(label, 14, "#EFEFEF", true));
        if (hint != "")
        {
            var detail = hint.Contains(@":\") ? Mono(hint, 12, dim) : T(hint, 12, dim);
            detail.Margin = new(0, 3, 0, 0);
            stack.Children.Add(detail);
        }
        var r = Pair(stack, control);
        s.Children.Add(new Border
        {
            BorderBrush = ColorOf("#383A3C"), BorderThickness = s.Children.Count == 0 ? new(0) : new(0, 1, 0, 0),
            Padding = new(0, 7, 0, 7), Child = r
        });
    }
    static ComboBox Choice<TValue>(IEnumerable<TValue> values, TValue value, Action<TValue> set, double width = 188, bool translate = true)
    {
        var options = values.ToArray();
        var c = new ComboBox { Width = width, ItemsSource = translate && options is string[] labels ? labels.Select(DisplayOption).ToArray() : options, SelectedIndex = Array.IndexOf(options, value), VerticalAlignment = VerticalAlignment.Center };
        if (typeof(TValue) == typeof(int))
            c.FontFamily = new("Consolas");
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(options[c.SelectedIndex]); };
        return c;
    }
    static ComboBox Flag(bool value, Action<bool> set) => Choice(new[] { "Sí", "No" }, value ? "Sí" : "No", v => set(v == "Sí"), 108);
    public MainWindow()
    {
        UiLanguage.Spanish = cfg.Language == "es";
        lastAction = Local("Sin atajos recibidos en esta sesión", "No shortcuts received this session");
        InitializeComponent();
        Workspace.SizeChanged += (_, e) => { if (e.WidthChanged) ResizeNavigation(e.NewSize.Width); };
        ApplyAppearance();
        Scroll.ScrollChanged += (_, _) => loadVisibleTiles?.Invoke();
        Activated += (_, _) => SyncPreview();
        IsVisibleChanged += (_, _) =>
        {
            SyncPreview();
            SyncBackgroundWork();
            if (IsVisible) Update();
        };
        StateChanged += (_, _) =>
        {
            SyncBackgroundWork();
            SyncPreview();
        };
        Loaded += (_, _) =>
        {
            if (BackgroundClose) StartUpdates();
            else _ = SafeRun("Player", WarmPlayer);
        };
        BuildTransport();
        PreviewKeyDown += RecordKey;
        PreviewKeyDown += LibraryKeys;
        Deactivated += (_, _) => { CancelKey(); StopHover(); };
        SourceInitialized += (_, _) =>
        {
            hwnd = new WindowInteropHelper(this).Handle;
            int dark = 1;
            DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
            keys.hwnd = hwnd;
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            if (!UpdateBlocked) Keys();
        };
        tray.DoubleClick += (_, _) => Restore();
        BuildTray();
        keyTimer.Tick += (_, _) => GameKeys();
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && cfg.Tray) ToTray(); };
        Closing += (_, e) =>
        {
            if (installing && !exiting) { e.Cancel = true; return; }
            if (!startupCheck) Remember();
            if (BackgroundClose && !exiting && !UpdateBlocked)
            {
                e.Cancel = true;
                _ = Dispatcher.InvokeAsync(ToTray);
                return;
            }
            if (export != null)
            {
                e.Cancel = true;
                if (MessageBox.Show(this, Local("¿Cancelar la exportación en curso?", "Cancel the current export?"), "Nexo Clips", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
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
            if (sendingReport && MessageBox.Show(this, Local("Hay un reporte en curso. ¿Salir de todas formas?", "A report is being sent. Quit anyway?"), "Nexo Clips", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }
            if (pending > 0 && MessageBox.Show(Local("Hay envíos a Discord en curso. ¿Cancelarlos y salir?", "Discord uploads are in progress. Cancel them and quit?"), "Nexo Clips", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                closeAfter = false;
                return;
            }
            CancelUploads();
        };
        Closed += (_, _) => { presence?.Dispose(); presence = null; CloseOverlay(false); StopPreview(); updates.Cancel(); timer.Stop(); hud?.Close(); toast?.Close(); ClosePlayer(); DisposeEngine(); Stop(); tray.Dispose(); Unbind(); };
        searchTimer.Tick += (_, _) => ApplySearch();
        timer.Tick += (_, _) => Tick();
        timer.Start();
        ShowPage(0);
        Notice.Text = Local("General captura el monitor. Selecciona un juego para capturar solo su ventana.", "General captures the monitor. Select a game to capture only its window.");
    }
    bool windowShown => IsVisible && WindowState != WindowState.Minimized;
    void SyncBackgroundWork()
    {
        if (!windowShown)
        {
            StopHover();
            playback?.Stop();
            if (player?.IsPlaying == true) player.SetPause(true);
            if (microphonePlayer?.IsPlaying == true) microphonePlayer.SetPause(true);
            if (previews != null)
            {
                previews.Cancel();
                refreshOnRestore = true;
            }
            library.TrimMemory(6 * 1024 * 1024);
            return;
        }
        if (UpdateBlocked) return;
        if (player != null) playback?.Start();
        if (refreshOnRestore) RefreshMedia();
        loadVisibleTiles?.Invoke();
    }
    void BuildTray()
    {
        tray.ContextMenuStrip?.Dispose();
        var menu = tray.ContextMenuStrip = new Forms.ContextMenuStrip();
        menu.Items.Add(Local("Abrir Nexo Clips", "Open Nexo Clips"), null, (_, _) => Restore());
        menu.Items.Add(Local("Guardar clip", "Save clip"), null, (_, _) => { if (!UpdateBlocked) Save(); });
        menu.Items.Add(Local("Activar / detener", "Toggle clips"), null, (_, _) => { if (!UpdateBlocked) Toggle(); });
        menu.Items.Add(Local("Grabar / detener", "Start / stop recording"), null, (_, _) => { if (!UpdateBlocked) Record(); });
        menu.Items.Add(Local("Foto de región", "Screenshot"), null, (_, _) => { if (!UpdateBlocked) Photo(); });
        menu.Items.Add(Local("Salir", "Quit"), null, (_, _) => Quit());
        menu.Opening += (_, _) =>
        {
            for (int i = 1; i <= 4; i++) menu.Items[i].Enabled = !UpdateBlocked;
            menu.Items[5].Enabled = !installing;
        };
    }
    void ChangeLanguage(string value)
    {
        Spanish = value == "Español";
        cfg.Language = Spanish ? "es" : "en";
        DrawUpdate();
        BuildTray();
        BuildTransport();
        lastAction = Local("Sin atajos recibidos en esta sesión", "No shortcuts received this session");
        Commit(true);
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
            keys.KeyboardInput(l, i => Dispatcher.InvokeAsync(() => Trigger(i, Local("Entrada directa", "Raw input"))));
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
        for (int i = 1; i <= ShortcutCount; i++)
            UnregisterHotKey(hwnd, i);
    }
    void Keys()
    {
        Unbind();
        if (UpdateBlocked) return;
        var failed = Enumerable.Range(1, ShortcutCount).Where(i => (i != 5 || cfg.OverlayEnabled) && !Register(i, BindingFor(i))).Select(BindingFor).ToArray();
        if (cfg.GameKeys)
        {
            RawMode(true);
            keyTimer.Start();
        }
        if (failed.Length > 0)
            Notice.Text = Local("Atajos ocupados · ", "Shortcuts in use · ") + string.Join(", ", failed);
        else
            Notice.Text = Local("Atajos globales disponibles.", "Global shortcuts available.");
    }
    string BindingFor(int id) => id switch { 1 => cfg.SaveKey, 2 => cfg.ToggleKey, 3 => cfg.RecordKey, 4 => cfg.PhotoKey, 5 => cfg.OverlayKey, 6 => cfg.MarkerKey, _ => throw new ArgumentOutOfRangeException(nameof(id)) };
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
            b.Content = Local("Pulsa las teclas…", "Press keys…");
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
        if (Enumerable.Range(1, ShortcutCount).Any(i => i != editing && BindingFor(i) == chord))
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
        else if (editing == 5)
            cfg.OverlayKey = chord;
        else if (editing == 6)
            cfg.MarkerKey = chord;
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
        nextScan = nextLocate = 0;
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
        StopPreview();
        pendingActive = false;
        capture.Stop();
        UpdatePresence();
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
            capture.Start(target, tracked, processId, Tones, microphoneMuted);
            _ = CaptureReady(rec!);
            started = Environment.TickCount64;
            Tell(tracked == 0 ? Local("Capturando el monitor ", "Capturing monitor ") + (target.Monitor + 1) : Local("Capturando solo ", "Capturing only ") + target.Exe + Local(".exe · Puedes cambiar de ventana.", ".exe · You can switch windows."));
            Update();
        }
        catch (Exception ex) { Log.Write("MainWindow.xaml.cs", ex); Fail(ex.Message); }
    }

    async Task CaptureReady(Recorder recorder)
    {
        if (!await recorder.FirstFrame.ConfigureAwait(false) || Dispatcher.HasShutdownStarted) return;
        await Dispatcher.InvokeAsync(() =>
        {
            if (rec != recorder || !pendingActive || running is not { } profile) return;
            if (retries > 0)
                Status(Local("Captura recuperada · ", "Capture restored · ") + (alternate ? "Windows Graphics Capture" : "DXGI"));
            pendingActive = false;
            if (Environment.TickCount64 >= detectedUntil)
            {
                string source = tracked != 0 ? profile.Name : "Monitor " + (profile.Monitor + 1);
                Popup(Alert.Active, (Spanish ? $"{source}  ·  {profile.Seconds} s  ·  Guardar con {Shortcut(cfg.SaveKey)}" : $"{source}  ·  {profile.Seconds} s  ·  Save with {Shortcut(cfg.SaveKey)}"));
            }
            RefreshHud();
            Update();
        }, DispatcherPriority.Input);
    }

    void Waiting()
    {
        if (waiting)
            return;
        waiting = true;
        string detail = Current.Exe == "" ? Local("Esperando un juego registrado.", "Waiting for a profiled game.") : Local("Esperando ", "Waiting for ") + Current.Exe + ".exe";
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
        Tell(Strings.Texto8 + reason.Trim()[..Math.Min(reason.Trim().Length, 165)] + Local(" · Consulta el registro en Ajustes.", " · Check the log in Settings."));
    }
    void Toggle()
    {
        if (busy)
            return;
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
        ReleaseIdleEngine(Environment.TickCount64);
        if (UpdateBlocked)
        {
            if (movie != null) MonitorMovie();
            return;
        }
        MonitorMovie();
        refreshOverlay?.Invoke();
        if (windowShown && Environment.TickCount64 >= nextMicStatus)
        {
            nextMicStatus = Environment.TickCount64 + 1000;
            RefreshMicrophone();
        }
        Detect();
        RefreshHud();
        if (refreshReport != null)
        {
            refreshReport();
            if (Environment.TickCount64 >= reportCooldown) refreshReport = null;
        }
        if (showingStudio && windowShown && cfg.ShowPreview) SyncPreview();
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
            Fail(Local("No llegaron imágenes. Revisa el monitor y el codificador.", "No frames received. Check the monitor and encoder."));
        if (armed)
        {
            if (Environment.TickCount64 < retryAt)
                return;
            if (rec != null && rec.Duration > 0 && Environment.TickCount64 - started > 10000)
                retries = 0;
            Sync();
            if (rec == null && armed)
                Waiting();
        }
        // Replay has no running counter. Redraw only on transitions or a new recording second.
        if (IsVisible && WindowState != WindowState.Minimized &&
            (movie != null && (long)movie.Elapsed.TotalSeconds != shownSecond ||
             armed && save.IsEnabled != (rec?.Duration >= 1 && !busy)))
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
            var msg = armed && Environment.TickCount64 < retryAt ? Local("Reconectando el monitor.", "Reconnecting monitor.") : armed ? Local("Esperando la ventana del juego.", "Waiting for the game window.") : Local("Activa la captura con ", "Enable capture with ") + Shortcut(cfg.ToggleKey) + ".";
            Tell(msg);
            Popup(Alert.Failure, msg, clipSave: true);
            return;
        }
        var display = tracked != 0 ? Forms.Screen.FromHandle(tracked) : captureScreen;
        var name = running!.Name;
        int delay = running.Delay;
        int configuredSeconds = running.Seconds;
        busy = true;
        string path;
        try
        {
            var progress = delay > 0
                ? Local($"Incluyendo {delay} s adicionales…", $"Including {delay} extra seconds…")
                : Strings.Texto14;
            Tell(progress);
            Popup(Alert.Saving, delay > 0 ? progress : name, display, clipSave: true);
            if (delay > 0)
            {
                var profile = running with { };
                var destination = cfg.Folder;
                var check = Task.Run(() =>
                {
                    var length = Math.Min((seconds ?? profile.Seconds), r.Duration + delay);
                    MediaSpace.Require(destination, MediaSpace.EncodedBytes(profile, length),
                        Path.GetTempPath(), MediaSpace.AudioWorkBytes(profile, length));
                });
                Update();
                await check;
                await Task.Delay(delay * 1000);
            }
            if (rec != r)
            {
                Tell(Strings.Texto13);
                Popup(Alert.Failure, Notice.Text, display, clipSave: true);
                return;
            }
            Tell(Strings.Texto14);
            if (delay > 0) Popup(Alert.Saving, name, display, clipSave: true);
            var folder = cfg.Folder;
            var shown = Math.Min(seconds ?? configuredSeconds, r.Duration) >= 45
                ? new Progress<int>(percent =>
                {
                    if (busy) Tell(Local($"Guardando clip · {percent} %", $"Saving clip · {percent}%"));
                })
                : null;
            var writing = Task.Run(() => r.Save(folder, seconds, shown));
            if (delay == 0) Update();
            path = await writing;
            Popup(Alert.Saved, $"{Math.Max(1, Math.Round(r.SavedSeconds))} s  ·  {name}  ·  {new FileInfo(path).Length / 1048576d:N1} MB", display, clipSave: true);
        }
        catch (Exception e) { Tell(Strings.Texto15 + e.Message); Popup(Alert.Failure, Notice.Text, display, clipSave: true); return; }
        finally { busy = false; Update(); }
        try { Saved(path, MediaKind.Clip); }
        catch (Exception ex) { Log.Write("Clip saved", ex); }
    }
    void ProfilePicker(StackPanel s)
    {
        Row(s, Strings.Texto16, Choice(cfg.Profiles.Select(x => x.Name), Current.Name, x => { pinned = null; cfg.Selected = cfg.Profiles.FindIndex(p => p.Name == x); Commit(true); }, translate: false), Local("Los cambios se guardan automáticamente.", "Changes are saved automatically."));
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
            Row(c, DisplayOption("Calidad"), Line(Btn(Local("Ligero", "Light"), () => Preset(0)), Btn(DisplayOption("Equilibrado"), () => Preset(1)), Btn(Local("Alta calidad", "High quality"), () => Preset(2))), Local("60 FPS · 720p, 1080p o nativa", "60 FPS · 720p, 1080p or native"));
            c.Children.Add(Mono(Ram(p), 13, accent));
            Row(c, Strings.Texto17, Line(Choice(new[] { 10, 15, 30, 45, 60, 90, 120, 180, 300 }, p.Seconds, x => { p.Seconds = x; Commit(true); }, 120), Mono("s", 13, dim)), Local("Tiempo que se guarda al pulsar el atajo.", "Amount of footage saved by the shortcut."));
            if (p.Exe == "")
                Row(c, Strings.Texto18, Flag(cfg.OnlyGames, x => { cfg.OnlyGames = x; Commit(); }));
            if (p.Exe != "")
                Row(c, Strings.Texto19, T(p.Exe + ".exe", 14, accent), Local("Se mantiene al cambiar de aplicación.", "Stays pinned when switching apps."));
            else
                Row(c, Strings.Texto20, Pick(Enumerable.Range(1, Math.Max(1, Forms.Screen.AllScreens.Length)).ToArray(), p.Monitor + 1, x => p.Monitor = x - 1), Local("Orden de salida de DirectX", "DirectX output order"));
            Row(c, Strings.Texto21, Pick(Hardware.Codecs, p.Codec, x => p.Codec = x), Local("NVENC utiliza la GPU de NVIDIA.", "NVENC uses the NVIDIA GPU."));
            Row(c, Strings.Texto22, Pick(["Nativa", "720p", "900p", "1080p", "1440p", "2160p"], p.Size, x => p.Size = x), Local("Nativa evita el escalado por CPU.", "Native avoids CPU scaling."));
            Row(c, Strings.Texto23, Pick([24, 30, 45, 60, 90, 120, 144], p.Fps, x => p.Fps = x));
            Row(c, Strings.Texto24, Pick([4, 6, 8, 10, 12, 16, 18, 20, 22, 25, 30, 40, 50, 60, 80, 100], p.Rate, x => p.Rate = x));
            Row(c, Strings.Texto25, Pick(["Rápido", "Equilibrado", "Calidad"], p.Speed, x => p.Speed = x));
            Row(c, Strings.Texto26, Pick(["mp4", "mkv"], p.Container, x => p.Container = x));
            Row(c, Strings.Texto27, Flag(p.Cursor, x => { p.Cursor = x; Commit(); }));
            Row(c, Strings.Texto28, Pick([0, 1, 2, 3, 5], p.Delay, x => p.Delay = x), Local("Se incluyen dentro de la duración elegida en Inicio.", "Included in the total clip length."));
        }
        else
        {
            DevicePanel(c, p);
            Row(c, Strings.Texto30, Choice(Enumerable.Range(-300, 601), p.OffsetMs, x => { p.OffsetMs = x; Commit(); }), Local("Valores positivos retrasan el audio.", "Positive values delay audio."));
            c = Card();
            c.Children.Add(T(Strings.Texto31, 16, "White", true));
            var tracks = T("", 13, accent);
            void TrackStatus() => tracks.Text = p.Mic > 0 && p.Desktop > 0
                ? Local("3 pistas · Mezcla predeterminada, PC y micrófono", "3 tracks · Default mix, PC and microphone")
                : p.Mic > 0 ? Local("1 pista · Solo micrófono", "1 track · Microphone only")
                : p.Desktop > 0 ? Local("1 pista · Micrófono apagado", "1 track · Microphone off") : Local("Sin audio", "Audio off");
            TrackStatus();
            c.Children.Add(tracks);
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
                    {
                        if (p.Mic > 0) p.LastMic = p.Mic;
                        p.Mic = (int)slider.Value;
                        if (p.Mic > 0) p.LastMic = p.Mic;
                    }
                    else
                        p.Desktop = (int)slider.Value;
                    TrackStatus();
                    Commit();
                }
                slider.PreviewMouseLeftButtonUp += (_, _) => Apply();
                slider.KeyUp += (_, _) => Apply();
                Row(c, mic ? Local("Micrófono", "Microphone") : p.Exe == "" ? Local("Sonido del sistema", "System audio") : Local("Sonido del juego", "Game audio"), Line(slider, label), mic ? Local("Sube el volumen para incluir tu voz.", "Raise the volume to include your voice.") : p.Exe != "" ? Local("Solo el juego y sus subprocesos", "Game and child processes only") : Local("Audio de la salida seleccionada", "Audio from selected output"));
            }
            c.Children.Add(T(p.Exe != "" ? Local("El nivel 0 desactiva la fuente. El micrófono se añade solo si lo activas.", "Set a level to zero to mute it. The microphone is included only when enabled.") : Local("El nivel 0 desactiva la fuente. La salida incluye todas las aplicaciones que suenen por ese dispositivo.", "Set a level to zero to mute it. Output includes all apps using this device."), 13, dim));
        }
    }

#if QA
 public async Task CheckPages(bool sample){
  if(sample){
   cfg.SaveKey=new Config().SaveKey;cfg.ToggleKey=new Config().ToggleKey;BuildTransport();
   cfg.Folder=Path.Combine(Path.GetTempPath(),"NexoStudioTests");
   cfg.Profiles=[new Profile{Seconds=30,Fps=60,Rate=18}];cfg.Selected=0;
   cfg.OnlyGames=false;cfg.Auto=false;cfg.Notify=false;cfg.Webhook="";
   rec=new Recorder(Current,true);running=Current with{};armed=true;
   started=Environment.TickCount64;await Task.Delay(2600);
   Notice.Text=Local("Vista previa de prueba   /   Fuente sintética", "Test preview   /   Synthetic source");
  }
  for(int i=0;i<=titles.Length;i++){
   if(i==titles.Length){settingsTab=3;cfg.Hud="Completo";}
   ShowPage(i==titles.Length ? 5 : i);
   if(sample && i==0 && previewImage!=null && rec!=null) {previewImage.Source=await rec.Snapshot();previewPlaceholder!.Visibility=Visibility.Collapsed;}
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
        Row(c, Strings.Texto32, Flag(cfg.Auto, x => { cfg.Auto = x; if (x) { cfg.Selected = 0; pinned = null; } Commit(true); }), Local("Con General, fija el juego detectado aunque cambies de ventana.", "General pins the detected game even when you switch windows."));
        if (Current.Exe != "" || pinned != null)
            Row(c, Strings.Texto33, Btn(Strings.Texto34, () => { pinned = null; cfg.Selected = 0; cfg.Auto = true; Commit(true); }), Local("Un perfil seleccionado manualmente tiene prioridad.", "A manually selected profile takes priority."));
        Row(c, Strings.Texto35, Line(Btn(Strings.Texto36, PickWindow), Btn(Strings.Texto37, () => Pin(null))), pinned?.Title ?? Local("La selección manual tiene prioridad.", "Manual selection takes priority."));
        Row(c, Strings.Texto38, Btn(Strings.Texto39, () =>
        {
            var dialog = new OpenFileDialog { Filter = Local("Aplicación (*.exe)|*.exe", "Application (*.exe)|*.exe") };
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
        }, true), Local("El nuevo perfil copia los ajustes del seleccionado.", "The new profile copies the selected settings."));
        var list = Card();
        foreach (var p in cfg.Profiles.ToArray())
        {
            var buttons = Line(Btn(Current == p ? Local("Seleccionado", "Selected") : Local("Seleccionar", "Select"), () => { pinned = null; cfg.Selected = cfg.Profiles.IndexOf(p); Commit(true); }, Current == p), Btn(Strings.Texto41, () => { pinned = null; cfg.Selected = cfg.Profiles.IndexOf(p); Commit(); ShowPage(1); }));
            if (p.Exe != "")
                buttons.Children.Add(Btn(Strings.Texto42, () =>
                {
                    if (MessageBox.Show(Local("¿Quitar el perfil de ", "Remove the profile for ") + p.Name + Local("? Los clips se conservarán.", "? Your clips will be kept."), "Nexo Clips", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                        return;
                    var old = Current;
                    cfg.Profiles.Remove(p);
                    pinned = null;
                    cfg.Selected = Math.Max(0, cfg.Profiles.IndexOf(old));
                    Commit(true);
                }));
            Row(list, p.Name, buttons, p.Exe == "" ? Local("Perfil base", "Base profile") : p.Exe + ".exe");
        }
    }
    static void Open(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    int settingsTab;
    void Preferences()
    {
        InstalledVersion.Text = "Nexo Clips  ·  " + Local("Versión ", "Version ") + Updates.Current;
        UpdateControls.Children.Clear();
        updateLabel = Mono(updateText(), 12, dim);
        reviewUpdate = Btn(Local("Ver actualización", "Review update"), () => { deferred = null; DrawUpdate(); });
        checkNow = Btn(Local("Buscar actualizaciones", "Check for updates"), () => _ = CheckNow());
        checkNow.IsEnabled = !checkingUpdates;
        UpdateControls.Children.Add(Line(updateLabel, reviewUpdate, checkNow));
        DrawUpdate();
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 14) };
        Body.Children.Add(tabs);
        string[] sections = ["General", Local("Atajos", "Shortcuts"), Local("Notificaciones", "Notifications"), "HUD", Local("Avanzado", "Advanced"), Local("Apariencia", "Appearance"), "Overlay"];
        for (int i = 0; i < sections.Length; i++)
        {
            int tab = i;
            var button = Btn(sections[i], () => { settingsTab = tab; ShowPage(5); }, settingsTab == i);
            button.Margin = new(0, 0, 6, 0);
            tabs.Children.Add(button);
        }
        if (settingsTab == 5) { AppearanceSettings(); return; }
        if (settingsTab == 6) { OverlaySettings(); return; }
        if (settingsTab is 2 or 3)
        {
            NotificationSettings(settingsTab == 3);
            return;
        }
        var c = Card();
        if (settingsTab == 0)
        {
            Row(c, Local("Idioma", "Language"), Choice(new[] { "English", "Español" }, Spanish ? "Español" : "English", ChangeLanguage));
            Row(c, Local("Carpeta de guardado", "Save folder"), Btn(Local("Cambiar carpeta", "Change folder"), ChooseFolder), cfg.Folder);
            Row(c, Local("Copiar capturas al portapapeles", "Copy screenshots to clipboard"),
                Flag(cfg.CopyScreenshots, value => { cfg.CopyScreenshots = value; Commit(); }),
                Local("El archivo PNG también se guarda en la biblioteca.", "The PNG is also saved in the library."));
            Row(c, Local("Iniciar con Windows", "Start with Windows"), Flag(cfg.AutoStart, Login));
            Row(c, Local("Abrir en segundo plano", "Start in background"), Flag(cfg.StartHidden, x => { cfg.StartHidden = x; Commit(); }));
            Row(c, Strings.Texto57, Flag(cfg.Tray, x => { cfg.Tray = x; Commit(); }));
            Row(c, Local("Salir de la aplicación", "Exit application"), Btn(Strings.Texto56, Quit), Local("La X oculta Nexo en la bandeja y mantiene la captura activa.", "Closing the window hides Nexo in the tray and keeps capture running."));

            return;
        }
        if (settingsTab == 1)
        {
            c.Children.Add(T(Strings.Texto43, 16, "White", true));
            c.Children.Add(T(Strings.Texto44, 13, dim));
            diagnostic = Mono(lastAction, 13, accent);
            Row(c, Strings.Texto45, diagnostic);
            Row(c, Strings.Texto46, BindButton(1));
            Row(c, Strings.Texto47, BindButton(2));
            Row(c, Strings.Texto48, BindButton(3));
            Row(c, Strings.Texto49, BindButton(4));
            Row(c, Local("Menú en el juego", "In-game overlay"), BindButton(5));
            Row(c, Local("Añadir marcador de grabación", "Add recording marker"), BindButton(6));
            return;
        }
        Row(c, Strings.Texto50, Choice(new[] { 0, 1, 2, 5, 10, 20, 50, 100, 200, 500 }, cfg.LimitGB, x => { cfg.LimitGB = x; Commit(); }), Local("0 desactiva el límite.", "Set to zero for unlimited storage."));
        Row(c, Strings.Texto51, Flag(cfg.CleanOld, x => { cfg.CleanOld = x; Commit(); }));
        Row(c, Strings.Texto54, Flag(cfg.GameKeys, x => { cfg.GameKeys = x; Commit(); Keys(); }), Local("Usa la entrada directa de Windows para los atajos cuando juegas.", "Use Windows raw input for shortcuts in games."));
        Row(c, Strings.Texto58, Btn(Strings.Texto59, () => Open(Directory.CreateDirectory(Log.Folder).FullName)), Local("Se conservan los últimos 14 días.", "Logs are kept for 14 days."));
        SystemPanel();
    }
}
