using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NexoClips;

public partial class MainWindow
{
    string? revealMedia;

    void RenameFromLibrary(FileInfo file)
    {
        if (UpdateBlocked) return;
        searchTimer.Stop();
        string title = Local("Cambiar nombre", "Rename");
        var dialog = new Window
        {
            Owner = this, Title = title, ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Width = 480,
            SizeToContent = SizeToContent.Height, Background = ColorOf("#202123"), Foreground = Brushes.White,
            FontFamily = FontFamily, FontSize = 13
        };
        var panel = new StackPanel { Margin = new(20) };
        dialog.Content = panel;
        var input = new TextBox
        {
            Text = Path.GetFileNameWithoutExtension(file.Name), Padding = new(8), MaxLength = 255,
            Background = ColorOf("#151617"), Foreground = Brushes.White, BorderBrush = ColorOf(accent),
            CaretBrush = Brushes.White, VerticalContentAlignment = VerticalAlignment.Center
        };
        System.Windows.Automation.AutomationProperties.SetName(input, title);
        panel.Children.Add(T(Local("Nombre del archivo", "File name"), 13, "White", true));
        var row = Pair(input, Mono("  " + file.Extension, 14, dim));
        row.Margin = new(0, 8, 0, 6);
        panel.Children.Add(row);
        var warning = T("", 12, accent);
        warning.MinHeight = 20;
        panel.Children.Add(warning);
        var cancel = Btn(Local("Cancelar", "Cancel"), dialog.Close);
        cancel.IsCancel = true;
        string? result = null;
        var confirm = Btn(Local("Guardar", "Save"), () =>
        {
            if (UpdateBlocked) { dialog.Close(); return; }
            if (string.Equals(editingPath, file.FullName, StringComparison.OrdinalIgnoreCase) ||
                uploading.Contains(file.FullName, StringComparer.OrdinalIgnoreCase))
            {
                warning.Text = Local("Espera a que termine la exportación o el envío.", "Wait for export or upload to finish.");
                return;
            }
            try
            {
                result = RenameMedia(file, input.Text);
                dialog.DialogResult = true;
            }
            catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
            {
                warning.Text = e.Message;
                input.Focus();
            }
        }, true);
        cancel.Style = confirm.Style = (Style)FindResource(typeof(Button));
        confirm.IsDefault = true;
        input.TextChanged += (_, _) =>
        {
            warning.Text = "";
            confirm.IsEnabled = !string.IsNullOrWhiteSpace(input.Text);
        };
        var actions = Line(cancel, confirm);
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        actions.Margin = new(0, 6, -10, 0);
        panel.Children.Add(actions);
        dialog.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        if (dialog.ShowDialog() != true || result == null || result == file.FullName) return;
        try { library.Forget(file); }
        catch (Exception e) { Log.Write("Thumbnail cache", e); }
        if (!Path.GetFileName(result).Contains(searchText.Trim(), StringComparison.OrdinalIgnoreCase))
            searchText = "";
        revealMedia = result;
        ShowPage(4);
        Tell(Local("Nombre cambiado · ", "Renamed · ") + Path.GetFileName(result));
    }
}
