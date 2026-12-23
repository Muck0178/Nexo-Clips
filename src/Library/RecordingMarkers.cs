using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MediaPlayer = LibVLCSharp.Shared.MediaPlayer;

namespace NexoClips;

public partial class MainWindow
{
    // Draw all ticks as a single frozen geometry, only when the width or duration changes.
    void AddMarkedTimeline(StackPanel panel, Slider seek, MediaPlayer mp, long[] times)
    {
        var ticks = new System.Windows.Shapes.Path
        {
            IsHitTestVisible = false, StrokeThickness = 2, Stroke = ColorOf(accent),
            VerticalAlignment = VerticalAlignment.Top, Height = 7, Stretch = Stretch.None
        };
        panel.Children.Add(new Grid { Children = { seek, ticks } });
        void Draw()
        {
            if (mp != player || mp.Length <= 0 || seek.ActualWidth < 8) return;
            long length = mp.Length;
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                foreach (long ms in times)
                {
                    double x = 4 + (seek.ActualWidth - 8) * Math.Min(1, (double)ms / length);
                    g.BeginFigure(new Point(x, 0), false, false);
                    g.LineTo(new Point(x, 7), true, false);
                }
            }
            geometry.Freeze();
            ticks.Data = geometry;
        }
        seek.SizeChanged += (_, _) => Draw();
        var timer = playback!;
        void Ready(object? sender, EventArgs e)
        {
            if (mp != player || mp.Length <= 0) return;
            timer.Tick -= Ready;
            Draw();
        }
        timer.Tick += Ready;
    }

    void AddMarkerPicker(StackPanel panel, MediaPlayer mp, long[] times, Action<long, bool> jump)
    {
        var pick = new ComboBox
        {
            Width = 205, FontFamily = new FontFamily("Consolas"),
            ItemsSource = times.Select((ms, i) => $"{i+1:00}    {TimeLabel(ms)}.{ms%1000:000}").ToArray(),
            IsEnabled = false
        };
        var label = Local("Marcadores", "Markers");
        System.Windows.Automation.AutomationProperties.SetName(pick, label);
        var placeholder = T($"{label}  ·  {times.Length}", 13, accent, true);
        placeholder.IsHitTestVisible = false;
        placeholder.Margin = new(11, 0, 25, 0);
        var box = new Grid { Children = { pick, placeholder } };
        // Keep the transport on a single row, even when the editor is open.
        panel.Children.Add(box);
        var timer = playback!;
        void Ready(object? sender, EventArgs e)
        {
            if (mp != player || mp.Length <= 0) return;
            timer.Tick -= Ready;
            pick.IsEnabled = true;
        }
        timer.Tick += Ready;
        pick.SelectionChanged += (_, _) =>
        {
            if (pick.SelectedIndex < 0 || mp != player) return;
            long ms = times[pick.SelectedIndex];
            pick.SelectedIndex = -1;
            jump(ms, false);
            System.Windows.Input.Keyboard.ClearFocus();
        };
    }
}
