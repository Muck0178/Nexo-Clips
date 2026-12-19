using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;
namespace NexoClips;

public partial class MainWindow {
 delegate bool Visit(IntPtr window,IntPtr state);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,IntPtr state);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder buffer,int length);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window,int attr,out int value,int size);
 sealed record Source(IntPtr Handle,int Pid,string Exe,string Title){
  public bool Open {
   get{GetWindowThreadProcessId(Handle,out int id);return id==Pid&&id!=0;}
  }
 }
 Source? pinned,automatic;
 Dictionary<int,Source> known=new();
 long nextScan;
 bool scanning;
 long detectedUntil;
 TextBlock? sourceHint;
 static List<Source> Windows(bool includeSelf=false){
  var result=new List<Source>();
  EnumWindows((w,_)=>{
   try{
    GetWindowThreadProcessId(w,out int id);
    if(!includeSelf&&id==Environment.ProcessId||!IsWindowVisible(w))return true;
    if(DwmGetWindowAttribute(w,14,out int hidden,4)==0&&hidden!=0)return true;
    var buffer=new StringBuilder(512);
    if(GetWindowText(w,buffer,buffer.Capacity)==0)return true;
    using var app=Process.GetProcessById(id);
    if(app.ProcessName!="ApplicationFrameHost"&&buffer.ToString()=="Program Manager")return true;
    result.Add(new(w,id,app.ProcessName,buffer.ToString()));
   }catch{}
   return true;
  },0);
  return result;
 }
 static List<Source> Scan(Profile[] profiles){
  List<Source> found=[];
  foreach(var profile in profiles)foreach(var app in Process.GetProcessesByName(profile.Exe)){
   using(app){
    try{
     var p=Matches(profile,app)?profile:null;
     if(p!=null&&app.MainWindowHandle!=0)found.Add(new(app.MainWindowHandle,app.Id,p.Exe,p.Name));
    }catch{}
   }
  }
  return found;
 }
 void Detect()=>_=SafeRun("Detect",()=>DetectAsync());
 async Task DetectAsync(){
  if(pinned!=null&&!pinned.Open){
   pinned=null;armed=false;waiting=false;Stop();if(showingStudio)ShowPage(0);Update();
   Tell("La ventana fijada se cerró. Clips desactivados.");Popup(Alert.Off,Notice.Text);
  }
  if(scanning||Environment.TickCount64<nextScan)return;
  var profiles=cfg.Profiles.Skip(1).ToArray();
  if(profiles.Length==0){automatic=null;known.Clear();return;}
  nextScan=Environment.TickCount64+(rec!=null||movie!=null?4000:1600);
  scanning=true;
  try{
   var list=await Task.Run(()=>Scan(profiles));
   if(!timer.IsEnabled||!cfg.Profiles.Skip(1).SequenceEqual(profiles))return;
   ApplyDetection(list);
  }catch(Exception ex){Log.Write("Sources.cs",ex);Debug.WriteLine(ex.Message);}
  finally{scanning=false;}
 }
 void ApplyDetection(List<Source> list){
  var prior=automatic;
  var focused=GetForegroundWindow();
  var fresh=list.Where(w=>!known.ContainsKey(w.Pid)).ToList();
  known=list.ToDictionary(w=>w.Pid);
  automatic=list.FirstOrDefault(w=>w.Handle==focused)??list.FirstOrDefault(w=>w.Handle==prior?.Handle)??list.FirstOrDefault();
  var opened=fresh.FirstOrDefault(w=>w.Handle==focused)??fresh.FirstOrDefault();
  if(opened!=null&&(cfg.Auto||cfg.OnlyGames||Current.Exe==opened.Exe)){
   string detail=opened.Title+(pinned==null&&(Current.Exe==opened.Exe||Current.Exe==""&&automatic==opened)?" · Ventana fija":"");
   Tell("Juego detectado · "+detail);
   Popup(Alert.Detected,detail,Forms.Screen.FromHandle(opened.Handle));
   detectedUntil=Environment.TickCount64+cfg.ToastSeconds*1000;
  }
  if(prior!=automatic){
   if(armed)Sync();
   if(page==0&&player==null&&showingStudio&&pinned==null&&Current.Exe=="")ShowPage(0);
   Update();
  }
 }
 Profile? Target(){
  if(pinned!=null){
   if(!pinned.Open)return null;
   var existing=cfg.Profiles.Skip(1).FirstOrDefault(x=>x.Exe.Equals(pinned.Exe,StringComparison.OrdinalIgnoreCase));
   return existing??Current with{Exe=pinned.Exe,ExePath="",Name=pinned.Exe};
  }
  if(Current.Exe!="")return Current;
  if((cfg.Auto||cfg.OnlyGames)&&automatic is {Open:true} game){
   var match=cfg.Profiles.Skip(1).FirstOrDefault(x=>x.Exe==game.Exe);
   if(match!=null)return match;
  }
  return cfg.OnlyGames?null:Current;
 }
 (IntPtr window,int pid) ResolveWindow(Profile profile){
  if(pinned!=null)return pinned.Open?(pinned.Handle,pinned.Pid):default;
  if(automatic is {Open:true} game&&game.Exe==profile.Exe)return (game.Handle,game.Pid);
  return Locate(profile);
 }
 void Pin(Source? choice){
  if(choice!=null&&!choice.Open){Tell("La ventana ya no está disponible.");return;}
  if(pinned==null&&choice==null)return;
  pinned=choice;
  if(choice==null&&armed){Stop();armed=false;waiting=false;}
  if(armed)Sync();
  ShowPage(page);
  Tell(choice==null?"Ventana liberada. Activa los clips para reanudar.":"Ventana fija · "+choice.Title);
 }
 internal void TestSources(){
  timer.Stop();cfg.Notify=false;cfg.Auto=true;cfg.OnlyGames=false;
  using var self=Process.GetCurrentProcess();
  cfg.Profiles=[new(),new(){Name="Demo",Exe=self.ProcessName,ExePath=Environment.ProcessPath!}];cfg.Selected=0;
  Window Make(string title){
   var w=new Window{Title=title,Width=230,Height=100,ShowActivated=false,WindowStyle=WindowStyle.None,Background=Brushes.DimGray};
   w.Show();return w;
  }
  var one=Make("Nexo prueba A");var two=Make("Nexo prueba B");
  try{
   var items=Windows(true).Where(x=>x.Pid==Environment.ProcessId).ToList();
   var a=items.Single(x=>x.Title==one.Title);var b=items.Single(x=>x.Title==two.Title);
   var games=Scan([cfg.Profiles[1]]);
   if(!games.Any(x=>x.Pid==Environment.ProcessId))throw new Exception("Scan");
   ApplyDetection([a]);ApplyDetection([a]);
   if(Target()?.Name!="Demo"||ResolveWindow(Target()!).window!=a.Handle||detectedUntil==0)throw new Exception("Auto");
   var picker=SourcePicker();
   var host=new Window{Width=300,Height=80,ShowActivated=false,ShowInTaskbar=false,Content=picker};
   host.Show();
   picker.IsDropDownOpen=true;
   picker.IsDropDownOpen=false;
   host.Close();
   picker=SourcePicker(true);
   var option=picker.Items.Cast<ComboBoxItem>().Single(item=>item.Tag is Source w&&w.Handle==b.Handle);
   picker.SelectedItem=option;
   if(pinned?.Handle!=b.Handle)throw new Exception("Window selector");
   if(ResolveWindow(Target()!).window!=b.Handle)throw new Exception("Manual");
   armed=true;two.Close();Detect();
   if(armed||pinned!=null)throw new Exception("Close");
   ApplyDetection([]);
   if(Target()!=Current)throw new Exception("General");
  }finally{one.Close();if(two.IsVisible)two.Close();}
 }
 ComboBox SourcePicker(bool testing=false){
  var box=new ComboBox{Width=198,VerticalAlignment=VerticalAlignment.Center};
  bool rebuilding=false;
  void Refresh(bool expanded){
   rebuilding=true;
   try{
    box.Items.Clear();
    void Add(string text,object? data,bool selected=false){
     var item=new ComboBoxItem{Content=text,Tag=data,IsEnabled=data!=null,MaxWidth=540,ToolTip=text};
     if(data==null){item.FontSize=11;item.FontWeight=FontWeights.SemiBold;item.Opacity=.7;}
     box.Items.Add(item);
     if(selected){box.SelectedItem=item;box.ToolTip=text;}
    }
    if(expanded)Add("PERFILES",null);
    for(int i=0;i<cfg.Profiles.Count;i++)Add(cfg.Profiles[i].Name,i,pinned==null&&cfg.Selected==i);
    var windows=expanded?Windows(testing):new List<Source>();
    if(pinned!=null&&!windows.Any(w=>w.Handle==pinned.Handle))windows.Insert(0,pinned);
    if(expanded)Add(windows.Count==0?"SIN VENTANAS DISPONIBLES":"VENTANAS ABIERTAS",null);
    foreach(var win in windows.OrderBy(w=>w.Exe,StringComparer.OrdinalIgnoreCase)){
     string title=win.Title.Length>55?win.Title[..52]+"…":win.Title;
     Add(win.Exe+"  —  "+title,win,pinned?.Handle==win.Handle);
     ((ComboBoxItem)box.Items[box.Items.Count-1]).ToolTip=win.Title+"  /  "+win.Exe+".exe";
    }
   }finally{rebuilding=false;}
  }
  Refresh(testing);
  box.DropDownOpened+=(_,_)=>Refresh(true);
  box.SelectionChanged+=(_,_)=>{
   if(rebuilding||box.SelectedItem is not ComboBoxItem item)return;
   if(item.Tag is Source win){Pin(win);if(!win.Open)Refresh(false);}
   else if(item.Tag is int index){pinned=null;cfg.Selected=index;Commit(true);}
  };
  return box;
 }
 void PickWindow(){
  var dialog=new Window{Title="Fijar ventana",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=660,Height=490,MinWidth=490,MinHeight=310,Background=ColorOf("#191A1B"),Foreground=Brushes.White};
  var root=new DockPanel{Margin=new(18)};dialog.Content=root;
  var items=new StackPanel();
  var search=new TextBox{Padding=new(9),Background=ColorOf("#292B2D"),Foreground=Brushes.White,BorderBrush=ColorOf("#535557"),VerticalContentAlignment=VerticalAlignment.Center};
  var windows=Windows();
  void Render(){
   items.Children.Clear();
   foreach(var win in windows.Where(w=>(w.Exe+" "+w.Title).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
    var label=T(win.Title,13,"White",true);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
    var line=Pair(label,Mono("   "+win.Exe+".exe   /   "+win.Pid,12,dim));
    var b=Btn("",()=>{dialog.Close();Pin(win);});b.Content=line;b.ToolTip=win.Title;b.Margin=new(0,0,6,5);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    items.Children.Add(b);
   }
   if(items.Children.Count==0)items.Children.Add(T("No hay ventanas que coincidan.",13,dim));
  }
  var head=T("Buscar por título o ejecutable",14,"White",true);DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
  var tools=Pair(search,Btn("Actualizar",()=>{windows=Windows();Render();}));tools.Margin=new(0,8,0,12);DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);
  var footer=T("Solo se fija la ventana elegida. El audio incluye el proceso y sus subprocesos. Si cierras la ventana, se detiene la captura.",12,dim);
  footer.Margin=new(0,10,0,0);DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
  root.Children.Add(new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)dialog.Close();};
  search.TextChanged+=(_,_)=>Render();Render();dialog.Loaded+=(_,_)=>search.Focus();dialog.ShowDialog();
 }
}
