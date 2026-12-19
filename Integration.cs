#if QA
using System.Windows;
using System.Windows.Controls;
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
   cfg.Folder=dir;ShowActivated=true;ShowInTaskbar=false;Left=60;Top=80;
   Show();
   pinned=new(new WindowInteropHelper(win).Handle,Environment.ProcessId,"NexoClips",win.Title);
   BackgroundClose=true;
   try{
    ShowPage(0);Activate();
    await Task.Delay(600);
    if(GetForegroundWindow()!=hwnd){
     if(previewProcess!=null || previewImage?.Source!=null)throw new Exception("Background preview");
     Log("Background preview stopped OK. Foreground preview SKIPPED because Windows kept another app in front.");
    }else{
    for(int i=0;i<50 && previewImage?.Source==null;i++) await Task.Delay(100);
    if(previewImage?.Source is not System.Windows.Media.Imaging.WriteableBitmap frame) throw new Exception($"Missing preview. Focus={IsActive} foreground={GetForegroundWindow()==hwnd} unavailable={GetForegroundWindow()==0} visible={IsVisible} source={previewSource} video={r.Duration} err={r.Error}");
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
    }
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
  static IEnumerable<T> Children<T>(DependencyObject root) where T : DependencyObject
  {
   foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
   {
    if(child is T match) yield return match;
    foreach(var item in Children<T>(child)) yield return item;
   }
  }
  static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Button ActionButton(string text)=>Children<Button>(UpdateActions).Single(b=>b.Content as string==text);
  int downloads=0;
  downloadUpdate=(_,_)=>{downloads++;throw new IOException("QA simulated download failure");};
  var next=new Updates.Release(new Version(9,0,0));
  OfferUpdate(next);
  Click(ActionButton("Later"));
  OfferUpdate(next);
  if(UpdateBar.IsVisible||downloads!=0)throw new Exception("Update deferral");
  ShowPage(5);
  Click(reviewUpdate!);
  if(!UpdateBar.IsVisible)throw new Exception("Review update");
  busy=true;
  Click(ActionButton("Update and restart"));
  busy=false;
  if(downloads!=0||installing)throw new Exception("Update while busy");
  Activate();
  await Task.Delay(100);
  Click(ActionButton("Update and restart"));
  if(downloads!=1||installing||!UpdateBar.IsVisible)throw new Exception("Update retry");
  ChangeLanguage("Español");
  var staleLater=ActionButton("Más tarde");
  Click(staleLater);
  OfferUpdate(next with { Required=true });
  Click(staleLater);
  if(!UpdateBar.IsVisible || reviewUpdate!.IsVisible || Children<Button>(UpdateActions).Count()!=1 ||
     downloads!=1 || !InstalledVersion.Text.Contains(Updates.Current.ToString()))throw new Exception("Required update was deferred");
  Click(ActionButton("Actualizar y reiniciar"));
  if(downloads!=2 || !UpdateBar.IsVisible || Children<Button>(UpdateActions).Count()!=1)
   throw new Exception("Required update lost on retry");
  ChangeLanguage("English");
  for(int tab=0;tab<5;tab++)
  {
   settingsTab=tab;ShowPage(5);
   if(!SettingsFooter.IsVisible || !InstalledVersion.Text.EndsWith(Updates.Current.ToString()) ||
      Children<Button>(UpdateActions).Count()!=1 || !UpdateMessage.Text.Contains("Required update"))
    throw new Exception("Settings version or required prompt");
  }
  settingsTab=0;
  OfferUpdate(new Updates.Release(new Version(9,0,1)));
  Click(ActionButton("Later"));
  if(UpdateBar.IsVisible || downloads!=2)throw new Exception("Optional release after required");
  OfferUpdate(null);
  Log("Required update, explicit confirmation, failed retry and five settings footers OK");
  Log("Update consent, defer, review, busy, retry and Spanish buttons OK");
  ShowPage(4);
  foreach(string filter in new[]{"NVENC H.264*.mp4","NVENC HEVC*.mp4","CPU*.mkv"}){
   var f=new DirectoryInfo(dir).GetFiles(filter).FirstOrDefault();
   if(f==null)continue;
   var watch=Stopwatch.StartNew();
   PlayClip(f,true);
   while(watch.ElapsedMilliseconds<8000 && (player==null||player.State!=LibVLCSharp.Shared.VLCState.Paused))await Task.Delay(20);
   Log("Tiempo hasta video pausado en editor "+watch.ElapsedMilliseconds+" ms");
   Log("Editor "+Heading.Text);
   Log($"{filter} VLC {player?.State} {player?.Time} {player?.Hwnd} {Notice.Text}");
   if(player?.State!=LibVLCSharp.Shared.VLCState.Paused)throw new Exception("Editor did not open");
   var seek=Children<Slider>(Body).First(x=>x.Maximum==1000);
   seek.Value=200;
   Click(Children<Button>(Body).Single(x=>x.Content as string==Strings.Texto118));
   seek.Value=800;
   Click(Children<Button>(Body).Single(x=>x.Content as string==Strings.Texto119));
   if(filter.StartsWith("CPU"))Children<ComboBox>(Body).Single(x=>x.Items.Count==2).SelectedIndex=1;
   var before=Directory.GetFiles(dir,"Edit *.mp4").Length;
   searchText="no-matching-files";
   sort="Juego";
   Click(Children<Button>(Body).Single(x=>x.Content as string==Strings.Texto121));
   var limit=Stopwatch.StartNew();
   while(export!=null && limit.ElapsedMilliseconds<20000)await Task.Delay(40);
   await releasingPlayers.WaitAsync(TimeSpan.FromSeconds(8));
   await Task.Delay(300);
   if(export!=null||page!=4||player!=null||Directory.GetFiles(dir,"Edit *.mp4").Length!=before+1||!File.Exists(f.FullName))
    throw new Exception("Export did not return to library: "+Notice.Text);
   var result=Directory.GetFiles(dir,"Edit *.mp4").MaxBy(File.GetCreationTimeUtc)!;
   if(searchText!=""||sort!="Fecha"||!Children<Button>(Body).Any(b=>b.ToolTip as string==Path.GetFileName(result)))
    throw new Exception("New export not visible");
   Log("Trim, export, player release and library return OK "+filter);
  }
  BackgroundClose=true;Close();await Task.Delay(250);
  Log($"Tray hidden={!IsVisible} icon={tray.Visible} keys={shortcuts.Count}");
  BackgroundClose=false;
 }
}


#endif
