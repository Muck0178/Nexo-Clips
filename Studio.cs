using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
namespace NexoClips;

public partial class MainWindow
{
    static TextBlock Mono(string s, double size = 13, string color = "#EFEFEF")
    {
        var label = T(s, size, color);
        label.FontFamily = new("Consolas");
        return label;
    }
    static TextBlock Glyph(string code, double size = 16, string color = "#DDDEDF")
    {
        var glyph = T(code, size, color);
        glyph.FontFamily = new("Segoe MDL2 Assets");
        return glyph;
    }
    static Border PanelBox(UIElement child) => new() { Child = child, Background = ColorOf("#202123"), BorderBrush = ColorOf("#393B3D"), BorderThickness = new(1), CornerRadius = new(3), Padding = new(16, 13, 16, 13) };
    TextBlock replayLabel = null!, movieLabel = null!;
    void BuildTransport()
    {
        Transport.Children.Clear();
        Button ActionKey(int id, string icon, string title, Action action, out TextBlock caption)
        {
            var b = Btn("", action);
            b.Padding = new(12, 8, 12, 8);
            b.Margin = new(8, 0, 0, 0);
            var stack = new StackPanel();
            caption = T(title, 13, "White", true);
            var key = Mono(Shortcut(BindingFor(id)), 11, dim);
            key.Margin = new(0, 3, 0, 0);
            stack.Children.Add(caption);
            stack.Children.Add(key);
            var content = Line(Glyph(icon, 16), stack);
            stack.Margin = new(1, 0, 0, 0);
            b.Content = content;
            b.MinWidth = 128;
            Transport.Children.Add(b);
            return b;
        }
        toggle = ActionKey(2, "\uE777", "Activar clips", Toggle, out replayLabel);
        save = ActionKey(1, "\uE74E", "Guardar clip", Save, out _);
        recordButton = ActionKey(3, "\uE7C8", "Grabar", Record, out movieLabel);
        photoButton = ActionKey(4, "\uE722", "Foto de región", Photo, out _);
    }
    void Update()
    {
        var p = running ?? Target() ?? Current;
        int secs = Math.Min(p.Seconds, (int)(rec?.Duration ?? 0));
        State.Text = movie != null ? "REC  " + movie.Elapsed.ToString(@"hh\:mm\:ss") : finishing ? "FINALIZANDO" : rec != null ? "CLIPS  ON" : armed && Environment.TickCount64 < retryAt ? "RECONECTANDO" : armed ? "EN ESPERA" : "INACTIVO";
        State.Foreground = ColorOf(armed || movie != null ? accent : dim);
        Active.Text = movie != null ? "REC  " + movie.Elapsed.ToString(@"hh\:mm\:ss") + "   " + movieSource : $"CLIPS   {secs / 60:00}:{secs % 60:00} / {p.Seconds / 60:00}:{p.Seconds % 60:00}";
        Active.Foreground = State.Foreground;
        Mode.Text = (rec != null ? "Clips activos" : armed ? "Esperando juego" : "Clips desactivados") + "   /   " + p.Name;
        Metrics.Text = $"{p.Codec}    {p.Size}    {p.Fps} FPS    {p.Rate} Mbps    {p.Container.ToUpperInvariant()}";
        Network.Text = pending > 0 ? $"DISCORD   {pending} EN COLA" : delivery != "" ? delivery : cfg.Webhook != "" && (cfg.SendMovies || cfg.SendPhotos || cfg.SendClips) ? "DISCORD   AUTO" : "SOLO LOCAL";
        Network.Foreground = ColorOf(pending > 0 ? accent : dim);
        var trayLabel = "Nexo Clips · " + State.Text;
        if (tray.Text != trayLabel)
            tray.Text = trayLabel;
        replayLabel.Text = armed ? "Desactivar clips" : "Activar clips";
        movieLabel.Text = movie != null ? "Detener" : finishing ? "Procesando" : "Grabar";
        recordButton.IsEnabled = !finishing;
        recordButton.Background = ColorOf(movie != null ? "#634718" : "#303235");
        movieLabel.Foreground = ColorOf(movie != null ? accent : "#FFFFFF");
        save.IsEnabled = secs > 0 && !busy;
        toggle.Background = ColorOf(!armed ? "#634718" : "#303235");
        replayLabel.Foreground = ColorOf(!armed ? accent : "#FFFFFF");
        save.Background = ColorOf(save.IsEnabled ? "#634718" : "#303235");
        if (page != 0)
            return;
        ramLabel.Text = $"{(rec?.Bytes ?? 0) / 1048576d:N0} MB  /  {Ram(p)}";
        counter.Text = $"{secs / 60:00}:{secs % 60:00}";
        if (sourceHint != null)
            sourceHint.Text = pinned != null ? "Ventana fija manual" : p.Exe != "" ? Current.Exe == "" ? "Ventana fija automática" : "Ventana fija" : cfg.OnlyGames ? "Detección automática" : "Pantalla completa";
        summary.Text = pinned != null ? pinned.Title : p.Exe != "" ? p.Exe + ".exe" : cfg.OnlyGames ? "Solo juegos registrados" : "Monitor " + (p.Monitor + 1);
        estimate.Text = $"{p.Seconds / 60:00}:{p.Seconds % 60:00}";
        ((ScaleTransform)fill.RenderTransform).ScaleX = (double)secs / p.Seconds;
        if (snapshotButton != null)
            snapshotButton.IsEnabled = secs > 0;
    }
    void ShowPage(int index)
    {
        CancelKey();
        ClosePlayer();
        resetPreview = null;
        showingStudio = index == 0;
        page = index;
        Heading.Text = index == 0 ? "Estudio de captura" : titles[index];
        Body.Children.Clear();
        Nav.Children.Clear();
        Scroll.ScrollToTop();
        foreach (int k in new[] { 0, 4, 1, 2, 3, 5, 6 })
        {
            var b = Btn(titles[k], () => ShowPage(k));
            b.Foreground = ColorOf(k == index ? "White" : dim);
            b.Padding = new(14, 6, 14, 6);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Background = Brushes.Transparent;
            Nav.Children.Add(new Border { BorderThickness = new(0, 0, 0, 2), BorderBrush = k == index ? ColorOf(accent) : Brushes.Transparent, Child = b });
        }
        if (index == 0)
            Home();
        else if (index <= 2)
            Settings(index);
        else if (index == 3)
            Games();
        else if (index == 4)
            Library();
        else if (index == 5)
            Preferences();
        else
            DiscordPanel();
        Update();
    }
    static TextBlock Section(string name) => T(name, 11, "#C5C7C9", true);
    bool showingStudio;
    TextBlock ramLabel = null!;
    Button? snapshotButton;
    Action? resetPreview;
    static string Ram(Profile p)
    {
        double mb = p.Rate * p.Seconds / 8d * 1.15 + p.Seconds * ((p.Desktop > 0 ? .384 : 0) + (p.Mic > 0 ? .192 : 0));
        return $"RAM estimada {mb:N0} MB" + (mb > 2048 ? " · Más de 2 GB" : "");
    }
    void Home()
    {
        if (toolWarning != "")
            Body.Children.Add(T(toolWarning, 13, accent));
        var layout = new Grid();
        layout.ColumnDefinitions.Add(new()
        {
            Width = new GridLength(1, GridUnitType.Star)
        });
        layout.ColumnDefinitions.Add(new()
        {
            Width = new GridLength(342)
        });
        Body.Children.Add(layout);
        var deck = new StackPanel { Margin = new(0, 0, 14, 0) };
        layout.Children.Add(deck);
        var source = new StackPanel();
        var profile = SourcePicker();
        summary = Mono("", 14);
        summary.TextTrimming = TextTrimming.CharacterEllipsis;
        summary.TextWrapping = TextWrapping.NoWrap;
        source.Children.Add(Pair(Line(Section(Strings.Texto60), profile), Line(pinned == null ? Btn(Strings.Texto36, PickWindow) : Btn(Strings.Texto37, () => Pin(null)), Btn(Strings.Texto61, () => ShowPage(1)))));
        var monitor = new Grid { Background = ColorOf("#101112"), Margin = new(0, 12, 0, 10), ClipToBounds = true };
        void Resize() => monitor.Height = Math.Clamp(ActualHeight - 448, 180, 680);
        Resize();
        SizeChangedEventHandler resize = (_, _) => Resize();
        SizeChanged += resize;
        monitor.Unloaded += (_, _) => SizeChanged -= resize;
        var empty = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var icon = Glyph(Current.Exe == "" ? "\uE7F4" : "\uE7FC", 34, dim);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        empty.Children.Add(icon);
        summary.HorizontalAlignment = HorizontalAlignment.Center;
        summary.Margin = new(0, 13, 0, 3);
        empty.Children.Add(summary);
        var hint = sourceHint = T(Current.Exe != "" ? "Ventana fija" : cfg.OnlyGames ? "Detección automática" : "Pantalla completa", 12, dim);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        empty.Children.Add(hint);
        monitor.Children.Add(empty);
        var image = new Image { Stretch = Stretch.Uniform };
        monitor.Children.Add(image);
        source.Children.Add(monitor);
        resetPreview = () => { image.Source = null; empty.Visibility = Visibility.Visible; };
        snapshotButton = Btn(Strings.Texto62, asyncSnapshot);
        void asyncSnapshot() => LoadSnapshot(image, empty);
        var autoFrame = new CheckBox { Content = "Actualizar fotograma cada 5 s", IsChecked = cfg.RefreshFrame, Foreground = Brushes.White, Margin = new(0, 0, 0, 7) };
        autoFrame.Click += (_, _) => { cfg.RefreshFrame = autoFrame.IsChecked == true; Commit(); };
        source.Children.Add(autoFrame);
        source.Children.Add(Pair(Line(Mono(Current.Desktop > 0 ? "Audio " + Current.Desktop + " %" : "Sin audio", 12, dim), Mono(Current.Mic > 0 ? "Mic " + Current.Mic + " %" : "Mic apagado", 12, dim), Btn(Strings.Texto31, () => ShowPage(2))), snapshotButton));
        deck.Children.Add(PanelBox(source));
        var buffer = new StackPanel();
        counter = Mono("", 24);
        estimate = Mono("", 15, dim);
        buffer.Children.Add(Pair(Line(Section(Strings.Texto63), counter, Mono("/", 14, dim), estimate), ramLabel = Mono("", 12, dim)));
        var track = new Grid { Height = 18, Margin = new(0, 11, 0, 10), Background = ColorOf("#393B3D") };
        fill = new Border { Background = ColorOf(accent), RenderTransform = new ScaleTransform(0, 1) };
        track.Children.Add(fill);
        var ticks = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        for (int i = 0; i < 40; i++)
            ticks.Children.Add(new Border { BorderBrush = ColorOf("#202123"), BorderThickness = new(0, 0, 1, 0) });
        track.Children.Add(ticks);
        buffer.Children.Add(track);
        var durationProfile = cfg.Profiles.FirstOrDefault(x => x == Target()) ?? Current;
        buffer.Children.Add(Pair(Line(T(Strings.Texto64, 13, dim), Choice(new[] { 10, 15, 30, 45, 60, 90, 120, 180, 300 }, durationProfile.Seconds, x => { durationProfile.Seconds = x; Commit(); }, 76), Mono("s", 13, dim)), Current.Exe == "" && pinned == null ? Line(T(Strings.Texto65, 13, dim), Flag(cfg.OnlyGames, x => { cfg.OnlyGames = x; Commit(true); })) : T(Strings.Texto19, 13, dim)));
        var buf = PanelBox(buffer);
        buf.Margin = new(0, 12, 0, 0);
        deck.Children.Add(buf);
        var recent = new DockPanel();
        var head = Pair(Section(Strings.Texto66), Btn(Strings.Texto67, () => ShowPage(4)));
        DockPanel.SetDock(head, Dock.Top);
        recent.Children.Add(head);
        var folder = Btn(Strings.Texto68, () => Open(Directory.CreateDirectory(cfg.Folder).FullName));
        DockPanel.SetDock(folder, Dock.Bottom);
        recent.Children.Add(folder);
        var list = new StackPanel { Margin = new(0, 12, 0, 12) };
        var area = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        recent.Children.Add(area);
        var panel = PanelBox(recent);
        Grid.SetColumn(panel, 1);
        layout.Children.Add(panel);
        deck.SizeChanged += (_, _) => area.MaxHeight = Math.Max(145, deck.ActualHeight - 100);
        Recent(list);
    }
    bool loadingFrame;
    long nextFrame;
    async void LoadSnapshot(Image image, StackPanel empty)
    {
        var r = rec;
        if (r == null || loadingFrame)
            return;
        loadingFrame = true;
        try
        {
            var frame = await r.Snapshot();
            if (rec == r && page == 0)
            {
                image.Source = frame;
                empty.Visibility = Visibility.Collapsed;
                if (!cfg.RefreshFrame)
                    Tell(Strings.Texto69);
            }
        }
        catch (Exception ex) { Log.Write("Studio.cs", ex); Tell(ex.Message); }
        finally { loadingFrame = false; }
    }
}
partial class Recorder
{
    public async Task<BitmapImage> Snapshot()
    {
        (byte[] bytes, int size, int frames) part;
        lock (ring)
        {
            if (ring.Count == 0)
                throw new Exception("Espera al primer segundo completo.");
            part = ring.Last();
        }

        using var ff = Process.Start(new ProcessStartInfo(Tools.Path("ffmpeg.exe"), "-v error -f mpegts -i pipe:0 -frames:v 1 -vf scale=960:-2 -c:v mjpeg -f image2pipe pipe:1") { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        using var result = new MemoryStream();
        var read = ff.StandardOutput.BaseStream.CopyToAsync(result);
        try
        {
            await ff.StandardInput.BaseStream.WriteAsync(part.bytes.AsMemory(0, part.size));
        }
        catch (IOException) { }
        ff.StandardInput.Close();
        await read;
        await ff.WaitForExitAsync();
        if (result.Length == 0)
            throw new Exception("No se pudo leer la vista previa.");
        result.Position = 0;
        BitmapImage bmp = new();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = result;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}