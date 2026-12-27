global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading.Tasks;
global using System.Diagnostics;
using System.Text.Json;
using NAudio.Wave;
using NAudio.CoreAudioApi;
namespace NexoClips;

static class Clock
{
    public static long Now => Stopwatch.GetTimestamp();
    public static long Frames(long ticks) => (long)Math.Round(ticks * (48000d / Stopwatch.Frequency));
}
public record Profile
{
    public string Name { get; set; } = "General";
    public string Exe { get; set; } = "";
    public string ExePath { get; set; } = "";
    public int Seconds { get; set; } = 60;
    public int Rate { get; set; } = 20;
    public int Fps { get; set; } = 60;
    public int Monitor
    {
        get; set;
    }
    public string Size { get; set; } = "Nativa";
    public string Codec { get; set; } = Hardware.Default;
    public string Speed { get; set; } = "Equilibrado";
    public bool Cursor { get; set; } = false;
    public int Desktop { get; set; } = 100;
    public string MicrophoneId { get; set; } = "";
    public int LastMic { get; set; } = 80;
    public string OutputId { get; set; } = "";
    public int Mic
    {
        get; set;
    }
    public string Container { get; set; } = "mp4";
    public int OffsetMs
    {
        get; set;
    }
    public int Delay
    {
        get; set;
    }
}
public class Config
{
    public static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexoClips");
    static string FileName => Path.Combine(Root, "config.json");
    public List<Profile> Profiles { get; set; } = [new()];
    public string Folder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Nexo Clips");
    public bool Auto { get; set; } = true;
    public string Theme { get; set; } = "Graphite";
    public string Accent { get; set; } = "Amber";
    public bool Compact { get; set; }
    public bool HoverPreview { get; set; } = true;
    public bool OverlayEnabled { get; set; } = true;
    public int OverlayOpacity { get; set; } = 92;
    public bool DiscordRichPresence { get; set; } = true;
    public bool CopyScreenshots { get; set; } = true;
    public string MarkerKey { get; set; } = "Ctrl + Shift + F10";
    public string OverlayKey { get; set; } = "Ctrl + Shift + O";
    public bool ShowPreview { get; set; } = true;
    public bool OnlyGames
    {
        get; set;
    }
    public string ToastSize { get; set; } = "Normal";
    public int ToastOpacity { get; set; } = 82;
    public bool ToneStart
    {
        get; set;
    }
    public bool ToneSave
    {
        get; set;
    }
    public bool ToneError
    {
        get; set;
    }
    public int ToneVolume { get; set; } = 35;
    public string Hud { get; set; } = "Discreto";
    public string HudCorner { get; set; } = "Arriba a la derecha";
    public int HudOpacity { get; set; } = 70;
    public int HudSize { get; set; } = 100;
    public bool MovieOnly
    {
        get; set;
    }
    public bool DimHud { get; set; } = true;
    public bool Blink
    {
        get; set;
    }
    public bool Notify { get; set; } = true;
    public string Corner { get; set; } = "Arriba a la izquierda";
    public int ToastSeconds { get; set; } = 3;
    public bool NotifySaved { get; set; } = true;
    public bool NotifyState { get; set; } = true;
    public bool NotifyError { get; set; } = true;
    public bool GameKeys { get; set; } = false;
    public string Language { get; set; } = "en";
    public bool StartHidden
    {
        get; set;
    }
    public bool AutoStart
    {
        get; set;
    }
    public double X
    {
        get; set;
    }
    public double Y
    {
        get; set;
    }
    public double W
    {
        get; set;
    }
    public double H
    {
        get; set;
    }
    public int PlaybackVolume { get; set; } = 70;
    public bool Tray { get; set; } = true;
    public string SaveKey { get; set; } = "Ctrl + Shift + F8";
    public string ToggleKey { get; set; } = "Ctrl + Shift + F9";

