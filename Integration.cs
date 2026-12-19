#if QA
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
namespace NexoClips;
public partial class MainWindow {
 public async Task Integration(string dir){
  void Log(string s)=>File.AppendAllText(Path.Combine(dir,"integration.txt"),s+"\n");
  var win=new Window{Width=480,Height=270,Left=80,Top=100,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,Background=Brushes.MediumPurple,Title="Nexo · Prueba sintética"};
  var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
  int n=0;
  clock.Tick+=(_,_)=>win.Background=++n%2==0?Brushes.MediumPurple:Brushes.DarkViolet;
  win.Show();clock.Start();
  await Task.Delay(350);
  try{
   using var r=new Recorder(new(){Exe="NexoClips",Name="WindowCheck",Seconds=3,Fps=30,Rate=4},window:new WindowInteropHelper(win).Handle,pid:Environment.ProcessId);
   await Task.Delay(1600);
   cfg.Folder=dir;ShowActivated=false;ShowInTaskbar=false;Left=60;Top=80;
   Show();
   pinned=new(new WindowInteropHelper(win).Handle,Environment.ProcessId,"NexoClips",win.Title);
   BackgroundClose=true;
   try{
    ShowPage(0);Activate();
    for(int i=0;i<50 && previewImage?.Source==null;i++) await Task.Delay(100);
    if(previewImage?.Source is not System.Windows.Media.Imaging.WriteableBitmap frame) throw new Exception($"Missing preview. Focus={IsActive}");
    var pixel=new byte[4];
    frame.CopyPixels(new Int32Rect(320,180,1,1),pixel,4,0);
    if(pixel[0]<120 || pixel[2]<80 || pixel[1]>150) throw new Exception("Wrong preview");
    win.Activate();await Task.Delay(300);
    if(previewProcess!=null || previewImage.Source!=null)throw new Exception("Preview still running in background");
    Activate();
    for(int i=0;i<50 && previewImage.Source==null;i++) await Task.Delay(100);
    if(previewImage.Source==null)throw new Exception("Preview did not resume");
    ShowPage(5);
    if(previewProcess!=null)throw new Exception("Preview still running outside Studio");
    Log("Pinned preview, focus stop, resume and page stop OK");
   }finally{BackgroundClose=false;pinned=null;ShowPage(4);}
   ChangeLanguage("Español");
   if(Heading.Text!="Biblioteca" || Config.Read().Language!="es")throw new Exception("Spanish");
   ChangeLanguage("English");
   if(Heading.Text!="Library" || Config.Read().Language!="en")throw new Exception("English");
   Log("Language switch OK");
   await Task.Delay(3700);
   Log($"Video={r.Duration} err={r.Error} audio={r.AudioError} previews={library.Count} keys={cfg.SaveKey},{cfg.ToggleKey}");
   if(r.Duration>1)Log(await r.Save(dir));
  }finally{clock.Stop();win.Close();}
  var temp=Config.Root;
  Config.Root=Path.Combine(dir,"settings");
  try{
   void KeyTest(int action,int vk,System.Windows.Input.ModifierKeys mods){
    var b=BindButton(action);
    b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    ApplyChord(vk,mods);
   }
   KeyTest(1,0x74,System.Windows.Input.ModifierKeys.None);
   KeyTest(2,0x4B,System.Windows.Input.ModifierKeys.Control|System.Windows.Input.ModifierKeys.Alt);
   var check=Config.Read();
   Log($"Saved keys {check.SaveKey}, {check.ToggleKey} profiles={check.Profiles.Count}");
   KeyTest(1,0x4B,System.Windows.Input.ModifierKeys.Control|System.Windows.Input.ModifierKeys.Alt);
   Log("Duplicate "+Notice.Text);
   CancelKey();
  }finally{Config.Root=temp;}
  foreach(string filter in new[]{"NVENC H.264*.mp4","NVENC HEVC*.mp4","CPU*.mkv"}){
   var f=new DirectoryInfo(dir).GetFiles(filter).FirstOrDefault();
   if(f==null)continue;
   var watch=Stopwatch.StartNew();
   PlayClip(f,true);
   while(watch.ElapsedMilliseconds<8000 && (player==null||player.State!=LibVLCSharp.Shared.VLCState.Paused))await Task.Delay(20);
   Log("Tiempo hasta video pausado en editor "+watch.ElapsedMilliseconds+" ms");
   Log("Editor "+Heading.Text);
   Log($"{filter} VLC {player?.State} {player?.Time} {player?.Hwnd} {Notice.Text}");
   ShowPage(4);
  }
  BackgroundClose=true;Close();await Task.Delay(250);
  Log($"Tray hidden={!IsVisible} icon={tray.Visible} keys={shortcuts.Count}");
  BackgroundClose=false;
 }
}


#endif
