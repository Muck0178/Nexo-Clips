using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Controls;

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
    internal static async Task<(string path,string digest)?> Fetch(Action<string> status,CancellationToken token)
    {
        using var json=JsonDocument.Parse(await client.GetStringAsync(Latest,token));
        var root=json.RootElement;
        if(root.GetProperty("draft").GetBoolean()||root.GetProperty("prerelease").GetBoolean())return null;
        var next=Newer(root.GetProperty("tag_name").GetString());
        if(next==null)return null;
        string version=next.ToString();
        string file=$"NexoClips-Setup-{version}-win-x64.exe";
        string url=Repo+"v"+version+"/"+file;
        using var reader=new StreamReader(typeof(Updates).Assembly.GetManifestResourceStream("UpdateKey.txt")!);
        byte[] key=Convert.FromBase64String(reader.ReadToEnd());
        byte[] signature=Convert.FromBase64String(await client.GetStringAsync(url+".sig",token));
        var digest=(await client.GetStringAsync(url+".sha256",token)).Split(' ')[0].ToUpperInvariant();
        if(digest.Length!=64||!Valid(version,digest,signature,key))throw new CryptographicException("Firma de actualización no válida.");
        var dir=Directory.CreateDirectory(Path.Combine(Config.Root,"updates"));
        var target=Path.Combine(dir.FullName,file);
        status("Descargando "+version);
        var part=target+".part";
        try
        {
            using var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is not (>0 and <1073741824))throw new InvalidDataException("Tamaño de actualización inválido.");
            await using(var stream=File.Create(part))await response.Content.CopyToAsync(stream,token);
            await using(var input=File.OpenRead(part))
            {
                if(Convert.ToHexString(await SHA256.HashDataAsync(input,token))!=digest)throw new CryptographicException("Descarga incompleta.");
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
    string updateText="Versión "+Updates.Current;
    bool checkingUpdates;
    void SetUpdateText(string text)
    {
        updateText=text;
        if(updateLabel!=null)updateLabel.Text=text;
    }
    void StartUpdates()
    {
        if(checkingUpdates||!File.Exists(Path.Combine(AppContext.BaseDirectory,"unins000.exe")))return;
        checkingUpdates=true;
        _=UpdateLoop(updates.Token);
    }
    async Task UpdateLoop(CancellationToken token)
    {
        try{
            await Task.Delay(TimeSpan.FromSeconds(8),token);
            while(!token.IsCancellationRequested)
            {
                try{
                    SetUpdateText("Buscando actualizaciones…");
                    var file=await Updates.Fetch(SetUpdateText,token);
                    if(file==null)SetUpdateText("Versión "+Updates.Current+" · Al día");
                    else{
                        SetUpdateText("Actualización lista · Se aplicará en reposo");
                        bool Ready()=>!armed&&movie==null&&!busy&&!finishing&&!selecting&&pending==0&&export==null&&player==null&&editing==0&&welcome==0&&IsEnabled&&System.Windows.Application.Current.Windows.OfType<System.Windows.Window>().All(w=>w==this||!w.IsActive);
                        while(!Ready())await Task.Delay(3000,token);
                        Popup(Alert.Preview,"Actualización lista. Nexo se reiniciará en unos segundos.");
                        await Task.Delay(5000,token);
                        while(!Ready())await Task.Delay(3000,token);
                        token.ThrowIfCancellationRequested();
                        using var locked=File.Open(file.Value.path,FileMode.Open,FileAccess.Read,FileShare.Read);
                        if(Convert.ToHexString(await SHA256.HashDataAsync(locked,token))!=file.Value.digest)throw new CryptographicException("Archivo de actualización modificado.");
                        if(!Ready())continue;
                        var info=new ProcessStartInfo(file.Value.path){UseShellExecute=false};
                        foreach(var arg in new[]{"/VERYSILENT","/SUPPRESSMSGBOXES","/NORESTART","/NOCLOSEAPPLICATIONS","/NEXOUPDATE=1","/DIR="+Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)})info.ArgumentList.Add(arg);
                        using var installer=Process.Start(info)??throw new IOException("No se pudo abrir el instalador.");
                        Quit();
                        return;
                    }
                }catch(Exception e)when(!token.IsCancellationRequested){
                    Log.Write("Actualización",e);
                    SetUpdateText("Se reintentará más tarde · v"+Updates.Current);
                }
                await Task.Delay(TimeSpan.FromHours(6),token);
            }
        }catch(OperationCanceledException){}
    }
}
