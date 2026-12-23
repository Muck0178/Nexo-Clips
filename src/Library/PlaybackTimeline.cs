using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using LibVLCSharp.Shared;
namespace NexoClips;

internal sealed class PlaybackTimeline
{
    internal long? Pending { get; private set; }
    long? issuedAt;
    internal bool Issued => issuedAt.HasValue;
    internal static double Position(double x, double width, double thumb) =>
        Math.Clamp((x - thumb / 2) / Math.Max(1, width - thumb), 0, 1) * 1000;

    internal long Request(long time, long length)
    {
        issuedAt = null;
        long target = Math.Clamp(time, 0, Math.Max(0, length - 1));
        Pending = target;
        return target;
    }

    internal void MarkIssued(long now) => issuedAt = now;
    internal void Clear() { Pending = null; issuedAt = null; }

    internal bool Settled(long time, long now)
    {
        if (Pending is not long target) return true;
        if (issuedAt is not long issued) return false;
        if (now - issued < 1800 && (time < 0 || Math.Abs(time - target) > 450)) return false;
        Clear();
        return true;
    }
}

public partial class MainWindow
{
    void BindTimeline(MediaPlayer mp, Slider seek, Button play, Slider volume, TextBlock clock,
        Func<double> audibleVolume, out Action<long,bool> jump, out Func<bool> seeking)
    {
        bool moving = false, restart = false, pauseAfterRestart = false;
        var timeline = new PlaybackTimeline();
        long duration = 0;
        long requestTime = 0, retryPausedAt = 0;
        long renderedSecond = -1, renderedLength = -1;
        System.Windows.Automation.AutomationProperties.SetName(seek, Local("Posición del vídeo", "Video position"));
        long Length()
        {
            long length = mp.Length;
            if (length > 0) duration = length;
            return duration;
        }
        // VLC opens asynchronously after EOF. Wait for a seekable input.
        void ApplyTarget()
        {
            if (timeline.Pending is not long target || timeline.Issued ||
                mp.State is not (VLCState.Playing or VLCState.Paused) || !mp.IsSeekable) return;
            // On a fresh VLC input a pause can discard the preceding seek.
            // Pause first and issue the seek only once VLC acknowledges it.
            if (restart && pauseAfterRestart && mp.State != VLCState.Paused)
            {
                mp.SetPause(true);
                return;
            }
            retryPausedAt = restart && pauseAfterRestart ? Environment.TickCount64 + 420 : 0;
            restart = false;
            mp.Time = target;
            timeline.MarkIssued(Environment.TickCount64);
        }
        void Jump(long ms, bool playSelection = false)
        {
            if (mp != player || Length() <= 0) return;
            requestTime = Environment.TickCount64;
            long target = timeline.Request(ms, duration);
            seek.Value = 1000d * target / duration;
            if (mp.State == VLCState.Ended && !restart)
            {
                restart = true;
                pauseAfterRestart = !playSelection;
                mp.Stop();
                mp.Play();
            }
            if (playSelection) pauseAfterRestart = false;
            ApplyTarget();
        }
        jump = Jump;
        seeking = () => timeline.Pending != null;
        playbackKey = key =>
        {
            if (player != mp || moving) return;
            if (key == Key.Space) play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else if (key == Key.M) volume.Value = volume.Value > 0 ? 0 : audibleVolume();
            else if (Length() > 0)
            {
                long current = timeline.Pending ?? (mp.State == VLCState.Ended ? duration : Math.Max(0, mp.Time));
                Jump(current + (key == Key.Left ? -5000 : 5000));
            }
        };
        void PointTo(MouseEventArgs e)
        {
            if (seek.Template.FindName("PART_Track", seek) is Track track)
                seek.Value = PlaybackTimeline.Position(e.GetPosition(track).X, track.ActualWidth, track.Thumb?.ActualWidth ?? 0);
        }
        void FinishDrag()
        {
            if (!moving) return;
            moving = false;
            if (seek.IsMouseCaptured) seek.ReleaseMouseCapture();
            if (player == mp && Length() > 0) Jump((long)Math.Round(seek.Value * duration / 1000));
        }
        seek.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (player != mp || Length() <= 0) return;
            e.Handled = true;
            seek.Focus();
            moving = seek.CaptureMouse();
            if (moving) PointTo(e);
        };
        seek.PreviewMouseMove += (_, e) => { if (moving) PointTo(e); };
        seek.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!moving) return;
            e.Handled = true;
            PointTo(e);
            FinishDrag();
        };
        seek.LostMouseCapture += (_, _) => FinishDrag();
        seek.PreviewKeyDown += (_, e) =>
        {
            if (player != mp || Keyboard.Modifiers != ModifierKeys.None || moving) return;
            if (e.Key is Key.Left or Key.Right or Key.Space or Key.M)
            {
                if (!e.IsRepeat || e.Key is Key.Left or Key.Right) playbackKey?.Invoke(e.Key);
            }
            else if (e.Key is Key.Home or Key.End) Jump(e.Key == Key.Home ? 0 : Length());
            else if (e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown)
                playbackKey?.Invoke(e.Key is Key.Up or Key.PageUp ? Key.Right : Key.Left);
            else return;
            e.Handled = true;
        };
        playback!.Tick += (_, _) =>
        {
            if (mp != player) return;
            if (!moving && Length() > 0)
            {
                // An unavailable input must not keep the timeline or microphone waiting forever.
                if (timeline.Pending != null && !timeline.Issued && Environment.TickCount64 - requestTime >= 5000)
                {
                    timeline.Clear();
                    restart = false;
                    seek.Value = 1000d * Math.Max(0, mp.Time) / duration;
                    Tell(Local("No se pudo cambiar la posición del vídeo.", "Could not seek in this video."));
                }
                ApplyTarget();
                var state = mp.State;
                if (state == VLCState.Ended && !restart)
                {
                    timeline.Clear();
                    seek.Value = 1000;
                }
                else if (state is VLCState.Playing or VLCState.Paused)
                {
                    long time = mp.Time;
                    if (state == VLCState.Paused && retryPausedAt != 0 && Environment.TickCount64 >= retryPausedAt &&
                        timeline.Pending is long pending && Math.Abs(time - pending) > 450)
                    {
                        retryPausedAt = 0;
                        mp.Time = pending;
                    }
                    if (timeline.Settled(time, Environment.TickCount64) && mp.IsPlaying && time >= 0)
                        seek.Value = 1000d * time / duration;
                }
            }
            long position = (long)(seek.Value * duration / 1000);
            if (renderedSecond != position / 1000 || renderedLength != duration)
            {
                renderedSecond = position / 1000;
                renderedLength = duration;
                clock.Text = TimeLabel(position) + " / " + TimeLabel(duration);
            }
        };
    }
}
