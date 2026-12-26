using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NexoClips;

public partial class MainWindow
{
    readonly CancellationTokenSource updates = new();
    CancellationTokenSource? transfer;
    TextBlock? updateLabel;
    Button? reviewUpdate, checkNow;
    Func<string> updateText = () => "";
    Updates.Release? offer;
    Version? deferred;
    bool checkingUpdates, installing, startupCheck, showChanges, startedWorkspace;
    bool IsDeferred => offer is { Required: false } && offer.Version == deferred;
    bool UpdateBlocked => startupCheck || installing || offer?.Required == true || showChanges;
    static string RequiredFile => Path.Combine(Config.Root, "required-version.txt");
    static bool Installed => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    void BeginLaunch()
    {
        startupCheck = Installed;
        showChanges = Environment.GetCommandLineArgs().Contains("--updated=" + Updates.Current);
        if (startupCheck || showChanges) DrawUpdate();
    }

    void StartUpdates()
    {
        if (!startupCheck) { DrawUpdate(); return; }
        _ = UpdateLoop(updates.Token);
    }

    async Task UpdateLoop(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await CheckNow();
                await Task.Delay(TimeSpan.FromHours(6), token);
            }
        }
        catch (OperationCanceledException) { }
    }

    void StartWorkspace()
    {
        if (!BackgroundClose || !IsLoaded || startedWorkspace || UpdateBlocked) return;
        startedWorkspace = true;
        if (Config.Warning != null) { Tell(Config.Warning); Popup(Alert.Failure, Config.Warning); }
        if (IsVisible && !cfg.StartHidden) _ = SafeRun("Player", WarmPlayer);
        Intro();
        _ = SafeRun("Startup", InspectTools);
    }

    async Task CheckNow()
    {
        if (checkingUpdates || installing || updates.IsCancellationRequested) return;
        checkingUpdates = true;
        if (checkNow != null) checkNow.IsEnabled = false;
        SetUpdateText(() => Local("Buscando actualizaciones…", "Checking for updates…"));
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(updates.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            var next = await Updates.Check(timeout.Token);
            if (updates.IsCancellationRequested || installing) return;
            try
            {
                if (next?.Required == true)
                {
                    Directory.CreateDirectory(Config.Root);
                    File.WriteAllText(RequiredFile + ".tmp", "v" + next.Version);
                    File.Move(RequiredFile + ".tmp", RequiredFile, true);
                }
                else if (File.Exists(RequiredFile)) File.Delete(RequiredFile);
            }
            catch (Exception e) { Log.Write("Update cache", e); }
            startupCheck = false;
            OfferUpdate(next);
        }
        catch (Exception e)
        {
            if (updates.IsCancellationRequested || installing) return;
            Log.Write("Update check", e);
            if (startupCheck)
            {
                try
                {
                    if (File.Exists(RequiredFile) && Updates.Newer(File.ReadAllText(RequiredFile).Trim()) is Version cached)
                        offer = new Updates.Release(cached, true);
                }
                catch (Exception readError) { Log.Write("Update cache", readError); }
            }
            startupCheck = false;
            SetUpdateText(() => Local("Sin conexión · Reintentar", "Offline · Retry"));
            DrawUpdate();
            if (offer?.Required == true)
                GateDetail.Text = Local("Hay una actualización obligatoria pendiente. Comprueba tu conexión y vuelve a intentarlo.",
                    "A required update is pending. Check your connection and try again.");
        }
        finally
        {
            checkingUpdates = false;
            if (checkNow != null) checkNow.IsEnabled = true;
        }
    }

    void SetUpdateText(Func<string> text)
    {
        updateText = text;
        if (updateLabel != null) updateLabel.Text = text();
    }

    void OfferUpdate(Updates.Release? release)
    {
        offer = release;
        if (release?.Required == true || release?.Version != deferred) deferred = null;
        SetUpdateText(release == null
            ? () => Local("Al día", "Up to date")
            : () => (release.Required ? Local("Obligatoria · v", "Required · v") : Local("Disponible · v", "Available · v")) + release.Version);
        DrawUpdate();
    }

    void GateButton(string label, Action action, bool primary = false)
    {
        var b = Btn(label, action, primary);
        b.Margin = new Thickness(8, 4, 0, 0);
        GateActions.Children.Add(b);
    }

    void DrawUpdate()
    {
        if (reviewUpdate != null) reviewUpdate.Visibility = IsDeferred ? Visibility.Visible : Visibility.Collapsed;
        bool blocked = UpdateBlocked;
        bool wasBlocked = !Workspace.IsEnabled;
        Workspace.IsEnabled = !blocked;
        Workspace.Visibility = blocked ? Visibility.Hidden : Visibility.Visible;
        UpdateGate.Visibility = blocked ? Visibility.Visible : Visibility.Collapsed;
        if (blocked && !wasBlocked)
        {
            CloseOverlay(false);
            StopHover();
            StopPreview();
            CancelKey();
            if (hwnd != 0) Unbind();
            player?.SetPause(true);
        }
        if (!blocked && wasBlocked && hwnd != 0) { Keys(); SyncPreview(); if (refreshOnRestore) RefreshMedia(); loadVisibleTiles?.Invoke(); }
        UpdateActions.Children.Clear();
        UpdateBar.Visibility = Visibility.Collapsed;
        GateActions.Children.Clear();
        GateVersion.Text = "v" + Updates.Current;
        DownloadBar.Visibility = Visibility.Collapsed;
        DownloadBar.IsIndeterminate = false;
        DownloadStats.Text = "";
        if (startupCheck)
        {
            GateTitle.Text = Local("Buscando actualizaciones…", "Checking for updates…");
            GateDetail.Text = Local("Comprobando la versión instalada.", "Checking your installed version.");
            DownloadBar.Visibility = Visibility.Visible;
            DownloadBar.IsIndeterminate = true;
            return;
        }
        if (installing)
        {
            GateVersion.Text += "   →   v" + offer?.Version;
            GateTitle.Text = Local("Descargando actualización", "Downloading update");
            GateDetail.Text = Local("Nexo se reiniciará cuando termine la instalación.", "Nexo will restart once installation is complete.");
            DownloadBar.Visibility = Visibility.Visible;
            DownloadBar.Value = 0;
            DownloadBar.IsIndeterminate = true;
            GateButton(Local("Cancelar descarga", "Cancel download"), () => transfer?.Cancel());
            return;
        }
        if (offer is { Required: true } required)
        {
            GateVersion.Text += "   →   v" + required.Version;
            GateTitle.Text = Local("Actualización obligatoria", "Required update");
            GateDetail.Text = Local("Actualiza Nexo Clips para continuar. El programa se reiniciará al terminar. Tus archivos y ajustes se conservarán.",
                "Update Nexo Clips to continue. The app will restart when finished. Your files and settings will be kept.");
            GateButton(Local("Salir", "Quit"), Quit);
            if (movie != null)
                GateButton(Local("Finalizar grabación", "Finish recording"), () => { EndMovie(); DrawUpdate(); });
            if (armed)
            {
                if (rec != null) GateButton(Strings.Texto46, Save);
                GateButton(Local("Desactivar clips", "Disable clips"), () => { if (!busy) Toggle(); DrawUpdate(); });
            }
            GateButton(Local("Actualizar y reiniciar", "Update and restart"), () => { if (offer == required) _ = InstallUpdate(); }, true);
            return;
        }
        if (showChanges)
        {
            GateTitle.Text = Local($"Versión {Updates.Current} instalada con éxito", $"Version {Updates.Current} installed successfully");
            GateDetail.Text = Local(
                "• Barra lateral adaptable, estudio reorganizado y controles de captura globales.\n• Menú en juego con fondo ajustable y avisos que muestran antes los cambios importantes.\n• Secciones de velocidad identificadas en la línea de tiempo.\n• Discord puede mostrar un estado genérico de captura. Puedes desactivarlo en la página Discord.",
                "• Adaptive sidebar, redesigned studio and capture controls available across pages.\n• In-game menu with adjustable background and quicker feedback for important changes.\n• Speed sections marked on the timeline.\n• Discord can show a generic capture status. You can switch it off on the Discord page.");
            GateButton(Local("Continuar", "Continue"), () => { showChanges = false; DrawUpdate(); }, true);
            return;
        }
        StartWorkspace();
        if (offer == null || IsDeferred) return;
        var release = offer;
        UpdateBar.Visibility = Visibility.Visible;
        UpdateMessage.Text = Local($"Nexo Clips {release.Version} disponible. Actualiza cuando quieras.",
            $"Nexo Clips {release.Version} is available. Update when you're ready.");
        UpdateActions.Children.Add(Line(Btn(Local("Más tarde", "Later"), () =>
        {
            if (offer != release || installing) return;
            deferred = release.Version;
            DrawUpdate();
        }), Btn(Local("Actualizar y reiniciar", "Update and restart"), () =>
        {
            if (offer == release) _ = InstallUpdate();
        }, true)));
    }

    void UpdateNotice(string text)
    {
        if (UpdateBlocked) GateDetail.Text = text;
        else UpdateMessage.Text = text;
    }

    void ReportDownload((long bytes, long total) value)
    {
        if (!installing || value.total <= 0) return;
        DownloadBar.IsIndeterminate = false;
        DownloadBar.Value = 100d * value.bytes / value.total;
        DownloadStats.Text = $"{DownloadBar.Value:0}%    {value.bytes / 1048576d:N1} / {value.total / 1048576d:N1} MB";
        if (value.bytes == value.total)
            GateTitle.Text = Local("Verificando actualización…", "Verifying update…");
    }

