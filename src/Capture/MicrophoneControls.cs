using System.Windows.Automation;
using System.Windows.Controls;

namespace NexoClips;

public partial class MainWindow
{
    bool microphoneMuted;
    Button? micControl;
    Button transportMic = null!;
    long nextMicStatus;

    Profile MicProfile() => running ?? (movie != null ? manualProfile : null) ?? Target() ?? Current;

    void RefreshMicControl(Button button, bool iconOnly = false)
    {
        var profile = MicProfile();
        bool attached = rec?.HasMicrophone == true || movie?.HasMicrophone == true;
        bool unavailable = rec?.MicrophoneUnavailable != null || movie?.MicrophoneUnavailable != null;
        string text = microphoneMuted ? Local("Mic silenciado", "Mic muted") :
            unavailable ? Local("Mic no disponible", "Mic unavailable") :
            attached && !(rec?.MicrophoneSignal == true || movie?.MicrophoneSignal == true) ? Local("Mic sin señal reciente", "Mic: no recent signal") :
            (attached || profile.Mic > 0) ? Local("Mic activo", "Mic on") : Local("Mic desactivado", "Mic off");
        bool enabled = attached || rec == null && movie == null && profile.Mic > 0;
        string action = enabled ? microphoneMuted ? Local("Reactivar micrófono", "Unmute microphone") :
            Local("Silenciar micrófono", "Mute microphone") : Local("Activar micrófono", "Enable microphone");
        string sources = rec != null && movie != null
            ? $" · {Local("Clips", "Replay")} {running?.Name} {(rec.HasMicrophone ? "✓" : "×")} · REC {movieSource} {(movie.HasMicrophone ? "✓" : "×")}"
            : "";
        if (iconOnly)
        {
            ((TextBlock)button.Content).Text = microphoneMuted || !enabled ? "\uE74F" : "\uE720";
            ((TextBlock)button.Content).Foreground = ColorOf(microphoneMuted || enabled ? accent : dim);
        }
        else button.Content = text;
        button.Foreground = ColorOf(microphoneMuted || attached ? accent : dim);
        button.ToolTip = text + " · " + action + " · " + profile.Name + sources + (unavailable ? " · " + (rec?.MicrophoneUnavailable ?? movie?.MicrophoneUnavailable) : "");
        AutomationProperties.SetName(button, text + " · " + action);
    }

    void RefreshMicrophone()
    {
        RefreshMicControl(transportMic, iconOnly: true);
        if (page == 0 && micControl != null) RefreshMicControl(micControl);
    }

    void ToggleMicrophone()
    {
        if (rec?.HasMicrophone == true || movie?.HasMicrophone == true || rec == null && movie == null && MicProfile().Mic > 0)
        {
            microphoneMuted = !microphoneMuted;
            rec?.SetMicrophoneMuted(microphoneMuted);
            movie?.SetMicrophoneMuted(microphoneMuted);
        }
        else
        {
            if (busy)
            {
                Tell(Local("Espera a que termine el guardado para activar el micrófono.", "Wait for the clip to finish saving before enabling the microphone."));
                return;
            }
            var active = MicProfile();
            var configured = cfg.Profiles.FirstOrDefault(p => p.Exe == active.Exe && p.Name == active.Name);
            int level = active.Mic > 0 ? active.Mic : Math.Clamp(configured?.LastMic ?? active.LastMic, 1, 100);
            if (rec != null && !rec.EnableMicrophone(level, false) ||
                movie != null && (rec == null || manualProfile?.Exe == active.Exe) && !movie.EnableMicrophone(level, false))
                Tell(rec?.MicrophoneUnavailable ?? movie?.MicrophoneUnavailable ?? Local("Micrófono no disponible.", "Microphone unavailable."));
            else
            {
                microphoneMuted = false;
                active.Mic = level;
                if (configured != null)
                {
                    configured.Mic = configured.LastMic = level;
                    try { cfg.Write(); } catch (Exception ex) { Tell(ex.Message); }
                }
                Tell(Local("El audio del micrófono se guarda desde ahora.", "Microphone audio is captured from now on."));
            }
        }
        Update();
        refreshOverlay?.Invoke();
    }
}
