using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace NexoClips;

public partial class MainWindow
{
    (FrameworkElement control, Action reset, Action<int> focus) BuildSpeedEditor(List<SpeedSection> sections, Func<long> length, Func<long> playhead, Action changed)
    {
        var fields = new StackPanel { Margin = new(0, 5, 0, 0) };
        fields.Children.Add(T(Local("Los tramos sin marcar se reproducen a velocidad normal.", "Unmarked portions play at normal speed."), 12, dim));
        var list = new ComboBox { MinWidth = 200, Margin = new(0, 5, 0, 4) };
        AutomationProperties.SetName(list, Local("Secciones de velocidad", "Speed sections"));
        fields.Children.Add(list);
        string Format(long ms) => (ms / 1000d).ToString("0.###", CultureInfo.CurrentCulture);
        TextBox TimeBox(string name)
        {
            var box = new TextBox { Width = 64, Padding = new(4), Background = ColorOf("#303235"), Foreground = ColorOf("White"), BorderBrush = ColorOf("#383A3C") };
            AutomationProperties.SetName(box, name);
            return box;
        }
        var from = TimeBox(Local("Inicio en segundos", "Start in seconds"));
        var to = TimeBox(Local("Fin en segundos", "End in seconds"));
        string[] speeds = [Local("Lenta ×0.5", "Slow ×0.5"), Local("Normal ×1", "Normal ×1"), Local("Rápida ×2", "Fast ×2")];
        int[] percentages = [50, 100, 200];
        var rate = Choice(speeds, speeds[1], _ => { }, 108, false);
        AutomationProperties.SetName(rate, Local("Velocidad", "Speed"));
        var delete = Btn(Local("Eliminar", "Delete"), () =>
        {
            if (list.SelectedIndex <= 0) return;
            sections.RemoveAt(list.SelectedIndex - 1);
            Rebuild(0);
            changed();
        });
        void Rebuild(int index)
        {
            list.ItemsSource = new[] { Local("Nueva sección", "New section") }
                .Concat(sections.Select(s => $"{Format(s.Start)} – {Format(s.End)} s · {speeds[Array.IndexOf(percentages, s.Percent)]}")).ToArray();
            list.SelectedIndex = index;
        }
        list.SelectionChanged += (_, _) =>
        {
            int index = list.SelectedIndex - 1;
            delete.IsEnabled = index >= 0;
            if (index < 0)
            {
                from.Text = Format(playhead());
                to.Text = Format(Math.Min(length(), playhead() + 1000));
                rate.SelectedIndex = 1;
                return;
            }
            var section = sections[index];
            from.Text = Format(section.Start);
            to.Text = Format(section.End);
            rate.SelectedIndex = Array.IndexOf(percentages, section.Percent);
        };
        bool Read(TextBox box, out long value)
        {
            value = 0;
            if (!double.TryParse(box.Text, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out double seconds) &&
                !double.TryParse(box.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out seconds)) return false;
            if (!double.IsFinite(seconds) || seconds < 0 || seconds * 1000 > length() + 1) return false;
            value = Math.Min(length(), (long)Math.Round(seconds * 1000));
            return true;
        }
        var apply = Btn(Local("Aplicar sección", "Apply section"), () =>
        {
            int index = list.SelectedIndex - 1;
            if (!Read(from, out long start) || !Read(to, out long end) || end - start < 100)
            {
                Tell(Local("Usa tiempos en segundos y selecciona al menos 0,1 s.", "Use times in seconds and select at least 0.1 s."));
                return;
            }
            if (sections.Where((_, i) => i != index).Any(s => s.Start < end && start < s.End))
            {
                Tell(Local("Elige un tramo que no se superponga.", "Choose a portion that does not overlap."));
                return;
            }
            var next = new SpeedSection(start, end, percentages[rate.SelectedIndex]);
            if (index >= 0) sections.RemoveAt(index);
            sections.Add(next);
            sections.Sort((a, b) => a.Start.CompareTo(b.Start));
            Rebuild(sections.IndexOf(next) + 1);
            changed();
        }, true);
        var buttons = new WrapPanel();
        foreach (var group in new[]
        {
            Line(T(Local("Inicio (s)", "Start (s)"), 12, dim), from, Btn(Local("Cursor", "Playhead"), () => from.Text = Format(playhead()))),
            Line(T(Local("Fin (s)", "End (s)"), 12, dim), to, Btn(Local("Cursor", "Playhead"), () => to.Text = Format(playhead()))),
            Line(rate, apply, delete)
        })
        {
            group.Margin = new(0, 0, 6, 4);
            buttons.Children.Add(group);
        }
        fields.Children.Add(buttons);
        Rebuild(0);
        var editor = new Expander
        {
            Header = Local("Secciones de velocidad", "Speed sections"),
            Foreground = Foreground, Margin = new(0, 6, 0, 2), Content = fields
        };
        editor.Expanded += (_, _) => { if (list.SelectedIndex == 0) Rebuild(0); };
        return (editor, () => { sections.Clear(); Rebuild(0); changed(); },
            index => { editor.IsExpanded = true; list.SelectedIndex = index + 1; });
    }
}
