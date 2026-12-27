using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;
namespace NexoClips;

partial class Recorder
{
    readonly string? movieDir;
    readonly long movieStart;
    readonly Task<string>? movieErrors;
    PreparedAudio? preparedAudio;

    internal void PrepareRecordingAudio()
    {
        if (movieDir == null || p.Container != "mp4" || preparedAudio != null || audio.Count == 0 || Elapsed.TotalSeconds < 30 ||
            Environment.ProcessorCount < 4) return;
        preparedAudio = new PreparedAudio(movieDir, audio.Select(track => track.sound.IsMicrophone ? 1 : 2).ToArray(),
            audio.Select(track => track.volume).ToArray(), () => Elapsed.TotalSeconds);
    }

    internal static async Task<string> FinalizeMedia(string movieDir, Profile p, int[] volumes, bool live = false,
        IProgress<int>? progress = null, PreparedAudio? preparation = null)
    {
        var video = Path.Combine(movieDir, "video.ts");
        var name = live ? string.Concat(p.Name.Split(Path.GetInvalidFileNameChars())) : Local("Recuperada", "Recovered");
        var container = live && p.Container == "mkv" ? "mkv" : "mp4";
        var output = Path.Combine(Path.GetDirectoryName(movieDir)!, Local("Grabación - ", "Recording - ") + $"{name} {DateTime.Now:yyyy-MM-dd HH-mm-ss} {Guid.NewGuid().ToString("N")[..6]}.{container}");
        var tmp = Path.Combine(movieDir, Guid.NewGuid().ToString("N") + ".final." + container);
        var duration = await MediaJob.Duration(video);
        var audioLength = duration.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        long audioBytes = (long)Math.Ceiling(duration * (volumes.Length == 2 ? 72000 : volumes.Length == 1 ? 24000 : 0));
        long outputBytes = new FileInfo(video).Length + audioBytes;
        try { MediaSpace.Require(movieDir, outputBytes); }
        catch (IOException) when (preparation != null)
        {
            await preparation.DiscardAsync();
            preparation = null;
            MediaSpace.Require(movieDir, outputBytes);
        }
        var args = $"-filter_complex_threads 2 -i \"{video}\" ";
        string graph = "";
        for (int i = 0; i < volumes.Length; i++)
        {

            var raw = Path.Combine(movieDir, i + ".raw");
            var channels = i == 0 && p.Desktop > 0 ? 2 : 1;
            var input = new FileInfo(raw);
            if (!input.Exists)
                throw new FileNotFoundException(Local("Falta un archivo de audio esperado. Se conservan los archivos de recuperación.",
                    "An expected audio file is missing. Recovery files are kept."), raw);
            args += input.Length >= channels * sizeof(float)
                ? $"-f f32le -ar 48000 -ac {channels} -i \"{raw}\" "
                : $"-f lavfi -i anullsrc=r=48000:cl={(channels == 2 ? "stereo" : "mono")}:d={audioLength} ";
            graph += $"[{i + 1}:a]atrim=duration={audioLength},apad=whole_dur={audioLength},volume={volumes[i]}/100[a{i}];";
        }
        if (volumes.Length == 2)
            args += ClipAudio.CaptureMix(graph);
        else if (volumes.Length > 0)
            args += "-filter_complex \"" + graph + "[a0]anull" + "\" -c:a aac -b:a 192k ";
        async Task Publish(string inputs)
        {
            try
            {
                using var mux = Run(MediaJob.Progress + inputs + $"-map 0:v -c:v copy -abort_on empty_output_stream \"{tmp}\"", true);
                await MediaJob.Complete(mux, duration, progress: progress);
                if (new FileInfo(tmp).Length == 0)
                    throw new IOException(Local("FFmpeg no produjo un archivo válido.", "FFmpeg did not produce a valid file."));
                await MediaJob.VerifyVideoEnd(tmp, duration);
                File.Move(tmp, output);
            }
            finally { try { File.Delete(tmp); } catch { } }
        }
        bool usedPreparedAudio = false;
        if (container == "mp4" && preparation?.Count == volumes.Length)
        {
            try
            {
                if (await preparation.Finish(duration) is { } sidecar)
                {
                    await Publish($"-i \"{video}\" -i \"{sidecar}\" -map 1:a -c:a copy ");
                    usedPreparedAudio = true;
                    preparation.Reused = true;
                    Log.Write("Recording", "Used prepared AAC tracks");
                }
            }
            catch (Exception ex) { Log.Write("Prepared audio mux", ex); }
            finally { await preparation.DiscardAsync(); }
        }
        if (!usedPreparedAudio) await Publish(args);
        // Store markers only after the media has been finalized, including crash recovery.
        try
        {
            string journal = Path.Combine(movieDir, "markers.txt");
            if (File.Exists(journal))
                LibraryService.StoreMarkers(new FileInfo(output), File.ReadLines(journal)
                    .Select(line => long.TryParse(line, out long ms) ? ms : -1));
        }
        catch (Exception ex) { Log.Write("Recording markers", ex); }
        if (live)
            try
            {
                Directory.Delete(movieDir, true);
            }
            catch { }
        return output;
    }
    internal long MarkMoment()
    {
        if (movieDir == null || Ended)
            throw new InvalidOperationException(Local("No hay una grabación activa.", "No recording in progress."));
        long ms = (long)Elapsed.TotalMilliseconds;
        File.AppendAllText(Path.Combine(movieDir, "markers.txt"), ms + Environment.NewLine);
        return ms;
    }
    public bool Ended => proc.HasExited;
    public TimeSpan Elapsed => Stopwatch.GetElapsedTime(movieStart);
    internal bool HasFinalizationSpace()
    {
        if (movieDir == null) return true;
        var video = new FileInfo(Path.Combine(movieDir, "video.ts"));
        long encoded = video.Exists ? video.Length : 0;
        long reserve = encoded + (long)Math.Ceiling(Elapsed.TotalSeconds * 73000) +
            MediaSpace.EncodedBytes(p, 15) * 2 + MediaSpace.AudioWorkBytes(p, 15);
        return MediaSpace.Fits(MediaSpace.Available(movieDir), reserve);
    }
    public async Task<string> Finish(IProgress<int>? progress = null)
    {
        if (movieDir == null)
            throw new InvalidOperationException();
        var video = Path.Combine(movieDir, "video.ts");
        try
        {
            if (!proc.HasExited)
            {
                try
                {
                    await proc.StandardInput.WriteLineAsync("q").WaitAsync(TimeSpan.FromSeconds(2));
                    await proc.StandardInput.FlushAsync().WaitAsync(TimeSpan.FromSeconds(2));
                    await proc.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
                }
                catch (Exception ex) when (ex is TimeoutException or IOException)
                {
                    if (!proc.HasExited) proc.Kill();
                    await proc.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                }
            }
            string err = await movieErrors!.WaitAsync(TimeSpan.FromSeconds(5));
            if (!File.Exists(video) || new FileInfo(video).Length == 0)
                throw new IOException(string.IsNullOrWhiteSpace(err) ? Local("No se recibieron fotogramas.", "No frames received.") : err);
            foreach (var item in audio)
                item.sound.EndTrack();
            return await FinalizeMedia(movieDir, p, audio.Select(x => x.volume).ToArray(), true, progress, preparedAudio);
        }
        catch (Exception e) { throw new IOException(Local("Revisa ", "Check ") + movieDir + " · " + e.Message, e); }
        finally { Dispose(); }
    }
}

