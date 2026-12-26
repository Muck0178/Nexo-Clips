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
    readonly List<string> uploading = new();
    int pending;
    string delivery = "";
    DiscordPresence? presence;

    void UpdatePresence()
    {
#if !QA
        bool replay = rec != null && capture.State == CaptureState.Active;
        bool recording = movie != null;
        var state = !cfg.DiscordRichPresence ? PresenceState.None : (replay, recording) switch
        {
            (true, true) => PresenceState.ReplayAndRecording,
            (true, false) => PresenceState.Replay,
            (false, true) => PresenceState.Recording,
            _ => PresenceState.None
        };
        if (state != PresenceState.None) presence ??= new();
        presence?.Set(state);
#endif
    }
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
        RefreshMedia();
    }
    void Upload(string path) => _ = SafeRun("Upload", () => UploadAsync(path));
    async Task UploadAsync(string path)
    {
        var token = transfers.Token;
        uploading.Add(path);
        pending++;
        Update();
        try
        {
            delivery = await DeliveryService.Send(cfg.Webhook, path, cfg.DeliveryMB, cfg.Fluid, token);
        }
        catch (OperationCanceledException) { delivery = token.IsCancellationRequested ? Local("Envío cancelado", "Upload canceled") : Local("Tiempo agotado en Discord", "Discord timed out"); }
        catch (InvalidDataException e) { delivery = e.Message; }
        catch { delivery = Local("No se pudo enviar a Discord", "Could not send to Discord"); }
        finally { uploading.Remove(path); pending--; Update(); }
        if (!token.IsCancellationRequested)
        {
            Tell(delivery + "   /   " + Path.GetFileName(path));
            if (!delivery.StartsWith(Local("Enviado", "Sent")))
                Popup(Alert.Failure, delivery + Local(" · Archivo local conservado", " · Local file kept"));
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
        var presenceCard = Card();
        presenceCard.Children.Add(T(Local("Presencia enriquecida", "Rich Presence"), 17, "White", true));
        Row(presenceCard, Local("Mostrar actividad", "Show activity"),
            Flag(cfg.DiscordRichPresence, enabled => { cfg.DiscordRichPresence = enabled; UpdatePresence(); Commit(); }),
            Local("Discord muestra solo si los clips o la grabación están activos. No se comparten juegos, nombres de archivos ni capturas.",
                "Discord shows only whether replay or recording is active. Games, file names and captures are kept private."));
        var c = Card();
        c.Children.Add(T(Strings.Texto95, 17, "White", true));
        c.Children.Add(T(Strings.Texto96, 13, dim));
        c.Children.Add(T(Strings.Texto97, 13, dim));
        var secret = new PasswordBox { Width = 355, Background = ColorOf("#151617"), Foreground = Brushes.White, BorderBrush = ColorOf("#545556"), Padding = new(8), MaxLength = 512 };
        Row(c, cfg.Webhook == "" ? Local("URL del webhook", "Webhook URL") : Local("Reemplazar webhook", "Replace webhook"), secret, Local("Clave cifrada para este usuario de Windows.", "Key encrypted for this Windows user."));
        Row(c, cfg.Webhook == "" ? Local("Sin configurar", "Not configured") : Local("Webhook guardado", "Webhook saved"), Line(Btn(Strings.Texto98, () =>
        {
            var sealedUrl = DeliveryService.Seal(secret.Password);
            CancelUploads();
            cfg.WebhookConfigured=true;
            cfg.Webhook = sealedUrl;
            cfg.SendClips = cfg.SendPhotos = cfg.SendMovies = false;
            delivery = "";
            secret.Clear();
            Commit(true);
        }, true), Btn(Strings.Texto42, () =>
        {
            CancelUploads();
            cfg.WebhookConfigured=false;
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
        Row(options, Strings.Texto101, Choice(new[] { "Resolución", "Fluidez" }, cfg.Fluid ? "Fluidez" : "Resolución", x => { cfg.Fluid = x == "Fluidez"; Commit(); }));
        Row(options, Strings.Texto102, Choice(new[] { "Original", "9 MB", "19 MB", "24 MB", "49 MB", "99 MB" }, cfg.DeliveryMB == 0 ? "Original" : cfg.DeliveryMB + " MB", v => { cfg.DeliveryMB = v == "Original" ? 0 : int.Parse(v.Split(' ')[0]); Commit(); }), Local("Si se supera el tamaño, se comprime una copia temporal. Usa CPU.", "Larger files are compressed into a temporary copy using the CPU."));
        Row(options, Strings.Texto103, Flag(cfg.SendClips, v => { cfg.SendClips = v; Switch(v); }), Local("Al guardar el historial de repetición.", "When you save a replay."));
        Row(options, Strings.Texto104, Flag(cfg.SendMovies, v => { cfg.SendMovies = v; Switch(v); }), Local("Al detener la grabación manual.", "When you stop a manual recording."));
        Row(options, Strings.Texto105, Flag(cfg.SendPhotos, v => { cfg.SendPhotos = v; Switch(v); }), Local("Se publica la región seleccionada del escritorio.", "Shares the selected region of your desktop."));
        options.Children.Add(T(Strings.Texto106, 12, dim));
        if (pending > 0)
            Row(options, Strings.Texto107, Btn(Strings.Texto108, CancelUploads));
    }
}
