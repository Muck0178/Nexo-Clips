using System.Net.Http;
using System.Text.Json;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace NexoClips;

public partial class MainWindow
{
    CancellationTokenSource transfers = new();
    int pending;
    string delivery = "";
    void Saved(string path, MediaKind kind)
    {
        if (cfg.LimitGB > 0)
            _ = SafeRun("Espacio", () => CheckLimit(path));
        Tell(Strings.Texto94 + Path.GetFileName(path));
        if (cfg.Webhook != "" && (kind switch
        {
            MediaKind.Movie => cfg.SendMovies,
            MediaKind.Photo => cfg.SendPhotos,
            _ => cfg.SendClips
        }))
            Upload(path);
        if ((page == 4 || page == 0) && player == null)
        {
            filter = "Todos";
            ShowPage(page);
        }
    }
    void Upload(string path) => _ = SafeRun("Upload", () => UploadAsync(path));
    async Task UploadAsync(string path)
    {
        var token = transfers.Token;
        pending++;
        Update();
        try
        {
            delivery = await DeliveryService.Send(cfg.Webhook, path, cfg.DeliveryMB, cfg.Fluid, cfg.ApplyAvatar, token);
        }
        catch (OperationCanceledException) { delivery = token.IsCancellationRequested ? "Envío cancelado" : "Tiempo agotado en Discord"; }
        catch (InvalidDataException e) { delivery = e.Message; }
        catch { delivery = "No se pudo enviar a Discord"; }
        finally { pending--; Update(); }
        if (!token.IsCancellationRequested)
        {
            Tell(delivery + "   /   " + Path.GetFileName(path));
            if (!delivery.StartsWith("Enviado"))
                Popup(Alert.Failure, delivery + " · Archivo local conservado");
        }
    }
    void CancelUploads()
    {
        transfers.Cancel();
        transfers.Dispose();
        transfers = new();
    }
    void DiscordPanel()
    {
        var c = Card();
        c.Children.Add(T(Strings.Texto95, 17, "White", true));
        c.Children.Add(T(Strings.Texto96, 13, dim));
        c.Children.Add(T(Strings.Texto97, 13, dim));
        var secret = new PasswordBox { Width = 355, Background = ColorOf("#151617"), Foreground = Brushes.White, BorderBrush = ColorOf("#545556"), Padding = new(8), MaxLength = 512 };
        Row(c, cfg.Webhook == "" ? "URL del webhook" : "Reemplazar webhook", secret, "Clave cifrada para este usuario de Windows.");
        Row(c, cfg.Webhook == "" ? "Sin configurar" : "Webhook guardado", Line(Btn(Strings.Texto98, () =>
        {
            var sealedUrl = DeliveryService.Seal(secret.Password);
            CancelUploads();
            cfg.Webhook = sealedUrl;
            cfg.SendClips = cfg.SendPhotos = cfg.SendMovies = false;
            delivery = "";
            secret.Clear();
            Commit(true);
        }, true), Btn(Strings.Texto42, () =>
        {
            CancelUploads();
            cfg.Webhook = "";
            cfg.SendClips = cfg.SendPhotos = cfg.SendMovies = false;
            delivery = "";
            Commit(true);
        })));
        var options = Card();
        options.IsEnabled = cfg.Webhook != "";
        options.Children.Add(T(Strings.Texto99, 16, "White", true));
        void Switch(bool on)
        {
            if (!on)
                CancelUploads();
            Commit();
        }
        Row(options, Strings.Texto100, Flag(cfg.ApplyAvatar, x => { cfg.ApplyAvatar = x; Commit(); }));
        Row(options, Strings.Texto101, Choice(new[] { "Resolución", "Fluidez" }, cfg.Fluid ? "Fluidez" : "Resolución", x => { cfg.Fluid = x == "Fluidez"; Commit(); }));
        Row(options, Strings.Texto102, Choice(new[] { "Original", "9 MB", "19 MB", "24 MB", "49 MB", "99 MB" }, cfg.DeliveryMB == 0 ? "Original" : cfg.DeliveryMB + " MB", v => { cfg.DeliveryMB = v == "Original" ? 0 : int.Parse(v.Split(' ')[0]); Commit(); }), "Si se supera el tamaño, se comprime una copia temporal. Usa CPU.");
        Row(options, Strings.Texto103, Flag(cfg.SendClips, v => { cfg.SendClips = v; Switch(v); }), "Al guardar el historial de repetición.");
        Row(options, Strings.Texto104, Flag(cfg.SendMovies, v => { cfg.SendMovies = v; Switch(v); }), "Al detener la grabación manual.");
        Row(options, Strings.Texto105, Flag(cfg.SendPhotos, v => { cfg.SendPhotos = v; Switch(v); }), "Se publica la región seleccionada del escritorio.");
        options.Children.Add(T(Strings.Texto106, 12, dim));
        if (pending > 0)
            Row(options, Strings.Texto107, Btn(Strings.Texto108, CancelUploads));
    }
}
