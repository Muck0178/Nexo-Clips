using System.Globalization;
using System.Threading;
namespace NexoClips;

static class DeliveryCopy
{
    internal static async Task<string> Tool(string exe, CancellationToken cancel, params string[] args)
    {

        var options = new ProcessStartInfo(Tools.Path(exe)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (string arg in args)
            options.ArgumentList.Add(arg);
        using var process = Process.Start(options)!;
        using var registration = cancel.Register(() => { try { process.Kill(); } catch { } });
        var errors = process.StandardError.ReadToEndAsync();
        var result = process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        await errors;
        cancel.ThrowIfCancellationRequested();
        if (process.ExitCode != 0)
            throw new InvalidDataException(Local("No se pudo preparar la copia.", "Could not prepare the copy."));
        return await result;
    }
    internal static string[] Mix(int pc, int mic) =>
        ["-filter_complex", $"[0:a:0]volume={pc}/100[pc];[0:a:1]volume={mic}/100[voice];[pc][voice]amix=inputs=2:normalize=0[out]", "-map", "[out]"];

    internal static async Task<bool> Dual(string path, CancellationToken token)
    {
        var audio = await Tool("ffprobe.exe", token, "-v", "error", "-select_streams", "a",
            "-show_entries", "stream=index", "-of", "csv=p=0", path);
        return audio.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length == 2;
    }
    internal static int Rate(long budget, double seconds) => (int)Math.Min(12000, budget * .89 * 8 / (Math.Max(1, seconds) * 1000) - 96);
    internal static IEnumerable<(int h, int fps, int min)> Ladder(int rate, bool fluid)
    {
        (int h, int fps, int min)[] steps = [(1080, 60, 6000), (1080, 30, 3500), (720, 60, 3000), (720, 30, 1500), (540, 30, 800), (480, 24, 400), (360, 24, 160)];
        if (fluid)
            (steps[1], steps[2]) = (steps[2], steps[1]);
        return steps.Where(x => rate >= x.min);
    }
    public static async Task<string> Create(string source, string folder, long budget, CancellationToken cancel, bool fluid = false)
    {
        var png = Path.GetExtension(source).Equals(".png", StringComparison.OrdinalIgnoreCase);
        var copy = Path.Combine(folder, png ? "foto.jpg" : "video.mp4");
        if (png)
        {
            await Tool("ffmpeg.exe", cancel, "-nostdin", "-v", "error", "-i", source, "-vf", "scale=min(1920\\,iw):-2", "-frames:v", "1", "-q:v", "3", copy);
        }
        else
        {
            string[] audio = await Dual(source, cancel) ? Mix(100, 100) : ["-map", "0:a:0?"];
            var raw = await Tool("ffprobe.exe", cancel, "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", source);
            double seconds = double.Parse(raw.Trim(), CultureInfo.InvariantCulture);
            int rate = Rate(budget, seconds);
            if (rate < 160)
                throw new InvalidDataException(Local("Video demasiado largo para el tamaño elegido.", "Video too long for the selected file size."));
            foreach (var step in Ladder(rate, fluid))
            {
                if (File.Exists(copy))
                    File.Delete(copy);
                await Tool("ffmpeg.exe", cancel, ["-nostdin", "-v", "error", "-i", source, "-map", "0:v:0", .. audio, "-vf", $"fps=min(source_fps\\,{step.fps}),scale=-2:trunc(min({step.h}\\,ih)/2)*2:flags=fast_bilinear", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "veryfast", "-threads", "2", "-b:v", rate + "k", "-maxrate", rate + "k", "-bufsize", rate + "k", "-c:a", "aac", "-b:a", "96k", "-movflags", "+faststart", copy]);
                if (new FileInfo(copy).Length <= budget)
                    return copy;
                rate = Math.Max(160, (int)(rate * .8));
            }
        }
        if (new FileInfo(copy).Length > budget)
            throw new InvalidDataException(Local("La copia supera el tamaño elegido.", "Copy exceeds the selected size."));
        return copy;
    }
}
