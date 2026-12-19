using System.Runtime.InteropServices;
using System.Windows.Controls;
namespace NexoClips;

public partial class MainWindow
{
    string lastAction;
    TextBlock? diagnostic;
    void Status(string message)
    {
        lastAction = $"{DateTime.Now:HH:mm:ss}   {message}";
        if (diagnostic != null)
            diagnostic.Text = lastAction;
    }
    bool alternate => capture.Alternate;
    int retries
    {
        get => capture.Retries; set => capture.Retries = value;
    }
    long retryAt
    {
        get => capture.RetryAt; set => capture.RetryAt = value;
    }
    bool Recover(string error)
    {
        if (!armed || tracked != 0 || !capture.Recover(error, System.Windows.Forms.Screen.AllScreens.Length == 1))
            return false;
        Stop();
        capture.State = CaptureState.Reconnecting;
        Tell(Local("Cambio de pantalla · Reconectando la captura…", "Display changed · Reconnecting capture…"));
        Status(Local("Reconectando monitor · intento ", "Reconnecting monitor · attempt ") + retries);
        Update();
        return true;
    }

#if QA
 internal async Task CheckRecovery(){
  cfg.Profiles=[new(){Desktop=0,Mic=0}];cfg.Selected=0;cfg.Auto=false;cfg.OnlyGames=false;cfg.Notify=false;cfg.GameKeys=true;
  ShowActivated=false;ShowInTaskbar=false;
  new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
  timer.Stop();
  if(!rawEnabled)throw new Exception("Raw input unavailable");
  running=Current with{};armed=true;rec=new Recorder(running,true);
  await Task.Delay(1300);
  if(rec.Duration<=0)throw new Exception("Synthetic video missing");
  rec.Error="AcquireNextFrame failed: 887a0026";
  Tick();
  if(!armed||rec!=null||retries!=1||retryAt==0)throw new Exception("Recovery failed");
  if(System.Windows.Forms.Screen.AllScreens.Length==1&&!alternate)throw new Exception("Fallback not selected");
  armed=false;Trigger(1);if(!lastAction.Contains(Local("Sin captura", "No capture")))throw new Exception("Shortcut failed");
  Unbind();
 }
#endif

}

