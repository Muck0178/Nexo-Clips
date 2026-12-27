using System.Text.Json;
using System.Threading;
using System.Runtime.InteropServices;

namespace NexoClips;

internal readonly record struct ClipAudio(int Count, bool HasDefaultMix)
{
    internal bool HasIsolatedTracks => HasDefaultMix || Count == 2;
    internal int Pc => HasDefaultMix ? 1 : 0;
    internal int Mic => HasDefaultMix ? 2 : 1;

    internal const string MixedName = "Nexo Mix";

    internal static string[] CaptureOptions(string graph) =>
        ["-filter_complex", graph + "[a0]asplit[pc][pm];[a1]asplit[mic][mm];" +
            "[mm]pan=stereo|c0=c0|c1=c0[voice];[pm][voice]amix=inputs=2:normalize=0,alimiter=limit=0.98:level=false:latency=true[mix]",
            "-map", "[mix]", "-map", "[pc]", "-map", "[mic]",
            "-metadata:s:a:0", "title=" + MixedName, "-metadata:s:a:0", "handler_name=" + MixedName,
            "-metadata:s:a:1", "title=PC", "-metadata:s:a:1", "handler_name=PC",
            "-metadata:s:a:2", "title=Mic", "-metadata:s:a:2", "handler_name=Mic",
            "-disposition:a:0", "default", "-disposition:a:1", "0", "-disposition:a:2", "0", "-c:a", "aac", "-b:a", "192k"];

    internal static string CaptureMix(string graph) => string.Join(' ', CaptureOptions(graph).Select(option => $"\"{option}\"")) + " ";

    internal static string InterleavedGraph(int input, int pc, int mic) =>
        $"[{input}:a]asplit[desktop][voiceIn];[desktop]pan=stereo|c0=c0|c1=c1,volume={pc}/100[a0];" +
        $"[voiceIn]pan=mono|c0=c2,volume={mic}/100[a1];";

    internal static void Interleave(ReadOnlySpan<byte> desktop, ReadOnlySpan<byte> microphone, Span<byte> destination)
    {
        var pc = MemoryMarshal.Cast<byte, float>(desktop);
        var mic = MemoryMarshal.Cast<byte, float>(microphone);
        var packed = MemoryMarshal.Cast<byte, float>(destination);
        for (int i = 0; i < mic.Length; i++)
        {
            packed[i * 3] = pc[i * 2];
            packed[i * 3 + 1] = pc[i * 2 + 1];
            packed[i * 3 + 2] = mic[i];
        }
    }

    internal static async Task<ClipAudio> Inspect(string path, CancellationToken token)
    {
        var raw = await DeliveryCopy.Tool("ffprobe.exe", token, "-v", "error", "-select_streams", "a",
            "-show_entries", "stream_tags=title,handler_name", "-of", "json", path);
        using var media = JsonDocument.Parse(raw);
        var tracks = media.RootElement.GetProperty("streams");
        int count = tracks.GetArrayLength();
        bool mix = count == 3 && tracks[0].TryGetProperty("tags", out var tags) &&
            tags.EnumerateObject().Any(tag => tag.Value.GetString() == MixedName);
        return new(count, mix);
    }
}
