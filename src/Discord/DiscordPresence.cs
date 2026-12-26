using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;

namespace NexoClips;

internal enum PresenceState { None, Replay, Recording, ReplayAndRecording }

internal sealed class DiscordPresence : IDisposable
{
    internal const string ApplicationId = "1586394763890917388";
    readonly CancellationTokenSource lifetime = new();
    readonly SemaphoreSlim changed = new(0, 1);
    readonly Func<CancellationToken, Task<Stream>> connect;
    readonly Task worker;
    int requested;

    internal DiscordPresence(Func<CancellationToken, Task<Stream>>? connection = null)
    {
        connect = connection ?? Connect;
        worker = Task.Run(Work);
    }

    internal void Set(PresenceState state)
    {
        if (Interlocked.Exchange(ref requested, (int)state) == (int)state) return;
        try { changed.Release(); }
        catch (SemaphoreFullException) { }
    }

    static async Task<Stream> Connect(CancellationToken token)
    {
        for (int index = 0; index < 10; index++)
        {
            token.ThrowIfCancellationRequested();
            var pipe = new NamedPipeClientStream(".", $"discord-ipc-{index}", PipeDirection.InOut,
                PipeOptions.Asynchronous, System.Security.Principal.TokenImpersonationLevel.Identification);
            try { await pipe.ConnectAsync(85, token); return pipe; }
            catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException) { pipe.Dispose(); }
            catch { pipe.Dispose(); throw; }
        }
        throw new IOException("Discord is not running");
    }

    async Task Work()
    {
        var token = lifetime.Token;
        Stream? pipe = null;
        try
        {
            while (!token.IsCancellationRequested)
            {
                changed.Wait(0);
                var state = (PresenceState)Volatile.Read(ref requested);
                try
                {
                    if (state == PresenceState.None)
                    {
                        if (pipe != null)
                        {
                            await Send(pipe, state, token);
                            pipe.Dispose();
                            pipe = null;
                        }
                        await changed.WaitAsync(token);
                        continue;
                    }
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(4));
                    if (pipe == null)
                    {
                        pipe = await connect(timeout.Token);
                        await Write(pipe, 0, JsonSerializer.SerializeToUtf8Bytes(new { v = 1, client_id = ApplicationId }), timeout.Token);
                        using var ready = await ReadReply(pipe, timeout.Token);
                        if (!ready.RootElement.TryGetProperty("evt", out var evt) || evt.GetString() != "READY")
                            throw new IOException("Discord RPC handshake was not accepted");
                    }
                    state = (PresenceState)Volatile.Read(ref requested);
                    await Send(pipe, state, timeout.Token);
                    if (state == PresenceState.None)
                    {
                        pipe.Dispose();
                        pipe = null;
                    }
                }
                catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException or JsonException)
                {
                    pipe?.Dispose();
                    pipe = null;
                }
                await changed.WaitAsync(TimeSpan.FromSeconds(30), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (pipe != null)
            {
                try
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
                    await Send(pipe, PresenceState.None, timeout.Token);
                }
                catch (Exception ex) when (ex is IOException or OperationCanceledException or JsonException) { }
                finally { pipe.Dispose(); }
            }
        }
    }

    static async Task Send(Stream pipe, PresenceState state, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        string nonce = Guid.NewGuid().ToString("N");
        string? details = state switch
        {
            PresenceState.Replay => "Capturing highlights",
            PresenceState.Recording => "Recording",
            PresenceState.ReplayAndRecording => "Recording and replay",
            _ => null
        };
        var payload = new
        {
            cmd = "SET_ACTIVITY", nonce,
            args = new { pid = Environment.ProcessId, activity = details == null ? null : new { details } }
        };
        await Write(pipe, 1, JsonSerializer.SerializeToUtf8Bytes(payload), timeout.Token);
        while (true)
        {
            using var reply = await ReadReply(pipe, timeout.Token);
            if (!reply.RootElement.TryGetProperty("nonce", out var returned) || returned.GetString() != nonce) continue;
            if (reply.RootElement.TryGetProperty("evt", out var evt) && evt.ValueKind == JsonValueKind.String && evt.GetString() == "ERROR")
                throw new IOException("Discord did not accept the activity");
            return;
        }
    }

    // Discord IPC frames are little-endian opcode/size followed by UTF-8 JSON.
    internal static async Task Write(Stream pipe, int opcode, byte[] payload, CancellationToken token)
    {
        var message = new byte[8 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(message, opcode);
        BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(4), payload.Length);
        payload.CopyTo(message, 8);
        await pipe.WriteAsync(message, token);
    }

    internal static async Task<(int Opcode, byte[] Payload)> Read(Stream pipe, CancellationToken token)
    {
        var header = new byte[8];
        await pipe.ReadExactlyAsync(header, token);
        int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
        if (length < 0 || length > 64 * 1024) throw new IOException("Invalid Discord RPC frame length");
        var payload = new byte[length];
        await pipe.ReadExactlyAsync(payload, token);
        return (BinaryPrimitives.ReadInt32LittleEndian(header), payload);
    }

    static async Task<JsonDocument> ReadReply(Stream pipe, CancellationToken token)
    {
        while (true)
        {
            var (opcode, payload) = await Read(pipe, token);
            if (opcode == 1) return JsonDocument.Parse(payload);
            if (opcode == 2) throw new IOException("Discord RPC disconnected");
            if (opcode == 3) await Write(pipe, 4, payload, token);
        }
    }

    public void Dispose() => lifetime.Cancel();

    internal async Task StopAsync()
    {
        Dispose();
        await worker;
    }
}
