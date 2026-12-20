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
    static readonly Version assemblyVersion = typeof(Updates).Assembly.GetName().Version!;
    internal static Version Current => assemblyVersion.Revision == 0
        ? new Version(assemblyVersion.ToString(3)) : assemblyVersion;
    static readonly Version distribution = new(typeof(Updates).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
        .Cast<System.Reflection.AssemblyMetadataAttribute>().Single(a => a.Key == "DistributionVersion").Value!);
    internal static Version? Newer(string? tag)
    {
        if(tag==null||!tag.StartsWith('v')||!Version.TryParse(tag[1..],out var v)||v.Build<0||v.Revision==0||"v"+v!=tag)return null;
        return v > Current && v > distribution ? v : null;
    }
    internal static bool Valid(string version,string hash,byte[] signature,byte[] publicKey)
    {
        using var key=ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(publicKey,out _);
        return key.VerifyData(Encoding.ASCII.GetBytes(version+":"+hash),signature,HashAlgorithmName.SHA256);
    }
    internal sealed record Release(Version Version, bool Required = false);

    internal static Release? ParseRelease(JsonElement root)
    {
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        var next = Newer(root.GetProperty("tag_name").GetString());
        if (next == null) return null;
        // Only an explicit standalone marker for this tag changes the default.
        string marker = $"<!-- nexo-required:v{next} -->";
        bool required = root.TryGetProperty("body", out var body) && body.ValueKind == JsonValueKind.String &&
            body.GetString()!.Split('\n').Any(line => line.Trim() == marker);
        return new Release(next, required);
    }

    internal static async Task<Release?> Check(CancellationToken token)
    {
        using var json = JsonDocument.Parse(await client.GetStringAsync(Latest, token));
        return ParseRelease(json.RootElement);
    }
    internal static async Task<(string path, string digest)> Download(Version next, CancellationToken token, IProgress<(long bytes, long total)> progress)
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
            await using (var inputStream = await response.Content.ReadAsStreamAsync(token))
            await using (var outputStream = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                await CopyDownload(inputStream, outputStream, response.Content.Headers.ContentLength.Value, progress, token);
            await using(var input=File.OpenRead(part))
            {
                if(Convert.ToHexString(await SHA256.HashDataAsync(input,token))!=digest)throw new CryptographicException(Local("Descarga incompleta.", "Incomplete download."));
            }
            File.Move(part,target,true);
            return (target,digest);
        }
        finally{if(File.Exists(part))File.Delete(part);}
    }
    internal static async Task CopyDownload(Stream source, Stream target, long total,
        IProgress<(long bytes, long total)> progress, CancellationToken token)
    {
        byte[] buffer = new byte[131072];
        long received = 0, nextReport = 0;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        while (received < total)
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            int n = await source.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, total - received)), timeout.Token).ConfigureAwait(false);
            if (n == 0) throw new EndOfStreamException();
            await target.WriteAsync(buffer.AsMemory(0, n), token).ConfigureAwait(false);
            received += n;
            if (Environment.TickCount64 >= nextReport || received == total)
            {
                progress.Report((received, total));
                nextReport = Environment.TickCount64 + 100;
            }
        }
    }
}
