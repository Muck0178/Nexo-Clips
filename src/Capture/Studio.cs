using System.Windows;
using System.Windows.Automation;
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
    Border PanelBox(UIElement child) => new() { Child = child, Background = ColorOf("#202123"), BorderBrush = ColorOf("#393B3D"), BorderThickness = new(1), CornerRadius = new(6), Padding = new(14, cfg.Compact ? 9 : 13, 14, cfg.Compact ? 9 : 13) };

    (Button button, TextBlock glyph, TextBlock caption) CaptureAction(int id, string icon, string title, Action action)
    {
        var button = Btn("", action);
        button.BorderBrush = ColorOf("#383A3C");
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.Padding = new(10, cfg.Compact ? 6 : 9, 10, cfg.Compact ? 6 : 9);
        var glyph = Glyph(icon, 15, dim);
        glyph.Margin = new(0, 0, 8, 0);
        var label = T(title, 13, "White", true);
        var shortcut = Shortcut(BindingFor(id));
        var key = Mono(CompactShortcut(shortcut), 10, dim);
        var keycap = new Border
        {
            Child = key, BorderBrush = ColorOf("#383A3C"), BorderThickness = new(1), CornerRadius = new(3),
            Padding = new(4, 1, 4, 1), Margin = new(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
            Visibility = shortcut.Length == 0 ? Visibility.Collapsed : Visibility.Visible
        };
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { label, keycap } };
        var content = new DockPanel { Children = { glyph, labels } };
        button.Content = content;
        AutomationProperties.SetAcceleratorKey(button, shortcut);
        SetCaptureAction(button, glyph, label, title, icon);
        return (button, glyph, label);
    }

    static void SetCaptureAction(Button button, TextBlock glyph, TextBlock caption, string label, string icon, bool emphasized = false)
    {
        caption.Text = label;
        glyph.Text = icon;
        glyph.Foreground = ColorOf(emphasized ? accent : dim);
        button.Background = ColorOf(emphasized ? "#634718" : "#303235");
        button.BorderBrush = ColorOf(emphasized ? accent : "#383A3C");
        if (label != AutomationProperties.GetName(button))
        {
            AutomationProperties.SetName(button, label);
            var shortcut = AutomationProperties.GetAcceleratorKey(button);
            button.ToolTip = shortcut.Length == 0 ? label : label + "  ·  " + shortcut;
        }
    }
    static string CompactShortcut(string shortcut) => shortcut.Replace(" + ", "+", StringComparison.Ordinal);

    Button markerButton = null!;
    TextBlock replayLabel = null!, replayIcon = null!, movieLabel = null!, movieIcon = null!, saveLabel = null!, saveIcon = null!;
    void BuildTransport()
    {
        Transport.Children.Clear();
        (Button, TextBlock, TextBlock) ActionKey(int id, string icon, string title, Action action)
        {
            var (b, glyph, caption) = CaptureAction(id, icon, title, action);
            b.Margin = new(8, 0, 0, 0);
            b.Width = cfg.Compact ? 134 : 142;
            Transport.Children.Add(b);
            return (b, glyph, caption);
        }
        (toggle, replayIcon, replayLabel) = ActionKey(2, "\uE777", Local("Activar clips", "Enable clips"), Toggle);
        (save, saveIcon, saveLabel) = ActionKey(1, "\uE74E", Local("Guardar clip", "Save clip"), Save);
        (recordButton, movieIcon, movieLabel) = ActionKey(3, "\uE7C8", Local("Grabar", "Record"), Record);
        markerButton = Btn("", AddMarker);
        markerButton.Content = Glyph("\uE7C1", 17, accent);
        markerButton.ToolTip = Local("Añadir marcador", "Add marker") + "  ·  " + Shortcut(cfg.MarkerKey);
        AutomationProperties.SetName(markerButton, Local("Añadir marcador", "Add marker"));
        AutomationProperties.SetAcceleratorKey(markerButton, Shortcut(cfg.MarkerKey));
        markerButton.Margin = new(8, 0, 0, 0);
        markerButton.Visibility = movie == null ? Visibility.Collapsed : Visibility.Visible;
        Transport.Children.Add(markerButton);
        transportMic = Btn("", ToggleMicrophone);
        transportMic.Content = Glyph("\uE720", 16, dim);
        transportMic.Margin = new(8, 0, 0, 0);
        Transport.Children.Add(transportMic);
        (photoButton, _, _) = ActionKey(4, "\uE722", Local("Foto de región", "Screenshot"), Photo);
    }

    string ReplayAction() => armed ? Local("Desactivar clips", "Disable clips") : Local("Activar clips", "Enable clips");
    string MovieAction() => movie != null ? Local("Detener grabación", "Stop recording") : finishing ? Local("Procesando", "Processing") : Local("Grabar", "Record");
    string ReplayStatus() => rec != null ? Local("Clips activos", "Clips enabled") :
        armed && Environment.TickCount64 < retryAt ? Local("Reconectando", "Reconnecting") :
        armed ? Local("En espera", "Standby") : Local("Clips desactivados", "Clips disabled");
    string MovieStatus() => movie != null ? "REC  " + movie.Elapsed.ToString(@"hh\:mm\:ss") :
        finishing ? Local("Finalizando", "Finalizing") : "";
    string CaptureName(Profile p) => p.Exe == "" ? "Monitor " + (p.Monitor + 1) :
        pinned != null && string.Equals(pinned.Exe, p.Exe, StringComparison.OrdinalIgnoreCase) ? pinned.Title : p.Name;

    long shownSecond = -1;
    void Update()
    {
        UpdatePresence();
        shownSecond = movie == null ? -1 : (long)movie.Elapsed.TotalSeconds;
        var p = PreviewProfile() ?? Current;
        State.Text = movie != null || finishing ? MovieStatus() : ReplayStatus();
        StateGlyph.Text = movie != null ? "\uE7C8" : rec != null ? "\uE777" : armed || finishing ? "\uE823" : "\uE71A";
        State.Foreground = ColorOf(armed || movie != null ? accent : dim);
        Active.Text = movie != null ? movieSource : CaptureName(p);
        Mode.Text = movie != null ? Local("Grabación en curso", "Recording in progress") + " · " + ReplayStatus() : p.Name;
        RefreshMicrophone();
        Metrics.Text = $"{p.Codec}    {DisplayOption(p.Size)}    {p.Fps} FPS    {p.Rate} Mbps    {p.Container.ToUpperInvariant()}";
        Network.Text = pending > 0 ? (Spanish ? $"DISCORD   {pending} EN COLA" : $"DISCORD   {pending} QUEUED") : delivery != "" ? delivery : cfg.Webhook != "" && (cfg.SendMovies || cfg.SendPhotos || cfg.SendClips) ? "DISCORD   AUTO" : Local("SOLO LOCAL", "LOCAL ONLY");
        Network.Foreground = ColorOf(pending > 0 ? accent : dim);
        var trayLabel = "Nexo Clips · " + State.Text;
        if (tray.Text != trayLabel)
            tray.Text = trayLabel;
        recordButton.IsEnabled = !finishing;
        markerButton.Visibility = movie == null ? Visibility.Collapsed : Visibility.Visible;
        toggle.IsEnabled = !busy;
        save.IsEnabled = rec?.Duration >= 1 && !busy;
        SetCaptureAction(recordButton, movieIcon, movieLabel, MovieAction(), movie != null ? "\uE71A" : "\uE7C8", movie != null);
        SetCaptureAction(toggle, replayIcon, replayLabel, ReplayAction(), "\uE777", movie == null && !save.IsEnabled && !armed);
        SetCaptureAction(save, saveIcon, saveLabel, Local("Guardar clip", "Save clip"), "\uE74E", movie == null && save.IsEnabled);
        if (page != 0)
            return;

        if (sourceHint != null)
            sourceHint.Text = pinned != null ? Local("Ventana fija manual", "Manually pinned window") : p.Exe != "" ? Current.Exe == "" ? Local("Ventana fija automática", "Automatically pinned window") : Local("Ventana fija", "Pinned window") : cfg.OnlyGames ? Local("Detección automática", "Automatic detection") : Local("Pantalla completa", "Full screen");
        summary.Text = pinned != null ? pinned.Title : p.Exe != "" ? p.Exe + ".exe" : cfg.OnlyGames ? Local("Solo juegos registrados", "Profiled games only") : "Monitor " + (p.Monitor + 1);
        studioSourceLabel.Text = pinned != null ? pinned.Title : p.Exe != "" ? p.Name : summary.Text;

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
        Metrics.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        var titles = MainWindow.titles;
        Heading.Text = index == 0 ? Local("Estudio de captura", "Capture studio") : titles[index];
        Body.Children.Clear();
        Scroll.ScrollToTop();
        SelectNavigation(index);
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
    TextBlock studioSourceLabel = null!;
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
            Width = new GridLength(302)
        });
        Body.Children.Add(layout);
        var deck = new StackPanel { Margin = new(0, 0, 14, 0) };
        layout.Children.Add(deck);
        var source = new StackPanel();
        var identity = new StackPanel();
        identity.Children.Add(Section(Local("FUENTE DE CAPTURA", "CAPTURE SOURCE")));
        studioSourceLabel = T("", 20, "White", true);
        studioSourceLabel.TextWrapping = TextWrapping.NoWrap;
        studioSourceLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        studioSourceLabel.Margin = new(0, 4, 0, 0);
        studioSourceLabel.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = studioSourceLabel });
        identity.Children.Add(studioSourceLabel);
        source.Children.Add(identity);
        var profile = SourcePicker();
        summary = T("", 16, "White", true);
        summary.TextTrimming = TextTrimming.CharacterEllipsis;
        summary.TextWrapping = TextWrapping.NoWrap;
        AutomationProperties.SetName(profile, Local("Fuente de captura", "Capture source"));
        var pin = pinned == null ? Btn(Strings.Texto36, PickWindow) : Btn(Strings.Texto37, () => Pin(null));
        var videoSettings = Btn(Local("Vídeo", "Video"), () => ShowPage(1));
        var sourceActions = Line(pin, videoSettings);
        videoSettings.Margin = new(0);
        var sourceBar = Pair(profile, sourceActions);
        profile.HorizontalAlignment = HorizontalAlignment.Left;
        sourceBar.Margin = new(0, 10, 0, 0);
        source.Children.Add(sourceBar);
        var monitor = new Grid { Background = ColorOf("#101112"), ClipToBounds = true };
        void Resize()
        {
            double height = (Workspace.ActualHeight > 0 ? Workspace.ActualHeight : Height) - (cfg.Compact ? 342 : 400);
            double ideal = monitor.ActualWidth > 0 ? monitor.ActualWidth * 9 / 16 : 320;
            monitor.Height = Math.Clamp(Math.Min(height, ideal), 154, 600);
        }
        Resize();
        SizeChangedEventHandler resize = (_, _) => Resize();
        Workspace.SizeChanged += resize;
        monitor.Unloaded += (_, _) => Workspace.SizeChanged -= resize;
        monitor.SizeChanged += (_, e) => { if (e.WidthChanged) Resize(); };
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
        source.Children.Add(new Border
        {
            BorderThickness = new(1), BorderBrush = ColorOf("#383A3C"),
            Margin = new(0, 10, 0, 9), Child = monitor
        });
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
        micControl = Btn("", ToggleMicrophone);
        source.Children.Add(Pair(Line(Glyph("\uE767", 14, dim), Mono(Current.Desktop > 0 ? "Audio " + Current.Desktop + "%" : Local("Sin audio", "Audio off"), 12, dim), micControl, Btn(Local("Audio", "Audio"), () => ShowPage(2))), togglePreview));
        deck.Children.Add(PanelBox(source));
        var secondary = new DockPanel { LastChildFill = true };
        Grid.SetColumn(secondary, 1);
        layout.Children.Add(secondary);
        var buffer = new StackPanel();
        buffer.Children.Add(T(Local("Repetición", "Replay"), 16, "White", true));
        var target = Target();
        var durationProfile = cfg.Profiles.FirstOrDefault(x => x == target) ?? Current;
        Row(buffer, Local("Duración (s)", "Clip length (s)"), Choice(new[] { 10, 15, 30, 45, 60, 90, 120, 180, 300 }, durationProfile.Seconds, x => { durationProfile.Seconds = x; Commit(); }, 76));
        if (Current.Exe == "" && pinned == null)
            Row(buffer, Strings.Texto65, Flag(cfg.OnlyGames, x => { cfg.OnlyGames = x; Commit(true); }));
        var buf = PanelBox(buffer);
        buf.Margin = new(0, 0, 0, 12);
        DockPanel.SetDock(buf, Dock.Top);
        secondary.Children.Add(buf);
        var recent = new DockPanel();
        var head = Pair(T(Local("Archivos recientes", "Recent captures"), 16, "White", true), Btn(Strings.Texto67, () => ShowPage(4)));
        DockPanel.SetDock(head, Dock.Top);
        recent.Children.Add(head);
        var folder = Btn(Strings.Texto68, () => Open(Directory.CreateDirectory(cfg.Folder).FullName));
        DockPanel.SetDock(folder, Dock.Bottom);
        recent.Children.Add(folder);
        var list = new StackPanel { Margin = new(0, 12, 0, 12) };
        var area = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        recent.Children.Add(area);
        var panel = PanelBox(recent);
        secondary.Children.Add(panel);
        deck.SizeChanged += (_, _) => area.MaxHeight = Math.Max(132, deck.ActualHeight - buf.ActualHeight - 110);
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
