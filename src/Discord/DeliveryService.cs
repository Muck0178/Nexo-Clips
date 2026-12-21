using System.Net.Http;
using System.Text.Json;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace NexoClips;

enum MediaKind
{
    Clip, Movie, Photo
}
static class DeliveryService
{
    static readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(10) };
    static readonly SemaphoreSlim gate = new(1);
    public static string Validate(string value)
    {
        var match = Regex.Match(value.Trim(), @"\Ahttps://(?:canary\.|ptb\.)?discord(?:app)?\.com/api/(?:v\d+/)?webhooks/([0-9]{15,22}/[a-zA-Z0-9_.-]{25,200})(?:\?wait=(?:true|false))?\z");
        if (!match.Success)
            throw new ArgumentException(Local("Usa la URL de un webhook de Discord válido.", "Enter a valid Discord webhook URL."));
        return "https://discord.com/api/webhooks/" + match.Groups[1].Value + "?wait=true";
    }
    public static string Seal(string url) => Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Validate(url)), null, DataProtectionScope.CurrentUser));
    public static string Read(string secret) => Validate(Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(secret), null, DataProtectionScope.CurrentUser)));
    const string Sender = "Nexo Clips";
    static readonly Lazy<byte[]> png = new(() =>
    {
        using var source = typeof(DeliveryService).Assembly.GetManifestResourceStream("Nexo.ico")!;
        using var logo = new System.Drawing.Icon(source, 64, 64);
        using var image = logo.ToBitmap();
        using var bytes = new MemoryStream();
        image.Save(bytes, System.Drawing.Imaging.ImageFormat.Png);
        return bytes.ToArray();
    });
    internal static string AvatarBody() => JsonSerializer.Serialize(new { avatar = "data:image/png;base64," + Convert.ToBase64String(png.Value) });
    static string? applied;
    static async Task<bool> ApplyLogo(string url, CancellationToken token)
    {
        string endpoint = new Uri(url).GetLeftPart(UriPartial.Path);
        string fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint + AvatarBody())));
        if (applied == fingerprint)
            return true;
        string marker = Path.Combine(Config.Root, "avatar.sha256");
        try
        {
            if (File.Exists(marker) && File.ReadAllText(marker) == fingerprint)
            {
                applied = fingerprint;
                return true;
            }
        }
        catch (IOException) { }
        try
        {
            using var body = new StringContent(AvatarBody(), Encoding.UTF8, "application/json");
            using var result = await client.PatchAsync(endpoint, body, token);
            if (!result.IsSuccessStatusCode)
                return false;
        }
        catch (HttpRequestException) { return false; }
        applied = fingerprint;
        try
        {
            Directory.CreateDirectory(Config.Root);
            File.WriteAllText(marker, fingerprint);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return true;
    }
    internal static MultipartFormDataContent Package(string path)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(JsonSerializer.Serialize(new
        {
            username = Sender
        }), Encoding.UTF8, "application/json"), "payload_json");
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
        form.Add(new StreamContent(file), "files[0]", "Nexo-" + Guid.NewGuid().ToString("N")[..8] + Path.GetExtension(path));
        return form;
    }
    public static async Task<string> Send(string secret, string path, int mb, bool fluid, CancellationToken cancel)
    {
        await gate.WaitAsync(cancel);
        string? folder = null;
        try
        {
            long budget = mb * 1000000L;
            if (mb > 0 && new FileInfo(path).Length > budget)
            {
                folder = Directory.CreateTempSubdirectory("NexoShare-").FullName;
                path = await DeliveryCopy.Create(path, folder, budget, cancel, fluid);
            }

            else if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && await DeliveryCopy.Dual(path, cancel))
            {
                folder = Directory.CreateTempSubdirectory("NexoShare-").FullName;
                var output = Path.Combine(folder, "shared.mp4");
                await DeliveryCopy.Tool("ffmpeg.exe", cancel, ["-nostdin", "-v", "error", "-i", path,
                    "-map", "0:v:0", .. DeliveryCopy.Mix(100, 100), "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", output]);
                path = mb > 0 && new FileInfo(output).Length > budget
                    ? await DeliveryCopy.Create(path, folder, budget, cancel, fluid) : output;
            }
            string url = Read(secret);
            bool logo = await ApplyLogo(url, cancel);
            for (int attempt = 1; ; attempt++)
            {
                using var form = Package(path);
                using var response = await client.PostAsync(url, form, cancel);
                if ((int)response.StatusCode == 429 && attempt < 3)
                {
                    var retry = response.Headers.RetryAfter;
                    var delay = retry?.Delta ?? (retry?.Date - DateTimeOffset.UtcNow) ?? TimeSpan.FromSeconds(attempt);
                    await Task.Delay(delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds(200), cancel);
                    continue;
                }
                if (response.IsSuccessStatusCode)
                    return logo ? Local("Enviado a Discord", "Sent to Discord") : Local("Enviado a Discord · Logo pendiente", "Sent to Discord · Logo pending");
                return (int)response.StatusCode switch
                {
                    413 => Local("Discord rechazó el archivo por su tamaño", "Discord rejected the file size"),
                    429 => Local("Discord limitó la frecuencia de envíos", "Discord rate limit reached"),
                    400 when (await response.Content.ReadAsStringAsync(cancel)).Contains("40005") => Local("El archivo supera el límite de Discord", "File exceeds the Discord limit"),
                    _ => Local("Discord rechazó el envío (HTTP ", "Discord rejected the upload (HTTP ") + (int)response.StatusCode + ")"
                };
            }
        }
        finally { gate.Release(); if (folder != null) try { Directory.Delete(folder, true); } catch { } }

    }
}
