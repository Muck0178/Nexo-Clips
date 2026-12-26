using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

namespace NexoClips;

// Shared by the in-game overlay and the two samples in Settings.
sealed class CaptureBadge : Border
{
    readonly ScaleTransform scale = new(1, 1);
    readonly TextBlock symbol = new() { FontFamily = new("Segoe MDL2 Assets"), FontSize = 15, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    readonly TextBlock mode = new() { FontSize = 11, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock clock = new() { FontFamily = new("Consolas"), FontSize = 14, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 1, 10, 0) };
    readonly TextBlock source = new() { MaxWidth = 168, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 11, 0) };
    readonly Border extra = new() { BorderThickness = new(1, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };

    readonly Border tagBox = new() { CornerRadius = new(4) };
    string? tint;
    public CaptureBadge()
    {
        LayoutTransform = scale;
        BorderThickness = new(1);
        CornerRadius = new(5);
        var colors = new BrushConverter();
        Brush BrushOf(string value) => (Brush)colors.ConvertFromString(value)!;
        Background = BrushOf("#131518");
        BorderBrush = BrushOf("#56595B");
        source.Foreground = BrushOf("#DCE0E4");
        extra.Child = source;
        extra.BorderBrush = BrushOf("#53565A");
        var tag = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(7, 0, 7, 0) };
        mode.Margin = new(5, 0, 1, 0);
        tag.Children.Add(symbol);
        tag.Children.Add(mode);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Height = 28 };
        tagBox.Child = tag;
        row.Children.Add(tagBox);
        row.Children.Add(clock);
        row.Children.Add(extra);
        Child = row;
    }

    public void Display(Config cfg, bool recording, string elapsed, string detail, bool dimIcon = false)
    {
        var ink = Appearance.Accent(cfg);
        if (tint != ink)
        {
            tint = ink;
            mode.Foreground = symbol.Foreground = (Brush)new BrushConverter().ConvertFromString(ink)!;
            tagBox.Background = new SolidColorBrush(Appearance.Tint(ink));
        }
        bool minimal = cfg.Hud == "Discreto";
        symbol.Text = recording ? "\uE7C8" : "\uE777";
        symbol.Opacity = dimIcon ? .38 : 1;
        mode.Text = recording ? "REC" : "CLIP";
        mode.Visibility = clock.Visibility = minimal ? Visibility.Collapsed : Visibility.Visible;
        if (!minimal) clock.Text = elapsed;
        extra.Visibility = cfg.Hud == "Completo" && detail.Length != 0 ? Visibility.Visible : Visibility.Collapsed;
        if (extra.Visibility == Visibility.Visible) source.Text = detail;
        double zoom = Math.Clamp(cfg.HudSize, 75, 150) / 100d;
        if (scale.ScaleX != zoom) scale.ScaleX = scale.ScaleY = zoom;
    }
}

sealed partial class ClipToast
{
    CaptureBadge? badge, replay;
    (bool recording, string style, string source, string corner) lastMode;
    (string style, int size, string source, bool recording, string? replay) layout;
    long changed;
    (string clock, string? replay, double dpi) measure;
    (int x, int y, int w, int h)? position;
    public void RenderHud(Config cfg, Screen screen, bool recording, string elapsed, string source, string? replayTime = null, string replaySource = "", double inset = 0)
    {
        long now = Environment.TickCount64;
        var state = (recording, cfg.Hud, source, cfg.HudCorner);
        if (!IsVisible || state != lastMode)
        {
            changed = now;
            lastMode = state;
        }
        var next = (cfg.Hud, cfg.HudSize, source, recording, replayTime == null ? null : replaySource);
        bool rebuild = badge == null || layout != next;
        if (rebuild)
        {
            layout = next;
            shell.Background = Brushes.Transparent;
            shell.BorderThickness = new(0);
            var badges = new StackPanel { Orientation = Orientation.Horizontal };
            shell.Child = badges;
            badges.Children.Add(replay = new CaptureBadge { Margin = new(0, 0, 8, 0) });
            badges.Children.Add(badge = new CaptureBadge());
        }
        badge!.Display(cfg, recording, elapsed, source, cfg.Blink && (now / 500) % 2 == 0);
        replay!.Visibility = replayTime == null ? Visibility.Collapsed : Visibility.Visible;
        if (replayTime != null) replay.Display(cfg, false, replayTime, replaySource, cfg.Blink && (now / 500) % 2 == 0);
        // Window size is needed before WPF's next layout pass, including on mode switches.
        Opacity = Math.Clamp(cfg.HudOpacity / 100d, .3, 1) * (cfg.DimHud && now - changed > 10000 ? .45 : 1);
        if (handle == 0) new WindowInteropHelper(this).EnsureHandle();
        var area = screen.WorkingArea;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var content = (cfg.Hud == "Discreto" ? "" : elapsed, cfg.Hud == "Discreto" ? null : replayTime, scale);
        if (rebuild || measure != content)
        {
            measure = content;
            var available = new Size(double.PositiveInfinity, double.PositiveInfinity);
            badge.Measure(available);
            replay.Measure(available);
            Width = Math.Ceiling(badge.DesiredSize.Width + replay.DesiredSize.Width);
            Height = Math.Ceiling(Math.Max(badge.DesiredSize.Height, replay.DesiredSize.Height));
        }
        int w = (int)Math.Ceiling(Width * scale), h = (int)Math.Ceiling(Height * scale), gap = (int)(18 * scale);
        int x = cfg.HudCorner.EndsWith("derecha") ? area.Right - w - gap : area.Left + gap;
        int y = cfg.HudCorner.StartsWith("Abajo") ? area.Bottom - h - gap : area.Top + gap;
        if (inset > 0) y += (cfg.HudCorner.StartsWith("Abajo") ? -1 : 1) * (int)Math.Ceiling((inset + 12) * scale);
        bool opening = !IsVisible;
        if (opening) Show();
        if (opening || position != (x, y, w, h))
        {
            position = (x, y, w, h);
            SetWindowPos(handle, -1, x, y, w, h, 0x10);
        }
    }
}

public partial class MainWindow
{
    ClipToast? hud;
    void RefreshHud()
    {
        if (!BackgroundClose || cfg.Hud == "Desactivado" || movie == null && (rec == null || cfg.MovieOnly))
        {
            if (hud?.IsVisible == true) hud.Hide();
            return;
        }
        var screen = movieWindow != 0 && movie != null ? Screen.FromHandle(movieWindow) : tracked != 0 ? Screen.FromHandle(tracked) : captureScreen ?? Screen.FromHandle(hwnd);
        var elapsed = movie?.Elapsed ?? TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64 - started));
        string detail = movie != null ? movieSource : running?.Name ?? "";
        if (movie == null && cfg.Hud == "Completo" && running != null)
            detail += $"  ·  {running.Seconds} s";
        bool both = movie != null && rec != null && !cfg.MovieOnly;
        string? replayTime = both ? TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64 - started)).ToString(@"hh\:mm\:ss") : null;
        double inset = toast?.IsVisible == true && cfg.Corner == cfg.HudCorner ? toast.Height : 0;
        (hud ??= new()).RenderHud(cfg, screen, movie != null, elapsed.ToString(@"hh\:mm\:ss"), detail,
            replayTime, running?.Name ?? "", inset);
    }
}
