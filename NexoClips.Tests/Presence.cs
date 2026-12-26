#nullable enable
using System;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NexoClips.Tests;

public sealed class Presence
{
    [Fact]
    public async Task SendsOnlyGenericActivityAndClearsIt()
    {
        string name = "nexo-qa-" + Guid.NewGuid().ToString("N");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fake = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using var presence = new DiscordPresence(async token =>
        {
            var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(token);
            return client;
        });
        Assert.True(new Config().DiscordRichPresence);
        presence.Set(PresenceState.Replay);
        await fake.WaitForConnectionAsync(deadline.Token);
        var (handshake, bytes) = await DiscordPresence.Read(fake, deadline.Token);
        Assert.Equal(0, handshake);
        using var hello = JsonDocument.Parse(bytes);
        Assert.Equal("1586394763890917388", hello.RootElement.GetProperty("client_id").GetString());
        Assert.Equal(1, hello.RootElement.GetProperty("v").GetInt32());
        await DiscordPresence.Write(fake, 1, JsonSerializer.SerializeToUtf8Bytes(new { evt = "READY" }), deadline.Token);

        async Task Check(string? details)
        {
            var (opcode, data) = await DiscordPresence.Read(fake, deadline.Token);
            Assert.Equal(1, opcode);
            using var request = JsonDocument.Parse(data);
            var root = request.RootElement;
            Assert.Equal("SET_ACTIVITY", root.GetProperty("cmd").GetString());
            var activity = root.GetProperty("args").GetProperty("activity");
            if (details == null)
                Assert.Equal(JsonValueKind.Null, activity.ValueKind);
            else
            {
                Assert.Equal(details, activity.GetProperty("details").GetString());
                Assert.Single(activity.EnumerateObject());
            }
            await DiscordPresence.Write(fake, 1, JsonSerializer.SerializeToUtf8Bytes(new { nonce = root.GetProperty("nonce").GetString() }), deadline.Token);
        }

        await Check("Capturing highlights");
        presence.Set(PresenceState.Recording);
        await Check("Recording");
        presence.Set(PresenceState.None);
        await Check(null);
        await presence.StopAsync();
    }
}