    public string RecordKey { get; set; } = "Ctrl + Shift + R";
    public string PhotoKey { get; set; } = "Ctrl + Shift + S";
    public bool WebhookConfigured {get;set;}
    public string Webhook { get; set; } = "";
    public int LimitGB
    {
        get; set;
    }
    public bool CleanOld
    {
        get; set;
    }
    public bool Fluid
    {
        get; set;
    }
    public int DeliveryMB { get; set; } = 9;
    public bool SendClips
    {
        get; set;
    }
    public bool SendPhotos
    {
        get; set;
    }
    public bool SendMovies
    {
        get; set;
    }
    public int Selected
    {
        get; set;
    }
    static bool blocked;
    public void Write()
    {
        if (blocked)
            throw new IOException(Warning);
        Directory.CreateDirectory(Root);
        File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(FileName + ".tmp", FileName, true);
    }
    public static string? Warning;
    public static bool FirstRun;
    public static Config Read()
    {
        Warning = null;
        FirstRun = !File.Exists(FileName);
        if (FirstRun)
            return new();
        try
        {
            var raw = File.ReadAllText(FileName);
            var c = JsonSerializer.Deserialize<Config>(raw)!;
            if (!c.WebhookConfigured) {
                c.Webhook="";
                c.SendClips=c.SendPhotos=c.SendMovies=false;
            }
            using var json = JsonDocument.Parse(raw);
            if (json.RootElement.TryGetProperty("Modifier", out var mod))
            {
                string prefix = mod.GetString() == "Ninguno" ? "" : mod.GetString() + " + ";
                c.SaveKey = prefix + c.SaveKey;
                c.ToggleKey = prefix + c.ToggleKey;
                var selected = c.Profiles.ElementAtOrDefault(c.Selected);
                c.Profiles.RemoveAll(p => (p.Name, p.Exe) is ("Fortnite", "FortniteClient-Win64-Shipping") or ("Valorant", "VALORANT-Win64-Shipping") or ("Minecraft", "javaw") or ("Counter-Strike 2", "cs2"));
                c.Selected = selected == null ? 0 : Math.Max(0, c.Profiles.IndexOf(selected));
            }
            if (c.Profiles.Count > 0)
            {
                c.Selected = Math.Clamp(c.Selected, 0, c.Profiles.Count - 1);
                return c;
            }
            throw new InvalidDataException(Local("Faltan perfiles", "Missing profiles"));
        }
        catch (Exception ex)
        {
            string backup = FileName + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            try
            {
                File.Move(FileName, backup);
                Warning = Local("Configuración dañada. Copia guardada en ", "Damaged settings. Backup saved in ") + backup;
            }
            catch { Warning = Local("No se pudo respaldar la configuración. ", "Could not back up settings. ") + ex.Message; blocked = true; }
            return new();
        }
    }
}
class Sound : IDisposable
{
    readonly WasapiCapture? input;
    readonly WaveFormat format;
    readonly Queue<(long time, byte[] data)> chunks = new();
    readonly int seconds;
    readonly ProcessSound? process;
    readonly MMDevice? endpoint;
    FileStream? continuous;
    long origin;
    readonly long offset;
    readonly bool microphone;
    long muteChanged, lastSignal;
    bool muted;
    internal bool IsMicrophone => microphone;
    internal volatile string? DeviceFailure;
    internal bool RecentSignal => Stopwatch.GetElapsedTime(System.Threading.Interlocked.Read(ref lastSignal)) < TimeSpan.FromSeconds(5);
    internal void Mute(bool value)
    {
        lock (chunks)
        {
            if (muted == value) return;
            muteChanged = Clock.Now;
            muted = value;
        }
    }
    internal static void ApplyMute(Span<byte> data, int before, bool muted)
    {
        if (muted) data[before..].Clear();
        else data[..before].Clear();
    }
    public void BeginTrack(string path, long start)
    {
        lock (chunks)
        {
            continuous = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 65536);
            origin = start - offset;
        }
    }
    public void EndTrack()
    {
        lock (chunks)
        {
            continuous?.Dispose();
            continuous = null;
        }
    }
    public Sound(bool mic, int length, bool test, int pid = 0, string deviceId = "", int shift = 0, bool exclude = false, bool initiallyMuted = false)
    {
        microphone = mic;
        muted = initiallyMuted;
        offset = Math.Clamp(shift, -300, 300) * Stopwatch.Frequency / 1000;
        format = WaveFormat.CreateIeeeFloatWaveFormat(48000, mic ? 1 : 2);
        if (test)
            return;
        seconds = length;
        void Push(byte[] data)
        {
            lock (chunks)
            {
                long now = Clock.Now;
                if (microphone)
                {
                    var samples = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(data);
                    for (int i = 0; i < samples.Length; i += 16)
                    {
                        if (Math.Abs(samples[i]) < .002f) continue;
                        System.Threading.Interlocked.Exchange(ref lastSignal, now);
                        break;
                    }
                    int after = (int)Math.Clamp(Clock.Frames(now - muteChanged), 0, data.Length / format.BlockAlign);
                    ApplyMute(data, data.Length - after * format.BlockAlign, muted);
                }
                if (continuous != null)
                {
                    try
                    {
                        long start = Clock.Frames(now - origin) * format.BlockAlign - data.Length;
                        if (start > continuous.Position + 48000 * format.BlockAlign / 20)
                            continuous.Position = start;
                        int skip = (int)Math.Min(data.Length, Math.Max(0, -start));
                        if (continuous.Position == 0 && start > 0)
                            continuous.Position = start;
                        continuous.Write(data, skip, data.Length - skip);
                    }
                    catch (Exception ex) { Failed = ex.Message; }
                    return;
                }
                chunks.Enqueue((now, data));
                while (chunks.Count > 0 && chunks.Peek().time < now - (seconds + 3) * Stopwatch.Frequency)
                    chunks.Dequeue();
            }
        }
        if (pid != 0 || exclude)
        {
            process = new(exclude ? Environment.ProcessId : pid, format, Push, e => Failed = e, exclude);
            return;
        }
        try
        {
            endpoint = Endpoint.Resolve(mic, deviceId);
            input = mic ? new MicrophoneCapture(endpoint) : new WasapiLoopbackCapture(endpoint);
            input.WaveFormat = format;
            input.DataAvailable += (_, e) => Push(e.Buffer.AsSpan(0, e.BytesRecorded).ToArray());
            input.RecordingStopped += (_, e) => DeviceFailure = e.Exception?.Message;
            input.StartRecording();
        }
        catch (Exception ex)
        {
            input?.Dispose();
            endpoint?.Dispose();
            throw new InvalidOperationException((mic ? Local("Micrófono", "Microphone") : Local("Salida de audio", "Audio output")) + Local(" no disponible. Revisa el dispositivo en Audio. ", " unavailable. Check the device in Audio. ") + ex.Message, ex);
        }
    }
    sealed class MicrophoneCapture(MMDevice device) : WasapiCapture(device)
    {
        protected override AudioClientStreamFlags GetAudioClientStreamFlags() =>
            base.GetAudioClientStreamFlags() | AudioClientStreamFlags.AutoConvertPcm | AudioClientStreamFlags.SrcDefaultQuality;
    }
    public volatile string? Failed;
