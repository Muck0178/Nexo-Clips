using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace NexoClips;

internal static class BugReports
{
    static readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(20)
    };
    const string Endpoint = "https://nexo-clips-reports.jm0833364.chatgpt.site/v1/reports";
    static readonly string? clientId = ReadClient();
    static string? ReadClient()
    {
        using var stream = typeof(BugReports).Assembly.GetManifestResourceStream("ReportClient");
        if (stream == null) return null;
        using var reader = new StreamReader(stream);
        string id = reader.ReadToEnd().Trim();
        return id.Length == 64 && id.All(Uri.IsHexDigit) ? id : null;
    }
    internal static bool Configured => clientId != null;

    internal static string Payload(string user, string message)
    {
        if (message.Length > 1800 || string.IsNullOrWhiteSpace(message) || user.Length > 64 || user.Any(char.IsControl))
            throw new ArgumentException();
        return JsonSerializer.Serialize(new { user = user.Trim(), message = message.Trim(), version = Updates.Current.ToString() });
    }

    internal static async Task Send(string user, string message, CancellationToken token)
    {
        if (!Configured) throw new InvalidOperationException();
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Add("X-Nexo-Client", clientId);
        request.Content = new StringContent(Payload(user, message), Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, token);
        if (response.StatusCode != HttpStatusCode.OK) throw new HttpRequestException();
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        if (result.RootElement.GetProperty("status").GetString() != "sent") throw new InvalidDataException();
    }
}