public partial class MainWindow
{
    Recorder? movie;
    IntPtr movieWindow;
    int moviePid;
    bool closeAfter;
    bool finishing
    {
        get => capture.Movie == MovieState.Finishing; set => capture.Movie = value ? MovieState.Finishing : MovieState.Idle;
    }
    bool selecting
    {
        get => capture.Photo == PhotoState.Selecting; set => capture.Photo = value ? PhotoState.Selecting : PhotoState.Idle;
    }
    Profile? manualProfile;
    long nextRecordingSpaceCheck;
    bool checkingRecordingSpace;
    string movieSource = "";
    void Record()
    {
        if (finishing)
            return;
        if (movie != null)
        {
            EndMovie();
            return;
        }
        try
        {
            var p = Target() ?? throw new Exception(Local("Selecciona un juego abierto para grabarlo.", "Select an open game to record."));
            (movieWindow, moviePid) = p.Exe == "" ? default : ResolveWindow(p);
            if (p.Exe != "" && movieWindow == 0)
                throw new Exception(Local("Esperando la ventana de ", "Waiting for the window of ") + p.Exe + ".exe");
            Directory.CreateDirectory(cfg.Folder);
            var free = MediaSpace.Available(cfg.Folder);
            MediaSpace.Require(cfg.Folder, MediaSpace.EncodedBytes(p, 60) * 2 + MediaSpace.AudioWorkBytes(p, 60));
            if (free < 5L * 1024 * 1024 * 1024 && MessageBox.Show(Local("Quedan menos de 5 GB. ¿Continuar grabando?", "Less than 5 GB left. Keep recording?"), "Nexo Clips", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            manualProfile = p with
            {
            };
            movie = new Recorder(manualProfile, window: movieWindow, pid: moviePid, destination: cfg.Folder, quiet: Tones, microphoneMuted: microphoneMuted);
            capture.Movie = MovieState.Recording;
            movieSource = CaptureName(p);
            Tell(Strings.Texto136 + movieSource);
            Popup(Alert.Recording, movieSource + "  ·  " + Shortcut(cfg.RecordKey) + Local(" para detener", " to stop"));
        }
        catch (Exception ex) { Log.Write("Recording.cs", ex); Tell(ex.Message); Popup(Alert.Failure, ex.Message); }
        Update();
    }
    void AddMarker()
    {
        if (movie == null || finishing || UpdateBlocked)
        {
            Tell(Local("Inicia una grabación para añadir marcadores.", "Start a recording to add markers."));
            return;
        }
        try
        {
            long ms = movie.MarkMoment();
            var detail = TimeLabel(ms) + "  ·  " + movieSource;
            Tell(Local("Marcador añadido  ·  ", "Marker added  ·  ") + detail);
            Popup(Alert.Marker, detail);
        }
        catch (Exception ex) { Tell(ex.Message); Popup(Alert.Failure, ex.Message); }
    }

    void MonitorMovie()
    {
        if (movie == null)
            return;
        movie.PrepareRecordingAudio();
        if (!checkingRecordingSpace && Environment.TickCount64 >= nextRecordingSpaceCheck)
        {
            nextRecordingSpaceCheck = Environment.TickCount64 + 5000;
            _ = CheckRecordingSpace(movie);
        }
        int id = 0;
        if (movieWindow != 0) GetWindowThreadProcessId(movieWindow, out id);
        if (movie.Ended && movie.Elapsed.TotalSeconds < 8 && manualProfile != null && !manualProfile.Codec.StartsWith("CPU") && (movieWindow == 0 || moviePid == id))
        {
            movie.Dispose();
            movie = null;
            try
            {
                manualProfile.Codec = "CPU H.264";
                movie = new Recorder(manualProfile, window: movieWindow, pid: moviePid, destination: cfg.Folder, quiet: Tones, microphoneMuted: microphoneMuted);
                Popup(Alert.Failure, Strings.Texto137);
            }
            catch (Exception ex) { Log.Write(Local("Grabación", "Recording"), ex); Tell(ex.Message); }
            Update();
            return;
        }
        if (movie.Ended || movie.AudioError != null || (movieWindow != 0 && id != moviePid))
        {
            EndMovie(movie.AudioError ?? Local("La fuente de grabación se cerró.", "Recording source closed."));
        }
    }
    async Task CheckRecordingSpace(Recorder recorder)
    {
        checkingRecordingSpace = true;
        try
        {
            bool enough = await Task.Run(recorder.HasFinalizationSpace);
            if (!enough && movie == recorder)
                EndMovie(Local("Grabación detenida por falta de espacio.", "Recording stopped because storage is running low."));
        }
        catch (Exception ex) { Log.Write("Recording storage", ex); }
        finally { checkingRecordingSpace = false; }
    }
    void EndMovie(string reason = "") => _ = SafeRun("EndMovie", () => EndMovieAsync(reason));
    async Task EndMovieAsync(string reason = "")
    {
        if (movie == null)
            return;
        var r = movie;
        movie = null;
        finishing = true;
        Tell(Local("Finalizando grabación…", "Finalizing recording…"));
        Update();
        try
        {
            var progress = new Progress<int>(percent =>
            {
                if (finishing) Tell(Local($"Finalizando grabación · {percent} %", $"Finalizing recording · {percent}%"));
            });
            string path = await Task.Run(() => r.Finish(progress));
            try { Saved(path, MediaKind.Movie); }
            catch (Exception ex) { Log.Write("Recording saved", ex); }
            Popup(Alert.MovieSaved, Path.GetFileName(path));
            if (reason != "")
                Tell(reason + Local(" Se guardó la parte disponible.", " Available footage saved."));
        }
        catch (Exception ex) { Log.Write("Recording.cs", ex); Tell(Strings.Texto138 + ex.Message); Popup(Alert.Failure, Notice.Text); }
        finally { finishing = false; Update(); if (closeAfter) { closeAfter = false; _ = Dispatcher.InvokeAsync(Quit); } }
    }
    static System.Drawing.Bitmap? SelectRegion()
    {
        using var selector = new RegionSelector();
        return selector.ShowDialog() == Forms.DialogResult.OK ? selector.Crop() : null;
    }

    internal static async Task<bool> CopyScreenshot(System.Drawing.Bitmap photo, Action<Forms.DataObject> publish)
    {
        try
        {
            var data = new Forms.DataObject();
            data.SetImage(photo);
            // Another application may briefly own the clipboard. Yield between attempts.
            for (int attempt = 0; ; attempt++)
            {
                try { publish(data); return true; }
                catch (ExternalException) when (attempt < 5) { await Task.Delay(50); }
            }
        }
        catch (Exception ex) { Log.Write("Clipboard", ex); return false; }
    }

    void Photo() => _ = SafeRun("Photo", () => PhotoAsync());
    async Task PhotoAsync()
    {
        if (selecting)
            return;
        selecting = true;
        bool restore = IsActive && WindowState != WindowState.Minimized;
        try
        {
            toast?.Dismiss();
            if (restore)
                Hide();
            await Task.Delay(160);
            using var photo = SelectRegion();
            if (photo == null) return;
            var folder = Directory.CreateDirectory(cfg.Folder);
            string path = Path.Combine(folder.FullName, Local("Foto - ", "Screenshot - ") + $"{DateTime.Now:yyyy-MM-dd HH-mm-ss} {Guid.NewGuid().ToString("N")[..6]}.png");
            await Task.Run(() => photo.Save(path, System.Drawing.Imaging.ImageFormat.Png));
            Saved(path, MediaKind.Photo);
            string detail = $"{photo.Width} × {photo.Height} px";
            if (cfg.CopyScreenshots)
            {
                bool copied = await CopyScreenshot(photo, data => Forms.Clipboard.SetDataObject(data, true, 0, 0));
                detail += copied ? Local(" · Copiada", " · Copied") :
                    Local(" · Guardada, no se pudo copiar", " · Saved, clipboard unavailable");
                if (!copied) Tell(detail);
            }
            Popup(Alert.PhotoSaved, detail);
        }
        catch (Exception e) { Tell(e.Message); Popup(Alert.Failure, e.Message); }
        finally { selecting = false; if (restore) { Show(); Activate(); } }
    }
}
