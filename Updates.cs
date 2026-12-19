using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Controls;
using System.Windows;

namespace NexoClips;

static class Updates
{
    const string Repo="https://github.com/Muck0178/Nexo-Clips/releases/download/";
    const string Latest="https://api.github.com/repos/Muck0178/Nexo-Clips/releases/latest";
    static readonly HttpClient client=new(){Timeout=TimeSpan.FromMinutes(30)};
    static Updates()
    {
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NexoClips/1.3");
    }
    internal static Version Current=>new(typeof(Updates).Assembly.GetName().Version!.ToString(3));
    internal static Version? Newer(string? tag)
    {
        if(tag==null||!tag.StartsWith('v')||!Version.TryParse(tag[1..],out var v)||v.Build<0||v.Revision>=0||"v"+v!=tag)return null;
        return v>Current?v:null;
    }
    internal static bool Valid(string version,string hash,byte[] signature,byte[] publicKey)
    {
        using var key=ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(publicKey,out _);
        return key.VerifyData(Encoding.ASCII.GetBytes(version+":"+hash),signature,HashAlgorithmName.SHA256);
    }
    internal static async Task<Version?> Check(CancellationToken token)
    {
        using var json=JsonDocument.Parse(await client.GetStringAsync(Latest,token));
        var root=json.RootElement;
        if(root.GetProperty("draft").GetBoolean()||root.GetProperty("prerelease").GetBoolean())return null;
        return Newer(root.GetProperty("tag_name").GetString());
    }
    internal static async Task<(string path, string digest)> Download(Version next, CancellationToken token)
    {
        string version=next.ToString();
        string file=$"NexoClips-Setup-{version}-win-x64.exe";
        string url=Repo+"v"+version+"/"+file;
        using var reader=new StreamReader(typeof(Updates).Assembly.GetManifestResourceStream("UpdateKey.txt")!);
        byte[] key=Convert.FromBase64String(reader.ReadToEnd());
        byte[] signature=Convert.FromBase64String(await client.GetStringAsync(url+".sig",token));
        var digest=(await client.GetStringAsync(url+".sha256",token)).Split(' ')[0].ToUpperInvariant();
        if(digest.Length!=64||!Valid(version,digest,signature,key))throw new CryptographicException(Local("Firma de actualización no válida.", "Invalid update signature."));
        var dir=Directory.CreateDirectory(Path.Combine(Config.Root,"updates"));
        var target=Path.Combine(dir.FullName,file);
        if (File.Exists(target))
        {
            await using var cached = File.OpenRead(target);
            if (Convert.ToHexString(await SHA256.HashDataAsync(cached, token)) == digest) return (target, digest);
        }
        var part=target+".part";
        try
        {
            using var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is not (>0 and <1073741824))throw new InvalidDataException(Local("Tamaño de actualización inválido.", "Invalid update size."));
            await using(var stream=File.Create(part))await response.Content.CopyToAsync(stream,token);
            await using(var input=File.OpenRead(part))
            {
                if(Convert.ToHexString(await SHA256.HashDataAsync(input,token))!=digest)throw new CryptographicException(Local("Descarga incompleta.", "Incomplete download."));
            }
            File.Move(part,target,true);
            return (target,digest);
        }
        finally{if(File.Exists(part))File.Delete(part);}
    }
}

public partial class MainWindow
{
    readonly CancellationTokenSource updates=new();
    TextBlock? updateLabel;
    Func<string> updateText=()=>Local("Versión ", "Version ")+Updates.Current;
    Button? reviewUpdate;
    Version? available, deferred;
    bool checkingUpdates, installing;

    void SetUpdateText(Func<string> text)
    {
        updateText = text;
        if (updateLabel != null) updateLabel.Text = text();
    }

    void OfferUpdate(Version? version)
    {
        available = version;
        SetUpdateText(version == null
            ? () => Local("Al día · v", "Up to date · v") + Updates.Current
            : () => Local("Disponible · v", "Available · v") + version);
        DrawUpdate();
    }

