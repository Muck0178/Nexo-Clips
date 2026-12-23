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
    internal static async Task<string> FinalizeMedia(string movieDir, Profile p, int[] volumes, bool live = false)
    {
        var video = Path.Combine(movieDir, "video.ts");
        if (!live)
        {
            p.Name = Local("Recuperada", "Recovered");
            p.Container = "mp4";
        }
        var output = Path.Combine(Path.GetDirectoryName(movieDir)!, Local("Grabación - ", "Recording - ") + $"{p.Name} {DateTime.Now:yyyy-MM-dd HH-mm-ss} {Guid.NewGuid().ToString("N")[..6]}.{p.Container}");
        var tmp = Path.Combine(movieDir, Guid.NewGuid().ToString("N") + ".final." + p.Container);
        var args = $"-i \"{video}\" ";
        string graph = "";
        for (int i = 0; i < volumes.Length; i++)
        {

            var raw = Path.Combine(movieDir, i + ".raw");
            if (new FileInfo(raw).Length == 0)
                await File.WriteAllBytesAsync(raw, new byte[1024]);
            var channels = i == 0 && p.Desktop > 0 ? 2 : 1;
            args += $"-f f32le -ar 48000 -ac {channels} -i \"{raw}\" ";
            graph += $"[{i + 1}:a]volume={volumes[i]}/100,apad[a{i}];";
        }
        if (volumes.Length == 2)
            args += $"-filter_complex \"{graph.TrimEnd(';')}\" -map \"[a0]\" -map \"[a1]\" -metadata:s:a:0 title=PC -metadata:s:a:0 handler_name=PC -metadata:s:a:1 title=Mic -metadata:s:a:1 handler_name=Mic -disposition:a:0 default -disposition:a:1 0 -c:a aac -b:a 192k -shortest ";
        else if (volumes.Length > 0)
            args += "-filter_complex \"" + graph + "[a0]anull" + "\" -c:a aac -b:a 192k -shortest ";
        using var mux = Run(args + $"-map 0:v -c:v copy \"{tmp}\"", false);
        var error = await mux.StandardError.ReadToEndAsync();
        await mux.WaitForExitAsync();
        if (mux.ExitCode != 0)
            throw new IOException(error);
        File.Move(tmp, output);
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
    public async Task<string> Finish()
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
                    await proc.StandardInput.WriteLineAsync("q");
                    await proc.StandardInput.FlushAsync();
                }
                catch (IOException) { }
                try
                {
                    await proc.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
                }
                catch (TimeoutException) { proc.Kill(); await proc.WaitForExitAsync(); }
            }
            string err = await movieErrors!;
            if (!File.Exists(video) || new FileInfo(video).Length == 0)
                throw new IOException(string.IsNullOrWhiteSpace(err) ? Local("No se recibieron fotogramas.", "No frames received.") : err);
            foreach (var item in audio)
                item.sound.EndTrack();
            return await FinalizeMedia(movieDir, p, audio.Select(x => x.volume).ToArray(), true);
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
            var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(cfg.Folder))!).AvailableFreeSpace;
            long minimum = (long)((p.Rate * 125000L * 1.1 + (p.Mic > 0 ? 192000 : 0) + (p.Desktop > 0 ? 384000 : 0)) * 60 * 2);
            if (free < minimum)
                throw new IOException(Local("Espacio insuficiente para un minuto de grabación y su exportación.", "Not enough space for one minute of recording and export."));
            if (free < 5L * 1024 * 1024 * 1024 && MessageBox.Show(Local("Quedan menos de 5 GB. ¿Continuar grabando?", "Less than 5 GB left. Keep recording?"), "Nexo Clips", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            manualProfile = p with
            {
            };
            movie = new Recorder(manualProfile, window: movieWindow, pid: moviePid, destination: cfg.Folder, quiet: Tones);
            capture.Movie = MovieState.Recording;
            movieSource = p.Exe == "" ? "Monitor " + (p.Monitor + 1) : p.Name;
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
        int id = 0;
        if (movieWindow != 0) GetWindowThreadProcessId(movieWindow, out id);
        if (movie.Ended && movie.Elapsed.TotalSeconds < 8 && manualProfile != null && !manualProfile.Codec.StartsWith("CPU") && (movieWindow == 0 || moviePid == id))
        {
            movie.Dispose();
            movie = null;
            try
            {
                manualProfile.Codec = "CPU H.264";
                movie = new Recorder(manualProfile, window: movieWindow, pid: moviePid, destination: cfg.Folder, quiet: Tones);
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
    void EndMovie(string reason = "") => _ = SafeRun("EndMovie", () => EndMovieAsync(reason));
    async Task EndMovieAsync(string reason = "")
    {
        if (movie == null)
            return;
        var r = movie;
        movie = null;
        finishing = true;
        Update();
        try
        {
            string path = await r.Finish();
            Saved(path, MediaKind.Movie);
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