#if QA
    Func<Version, CancellationToken, IProgress<(long, long)>, Task<(string path, string digest)>> downloadUpdate = Updates.Download;
#else
    static Task<(string path, string digest)> downloadUpdate(Version v, CancellationToken t, IProgress<(long, long)> p)
        => Updates.Download(v, t, p);
#endif

    async Task InstallUpdate()
    {
        if (installing || offer is not { } release || IsDeferred || startupCheck) return;
        if (armed || movie != null || busy || finishing || selecting || sendingReport || pending != 0 || export != null || editing != 0 ||
            !IsEnabled || (!release.Required && (player != null || welcome != 0)))
        {
            UpdateNotice(Local("Desactiva los clips y termina las grabaciones, la reproducción y las tareas pendientes. Después vuelve a confirmar.",
                "Disable clips and finish recording, playback and pending tasks. Then confirm again."));
            return;
        }
        if (player != null) ClosePlayer();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(updates.Token);
        transfer = cancel;
        var token = cancel.Token;
        installing = true;
        DrawUpdate();
        try
        {
            await releasingPlayers.WaitAsync(TimeSpan.FromSeconds(10), token);
            var progress = new Progress<(long bytes, long total)>(v => { if (transfer == cancel) ReportDownload(v); });
            var file = await downloadUpdate(release.Version, token, progress);
            using var locked = File.Open(file.path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Convert.ToHexString(await SHA256.HashDataAsync(locked, token)) != file.digest)
                throw new CryptographicException(Local("Archivo de actualización modificado.", "Update file changed."));
            token.ThrowIfCancellationRequested();
            transfer = null;
            GateActions.Children.Clear();
            DownloadBar.IsIndeterminate = false;
            DownloadBar.Value = 100;
            GateTitle.Text = Local("Instalando actualización…", "Installing update…");
            DownloadStats.Text = "100%";
            await Dispatcher.Yield(DispatcherPriority.Background);
            token.ThrowIfCancellationRequested();
            var info = new ProcessStartInfo(file.path) { UseShellExecute = false };
            foreach (var arg in new[] { "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/NOCLOSEAPPLICATIONS",
                "/NEXOUPDATE=1", Spanish ? "/NEXOLANG=es" : "/NEXOLANG=en", "/DIR=" + Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory) })
                info.ArgumentList.Add(arg);
            using var installer = Process.Start(info) ?? throw new IOException("Setup");
            Quit();
        }
        catch (Exception ex)
        {
            if (updates.IsCancellationRequested) return;
            if (!token.IsCancellationRequested) Log.Write("Update", ex);
            transfer = null;
            installing = false;
            OfferUpdate(release);
            UpdateNotice(token.IsCancellationRequested
                ? Local("Descarga cancelada. Pulsa Actualizar y reiniciar para volver a intentarlo.", "Download canceled. Click Update and restart to retry.")
                : Local("No se pudo actualizar. Revisa tu conexión y el espacio disponible e inténtalo de nuevo.", "Update failed. Check your connection and free space, then retry."));
        }
    }
}
