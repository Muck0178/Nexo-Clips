using System.Globalization;
using System.Threading;
using System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using LibVLCSharp.Shared;
namespace NexoClips;

public partial class MainWindow
{
    CancellationTokenSource? export;
    string? editingPath;
    internal static async Task<string> ExportCut(FileInfo source, long start, long end, int volume, CancellationToken token, bool fast = false, bool cpu = false, int? microphone = null, IReadOnlyList<SpeedSection>? speed = null, int height = 0)
    {
        if (start < 0 || end - start < 100 || volume < 0 || volume > 200 || microphone is < 0 or > 200)
            throw new ArgumentException(Local("Selecciona al menos 0,1 segundos.", "Select at least 0.1 seconds."));
        string prefix = Category(source) == "Grabaciones" ? Local("Grabación - ", "Recording - ") : "";
        string result = Path.Combine(source.DirectoryName!, prefix + (Spanish ? $"Edición {DateTime.Now:yyyy-MM-dd HH-mm-ss} " : $"Edit {DateTime.Now:yyyy-MM-dd HH-mm-ss} ") + Guid.NewGuid().ToString("N")[..6] + ".mp4");
        var temp = result + ".tmp.mp4";
        var plan = SpeedSection.Plan(start, end, speed ?? []);
        bool retime = plan.Any(span => span.Percent != 100);
        if (fast && (retime || height != 0 || volume != 100 || microphone is not (null or 100)))
            throw new ArgumentException(Local("Los cambios requieren exportar en calidad alta.", "These edits require a high quality export."));
        var duration = plan.Sum(span => span.Duration);
        var rawDuration = await DeliveryCopy.Tool("ffprobe.exe", token, "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", source.FullName);
        double length = double.TryParse(rawDuration.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed)
            ? Math.Max(end / 1000d, parsed) : end / 1000d;
        long proportional = (long)Math.Ceiling(source.Length / length * Math.Min(length, (end - start) / 1000d + 1));
        var estimate = fast ? proportional : Math.Max((long)(proportional * Math.Max(1, duration / (end - start))), (long)(duration * (height >= 2160 ? 6500 : height >= 1440 ? 4300 : 2800)));
        MediaSpace.Require(source.DirectoryName!, estimate);
        static string Seconds(double ms) => SpeedSection.Seconds(ms);
        string filter = height == 0 ? "pad=ceil(iw/2)*2:ceil(ih/2)*2" :
            $"scale=w='if(lt(iw,ih),{height},{height * 16 / 9})':h='if(lt(iw,ih),{height * 16 / 9},{height})':force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos";

        var options = new ProcessStartInfo(Tools.Path("ffmpeg.exe"))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardError = true,
            ArgumentList = { "-nostdin", "-v", "error", "-ss", Seconds(start), "-i", source.FullName }
        };
        void Add(params string[] args) { foreach (var arg in args) options.ArgumentList.Add(arg); }
        if (fast)
        {
            options.ArgumentList.Clear();
            foreach (var arg in new[] { "-nostdin", "-v", "error", "-ss", Seconds(start), "-i", source.FullName, "-t", Seconds(end - start), "-map", "0:v:0", "-map", "0:a?", "-c", "copy", "-avoid_negative_ts", "make_zero" })
                options.ArgumentList.Add(arg);
        }
        else
        {
            var tracks = await ClipAudio.Inspect(source.FullName, token);
            bool addAudio = tracks.Count > 0 && (volume > 0 || microphone > 0);
            var graph = new List<string>();
            if (addAudio && tracks.HasIsolatedTracks && (microphone is int || !tracks.HasDefaultMix))
            {
                graph.Add($"[0:a:{tracks.Pc}]volume={volume}/100[pc]");
                graph.Add($"[0:a:{tracks.Mic}]volume={microphone ?? volume}/100" +
                    (tracks.HasDefaultMix ? ",pan=stereo|c0=c0|c1=c0" : "") + "[mic]");
                graph.Add("[pc][mic]amix=inputs=2:normalize=0,alimiter=limit=0.98:level=false:latency=true[audio]");
            }
            else if (addAudio)
                graph.Add($"[0:a:0]volume={volume}/100[audio]");
            if (retime)
            {
                int input = options.ArgumentList.IndexOf("-i");
                options.ArgumentList.Insert(input, Seconds(end - start));
                options.ArgumentList.Insert(input, "-t");
                Add("-filter_complex_threads", "2");
                if (addAudio)
                    graph.Add($"[audio]aresample=async=1:first_pts=0,apad,asplit={plan.Length}" +
                        string.Concat(plan.Select((_,i) => $"[source{i}]")));
                for (int i = 0; i < plan.Length; i++)
                {
                    var span = plan[i];
                    string bounds = $"start={Seconds(span.Start - start)}:end={Seconds(span.End - start)}";
                    string rate = SpeedSection.Number(span.Percent / 100d);
                    graph.Add($"[0:v:0]trim={bounds},settb=AVTB,setpts=(PTS-STARTPTS)/{rate},fps=fps=source_fps," +
                        $"tpad=stop_mode=clone:stop_duration=0.1,trim=duration={Seconds(span.Duration)}[v{i}]");
                    if (addAudio)
                        graph.Add($"[source{i}]atrim={bounds},asetpts=PTS-STARTPTS,atempo={rate},apad,atrim=duration={Seconds(span.Duration)}[a{i}]");
                }
                string inputs = string.Concat(plan.Select((_,i) => addAudio ? $"[v{i}][a{i}]" : $"[v{i}]"));
                graph.Add($"{inputs}concat=n={plan.Length}:v=1:a={(addAudio ? 1 : 0)}[joined]" + (addAudio ? "[sound]" : ""));
                graph.Add("[joined]" + filter + "[video]");
                Add("-map", "[video]", "-fps_mode", "vfr");
                if (addAudio) Add("-map", "[sound]");
            }
            else
            {
                Add("-map", "0:v:0", "-vf", filter, "-t", Seconds(end - start));
                if (addAudio) Add("-map", "[audio]");
            }
            if (graph.Count > 0) Add("-filter_complex", string.Join(";", graph));
            if (addAudio) Add("-c:a", "aac", "-b:a", "192k");
            Add("-c:v", cpu ? "libx264" : "h264_nvenc", "-threads", "4", "-preset", cpu ? "veryfast" : "p4",
                cpu ? "-crf" : "-cq", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart");
        }
        options.ArgumentList.Add(temp);
        try
        {
            token.ThrowIfCancellationRequested();
            using var task = Process.Start(options)!;
            using var registration = token.Register(() => { try { task.Kill(); } catch { } });
            var errors = await task.StandardError.ReadToEndAsync();
            await task.WaitForExitAsync();
            token.ThrowIfCancellationRequested();
            if (task.ExitCode != 0 && !fast && !cpu)
                return await ExportCut(source, start, end, volume, token, false, true, microphone, speed, height);
            if (task.ExitCode != 0)
                throw new IOException(errors);
            File.Move(temp, result);
            if (!fast)
            {
                try
                {
                    StoreMarkers(new FileInfo(result), Markers(source).Where(ms => ms >= start && ms < end).Select(ms => SpeedSection.Retimed(ms, plan)));
                }
                catch (Exception ex) { Log.Write("Export markers", ex); }
            }
            return result;
        }
        finally { try { File.Delete(temp); } catch { } }
    }
    void CutControls(FileInfo file, MediaPlayer mp, Slider seek, Slider volume, LibVLCSharp.WPF.VideoView screen, Button edit, LibVLC engine, Action<long, bool> jump, Func<bool> seeking)
    {
        var c = Card();
        var panel = (Border)c.Parent;
        panel.Visibility = Visibility.Collapsed;
        long start = 0, end = 0;
        bool preview = false;
        var range = Mono("", 14, accent);
        Slider Level() => new() { Minimum = 0, Maximum = 200, Value = 100, Width = 92,
            VerticalAlignment = VerticalAlignment.Center, IsSnapToTickEnabled = true, TickFrequency = 1 };
        var gain = Level();
        var micGain = Level();
        var audioName = T(Strings.Texto124, 13, dim);
        var pcValue = Mono("100%", 12, accent);
        var micValue = Mono("100%", 12, accent);
        pcValue.Width = micValue.Width = 38;
        System.Windows.Automation.AutomationProperties.SetName(gain, Strings.Texto124);
        System.Windows.Automation.AutomationProperties.SetName(micGain, Local("Micrófono", "Microphone"));
        var micRow = Line(T("Mic", 13, dim), micGain, micValue);
        micRow.Visibility = Visibility.Collapsed;
        bool dual = false;
        ClipAudio layout = default;
        bool inspected = false;
        var sections = new List<SpeedSection>();
        float previewRate = 1;
        int Gain() => (int)gain.Value;
        string Stamp(long ms) => TimeLabel(ms) + "." + (ms % 1000).ToString("000");
        var strip = new Canvas { Height = 32, Background = ColorOf("#121314"), Cursor = Cursors.Hand, ClipToBounds = true, Margin = new(0, 6, 0, 8) };
        var selection = new Border { Height = 32, Background = ColorOf("#63502D") };
        var cursor = new Border { Width = 2, Height = 32, Background = ColorOf("#FFFFFF") };
        var speedLane = new Canvas
        {
            Height = 28, Margin = new(16, 0, 16, 9), Background = ColorOf("#303235"),
            ClipToBounds = true, Visibility = Visibility.Collapsed
        };
        Action<int>? selectSpeed = null;
        strip.Children.Add(selection);
        Border Grip(string sign)
        {
            var label = Mono(sign, 16, "#111111");
            label.HorizontalAlignment = HorizontalAlignment.Center;
            var handle = new Border { Width = 16, Height = 32, Background = ColorOf(accent), Cursor = Cursors.SizeWE, Child = label };
            strip.Children.Add(handle);
            return handle;
        }
        var left = Grip("[");
        var right = Grip("]");
        strip.Children.Add(cursor);
        int drag = 0;
        long settling = 0;
        double WidthPx() => Math.Max(1, strip.ActualWidth - 32);
        void DrawSpeedLane()
        {
            speedLane.Children.Clear();
            speedLane.Visibility = sections.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (sections.Count == 0 || speedLane.ActualWidth <= 0 || mp.Length <= 0) return;
            for (int i = 0; i < sections.Count; i++)
            {
                int index = i;
                var part = sections[i];
                string rate = part.Percent == 50 ? "×0.5" : part.Percent == 200 ? "×2" : "×1";
                var span = Btn(rate, () => selectSpeed?.Invoke(index));
                span.Padding = new(1, 0, 1, 0);
                span.BorderBrush = ColorOf(accent);
                span.Background = ColorOf(part.Percent == 100 ? "#202123" : "#634718");
                span.Height = 28;
                span.Width = Math.Max(1, speedLane.ActualWidth * (part.End - part.Start) / mp.Length);
                span.ToolTip = $"{Stamp(part.Start)} – {Stamp(part.End)}  ·  {rate}";
                System.Windows.Automation.AutomationProperties.SetName(span, (string)span.ToolTip);
                Canvas.SetLeft(span, speedLane.ActualWidth * part.Start / mp.Length);
                speedLane.Children.Add(span);
            }
        }
        speedLane.SizeChanged += (_, e) => { if (e.WidthChanged) DrawSpeedLane(); };
        void Refresh()
        {
            if (player != mp || mp.Length <= 0)
                return;
            long duration = sections.Count > 0 ? (long)Math.Round(SpeedSection.Plan(start, end, sections).Sum(span => span.Duration)) : end - start;
            range.Text = (Spanish ? $"Inicio {Stamp(start)}    Fin {Stamp(end)}    Salida {Stamp(duration)}" : $"Start {Stamp(start)}    End {Stamp(end)}    Output {Stamp(duration)}");
            double a = WidthPx() * start / mp.Length, b = WidthPx() * end / mp.Length;
            Canvas.SetLeft(left, a);
            Canvas.SetLeft(right, b + 16);
            Canvas.SetLeft(selection, a + 16);
            selection.Width = Math.Max(0, b - a);
            Canvas.SetLeft(cursor, 16 + WidthPx() * seek.Value / 1000);
        }
        void Sound()
        {
            if (player != mp) return;
            pcValue.Text = $"{gain.Value:0}%";
            micValue.Text = $"{micGain.Value:0}%";
            mp.Volume = (int)(volume.Value * (panel.IsVisible ? gain.Value : 100) / 100);
            if (microphonePlayer is { } voice)
                voice.Volume = layout.HasDefaultMix && !panel.IsVisible ? 0 : (int)(volume.Value * (panel.IsVisible ? micGain.Value : 100) / 100);
        }
        gain.ValueChanged += (_, _) => Sound();
        micGain.ValueChanged += (_, _) => Sound();
        // VLC selects one audio stream per player. Only open an audio-only decoder
        // for two-track clips, and follow the main player's transport.
        bool running = false;
        void ShowDual()
        {
            dual = true;
            audioName.Text = "PC";
            System.Windows.Automation.AutomationProperties.SetName(gain, "PC");
            micRow.Visibility = Visibility.Visible;
        }
        long lastTime = -1;
        playback!.Tick += (_, _) =>
        {
            if (player != mp) return;
            if (mp.Length > 0 && mp.State is VLCState.Playing or VLCState.Paused)
            {
                var tracks = mp.AudioTrackDescription.Where(t => t.Id >= 0).ToArray();
                if (tracks.Length == 2 && !inspected) layout = new(2, false);
                if (tracks.Length == layout.Count && layout.HasIsolatedTracks)
                {
                    ShowDual();
                    int mainTrack = layout.HasDefaultMix && !panel.IsVisible ? 0 : layout.Pc;
                    if (mp.AudioTrack != tracks[mainTrack].Id) mp.SetAudioTrack(tracks[mainTrack].Id);
                    if (microphonePlayer == null && (!layout.HasDefaultMix || panel.IsVisible))
                    {
                        using var audio = new Media(engine, file.FullName, FromType.FromPath);
                        audio.AddOption(":no-video");
                        audio.AddOption(":audio-track=" + layout.Mic);
                        var second = microphonePlayer = new MediaPlayer(engine);
                        second.Volume = 0;
                        second.Play(audio);
                        running = true;
                    }
                }
            }
            if (microphonePlayer is not { } voice) return;
            if (voice.State is VLCState.Opening or VLCState.Buffering) return;
            if (seeking())
            {
                if (running) voice.SetPause(true);
                running = false;
                lastTime = -1;
                return;
            }
            var current = mp.Time;
            bool playing = mp.IsPlaying && (!layout.HasDefaultMix || panel.IsVisible);
            if (voice.State == VLCState.Ended)
            {
                if (playing && current < mp.Length - 250)
                {
                    voice.Stop();
                    voice.Play();
                    running = true;
                    lastTime = -1;
                }
                return;
            }
            if (lastTime < 0)
            {
                var tracks = voice.AudioTrackDescription.Where(t => t.Id >= 0).ToArray();
                if (tracks.Length != layout.Count) return;
                if (voice.AudioTrack != tracks[layout.Mic].Id) voice.SetAudioTrack(tracks[layout.Mic].Id);
                Sound();
            }
            if (Math.Abs(voice.Rate - previewRate) >= .01f) voice.SetRate(previewRate);
            if (running != playing || lastTime < 0 || current < lastTime ||
                current - lastTime > 500 || Math.Abs(voice.Time - current) > 380)
                voice.Time = Math.Max(0, current);
            if (running != playing) voice.SetPause(!playing);
            running = playing;
            lastTime = current;
        };
        volume.ValueChanged += (_, _) => Sound();
        void Scrub(double x)
        {
            if (mp.Length < 100)
                return;
            long ms = (long)Math.Round(Math.Clamp((x - 16) / WidthPx(), 0, 1) * mp.Length);
            if (drag == 1)
                ms = start = Math.Min(ms, end - 100);
            if (drag == 2)
                ms = end = Math.Max(ms, start + 100);
            seek.Value = 1000d * ms / mp.Length;
            Refresh();
        }
        strip.SizeChanged += (_, _) => Refresh();
        seek.ValueChanged += (_, _) => { if (panel.IsVisible) Canvas.SetLeft(cursor, 16 + WidthPx() * seek.Value / 1000); };
        strip.MouseLeftButtonDown += (_, e) =>
        {
            preview = false;
            mp.SetPause(true);
            var x = e.GetPosition(strip).X;
            drag = x <= Canvas.GetLeft(left) + 16 && x >= Canvas.GetLeft(left) ? 1 : x >= Canvas.GetLeft(right) && x <= Canvas.GetLeft(right) + 16 ? 2 : 3;
            strip.CaptureMouse();
            if (drag == 3)
                Scrub(x);
        };
        strip.MouseMove += (_, e) => { if (drag != 0 && e.LeftButton == MouseButtonState.Pressed) Scrub(e.GetPosition(strip).X); };
        strip.MouseLeftButtonUp += (_, _) =>
        {
            if (drag == 0)
                return;
            drag = 0;
            strip.ReleaseMouseCapture();
            jump((long)Math.Round(seek.Value * mp.Length / 1000), false);
        };
        strip.LostMouseCapture += (_, _) => drag = 0;
        seek.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, _) =>
        {
            if (mp == player && panel.IsVisible) { preview = false; mp.SetPause(true); }
        }), true);
        c.Children.Add(Pair(T(Strings.Texto113, 13, dim), range));
        c.Children.Add(strip);
        c.Children.Add(speedLane);
        var (speedEditor, resetSections, focusSpeed) = BuildSpeedEditor(sections, () => mp.Length,
            () => (long)Math.Round(seek.Value * mp.Length / 1000), () => { DrawSpeedLane(); Refresh(); });
        selectSpeed = focusSpeed;
        void Reset()
        {
            preview = false;
            start = 0;
            end = mp.Length;
            gain.Value = micGain.Value = 100;
            resetSections();
            Refresh();
            mp.Volume = (int)volume.Value;
        }
        void Mark(bool first)
        {
            long pos = (long)Math.Round(seek.Value * mp.Length / 1000);
            if ((first ? end - pos : pos - start) < 100)
            {
                Tell(Strings.Texto114);
                return;
            }
            if (first)
                start = pos;
            else
                end = pos;
            preview = false;
            Refresh();
        }
        void ResizeVideo() => screen.Height = panel.Visibility == Visibility.Visible
            ? Math.Clamp(ActualHeight - 658, 104, 650)
            : Math.Clamp(ActualHeight - 422, 200, 760);
        SizeChangedEventHandler resize = (_, _) => ResizeVideo();
        SizeChanged += resize;
        screen.Unloaded += (_, _) => SizeChanged -= resize;
        async Task InspectAudio()
        {
            if (inspected) return;
            inspected = true;
            try
            {
                var result = await ClipAudio.Inspect(file.FullName, updates.Token);
                if (player != mp) return;
                layout = result;
                if (result.HasIsolatedTracks) ShowDual();
                else if (panel.IsVisible && result.Count == 1) Tell(Local("Solo hay una pista. Para separar PC y micrófono, activa ambos en Audio antes de capturar.",
                    "One audio track. Enable both PC and microphone in Audio before capturing to edit them separately."));
                else if (panel.IsVisible && result.Count == 0) Tell(Local("Este video no contiene audio.", "This video has no audio."));
            }
            catch (Exception ex) { Log.Write("Audio tracks", ex); }
        }
        edit.Click += (_, _) =>
        {
            if (panel.Visibility == Visibility.Visible)
            {
                panel.Visibility = Visibility.Collapsed;
                edit.Content = Local("Editar", "Edit");
                Heading.Text = Local("Vista previa", "Preview");
                ResizeVideo();
                preview = false;
                Sound();
                return;
            }
            if (mp.Length <= 0)
            {
                Tell(Strings.Texto115);
                return;
            }
            if (end == 0)
                Reset();
            mp.SetPause(true);
            panel.Visibility = Visibility.Visible;
            edit.Content = Local("Cerrar editor", "Close editor");
            Heading.Text = Local("Editar video", "Edit video");
            ResizeVideo();
            Refresh();
            Sound();
            Tell(Strings.Texto116);
            _ = InspectAudio();
        };
        _ = InspectAudio();
        var listen = Btn(Strings.Texto117, () =>
        {
            if (mp != player || end <= start) return;
            jump(start, true);
            settling = Environment.TickCount64 + 120;
            preview = true;
            Sound();
            mp.SetPause(false);
        });
        playback!.Tick += (_, _) =>
        {
            float rate = preview ? sections.Find(s => mp.Time >= s.Start && mp.Time < s.End).Percent / 100f : 1;
            if (rate == 0) rate = 1;
            if (player == mp && rate != previewRate)
            {
                mp.SetRate(rate);
                microphonePlayer?.SetRate(rate);
                previewRate = rate;
            }
            if (!preview || player != mp || seeking() || Environment.TickCount64 < settling)
                return;
            if (mp.Time >= end || mp.State == VLCState.Ended)
            {
                mp.SetPause(true);
                preview = false;
                seek.Value = end * 1000d / Math.Max(1, mp.Length);
            }
        };
        var controls = Line(Btn(Strings.Texto118, () => Mark(true)), Btn(Strings.Texto119, () => Mark(false)), listen, Btn(Strings.Texto120, Reset));
        c.Children.Add(controls);
        c.Children.Add(speedEditor);
        var write = Btn(Strings.Texto121, () => { }, true);
        var stop = Btn(Strings.Texto122, () => export?.Cancel());
        stop.Visibility = Visibility.Collapsed;
        var bottom = Pair(Line(audioName, gain, pcValue, micRow), Line(stop, write));
        bottom.Margin = new(0, 8, 0, 0);
        c.Children.Add(bottom);
        write.Click += async (_, _) =>
        {
            if (player != mp) return;
            if (export != null)
            {
                Tell(Strings.Texto125);
                return;
            }
            mp.SetPause(true);
            preview = false;
            int level = Gain();
            int? mic = dual ? (int)micGain.Value : null;
            long from = start, to = end;
            var speed = sections.ToArray();
            bool canCopy = level == 100 && (mic is null or 100) &&
                !SpeedSection.Plan(from, to, speed).Any(part => part.Percent != 100);
            uint width = 0, height = 0;
            mp.Size(0, ref width, ref height);
            var quality = AskExportQuality(canCopy, width, height);
            if (quality == null || player != mp) return;
            using var cancel = new CancellationTokenSource();
            export = cancel;
            editingPath = file.FullName;
            stop.Visibility = Visibility.Visible;
            strip.IsEnabled = controls.IsEnabled = speedEditor.IsEnabled = micGain.IsEnabled = gain.IsEnabled = edit.IsEnabled = write.IsEnabled = false;
            write.Content = Local("Exportando…", "Exporting…");
            Tell(Strings.Texto126);
            string? saved = null;
            int version = playerVersion;
            try
            {
                bool copy = quality == ExportQuality.Original;
                saved = await Task.Run(() => ExportCut(file, from, to, level, cancel.Token, copy, microphone: mic, speed: speed, height: copy ? 0 : (int)quality));
            }
            catch (OperationCanceledException) { Tell(Strings.Texto128); }
            catch (Exception ex) { Log.Write("ClipEditor.cs", ex); Tell(Strings.Texto129 + ex.Message); }
            finally
            {
                export = null;
                editingPath = null;
                if (version == playerVersion)
                {
                    stop.Visibility = Visibility.Collapsed;
                    strip.IsEnabled = controls.IsEnabled = speedEditor.IsEnabled = edit.IsEnabled = write.IsEnabled = true;
                    micGain.IsEnabled = gain.IsEnabled = true;
                    write.Content = Strings.Texto121;
                }
            }
            if (saved == null) return;
            Tell(Strings.Texto127 + Path.GetFileName(saved));
            // A finished file stays a success even if refreshing the library fails.
            if (version == playerVersion && player == mp)
            {
                favoritesOnly = false;
                filter = "Todos";
                sort = "Fecha";
                searchText = "";
                libraryPage = 0;
                try { ShowPage(4); }
                catch (Exception ex) { Log.Write("Library refresh", ex); }
            }
        };
    }
}