#if QA
    internal void SeedReplayAudio(string path, long end, int length)
    {
        using var source = File.OpenRead(path);
        int stride = format.BlockAlign;
        int frames = length * 48000;
        lock (chunks)
        {
            chunks.Clear();
            for (int position = 0; position < frames;)
            {
                int size = Math.Min(4096, frames - position);
                var block = new byte[size * stride];
                source.ReadExactly(block);
                position += size;
                long timestamp = end + (position - (long)frames) * Stopwatch.Frequency / 48000;
                chunks.Enqueue((timestamp, block));
            }
        }
    }
#endif
    // Alinear paquetes por el final del video, rellenando silencios y recortando solapamientos.
    public void Write(string file, long end, double duration)
    {
        using var wav = new WaveFileWriter(file, format);
        foreach (var block in Pcm(end, duration))
            wav.Write(block.Array!, block.Offset, block.Count);
    }

    internal IEnumerable<ArraySegment<byte>> Pcm(long end, double duration)
    {
        var fmt = format;
        int stride = fmt.BlockAlign;
        int frames = (int)(duration * 48000);
        (long time, byte[] data)[] copy;
        lock (chunks)
            copy = chunks.ToArray();
        int pos = 0;
        byte[] zero = new byte[4096 * stride];
        IEnumerable<ArraySegment<byte>> Silence(int to)
        {
            while (pos < to)
            {
                int n = Math.Min(4096, to - pos);
                pos += n;
                yield return new(zero, 0, n * stride);
            }
        }
        foreach (var (time, data) in copy)
        {
            int count = data.Length / stride;
            int start = frames + (int)(Clock.Frames(time - end + offset)) - count;
            if (start >= frames)
                break;
            if (start + count <= 0)
                continue;
            if (pos > 0 && Math.Abs(start - pos) < 1440)
                start = pos;
            foreach (var block in Silence(start)) yield return block;
            int skip = Math.Max(0, pos - start);
            int size = Math.Min(count - skip, frames - pos);
            if (size > 0)
            {
                pos += size;
                yield return new(data, skip * stride, size * stride);
            }
        }
        foreach (var block in Silence(frames)) yield return block;
    }
    public void Dispose()
    {
        EndTrack();
        process?.Dispose();
        input?.StopRecording();
        input?.Dispose();
        endpoint?.Dispose();
    }
}
partial class Recorder : IDisposable
{
    readonly Profile p;
    readonly Process proc;
    readonly List<(Sound sound, int volume)> audio = [];
    readonly bool synthetic;
#if QA
    internal void SeedSyntheticReplayAudio(string folder)
    {
        if (!synthetic) throw new InvalidOperationException("Only synthetic capture can be seeded");
        long timestamp;
        lock (ring) timestamp = last;
        for (int i = 0; i < audio.Count; i++)
            audio[i].sound.SeedReplayAudio(Path.Combine(folder, i + ".raw"), timestamp, p.Seconds);
    }
#endif
    Sound? microphoneTrack;
    internal string? MicrophoneUnavailable => microphoneTrack?.DeviceFailure ?? unavailableMic;
    string? unavailableMic;
    internal bool HasMicrophone => microphoneTrack != null;
    internal bool MicrophoneSignal => microphoneTrack?.RecentSignal == true;
    internal void SetMicrophoneMuted(bool muted) => microphoneTrack?.Mute(muted);

