using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
namespace NexoClips;
public partial class MainWindow {
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 static bool Down(int key)=>(GetAsyncKeyState(key)&0x8000)!=0;
 readonly DispatcherTimer keyTimer=new(){Interval=TimeSpan.FromMilliseconds(24)};
 readonly Dictionary<int,(int key,int mods)> shortcuts=new();
 readonly bool[] held=new bool[5];
 readonly long[] lastPress=new long[5];
 bool exiting;
 public bool BackgroundClose {get;set;}
 void ToTray(){
  CancelKey();player?.SetPause(true);
  tray.Visible=true;Hide();
 }
 void Quit(){exiting=true;Close();exiting=false;}
 void Trigger(int id,string via="Windows"){
  if(editing!=0||selecting||id<1||id>4)return;
  var now=Environment.TickCount64;
  if(now-lastPress[id]<240)return;
  lastPress[id]=now;
  Status(Shortcut(BindingFor(id))+" · "+via+(id==1?(rec==null?" · Sin captura":" · Guardar clip"):""));
  if(id==1)Save();else if(id==2)Toggle();else if(id==3)Record();else Photo();
 }
 void GameKeys(){
  if(editing!=0||selecting||IsActive||!cfg.GameKeys)return;
  foreach(var (id,chord) in shortcuts.ToArray()){
   bool pressed=Down(chord.key);
   bool edge=pressed&&!held[id];
   held[id]=pressed;
   if(!edge)continue;
   int mods=(Down(18)?1:0)|(Down(17)?2:0)|(Down(16)?4:0)|(Down(91)||Down(92)?8:0);
   if(chord.mods==mods)Trigger(id,"Compatibilidad");
  }
 }
}
