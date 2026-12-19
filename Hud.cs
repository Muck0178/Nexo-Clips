using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;
namespace NexoClips;

sealed partial class ClipToast
{
    readonly TextBlock readout = new() { FontFamily = new("Consolas"), Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
    readonly Border dot = new() { Background = Paint("#F3B449"), CornerRadius = new(5), Width = 9, Height = 9 };
    string lastMode = "";
    long changed;
    public void RenderHud(Config cfg, Screen screen, string mode, string text)
    {
        long now = Environment.TickCount64;
        if (mode != lastMode)
        {
            changed = now;
            lastMode = mode;
        }
        bool small = cfg.Hud == "Discreto";
        if (shell.Child == null)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            line.Children.Add(dot);
            line.Children.Add(readout);
            shell.Child = line;
        }
        readout.Text = small ? "" : "  " + text;
        double zoom = cfg.HudSize / 100d;
        readout.FontSize = 13 * zoom;
        readout.Measure(new Size(550, 60));
        dot.Width = dot.Height = 9 * zoom;
        dot.Opacity = cfg.Blink && (now / 500) % 2 == 0 ? .28 : 1;
        Width = small ? 15 * zoom : Math.Min(590, readout.DesiredSize.Width + 34 * zoom);
        Height = (small ? 15 : 30) * zoom;
        shell.Background = small ? Brushes.Transparent : Paint("#191A1C");
        shell.BorderThickness = new(0);
        Opacity = Math.Clamp(cfg.HudOpacity / 100d, .3, 1) * (cfg.DimHud && now - changed > 10000 ? .45 : 1);
        if (handle == 0)
            new WindowInteropHelper(this).EnsureHandle();
        var area = screen.WorkingArea;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int w = (int)(Width * scale), h = (int)(Height * scale), gap = (int)(18 * scale);
        int x = cfg.HudCorner.EndsWith("derecha") ? area.Right - w - gap : area.Left + gap;
        int y = cfg.HudCorner.StartsWith("Abajo") ? area.Bottom - h - gap : area.Top + gap;
        if (!IsVisible)
            Show();
        SetWindowPos(handle, -1, x, y, w, h, 0x10);
    }
}
public partial class MainWindow
{
    ClipToast? hud;
    void RefreshHud()
    {
        if (!BackgroundClose || cfg.Hud == "Desactivado" || movie == null && (rec == null || cfg.MovieOnly))
        {
            if (hud?.IsVisible == true)
                hud.Hide();
            return;
        }
        var screen = movieWindow != 0 && movie != null ? Screen.FromHandle(movieWindow) : tracked != 0 ? Screen.FromHandle(tracked) : captureScreen ?? Screen.FromHandle(hwnd);
        var mode = movie == null ? "CLIP" : "REC";
        var elapsed = movie?.Elapsed ?? TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64 - started));
        string text = mode + " " + elapsed.ToString(@"hh\:mm\:ss");
        if (cfg.Hud == "Completo")
            text += $"  {(movie != null ? movieSource : running?.Name)}  {Math.Min(running?.Seconds ?? 0, (int)(rec?.Duration ?? 0))}/{running?.Seconds ?? 0} s";
        (hud ??= new()).RenderHud(cfg, screen, mode + cfg.Hud + running?.Name + cfg.HudCorner, text);
    }
}