    internal bool EnableMicrophone(int volume, bool muted)
    {
        if (microphoneTrack != null) return MicrophoneUnavailable == null;
        Sound? track = null;
        try
        {
            track = new Sound(true, p.Seconds, synthetic, deviceId: p.MicrophoneId, shift: p.OffsetMs, initiallyMuted: muted);
            if (movieDir != null)
            {
                preparedAudio?.Dispose();
                preparedAudio = null;
                track.BeginTrack(Path.Combine(movieDir, audio.Count + ".raw"), movieStart);
                WriteRecoveryProfile(p with { Mic = volume });
            }
            audio.Add((track, volume));
            microphoneTrack = track;
            unavailableMic = null;
            p.Mic = volume;
            return true;
        }
        catch (Exception ex)
        {
            track?.Dispose();
            unavailableMic = ex.Message;
            Log.Write("Microphone", ex);
            return false;
        }
    }

    void WriteRecoveryProfile(Profile profile)
    {
        if (movieDir == null) return;
        string path = Path.Combine(movieDir, "profile.json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(profile));
        File.Move(path + ".tmp", path, overwrite: true);
    }
    readonly Queue<(VideoSegment data, int frames)> ring = new();
    // A save holds references to completed segments until its async writes finish.
    int readers;
#if QA
    internal int ReusedSegments { get; private set; }
#endif
    VideoSegment current = new();
    int frames, total, complete;
    readonly TaskCompletionSource<bool> firstFrame = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool frameReady;
    internal Task<bool> FirstFrame => firstFrame.Task;
    long last;
    public bool CanPlayTone
    {
        get;
    }
    public long Bytes
    {
        get
        {
            lock (ring)
                return ring.Sum(x => (long)x.data.Length) + current.Length;
        }
    }
    public double Duration
    {
        get
        {
            lock (ring)
                return (double)(total + frames) / p.Fps;
        }
    }
    public volatile string? Error;
    public string? AudioError
    {
        get
        {
            foreach (var a in audio)
            {
                if (a.sound.Failed is { } error) return error;
                if (!a.sound.IsMicrophone && a.sound.DeviceFailure is { } interrupted) return interrupted;
            }
            return null;
        }
    }
    volatile bool stopping;
    static Process Run(string args, bool pipe, bool manual = false, bool redirectInput = false)
    {

        return Process.Start(new ProcessStartInfo(Tools.Path("ffmpeg.exe"), "-hide_banner -loglevel error " + (manual ? "-stdin " : "-nostdin ") + args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = manual || redirectInput,
            RedirectStandardOutput = pipe,
            RedirectStandardError = true
        })!;
    }
    public Recorder(Profile profile, bool test = false, IntPtr window = default, int pid = 0, string? destination = null, bool graphics = false, bool quiet = false, bool microphoneMuted = false, bool paceSynthetic = true)
    {
        if (!test && profile.Exe != "" && (window == 0 || pid <= 0))
            throw new Exception(Local("Falta una ventana del juego.", "Game window missing."));
        p = profile with { };
        synthetic = test;
        CanPlayTone = pid != 0 || p.Desktop == 0 || quiet && p.OutputId == "" && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348);
        bool cpu = p.Codec.StartsWith("CPU");
        string codec = Hardware.Encoder(p.Codec);
        bool other = codec.EndsWith("_amf") || codec.EndsWith("_qsv");
        string preset = p.Speed switch
        {
            "Rápido" => cpu ? "ultrafast" : "p1",
            "Calidad" => cpu ? "veryfast" : "p5",
            _ => cpu ? "superfast" : "p3"
        };
        string src = test ? $"testsrc2=size=640x360:rate={p.Fps}" : $"ddagrab=output_idx={p.Monitor}:framerate={p.Fps}:draw_mouse={(p.Cursor ? 1 : 0)}";
        if (graphics && !test && window == 0)
            src = $"gfxcapture=monitor_idx={p.Monitor}:max_framerate={p.Fps}:capture_cursor={(p.Cursor ? 1 : 0)}:output_fmt=bgra:width=-2:height=-2";
        if (window != 0)
            src = $"gfxcapture=hwnd={window.ToInt64()}:max_framerate={p.Fps}:capture_cursor={(p.Cursor ? 1 : 0)}:output_fmt=bgra:width=-2:height=-2:resize_mode=scale_aspect";
        string scale = "";
        if ((cpu || other || p.Size != "Nativa") && !test)
            scale = "hwdownload,format=bgra,";
        if (p.Size != "Nativa")
        {
            var h = int.Parse(p.Size.TrimEnd('p'));
            scale += $"scale=-2:{h}:flags=fast_bilinear,";
        }
        if (cpu)
            scale += "format=yuv420p,";
        string vf = scale == "" ? "" : "-vf " + scale.TrimEnd(',');
        string opts = cpu ? "-tune zerolatency -threads 4 -sc_threshold 0" : "-tune ll -rc cbr -rc-lookahead 0 -forced-idr 1";
        if (other)
        {
            preset = codec.EndsWith("_amf") ? ("-quality " + (p.Speed == "Rápido" ? "speed" : p.Speed == "Calidad" ? "quality" : "balanced")) : "-preset " + (p.Speed == "Rápido" ? "veryfast" : p.Speed == "Calidad" ? "slow" : "medium");
            opts = "";
        }
        else
            preset = "-preset " + preset;
        try
        {
            if (p.Desktop > 0 && (pid == 0 || OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041)))
                audio.Add((new Sound(false, p.Seconds, test, pid, p.OutputId, p.OffsetMs, quiet && pid == 0 && p.OutputId == "" && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348)), p.Desktop));
            else
                p.Desktop = 0;
            if (p.Mic > 0)
                EnableMicrophone(p.Mic, microphoneMuted);
            string sink = "pipe:1";
            if (destination != null)
            {
                Directory.CreateDirectory(destination);
                movieDir = Directory.CreateDirectory(Path.Combine(destination, ".nexo-" + Guid.NewGuid().ToString("N"))).FullName;
                WriteRecoveryProfile(p with
                {
                    Desktop = audio.Any(track => !track.sound.IsMicrophone) ? p.Desktop : 0,
                    Mic = HasMicrophone ? p.Mic : 0
                });
                sink = "\"" + Path.Combine(movieDir, "video.ts") + "\"";
                movieStart = Clock.Now;
                for (int i = 0; i < audio.Count; i++)
                    audio[i].sound.BeginTrack(Path.Combine(movieDir, i + ".raw"), movieStart);
            }
            proc = Run($"{(test && paceSynthetic ? "-re" : "")} -f lavfi -i {src} {vf} -an -fps_mode cfr -r {p.Fps} -c:v {codec} {preset} {opts} -b:v {p.Rate}M -maxrate {p.Rate}M -bufsize {p.Rate * 2}M -g {p.Fps} -bf 0 -pix_fmt {(other ? "nv12" : cpu || test ? "yuv420p" : p.Size == "Nativa" ? "d3d11" : "nv12")} -mpegts_start_pid 256 -flush_packets 1 -f mpegts {sink}", destination == null, destination != null);
        }
        catch { foreach (var a in audio) a.sound.Dispose(); if (movieDir != null) try { Directory.Delete(movieDir, true); } catch { } throw; }
        if (movieDir == null)
            Task.Run(Read);
        else
            movieErrors = MediaJob.Errors(proc);
    }
    async Task Read()
    {
        try
        {
            var errors = proc.StandardError.ReadToEndAsync();
            var stream = proc.StandardOutput.BaseStream;
            byte[] buf = new byte[188 * 512];
            int remain = 0;
            while (!stopping)
            {
                int n = await stream.ReadAsync(buf.AsMemory(remain));
                if (n == 0)
                    break;
                n += remain;
                lock (ring)
                {
                    int i = 0;
                    for (; i + 188 <= n; i += 188)
                        Packet(buf, i);
                    remain = n - i;
                    Buffer.BlockCopy(buf, i, buf, 0, remain);
                }
            }
            var msg = await errors;
            if (!stopping)
                Error = msg.Length > 0 ? msg : Local("FFmpeg terminó inesperadamente.", "FFmpeg stopped unexpectedly.");
        }
        catch (Exception ex) { if (!stopping) Error = ex.Message; }
        finally { firstFrame.TrySetResult(false); }
    }
    // Keep the transport stream tables with the first independently decodable frame.
    readonly MemoryStream tables = new();
    internal static int PacketPid(byte[] b, int i)
    {
        if (b.Length - i < 188 || b[i] != 71)
            throw new InvalidDataException();
        return ((b[i + 1] & 31) << 8) + b[i + 2];
    }
    // La cabecera TS identifica el comienzo del fotograma y la marca de acceso aleatorio inicia un GOP.
    void Packet(byte[] b, int i)
    {
        if (b[i] != 71)
            throw new InvalidDataException(Local("Flujo de video inválido.", "Invalid video stream."));
        int pid = PacketPid(b, i);
        if (pid != 256)
        {
            if (tables.Length < 188 * 16)
                tables.Write(b, i, 188);
            return;
        }
        if ((b[i + 1] & 64) != 0)
        {
            if ((b[i + 3] & 32) != 0 && b[i + 4] > 0 && (b[i + 5] & 64) != 0 && frames > 0)
            {
                ring.Enqueue((current, frames));
                total += frames;
                frames = 0;
                VideoSegment? recycle = null;
                while (ring.Count > 0 && total - ring.Peek().frames >= p.Seconds * p.Fps)
                {
                    var expired = ring.Dequeue();
                    total -= expired.frames;
                    if (readers == 0) recycle = expired.data;
                }
#if QA
                if (recycle != null) ReusedSegments++;
#endif
                long sequence = current.Sequence + 1;
                current = recycle ?? new VideoSegment();
                current.Reset(sequence);
            }
            complete = (int)current.Length;
            frames++;
            if (!frameReady && (total > 0 || complete > 0))
            {
                frameReady = true;
                firstFrame.TrySetResult(true);
            }
            last = Clock.Now;
        }
        if (tables.Length != 0)
        {
            current.Write(tables.GetBuffer().AsSpan(0, (int)tables.Length));
            tables.SetLength(0);
        }
        current.Write(b.AsSpan(i, 188));
    }
    public double SavedSeconds
    {
        get; private set;
    }
    void WriteCombinedReplayAudio(string wav, long end, double duration)
    {
        using var pc = audio[0].sound.Pcm(end, duration).GetEnumerator();
        using var mic = audio[1].sound.Pcm(end, duration).GetEnumerator();
        using var writer = new WaveFileWriter(wav, WaveFormat.CreateIeeeFloatWaveFormat(48000, 3));
        const int samples = 4096;
        var desktop = new byte[samples * 8];
        var microphone = new byte[samples * 4];
        var packed = new byte[samples * 12];
        ArraySegment<byte> pcPending = default, micPending = default;
        static void Read(Span<byte> destination, IEnumerator<ArraySegment<byte>> from, ref ArraySegment<byte> pending)
        {
            while (!destination.IsEmpty)
            {
                if (pending.Count == 0)
                {
                    if (!from.MoveNext()) throw new EndOfStreamException();
                    pending = from.Current;
                }
                int count = Math.Min(destination.Length, pending.Count);
                pending.AsSpan(0, count).CopyTo(destination);
                pending = pending.Slice(count);
                destination = destination[count..];
            }
        }
        for (int remaining = (int)(duration * 48000); remaining > 0; remaining -= samples)
        {
            int count = Math.Min(remaining, samples);
            Read(desktop.AsSpan(0, count * 8), pc, ref pcPending);
            Read(microphone.AsSpan(0, count * 4), mic, ref micPending);
            ClipAudio.Interleave(desktop.AsSpan(0, count * 8), microphone.AsSpan(0, count * 4), packed);
            writer.Write(packed, 0, count * 12);
        }
    }

    public async Task<string> Save(string folder, int? seconds = null, IProgress<int>? progress = null, bool optimizeAudio = true)
    {
        var work = Directory.CreateTempSubdirectory("Nexo-").FullName;
        string id = Guid.NewGuid().ToString("N")[..6];
        string name = string.Concat(p.Name.Split(Path.GetInvalidFileNameChars()));
        string output = Path.Combine(folder, $"{name} {DateTime.Now:yyyy-MM-dd HH-mm-ss} {id}.{p.Container}");
        string partial = output + ".tmp." + p.Container;
        bool reading = false;
        bool writerStarted = false;
        void ReleaseReader()
        {
            lock (ring)
            {
                if (!reading) return;
                readers--;
                reading = false;
            }
        }
        try
        {
            Directory.CreateDirectory(folder);
            VideoSegment.Snapshot[] parts;
            long end;
            lock (ring)
            {
                if (total == 0)
                    throw new Exception(Local("Espera al menos un segundo de captura.", "Wait for at least one second of capture."));
                int limit = Math.Min(seconds ?? p.Seconds, p.Seconds) * p.Fps + p.Fps / 2;
                int remaining = total + (complete > 0 ? frames - 1 : 0);
                var selected = new List<VideoSegment.Snapshot>(ring.Count + 1);
                foreach (var segment in ring)
                {
                    if (remaining > limit && remaining > segment.frames)
                    {
                        remaining -= segment.frames;
                        continue;
                    }
                    selected.Add(segment.data.Freeze(segment.data.Length, segment.frames));
                }
                if (complete > 0) selected.Add(current.Freeze(complete, frames - 1));
                parts = selected.ToArray();
                end = last;
                readers++;
                reading = true;
            }
            double duration = (double)parts.Sum(x => x.Frames) / p.Fps;
            MediaSpace.Require(folder, parts.Sum(x => (long)x.Size) + 72000L * (long)Math.Ceiling(duration),
                audio.Count > 0 ? work : null, MediaSpace.AudioWorkBytes(p, duration));
            string args = "-filter_complex_threads 2 -f mpegts -i pipe:0 ", mix = "";
            if (optimizeAudio && audio.Count == 2 && duration >= 45)
            {
                string combined = Path.Combine(work, "audio.wav");
                WriteCombinedReplayAudio(combined, end, duration);
                args += $"-i \"{combined}\" " + ClipAudio.CaptureMix(ClipAudio.InterleavedGraph(1, audio[0].volume, audio[1].volume));
            }
            else
            {
                int idx = 0;
                foreach (var a in audio)
                {
                    string wav = Path.Combine(work, idx + ".wav");
                    a.sound.Write(wav, end, duration);
                    args += $"-i \"{wav}\" ";
                    idx++;
                    mix += $"[{idx}:a]volume={a.volume}/100[a{idx - 1}];";
                }
                if (idx == 2)
                    args += ClipAudio.CaptureMix(mix);
                else if (idx > 0)
                    args += $"-filter_complex \"{mix}[a0]anull\" -c:a aac -b:a 192k ";
            }
            using var ff = Run(MediaJob.Progress + args + $"-map 0:v -c:v copy -abort_on empty_output_stream \"{partial}\"", true, redirectInput: true);
            await MediaJob.Complete(ff, duration, async token =>
            {
                writerStarted = true;
                try
                {
                    using var input = ff.StandardInput.BaseStream;
                    foreach (var part in parts)
                        await part.WriteTo(input, token);
                }
                finally { ReleaseReader(); }
            }, progress: progress);
            if (new FileInfo(partial).Length == 0)
                throw new IOException(Local("FFmpeg no produjo un clip válido.", "FFmpeg did not produce a valid clip."));
            File.Move(partial, output);
            SavedSeconds = duration;
            return output;
        }
        finally
        {
            if (!writerStarted) ReleaseReader();
            try { File.Delete(partial); Directory.Delete(work, true); } catch { }
        }
    }
    public void Dispose()
    {
        preparedAudio?.Dispose();
        preparedAudio = null;
        stopping = true;
        firstFrame.TrySetResult(false);
        try
        {
            if (!proc.HasExited)
                proc.Kill();
            proc.WaitForExit(2000);
        }
        catch { }
        proc.Dispose();
        foreach (var a in audio)
            a.sound.Dispose();
    }
}



