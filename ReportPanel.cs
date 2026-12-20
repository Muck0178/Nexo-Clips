using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexoClips;

public partial class MainWindow
{
    string reportUser = "", reportMessage = "", reportStatus = "";
    bool sendingReport;
    long reportCooldown;

    void ReportPanel()
    {
        var card = Card();
        card.Children.Add(T(Local("Reportar bug", "Report a bug"), 16, "White", true));
        var info = T(Local("El equipo de Nexo Clips recibirá este mensaje en Discord junto con la versión de la app. No incluyas contraseñas, webhooks ni datos privados.",
            "The Nexo Clips team will receive your message and app version in Discord. Keep passwords, webhooks and private information out of your report."), 13, dim);
        info.Margin = new(0, 4, 0, 10);
        card.Children.Add(info);
        TextBox Field(string title, string draft, int limit, bool multiline)
        {
            var label = T(title, 13, "White", true);
            label.Margin = new(0, 4, 0, 5);
            card.Children.Add(label);
            var field = new TextBox
            {
                Text = draft, MaxLength = limit, AcceptsReturn = multiline,
                TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Background = ColorOf("#151617"), Foreground = Brushes.White, CaretBrush = Brushes.White,
                Padding = new(8), BorderBrush = ColorOf("#545556"), IsReadOnly = sendingReport,
                Height = multiline ? 124 : 36, VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
                Margin = new(0, 0, 0, 8)
            };
            field.IsKeyboardFocusedChanged += (_, _) => field.BorderBrush = ColorOf(field.IsKeyboardFocused ? accent : "#545556");
            System.Windows.Automation.AutomationProperties.SetName(field, title);
            card.Children.Add(field);
            return field;
        }
        var user = Field(Local("Usuario de Discord (opcional)", "Discord username (optional)"), reportUser, 64, false);
        var message = Field(Local("¿Qué pasó y cómo podemos reproducirlo?", "What happened and how can we reproduce it?"), reportMessage, 1800, true);
        var count = Mono("", 12, dim);
        var status = T(reportStatus, 13, accent);
        var send = Btn(sendingReport ? Local("Enviando…", "Sending…") : Local("Enviar reporte", "Send report"), () => { }, true);
        void Refresh()
        {
            count.Text = $"{message.Text.Length} / 1800";
            send.IsEnabled = !sendingReport && !string.IsNullOrWhiteSpace(message.Text) && BugReports.Configured;
        }
        user.TextChanged += (_, _) => reportUser = user.Text;
        message.TextChanged += (_, _) =>
        {
            reportMessage = message.Text;
            if (BugReports.Configured) status.Text = reportStatus = "";
            Refresh();
        };
        send.Click += async (_, _) =>
        {
            if (sendingReport || UpdateBlocked || !send.IsEnabled) return;
            if (Environment.TickCount64 < reportCooldown)
            {
                status.Text = Local("Espera unos segundos antes de enviar otro reporte.", "Wait a few seconds before sending another report.");
                return;
            }
            sendingReport = true;
            reportStatus = "";
            send.Content = status.Text = Local("Enviando…", "Sending…");
            user.IsReadOnly = message.IsReadOnly = true;
            Refresh();
            try
            {
                await BugReports.Send(reportUser.Trim(), reportMessage.Trim(), updates.Token);
                reportUser = reportMessage = "";
                reportCooldown = Environment.TickCount64 + 30000;
                reportStatus = Local("Reporte enviado. Gracias.", "Report sent. Thank you.");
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
                    if (page == 5 && settingsTab == 5) ShowPage(5);
                }
            }
        };
        if (!BugReports.Configured)
            status.Text = Local("Envío no configurado en esta compilación.", "Reporting is not configured in this build.");
        Refresh();
        card.Children.Add(Pair(status, Line(count, send)));
    }
}
