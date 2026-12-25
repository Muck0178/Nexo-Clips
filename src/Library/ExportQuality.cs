using System.Windows;
using System.Windows.Controls;

namespace NexoClips;

public partial class MainWindow
{
    internal enum ExportQuality { Original = -1, High = 0, Qhd = 1440, Uhd = 2160 }
#if QA
    Func<bool, ExportQuality?>? qualityForTest;
#endif

    ExportQuality? AskExportQuality(bool canCopy, uint width, uint height)
    {
#if QA
        if (qualityForTest != null) return qualityForTest(canCopy);
#endif
        ExportQuality? selection = null;
        var content = new StackPanel { Margin = new(20) };
        var dialog = new Window
        {
            Owner = IsVisible ? this : null, Title = Local("Calidad de exportación", "Export quality"),
            WindowStartupLocation = IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize, Width = 430, SizeToContent = SizeToContent.Height,
            ShowInTaskbar = false, Background = ColorOf("#151617"), Foreground = Foreground,
            FontFamily = FontFamily, Content = content
        };
        dialog.Resources.MergedDictionaries.Add(Resources);
        dialog.Closed += (_, _) => dialog.Resources.MergedDictionaries.Clear();
        void Quality(ExportQuality quality, string title, string detail, bool enabled = true)
        {
            var caption = new StackPanel { Children = { T(title, 14, "White", true), T(detail, 12, dim) } };
            var button = Btn("", () => { selection = quality; dialog.DialogResult = true; });
            button.Content = caption;
            button.IsEnabled = enabled;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Margin = new(0, 0, 0, 8);
            button.BorderBrush = ColorOf(quality == ExportQuality.High ? accent : "#383A3C");
            System.Windows.Automation.AutomationProperties.SetName(button, title);
            content.Children.Add(button);
        }
        Quality(ExportQuality.Original, Local("Conservar calidad original", "Keep original quality"),
            canCopy ? Local("Copia las pistas y ajusta el inicio a un fotograma clave.", "Copies the tracks and starts at a keyframe.") :
                Local("Los cambios de velocidad o volumen requieren recodificar.", "Speed or volume changes require re-encoding."), canCopy);
        Quality(ExportQuality.High, Local("Calidad alta", "High quality"),
            Local("Recodifica a la resolución de origen con un corte preciso.", "Re-encodes at the source resolution with a precise cut."));
        var upscale = Local("Reescalado. Aumenta el tamaño, sin añadir detalle.", "Upscaling increases size without adding detail.");
        bool portrait = width < height;
        uint side = portrait ? width : height;
        uint longSide = portrait ? height : width;
        if (side > 0 && side < 1440 && longSide < 2560)
            Quality(ExportQuality.Qhd, Local("Hasta 1440p", "Up to 1440p"), upscale);
        if (side > 0 && side < 2160 && longSide < 3840)
            Quality(ExportQuality.Uhd, Local("Hasta 4K", "Up to 4K"), upscale);
        var cancel = new Button { Content = Local("Cancelar", "Cancel"), IsCancel = true };
        cancel.HorizontalAlignment = HorizontalAlignment.Right;
        content.Children.Add(cancel);
        dialog.ShowDialog();
        return selection;
    }
}
