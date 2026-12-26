using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexoClips;

public partial class MainWindow
{
    readonly Dictionary<int, (Button button, TextBlock icon, TextBlock label, Border indicator)> navigation = new();

    void SelectNavigation(int pageIndex)
    {
        if (navigation.Count == 0)
        {
            string[] symbols = ["\uE7F4", "\uE714", "\uE8D6", "\uE7FC", "\uE8B7", "\uE713", "\uE8F2", "\uE7BA"];
            foreach (int item in new[] { 0, 4, 3, 1, 2, 5, 6, 7 })
            {
                var icon = Glyph(symbols[item], 16);
                var label = T("", 13, dim, true);
                label.Margin = new(11, 0, 0, 0);
                var button = Btn("", () => ShowPage(item));
                button.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, label } };
                button.Margin = new(0, 2, 0, 2);
                var indicator = new Border
                {
                    Width = 3, CornerRadius = new(2), HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Stretch, Margin = new(0, 8, 0, 8), IsHitTestVisible = false
                };
                var row = new Grid { Children = { button, indicator } };
                (item < 5 ? Nav : NavSupport).Children.Add(row);
                navigation[item] = (button, icon, label, indicator);
            }
        }
        var names = titles;
        foreach (var (item, (button, icon, label, indicator)) in navigation)
        {
            bool selected = item == pageIndex;
            label.Text = names[item];
            label.Foreground = ColorOf(selected ? "White" : dim);
            icon.Foreground = ColorOf(selected ? accent : dim);
            button.Background = selected ? ColorOf("#634718") : Brushes.Transparent;
            indicator.Background = selected ? ColorOf(accent) : Brushes.Transparent;
            AutomationProperties.SetName(button, names[item]);
            AutomationProperties.SetItemStatus(button, selected ? Local("Página actual", "Current page") : "");
            button.ToolTip = names[item];
        }
        ResizeNavigation(Workspace.ActualWidth > 0 ? Workspace.ActualWidth : Width);
    }

    void ResizeNavigation(double width)
    {
        bool rail = cfg.Compact || width < 1120;
        Sidebar.Width = rail ? 64 : 172;
        SidebarBrand.Visibility = rail ? Visibility.Collapsed : Visibility.Visible;
        foreach (var (button, _, label, _) in navigation.Values)
        {
            label.Visibility = SidebarBrand.Visibility;
            button.HorizontalContentAlignment = rail ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            button.Padding = new(rail ? 6 : 12, cfg.Compact ? 7 : 10, rail ? 6 : 10, cfg.Compact ? 7 : 10);
        }
    }
}
