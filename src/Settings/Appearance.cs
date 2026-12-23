using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexoClips;

internal static class Appearance
{
    internal static readonly Dictionary<string, string> Accents = new()
    {
        ["Amber"] = "#F3B449", ["Coral"] = "#FF886F", ["Mint"] = "#62D5AC",
        ["Sky"] = "#80B9FF", ["Rose"] = "#F497BF", ["Silver"] = "#DFE3E7"
    };
    internal static readonly string[] Themes = ["Graphite", "OLED", "Slate"];
    internal static string Accent(Config cfg) => Accents.GetValueOrDefault(cfg.Accent ?? "", "#F3B449");
    internal static string Theme(Config cfg) => Themes.Contains(cfg.Theme) ? cfg.Theme : "Graphite";
    internal static Color Tint(string hex)
    {
        var c = (Color)ColorConverter.ConvertFromString(hex);
        return Color.FromRgb((byte)(16 + c.R * .24), (byte)(17 + c.G * .24), (byte)(18 + c.B * .24));
    }
}

public partial class MainWindow
{
    static readonly Dictionary<string, string> themeColors = new();
    void ApplyAppearance()
    {
        var ink = Appearance.Accent(cfg);
        var tint = Appearance.Tint(ink).ToString();
        var theme = Appearance.Theme(cfg);
        themeColors.Clear();
        palette.Clear();
        void Map(string key, string normal, string oled, string slate, params string[] aliases)
        {
            string value = theme switch { "OLED" => oled, "Slate" => slate, _ => normal };
            themeColors[normal] = value;
            foreach (string alias in aliases) themeColors[alias] = value;
            Resources[key] = ColorOf(normal);
        }
        Map("CanvasBrush", "#151617", "#000000", "#17202A", "#171819", "#151719", "#1B1C1E");
        Map("PanelBrush", "#202123", "#0F1011", "#222E3B", "#1E2022", "#232527", "#252729", "#262729");
        Map("ControlBrush", "#303235", "#242526", "#344457", "#2C2D30");
        Map("LineBrush", "#383A3C", "#343638", "#445466", "#383A3D", "#393B3D", "#3B3C3E");
        themeColors[accent] = ink;
        Resources["AccentBrush"] = ColorOf(accent);
        themeColors["#634718"] = themeColors["#503C1B"] = themeColors["#63502D"] = tint;
        Resources["ButtonInset"] = cfg.Compact ? new Thickness(10, 5, 10, 5) : new Thickness(13, 8, 13, 8);
        Resources["HeaderHeight"] = cfg.Compact ? 46d : 57d;
        Resources["TransportInset"] = new Thickness(20, cfg.Compact ? 7 : 15, 20, cfg.Compact ? 7 : 15);
        hud?.Close();
        hud = null;
    }
    void ChangeAppearance()
    {
        ApplyAppearance();
        BuildTransport();
        Commit(true);
    }
    void AppearanceSettings()
    {
        var panel = Card();
        var names = new[] { Local("Grafito", "Graphite"), "OLED", Local("Pizarra", "Slate") };
        var choices = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < names.Length; i++)
        {
            var key = Appearance.Themes[i];
            var b = Btn(names[i], () => { cfg.Theme = key; ChangeAppearance(); }, key == Appearance.Theme(cfg));
            b.Margin = new(6, 0, 0, 0);
            choices.Children.Add(b);
        }
        Row(panel, Local("Tema", "Theme"), choices);
        var colors = new StackPanel { Orientation = Orientation.Horizontal };
        string[] labels = Spanish ? ["Ámbar", "Coral", "Menta", "Cielo", "Rosa", "Plata"] : Appearance.Accents.Keys.ToArray();
        int index = 0;
        foreach (var (name, hex) in Appearance.Accents)
        {
            var button = Btn("", () => { cfg.Accent = name; ChangeAppearance(); });
            button.Content = Glyph(hex == Appearance.Accent(cfg) ? "\uE73E" : "", 15, "#161719");
            button.Background = (Brush)new BrushConverter().ConvertFromString(hex)!;
            button.Width = 41;
            button.Height = 31;
            button.Padding = new(0);
            button.Margin = new(6, 0, 0, 0);
            button.ToolTip = labels[index++];
            System.Windows.Automation.AutomationProperties.SetName(button, (string)button.ToolTip);
            colors.Children.Add(button);
        }
        Row(panel, Local("Color de acento", "Accent color"), colors, Local("Controles, HUD y avisos", "Controls, HUD and notifications"));
        Row(panel, Local("Interfaz compacta", "Compact layout"), Flag(cfg.Compact, value => { cfg.Compact = value; ChangeAppearance(); }));
        Row(panel, Local("Vista previa al pasar el cursor", "Hover previews"), Flag(cfg.HoverPreview, value => { cfg.HoverPreview = value; Commit(); }),
            Local("Reproduce hasta seis segundos sin audio en la biblioteca.", "Play up to six seconds silently in the library."));
        Row(panel, Local("Diseño original", "Original layout"), Btn(Local("Restablecer diseño", "Reset appearance"), () =>
        {
            cfg.Theme = "Graphite";
            cfg.Accent = "Amber";
            cfg.Compact = false;
            ChangeAppearance();
        }));
    }
}
