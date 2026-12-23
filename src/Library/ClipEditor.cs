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
    internal static async Task<string> ExportCut(FileInfo source, long start, long end, int volume, CancellationToken token, bool fast = false, bool cpu = false, int? microphone = null)
    {
        if (start < 0 || end - start < 100 || volume < 0 || volume > 200 || microphone is < 0 or > 200)
            throw new ArgumentException(Local("Selecciona al menos 0,1 segundos.", "Select at least 0.1 seconds."));
        string prefix = Category(source) == "Grabaciones" ? Local("Grabación - ", "Recording - ") : "";
        string result = Path.Combine(source.DirectoryName!, prefix + (Spanish ? $"Edición {DateTime.Now:yyyy-MM-dd HH-mm-ss} " : $"Edit {DateTime.Now:yyyy-MM-dd HH-mm-ss} ") + Guid.NewGuid().ToString("N")[..6] + ".mp4");
        var temp = result + ".tmp.mp4";
        static string Seconds(long ms) => (ms / 1000d).ToString("0.000", CultureInfo.InvariantCulture);

        var options = new ProcessStartInfo(Tools.Path("ffmpeg.exe"))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardError = true,
            ArgumentList = { "-nostdin", "-v", "error", "-ss", Seconds(start), "-i", source.FullName, "-t", Seconds(end - start), "-map", "0:v:0", "-c:v", "libx264", "-threads", "4", "-preset", "veryfast", "-crf", "18", "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", "-pix_fmt", "yuv420p", "-movflags", "+faststart" }
        };
        if (fast)
        {
            options.ArgumentList.Clear();
            foreach (var arg in new[] { "-nostdin", "-v", "error", "-ss", Seconds(start), "-i", source.FullName, "-t", Seconds(end - start), "-map", "0:v:0", "-map", "0:a?", "-c", "copy", "-avoid_negative_ts", "make_zero" })
                options.ArgumentList.Add(arg);
        }
        else if (!cpu)
        {
            var list = options.ArgumentList;
            list[list.IndexOf("libx264")] = "h264_nvenc";
            list[list.IndexOf("veryfast")] = "p4";
            list[list.IndexOf("-crf")] = "-cq";
        }
        if (!fast && microphone is int mic && (volume > 0 || mic > 0))
        {
            foreach (var arg in DeliveryCopy.Mix(volume, mic)) options.ArgumentList.Add(arg);
            foreach (var arg in new[] { "-c:a", "aac", "-b:a", "192k" }) options.ArgumentList.Add(arg);
        }
        else if (!fast && volume > 0)
        {
            foreach (var arg in new[] { "-map", "0:a?", "-c:a", "aac", "-b:a", "192k", "-af", "volume=" + volume + "/100" })
                options.ArgumentList.Add(arg);
        }
        else if (!fast)
            options.ArgumentList.Add("-an");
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
                return await ExportCut(source, start, end, volume, token, false, true, microphone);
            if (task.ExitCode != 0)
                throw new IOException(errors);
            File.Move(temp, result);
            if (!fast)
            {
                try
                {
                    StoreMarkers(new FileInfo(result), Markers(source).Where(ms => ms >= start && ms < end).Select(ms => ms - start));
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
        int Gain() => (int)gain.Value;
        string Stamp(long ms) => TimeLabel(ms) + "." + (ms % 1000).ToString("000");
        var strip = new Canvas { Height = 32, Background = ColorOf("#121314"), Cursor = Cursors.Hand, ClipToBounds = true, Margin = new(0, 6, 0, 8) };
        var selection = new Border { Height = 32, Background = ColorOf("#63502D") };
        var cursor = new Border { Width = 2, Height = 32, Background = ColorOf("#FFFFFF") };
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
        void Refresh()
        {
            if (player != mp || mp.Length <= 0)
                return;
            range.Text = (Spanish ? $"Inicio {Stamp(start)}    Fin {Stamp(end)}    Duración {Stamp(end - start)}" : $"Start {Stamp(start)}    End {Stamp(end)}    Length {Stamp(end - start)}");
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
                voice.Volume = (int)(volume.Value * (panel.IsVisible ? micGain.Value : 100) / 100);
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
            if (microphonePlayer == null && mp.Length > 0 && mp.AudioTrackCount > 1 && (dual || mp.AudioTrackCount >= 3))
            {
                var tracks = mp.AudioTrackDescription.Where(t => t.Id >= 0).ToArray();
                if (tracks.Length == 0 || mp.State is not (VLCState.Playing or VLCState.Paused)) return;
                if (tracks.Length != 2) return;
                ShowDual();
                mp.SetAudioTrack(tracks[0].Id);
                using var audio = new Media(engine, file.FullName, FromType.FromPath);
                audio.AddOption(":no-video");
                audio.AddOption(":audio-track=1");
                var second = microphonePlayer = new MediaPlayer(engine);
                second.Volume = 0;
                second.Play(audio);
                running = true;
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
            bool playing = mp.IsPlaying;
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
                if (tracks.Length != 2) return;
                if (voice.AudioTrack != tracks[1].Id) voice.SetAudioTrack(tracks[1].Id);
                Sound();
            }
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
        void Reset()
        {
            preview = false;
            start = 0;
            end = mp.Length;
            gain.Value = micGain.Value = 100;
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
            if (dual) return;
            try
            {
                var raw = await DeliveryCopy.Tool("ffprobe.exe", updates.Token, "-v", "error", "-select_streams", "a",
                    "-show_entries", "stream=index", "-of", "csv=p=0", file.FullName);
                if (player != mp || dual || !panel.IsVisible) return;
                int count = raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
                if (count == 2) ShowDual();
                else if (count == 1) Tell(Local("Solo hay una pista. Para separar PC y micrófono, activa ambos en Audio antes de capturar.",
                    "One audio track. Enable both PC and microphone in Audio before capturing to edit them separately."));
                else if (count == 0) Tell(Local("Este video no contiene audio.", "This video has no audio."));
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
        var write = Btn(Strings.Texto121, () => { }, true);
        var stop = Btn(Strings.Texto122, () => export?.Cancel());
        stop.Visibility = Visibility.Collapsed;
        bool fast = false;
        var mode = Choice(new[] { "Preciso", "Corte rápido sin recodificar" }, "Preciso", v => { fast = v != "Preciso"; micGain.IsEnabled = gain.IsEnabled = !fast; if (fast) { gain.Value = micGain.Value = 100; Tell(Local("Elige Preciso para cambiar los volúmenes.", "Choose Precise to adjust audio levels.")); } }, 215);
        var bottom = Pair(Line(audioName, gain, pcValue, micRow, mode), Line(stop, write));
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
            using var cancel = new CancellationTokenSource();
            export = cancel;
            editingPath = file.FullName;
            stop.Visibility = Visibility.Visible;
            strip.IsEnabled = controls.IsEnabled = micGain.IsEnabled = gain.IsEnabled = mode.IsEnabled = edit.IsEnabled = write.IsEnabled = false;
            write.Content = Local("Exportando…", "Exporting…");
            Tell(Strings.Texto126);
            string? saved = null;
            int version = playerVersion;
            try
            {
                int level = Gain();
                int? mic = dual ? (int)micGain.Value : null;
                long from = start, to = end;
                bool copy = fast;
                saved = await Task.Run(() => ExportCut(file, from, to, level, cancel.Token, copy, microphone: mic));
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
                    strip.IsEnabled = controls.IsEnabled = mode.IsEnabled = edit.IsEnabled = write.IsEnabled = true;
                    micGain.IsEnabled = gain.IsEnabled = !fast;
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
