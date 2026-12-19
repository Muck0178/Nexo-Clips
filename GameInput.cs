using System.Runtime.InteropServices;
using System.Windows.Controls;
namespace NexoClips;
public partial class MainWindow {
 [StructLayout(LayoutKind.Sequential)]
 struct KeyboardDevice {public ushort page,usage; public uint flags;public IntPtr target;}
 [DllImport("user32.dll")]static extern bool RegisterRawInputDevices(ref KeyboardDevice device,uint count,uint size);
 [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr handle,uint command,IntPtr buffer,ref uint size,uint header);
 bool rawEnabled;
 void RawMode(bool enable){
  if(rawEnabled==enable)return;
  var device=new KeyboardDevice{page=1,usage=6,flags=enable?0x100u:1u,target=enable?hwnd:0};
  if(RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf<KeyboardDevice>()))rawEnabled=enable;
 }
 static int Modifiers()=>(Down(18)?1:0)|(Down(17)?2:0)|(Down(16)?4:0)|(Down(91)||Down(92)?8:0);
 readonly bool[] rawHeld=new bool[5];
 void KeyboardInput(IntPtr handle){
  if(!rawEnabled||editing!=0||selecting||IsActive)return;
  const int header=24;
  uint size=40;
  var buffer=Marshal.AllocHGlobal(40);
  try{
   if(GetRawInputData(handle,0x10000003,buffer,ref size,header)!=40||Marshal.ReadInt32(buffer)!=1)return;
   int key=Marshal.ReadInt16(buffer,header+6);
   bool down=(Marshal.ReadInt16(buffer,header+2)&1)==0;
   foreach(var (id,chord) in shortcuts){
    if(key!=chord.key)continue;
    bool edge=down&&!rawHeld[id];rawHeld[id]=down;
    if(edge&&Modifiers()==chord.mods)_=Dispatcher.InvokeAsync(()=>Trigger(id,"Entrada directa"));
   }
  }finally{Marshal.FreeHGlobal(buffer);}
 }
 string lastAction="Sin atajos recibidos en esta sesión";
 TextBlock? diagnostic;
 void Status(string message){
  lastAction=$"{DateTime.Now:HH:mm:ss}   {message}";
  if(diagnostic!=null)diagnostic.Text=lastAction;
 }
 bool alternate;
 int retries;
 long retryAt;
 bool Recover(string error){
  if(!armed||tracked!=0||running?.Exe!=""||retries>=3)return false;
  if(!alternate&&!error.Contains("887a0026",StringComparison.OrdinalIgnoreCase)&&!error.Contains("AcquireNextFrame",StringComparison.OrdinalIgnoreCase))return false;
  retries++;
  alternate=retries!=2&&System.Windows.Forms.Screen.AllScreens.Length==1;
  retryAt=Environment.TickCount64+retries*600;
  Stop();
  Tell("Cambio de pantalla · Reconectando la captura…");
  Status("Reconectando monitor · intento "+retries);
  Update();return true;
 }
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
  armed=false;Trigger(1);if(!lastAction.Contains("Sin captura"))throw new Exception("Shortcut failed");
  Unbind();
 }
}

