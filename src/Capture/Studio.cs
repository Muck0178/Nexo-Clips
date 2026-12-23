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
    Button markerButton = null!;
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
        toggle = ActionKey(2, "\uE777", Local("Activar clips", "Enable clips"), Toggle, out replayLabel);
        save = ActionKey(1, "\uE74E", Local("Guardar clip", "Save clip"), Save, out _);
        recordButton = ActionKey(3, "\uE7C8", Local("Grabar", "Record"), Record, out movieLabel);
        markerButton = Btn("", AddMarker);
        markerButton.Content = Glyph("\uE7C1", 17, accent);
        markerButton.ToolTip = Local("Añadir marcador", "Add marker") + "  ·  " + Shortcut(cfg.MarkerKey);
        System.Windows.Automation.AutomationProperties.SetName(markerButton, (string)markerButton.ToolTip);
        markerButton.Margin = new(8, 0, 0, 0);
        markerButton.Visibility = movie == null ? Visibility.Collapsed : Visibility.Visible;
        Transport.Children.Add(markerButton);
        photoButton = ActionKey(4, "\uE722", Local("Foto de región", "Screenshot"), Photo, out _);
    }
    long shownSecond = -1;
    void Update()
    {
        shownSecond = movie == null ? -1 : (long)movie.Elapsed.TotalSeconds;
        var p = PreviewProfile() ?? Current;
        int secs = Math.Min(p.Seconds, (int)(rec?.Duration ?? 0));
        State.Text = movie != null ? "REC  " + movie.Elapsed.ToString(@"hh\:mm\:ss") : finishing ? Local("FINALIZANDO", "FINALIZING") : rec != null ? "CLIPS  ON" : armed && Environment.TickCount64 < retryAt ? Local("RECONECTANDO", "RECONNECTING") : armed ? Local("EN ESPERA", "STANDBY") : Local("INACTIVO", "IDLE");
        StateGlyph.Text = movie != null ? "\uE7C8" : rec != null ? "\uE777" : armed || finishing ? "\uE823" : "\uE71A";
        State.Foreground = ColorOf(armed || movie != null ? accent : dim);
        Active.Text = movie != null ? "REC  " + movie.Elapsed.ToString(@"hh\:mm\:ss") + "   " + movieSource : p.Name;
        Active.Foreground = State.Foreground;
        Mode.Text = (rec != null ? Local("Clips activos", "Clips enabled") : armed ? Local("Esperando juego", "Waiting for game") : Local("Clips desactivados", "Clips disabled")) + (movie != null ? "   /   " + p.Name : "");
        Metrics.Text = $"{p.Codec}    {DisplayOption(p.Size)}    {p.Fps} FPS    {p.Rate} Mbps    {p.Container.ToUpperInvariant()}";
        Network.Text = pending > 0 ? (Spanish ? $"DISCORD   {pending} EN COLA" : $"DISCORD   {pending} QUEUED") : delivery != "" ? delivery : cfg.Webhook != "" && (cfg.SendMovies || cfg.SendPhotos || cfg.SendClips) ? "DISCORD   AUTO" : Local("SOLO LOCAL", "LOCAL ONLY");
        Network.Foreground = ColorOf(pending > 0 ? accent : dim);
        var trayLabel = "Nexo Clips · " + State.Text;
        if (tray.Text != trayLabel)
            tray.Text = trayLabel;
        replayLabel.Text = armed ? Local("Desactivar clips", "Disable clips") : Local("Activar clips", "Enable clips");
        movieLabel.Text = movie != null ? Local("Detener", "Stop") : finishing ? Local("Procesando", "Processing") : Local("Grabar", "Record");
        recordButton.IsEnabled = !finishing;
        markerButton.Visibility = movie == null ? Visibility.Collapsed : Visibility.Visible;
        recordButton.Background = ColorOf(movie != null ? "#634718" : "#303235");
        movieLabel.Foreground = ColorOf(movie != null ? accent : "#FFFFFF");
        save.IsEnabled = secs > 0 && !busy;
        toggle.Background = ColorOf(!armed ? "#634718" : "#303235");
        replayLabel.Foreground = ColorOf(!armed ? accent : "#FFFFFF");
        save.Background = ColorOf(save.IsEnabled ? "#634718" : "#303235");
        if (page != 0)
            return;

        if (sourceHint != null)
            sourceHint.Text = pinned != null ? Local("Ventana fija manual", "Manually pinned window") : p.Exe != "" ? Current.Exe == "" ? Local("Ventana fija automática", "Automatically pinned window") : Local("Ventana fija", "Pinned window") : cfg.OnlyGames ? Local("Detección automática", "Automatic detection") : Local("Pantalla completa", "Full screen");
        summary.Text = pinned != null ? pinned.Title : p.Exe != "" ? p.Exe + ".exe" : cfg.OnlyGames ? Local("Solo juegos registrados", "Profiled games only") : "Monitor " + (p.Monitor + 1);

    }
    void ShowPage(int index, bool fromGuide = false)
    {
        // Leaving onboarding manually must also leave its refresh path.
        if (!fromGuide) welcome = 0;
        CancelKey();
        ClosePlayer();
        StopPreview();
        previewImage = null;
        previewPlaceholder = null;
        resetPreview = null;
        showingStudio = index == 0;
        refreshReport = null;
        page = index;
        SettingsFooter.Visibility = index == 5 ? Visibility.Visible : Visibility.Collapsed;
        Metrics.Visibility = index == 7 ? Visibility.Collapsed : Visibility.Visible;
        var titles = MainWindow.titles;
        Heading.Text = index == 0 ? Local("Estudio de captura", "Capture studio") : titles[index];
        Body.Children.Clear();
        Nav.Children.Clear();
        Scroll.ScrollToTop();
        foreach (int k in new[] { 0, 4, 1, 2, 3, 5, 6, 7 })
        {
            var b = Btn(titles[k], () => ShowPage(k));
            b.Foreground = ColorOf(k == index ? "White" : dim);
            if (k == 7)
            {
                var label = T(titles[k], 13, k == index ? "White" : dim, true);
                var icon = Glyph("\uE7BA", 13, k == index ? accent : dim);
                icon.Margin = new(0, 0, 6, 0);
                b.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, label } };
                System.Windows.Automation.AutomationProperties.SetName(b, titles[k]);
            }
            b.Padding = new(10, 6, 10, 6);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Background = k == index ? ColorOf("#2C2D30") : Brushes.Transparent;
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
        else if (index == 6)
            DiscordPanel();
        else
            ReportPanel();
        Update();
        SyncPreview();
    }
    static TextBlock Section(string name) => T(name, 11, "#C5C7C9", true);
    bool showingStudio;
    Action? resetPreview;
    static string Ram(Profile p)
    {
        double mb = p.Rate * p.Seconds / 8d * 1.15 + p.Seconds * ((p.Desktop > 0 ? .384 : 0) + (p.Mic > 0 ? .192 : 0));
        return (Spanish ? $"RAM estimada {mb:N0} MB" : $"Estimated RAM {mb:N0} MB") + (mb > 2048 ? Local(" · Más de 2 GB", " · Over 2 GB") : "");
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
        void Resize() => monitor.Height = Math.Clamp(ActualHeight - 424, 180, 680);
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
        var hint = sourceHint = T(Current.Exe != "" ? Local("Ventana fija", "Pinned window") : cfg.OnlyGames ? Local("Detección automática", "Automatic detection") : Local("Pantalla completa", "Full screen"), 12, dim);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        empty.Children.Add(hint);
        monitor.Children.Add(empty);
        var image = new Image { Stretch = Stretch.Uniform };
        monitor.Children.Add(image);
        previewPlaceholder = empty;
        source.Children.Add(monitor);
        resetPreview = () => { image.Source = null; empty.Visibility = Visibility.Visible; };
        previewImage = image;
        string PreviewLabel() => cfg.ShowPreview ? Local("Ocultar vista previa", "Hide preview") : Local("Mostrar vista previa", "Show preview");
        Button? togglePreview = null;
        togglePreview = Btn(PreviewLabel(), () =>
        {
            cfg.ShowPreview = !cfg.ShowPreview;
            togglePreview!.Content = PreviewLabel();
            previewRetry = 0;
            SyncPreview();
            try { cfg.Write(); } catch (Exception ex) { Tell(ex.Message); }
        });
        togglePreview.ToolTip = Local("Solo afecta a la vista previa, no a la captura.", "Only affects the preview. Capture continues.");
        source.Children.Add(Pair(Line(Mono(Current.Desktop > 0 ? "Audio " + Current.Desktop + " %" : Local("Sin audio", "Audio off"), 12, dim), Mono(Current.Mic > 0 ? "Mic " + Current.Mic + " %" : Local("Mic apagado", "Mic off"), 12, dim), Btn(Strings.Texto31, () => ShowPage(2))), togglePreview));
        deck.Children.Add(PanelBox(source));
        var buffer = new StackPanel();
        var target = Target();
        var durationProfile = cfg.Profiles.FirstOrDefault(x => x == target) ?? Current;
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
}
partial class Recorder
{
    public async Task<BitmapImage> Snapshot()
    {
        byte[] part;
        lock (ring)
        {
            if (ring.Count == 0)
                throw new Exception(Local("Espera al primer segundo completo.", "Wait for the first full second."));
            part = ring.Last().data.ToArray();
        }

        using var ff = Process.Start(new ProcessStartInfo(Tools.Path("ffmpeg.exe"), "-v error -f mpegts -i pipe:0 -frames:v 1 -vf scale=960:-2 -c:v mjpeg -f image2pipe pipe:1") { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        using var result = new MemoryStream();
        var read = ff.StandardOutput.BaseStream.CopyToAsync(result);
        try
        {
            await ff.StandardInput.BaseStream.WriteAsync(part);
        }
        catch (IOException) { }
        ff.StandardInput.Close();
        await read;
        await ff.WaitForExitAsync();
        if (result.Length == 0)
            throw new Exception(Local("No se pudo leer la vista previa.", "Could not read the preview."));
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