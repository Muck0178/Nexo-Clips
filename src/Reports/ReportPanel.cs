using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexoClips;

public partial class MainWindow
{
    string reportUser = "", reportMessage = "", reportSteps = "", reportStatus = "";
    byte[]? reportPhoto;
    int reportArea;
    bool sendingReport;
    long reportCooldown;
    Action? refreshReport;

    void ReportPanel()
    {
        string[] areas = [Local("General", "General"), Local("Clips y atajos", "Clips and shortcuts"),
            Local("Grabación", "Recording"), "HUD", "Audio", Local("Biblioteca", "Library"),
            Local("Editor de video", "Video editor"), "Discord", Local("Actualizaciones", "Updates")];
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(310) });
        Body.Children.Add(grid);
        StackPanel Column(int index)
        {
            var content = new StackPanel();
            var panel = PanelBox(content);
            panel.VerticalAlignment = VerticalAlignment.Top;
            panel.Margin = new(index == 1 ? 14 : 0, 0, 0, 0);
            Grid.SetColumn(panel, index);
            grid.Children.Add(panel);
            return content;
        }
        var form = Column(0);
        var side = Column(1);
        var area = Choice(areas, areas[reportArea], _ => { }, 218, false);
        area.IsEnabled = !sendingReport;
        form.Children.Add(Pair(T(Local("¿Dónde ocurrió?", "Where did it happen?"), 14, "White", true), area));

        TextBox Field(StackPanel parent, string label, string draft, int limit, int height, string hint)
        {
            var title = T(label, 13, "White", true);
            title.Margin = new(0, 14, 0, 5);
            parent.Children.Add(title);
            var field = new TextBox
            {
                Text = draft, MaxLength = limit, AcceptsReturn = height > 40, Height = height,
                TextWrapping = height > 40 ? TextWrapping.Wrap : TextWrapping.NoWrap,
                VerticalScrollBarVisibility = height > 40 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
                Background = ColorOf("#151617"), Foreground = Brushes.White, CaretBrush = Brushes.White,
                Padding = new(9, 7, 9, 7), BorderBrush = ColorOf("#545556"), IsReadOnly = sendingReport
            };
            var prompt = T(hint, 13, "#A5A8AC");
            prompt.VerticalAlignment = VerticalAlignment.Top;
            prompt.Margin = new(12, 8, 12, 0);
            prompt.IsHitTestVisible = false;
            void UpdateHint() => prompt.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateHint();
            field.TextChanged += (_, _) => UpdateHint();
            field.IsKeyboardFocusedChanged += (_, _) => field.BorderBrush = ColorOf(field.IsKeyboardFocused ? accent : "#545556");
            System.Windows.Automation.AutomationProperties.SetName(field, label);
            parent.Children.Add(new Grid { Children = { field, prompt } });
            return field;
        }
        var message = Field(form, Local("¿Qué pasó?", "What went wrong?"), reportMessage, 1800, 102,
            Local("Describe qué esperabas y qué ocurrió en su lugar.", "Describe what you expected and what actually happened."));
        var steps = Field(form, Local("Pasos para reproducirlo (opcional)", "Steps to reproduce (optional)"), reportSteps, 1800, 78,
            Local("Ej. Abrí un clip, ajusté el inicio y pulsé Exportar copia.", "Example: I opened a clip, moved the start handle and clicked Export copy."));
        var count = Mono("", 12, dim);
        var send = Btn(sendingReport ? Local("Enviando…", "Sending…") : Local("Enviar reporte", "Send report"), () => { }, true);
        var status = T("", 13, accent);
        var actions = Pair(status, Line(count, send));
        actions.Margin = new(0, 15, 0, 0);
        form.Children.Add(actions);

        side.Children.Add(T(Local("Contacto", "Contact"), 16, "White", true));
        var user = Field(side, Local("Usuario de Discord (opcional)", "Discord username (optional)"), reportUser, 64, 36,
            Local("Para que podamos responderte", "Only if you want a reply"));
        var photo = new Image { Width = 82, Height = 46, Stretch = Stretch.Uniform, Margin = new(8, 0, 0, 0) };
        var attach = Btn("", () => { });
        attach.IsEnabled = !sendingReport;
        void ShowPhoto()
        {
            attach.Content = reportPhoto == null ? Local("Adjuntar foto", "Attach photo") : Local("Quitar foto", "Remove photo");
            photo.Source = reportPhoto == null ? null : ReportPhoto.Preview(reportPhoto);
            photo.Visibility = reportPhoto == null ? Visibility.Collapsed : Visibility.Visible;
        }
        ShowPhoto();
        attach.Click += (_, _) =>
        {
            if (sendingReport) return;
            if (reportPhoto != null) reportPhoto = null;
            else
            {
                var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "PNG / JPEG|*.png;*.jpg;*.jpeg" };
                if (dialog.ShowDialog(this) != true) return;
                try { reportPhoto = ReportPhoto.Encode(dialog.FileName); }
                catch { Tell(Local("Usa un PNG o JPG válido de hasta 15 MB.", "Choose a valid PNG or JPEG up to 15 MB.")); return; }
            }
            ShowPhoto();
            EditDraft();
        };
        var attachment = Line(attach, photo);
        attachment.Margin = new(0, 12, 0, 0);
        side.Children.Add(attachment);
        side.Children.Add(new Border { Height = 1, Background = ColorOf("#414345"), Margin = new(0, 17, 0, 15) });
        side.Children.Add(Pair(T(Local("Datos enviados", "Report details"), 14, "White", true), Mono($"v{Updates.Current}", 13, accent)));
        var note = T(Local("El equipo de Nexo Clips recibirá estos campos y la versión de la app en Discord. Solo se adjunta la imagen que elijas.",
            "The Nexo Clips team will receive these fields and the app version in Discord. Only the image you select is attached."), 13, dim);
        note.Margin = new(0, 9, 0, 10);
        side.Children.Add(note);
        side.Children.Add(T(Local("No incluyas contraseñas ni datos privados.", "Leave out passwords and private information."), 13, dim));
        string BodyText() => BugReports.Compose(areas[reportArea], reportMessage, reportSteps, Local("Pasos", "Steps"));
        void Refresh()
        {
            string body = BodyText();
            int wait = (int)Math.Max(0, (reportCooldown - Environment.TickCount64 + 999) / 1000);
            count.Text = $"{body.Length} / 1800";
            count.Foreground = ColorOf(body.Length > 1800 ? accent : dim);
            bool privateUrl = BugReports.HasWebhook(body) || BugReports.HasWebhook(reportUser);
            status.Text = !BugReports.Configured ? Local("Envío no configurado en esta compilación.", "Reporting is not configured in this build.")
                : privateUrl ? Local("Quita el webhook antes de enviar.", "Remove the webhook before sending.")
                : body.Length > 1800 ? Local("Acorta el reporte.", "Shorten the report.")
                : reportStatus;
            if (!sendingReport) send.Content = wait > 0 ? Local($"Espera {wait} s", $"Wait {wait} s") : Local("Enviar reporte", "Send report");
            send.IsEnabled = !sendingReport && wait == 0 && body.Length is > 0 and <= 1800 &&
                !string.IsNullOrWhiteSpace(reportMessage) && !privateUrl && BugReports.Configured;
        }
        void EditDraft()
        {
            reportStatus = "";
            Refresh();
        }
        user.TextChanged += (_, _) => { reportUser = user.Text; EditDraft(); };
        message.TextChanged += (_, _) => { reportMessage = message.Text; EditDraft(); };
        steps.TextChanged += (_, _) => { reportSteps = steps.Text; EditDraft(); };
        area.SelectionChanged += (_, _) => { if (area.SelectedIndex >= 0) { reportArea = area.SelectedIndex; EditDraft(); } };
        send.Click += async (_, _) =>
        {
            if (sendingReport || UpdateBlocked || !send.IsEnabled || Environment.TickCount64 < reportCooldown) return;
            sendingReport = true;
            reportStatus = "";
            send.Content = Local("Enviando…", "Sending…");
            user.IsReadOnly = message.IsReadOnly = steps.IsReadOnly = true;
            attach.IsEnabled = area.IsEnabled = false;
            Refresh();
            try
            {
                await BugReports.Send(reportUser.Trim(), BodyText(), updates.Token, reportPhoto);
                reportPhoto = null;
                reportUser = reportMessage = reportSteps = "";
                reportArea = 0;
                reportCooldown = Environment.TickCount64 + 30000;
                reportStatus = Local("Reporte enviado. Gracias.", "Report sent. Thank you.");
            }
            catch (System.Net.Http.HttpRequestException e) when (e.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                reportCooldown = Environment.TickCount64 + 30000;
                reportStatus = Local("Demasiados envíos. Tu borrador sigue aquí.", "Too many reports. Your draft is safe.");
            }
            catch (Exception)
            {
                reportStatus = Local("No se pudo enviar. Conservamos el borrador para que puedas reintentarlo.",
                    "Could not send. Your draft is still here so you can retry.");
            }
            finally
            {
                sendingReport = false;
                if (!updates.IsCancellationRequested)
                {
                    Tell(reportStatus);
                    if (page == 7) ShowPage(7);
                }
            }
        };
        if (reportCooldown > Environment.TickCount64) refreshReport = Refresh;
        Refresh();
    }
}