    void DrawUpdate()
    {
        if (reviewUpdate != null)
            reviewUpdate.Visibility = available != null && available == deferred ? Visibility.Visible : Visibility.Collapsed;
        UpdateActions.Children.Clear();
        UpdateBar.Visibility = available != null && available != deferred ? Visibility.Visible : Visibility.Collapsed;
        if (UpdateBar.Visibility != Visibility.Visible) return;
        if (installing)
        {
            UpdateMessage.Text = updateText();
            return;
        }
        UpdateMessage.Text = Local(
            $"Nexo Clips {available} disponible. Al actualizar, Nexo descargará la versión, se cerrará y volverá a abrirse.",
            $"Nexo Clips {available} is available. Updating will download the new version, close Nexo and reopen it.");
        UpdateActions.Children.Add(Line(
            Btn(Local("Más tarde", "Later"), () => { deferred = available; DrawUpdate(); }),
            Btn(Local("Actualizar y reiniciar", "Update and restart"), () => _ = InstallUpdate(), true)));
    }

    bool ReadyToUpdate() => IsVisible && IsActive && IsEnabled && !armed && movie == null &&
        !busy && !finishing && !selecting && pending == 0 && export == null && player == null &&
        releasingPlayers.IsCompleted && editing == 0 && welcome == 0 &&
        Application.Current.Windows.OfType<Window>().All(w => w == this || !w.IsActive);

    void StartUpdates()
    {
        if (checkingUpdates || !File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"))) return;
        checkingUpdates = true;
        _ = UpdateLoop(updates.Token);
    }

    async Task UpdateLoop(CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(8), token);
            while (!token.IsCancellationRequested)
            {
                if (!installing)
                {
                    try
                    {
                        if (available == null) SetUpdateText(() => Local("Buscando actualizaciones…", "Checking for updates…"));
                        var next = await Updates.Check(token);
                        if (!installing && !token.IsCancellationRequested) OfferUpdate(next);
                    }
                    catch (Exception ex)
                    {
                        if (token.IsCancellationRequested) return;
                        Log.Write("Update check", ex);
                        if (available == null) SetUpdateText(() => Local("Se reintentará más tarde", "Will retry later"));
                    }
                }
                await Task.Delay(TimeSpan.FromHours(6), token);
            }
        }
        catch (OperationCanceledException) { }
    }

#if QA
    Func<Version, CancellationToken, Task<(string path, string digest)>> downloadUpdate = Updates.Download;
#else
    static Task<(string path, string digest)> downloadUpdate(Version version, CancellationToken token)
        => Updates.Download(version, token);
#endif

    async Task InstallUpdate()
    {
        if (installing || available is not Version version || version == deferred) return;
        var token = updates.Token;
        string WaitMessage() => Local(
            "Para actualizar, desactiva los clips, cierra el reproductor y termina las tareas activas. Luego vuelve a pulsar Actualizar y reiniciar.",
            "To update, disable clips, close the player and finish active tasks. Then click Update and restart again.");
        if (!ReadyToUpdate())
        {
            UpdateMessage.Text = WaitMessage();
            return;
        }
        installing = true;
        try
        {
            SetUpdateText(() => Local("Descargando y verificando ", "Downloading and verifying ") + version +
                Local(" · Nexo se reiniciará al terminar.", " · Nexo will restart when ready."));
            DrawUpdate();
            var file = await downloadUpdate(version, token);
            using var locked = File.Open(file.path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Convert.ToHexString(await SHA256.HashDataAsync(locked, token)) != file.digest)
                throw new CryptographicException(Local("Archivo de actualización modificado.", "Update file changed."));
            token.ThrowIfCancellationRequested();
            if (!ReadyToUpdate())
            {
                installing = false;
                OfferUpdate(version);
                UpdateMessage.Text = !IsVisible || !IsActive
                    ? Local("Descarga lista. Pulsa Actualizar y reiniciar cuando estés listo.", "Download ready. Click Update and restart when ready.")
                    : WaitMessage();
                return;
            }
            var info = new ProcessStartInfo(file.path) { UseShellExecute = false };
            foreach (var arg in new[] { "/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/NOCLOSEAPPLICATIONS",
                "/NEXOUPDATE=1", "/DIR=" + Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory) })
                info.ArgumentList.Add(arg);
            using var installer = Process.Start(info) ?? throw new IOException("Setup");
            Quit();
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            Log.Write("Update", ex);
            installing = false;
            OfferUpdate(version);
            UpdateMessage.Text = Local("No se pudo actualizar. Puedes volver a intentarlo.", "Update failed. You can try again.");
        }
    }
}
