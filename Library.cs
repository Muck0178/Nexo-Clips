using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using LibVLCSharp.Shared;
using MediaPlayer=LibVLCSharp.Shared.MediaPlayer;
using LibVLCSharp.WPF;
namespace NexoClips;
public partial class MainWindow {
 CancellationTokenSource? previews;
 readonly Dictionary<string,BitmapImage> images=new();
 readonly LinkedList<string> order=new();
 static readonly SemaphoreSlim slots=new(2);
 static string Disk(string key)=>Path.Combine(Config.Root,"thumbs",Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)))+".jpg");
 void Cache(string key,BitmapImage bmp){
  images[key]=bmp;order.Remove(key);order.AddFirst(key);
  if(order.Count>100){images.Remove(order.Last!.Value);order.RemoveLast();}
 }
 LibVLC? engine;
 MediaPlayer? player;
 VideoView? view;
 DispatcherTimer? playback;
 void ClosePlayer(){
  previews?.Cancel();previews?.Dispose();previews=null;
  playback?.Stop();playback=null;
  if(view!=null)view.MediaPlayer=null;
  player?.Stop();player?.Dispose();player=null;
  view?.Dispose();view=null;

 }
 async Task Preview(FileInfo f,Image image,CancellationToken token){
  string key=f.FullName+"|"+f.LastWriteTimeUtc.Ticks+"|"+f.Length;
  if(images.TryGetValue(key,out var cached)){Cache(key,cached);image.Source=cached;return;}
  await slots.WaitAsync(token);
  try{
   var path=Disk(key);
   if(File.Exists(path)){
    try{var hit=LoadPhoto(new FileInfo(path));Cache(key,hit);image.Source=hit;return;}catch{File.Delete(path);}
   }
   if(Category(f)=="Fotos"){
    var photo=LoadPhoto(f,480);Cache(key,photo);image.Source=photo;return;
   }

   using var ff=Process.Start(new ProcessStartInfo(Tools.Path("ffmpeg.exe")){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
    ArgumentList={"-v","error","-nostdin","-threads","2","-ss","0.1","-i",f.FullName,"-frames:v","1","-vf","scale=480:-2","-f","image2pipe","-c:v","mjpeg","pipe:1"}
   })!;
   using var cancel=token.Register(()=>{try{ff.Kill();}catch{}});
   using var data=new MemoryStream();
   var errors=ff.StandardError.ReadToEndAsync();
   await ff.StandardOutput.BaseStream.CopyToAsync(data,token);
   await ff.WaitForExitAsync(token);await errors;
   if(token.IsCancellationRequested||data.Length==0)return;
   data.Position=0;
   BitmapImage bmp=new();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=data;bmp.EndInit();bmp.Freeze();
   Cache(key,bmp);image.Source=bmp;
   Directory.CreateDirectory(Path.GetDirectoryName(path)!);
   await File.WriteAllBytesAsync(path,data.ToArray(),token);
  }catch(Exception){/* Keep the play button available for unreadable thumbnails. */}finally{slots.Release();}
 }
 string filter="Todos";
 static string Category(FileInfo f)=>f.Extension.Equals(".png",StringComparison.OrdinalIgnoreCase)?"Fotos":f.Name.StartsWith("Grabación - ")?"Grabaciones":"Clips";
 FileInfo[] Files(string category="Todos",int count=100){
  if(!Directory.Exists(cfg.Folder))return [];
  return new DirectoryInfo(cfg.Folder).EnumerateFiles().Where(f=>(f.Extension.ToLowerInvariant() is ".mp4" or ".mkv" or ".png")&&!f.Name.Contains(".tmp.")&&(category=="Todos"||Category(f)==category)).OrderByDescending(f=>f.LastWriteTime).Take(count).ToArray();
 }
 void Recent(StackPanel list)=>_=SafeRun("Recent",()=>RecentAsync(list));
 async Task RecentAsync(StackPanel list){
  try{
   var items=Files(count:12);
   if(items.Length==0){
    var message=new StackPanel{Margin=new(0,28,0,0)};
    message.Children.Add(T("Sin archivos todavía",15,"White",true));
    message.Children.Add(T("Activa los clips, inicia una grabación o selecciona una región para hacer una foto.",13,dim));
    var path=Mono(cfg.Folder,12,dim);path.Margin=new(0,16,0,15);message.Children.Add(path);
    message.Children.Add(Btn("Cambiar carpeta",ChooseFolder));list.Children.Add(message);return;
   }
   previews=new();var token=previews.Token;
   var tiles=new List<(FileInfo f,Image image)>();
   foreach(var f in items){
    var img=new Image{Width=84,Height=52,Stretch=Stretch.UniformToFill};
    tiles.Add((f,img));
    var labels=new StackPanel{Width=122,VerticalAlignment=VerticalAlignment.Center};
    var title=T(Category(f)+"   /   "+f.LastWriteTime.ToString("HH:mm:ss"),12,"White",true);
    title.TextTrimming=TextTrimming.CharacterEllipsis;title.TextWrapping=TextWrapping.NoWrap;
    labels.Children.Add(title);labels.Children.Add(Mono($"{f.LastWriteTime:dd/MM/yyyy}   {f.Extension[1..].ToUpper()}",12,dim));
    var b=Btn("",()=>PlayClip(f));b.Content=Line(img,labels);b.Padding=new(6);b.ToolTip=f.Name;b.Margin=new(0,0,0,5);b.HorizontalContentAlignment=HorizontalAlignment.Left;list.Children.Add(Pair(b,RemoveButton(f,true)));
   }
   try{await Task.WhenAll(tiles.Select(item=>Preview(item.f,item.image,token)));}catch(OperationCanceledException){}
  }catch(Exception e){Tell(e.Message);}
 }
 internal static void DeleteLocal(string path)=>Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
 Button RemoveButton(FileInfo file,bool compact){
  var button=Btn("Eliminar",()=>{
   if(editingPath==file.FullName){Tell("Espera a que termine la exportación.");return;}
   if(MessageBox.Show(this,"¿Mover este archivo a la Papelera de reciclaje?\n\n"+file.FullName,"Mover a la Papelera",
    MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   ClosePlayer();
   try{
    DeleteLocal(file.FullName);
    foreach(var key in images.Keys.Where(x=>x.StartsWith(file.FullName+"|",StringComparison.OrdinalIgnoreCase)).ToArray()){images.Remove(key);order.Remove(key);File.Delete(Disk(key));}
    Tell("Enviado a la Papelera · "+file.Name);
   }catch(OperationCanceledException){Tell("Eliminación cancelada.");}
   catch(Exception ex){Log.Write("Library.cs",ex);Tell("No se pudo eliminar el archivo. "+ex.Message);}
   ShowPage(page);
  });
  button.ToolTip="Mover a la Papelera · "+file.Name;
  System.Windows.Automation.AutomationProperties.SetName(button,"Eliminar "+file.Name);
  if(compact){button.Content=Glyph("\uE74D",15);button.Padding=new(8);button.VerticalAlignment=VerticalAlignment.Center;}
  return button;
 }
 void ChooseFolder(){
  var d=new Microsoft.Win32.OpenFolderDialog();if(d.ShowDialog()==true){cfg.Folder=d.FolderName;Commit(true);}
 }
 void Library()=>_=SafeRun("Library",()=>LibraryAsync());
 async Task LibraryAsync(){
  var c=Card();
  Row(c,"Medios locales",Line(Choice(new[]{"Todos","Clips","Grabaciones","Fotos"},filter,v=>{filter=v;ShowPage(4);},130),Btn("Actualizar",()=>ShowPage(4)),Btn("Abrir carpeta",()=>Open(Directory.CreateDirectory(cfg.Folder).FullName),true)),cfg.Folder);
  try{
   var files=Files(filter);
   if(files.Length==0){var blank=Card();blank.Children.Add(T("No hay archivos en esta vista.",15,"White",true));return;}
   var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=Body.ActualWidth>=740?3:2};
   grid.SizeChanged+=(_,_)=>grid.Columns=grid.ActualWidth>=740?3:2;
   Body.Children.Add(grid);
   var items=new List<(FileInfo file,Image thumbnail)>();
   previews=new();
   var token=previews.Token;
   foreach(var f in files){
    var card=new StackPanel();
    var frame=new Grid{Background=Brushes.Black,ClipToBounds=true};
    frame.SizeChanged+=(_,_)=>frame.Height=frame.ActualWidth*9/16;
    var image=new Image{Stretch=Stretch.UniformToFill};
    items.Add((f,image));frame.Children.Add(image);
    if(Category(f)!="Fotos")frame.Children.Add(new Border{Background=ColorOf("#202122"),CornerRadius=new(3),Width=44,Height=44,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Child=new TextBlock{FontFamily=new("Segoe MDL2 Assets"),Text="\uE768",FontSize=19,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});
    card.Children.Add(frame);
    var caption=T(Path.GetFileNameWithoutExtension(f.Name),14,"White",true);
    caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.Margin=new(5,9,5,4);
    card.Children.Add(caption);
    var weight=f.Length<104858?$"{Math.Max(1,f.Length/1024)} KB":$"{f.Length/1048576.0:N1} MB";
    var info=Mono($"{f.LastWriteTime:dd/MM HH:mm}   ·   {weight}   ·   {f.Extension[1..].ToUpper()}",12,dim);
    info.Margin=new(5,0,0,5);card.Children.Add(info);
    var button=Btn("",()=>PlayClip(f));button.Content=card;button.ToolTip=f.Name;
    button.Padding=new(8);button.Margin=new(0,0,10,12);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    button.Background=ColorOf("#232527");
    var tile=new Grid();tile.Children.Add(button);
    if(Category(f)!="Fotos"){
     var cut=Btn("Editar",()=>PlayClip(f,true));cut.HorizontalAlignment=HorizontalAlignment.Left;cut.VerticalAlignment=VerticalAlignment.Top;
     cut.Margin=new(14,14,0,0);cut.Padding=new(10,6,10,6);tile.Children.Add(cut);
    }
    var remove=RemoveButton(f,true);
    remove.HorizontalAlignment=HorizontalAlignment.Right;remove.VerticalAlignment=VerticalAlignment.Top;
    remove.Margin=new(0,14,24,0);tile.Children.Add(remove);grid.Children.Add(tile);
   }
   try{await Task.WhenAll(items.Select(item=>Preview(item.file,item.thumbnail,token)));}catch(OperationCanceledException){}
  }catch(Exception ex){Log.Write("Library.cs",ex);Tell(ex.Message);}
 }
 static BitmapImage LoadPhoto(FileInfo f,int width=0){
  using var data=f.OpenRead();BitmapImage image=new();image.BeginInit();image.StreamSource=data;image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=width;image.EndInit();image.Freeze();return image;
 }
 static string TimeLabel(long ms)=>TimeSpan.FromMilliseconds(Math.Max(0,ms)).ToString(@"hh\:mm\:ss");
 void PlayClip(FileInfo file,bool openEditor=false){
  showingStudio=false;ClosePlayer();Body.Children.Clear();Scroll.ScrollToTop();Heading.Text="Vista previa";
  var top=Card();
  var edit=Btn("Editar",()=>{},true);if(Category(file)=="Fotos")edit.Visibility=Visibility.Collapsed;
  Row(top,Path.GetFileNameWithoutExtension(file.Name),Line(edit,RemoveButton(file,false),Btn(page==0?"Volver al estudio":"Volver a biblioteca",()=>ShowPage(page))),file.LastWriteTime.ToString("g"));
  try{
   if(Category(file)=="Fotos"){
    var image=LoadPhoto(file);
    Body.Children.Add(new Image{Source=image,Height=Math.Clamp(ActualHeight-385,260,750),Stretch=Stretch.Uniform});
    Row(Card(),$"{image.PixelWidth} × {image.PixelHeight} px",Btn("Ubicar",()=>Process.Start("explorer.exe","/select,\""+file.FullName+"\"")),file.FullName);return;
   }
   Core.Initialize(Path.Combine(AppContext.BaseDirectory,"libvlc","win-x64"));
   engine??=new LibVLC("--no-video-title-show","--no-snapshot-preview","--no-metadata-network-access");
   var mp=player=new MediaPlayer(engine);
   var screen=view=new VideoView{MediaPlayer=mp,Height=Math.Clamp(ActualHeight-422,200,760)};
   Body.Children.Add(screen);
   var panel=Card();
   var seek=new Slider{Minimum=0,Maximum=1000,IsMoveToPointEnabled=true,Margin=new(0,0,0,9)};
   var volume=new Slider{Minimum=0,Maximum=100,Value=70,Width=90,VerticalAlignment=VerticalAlignment.Center};
   var clock=Mono("00:00 / 00:00",13,dim);
   var play=Btn("Pausar",()=>{
    if(mp.State==VLCState.Ended){mp.Stop();mp.Play();}
    else if(mp.IsPlaying)mp.SetPause(true);else mp.Play();
   },true);
   var locate=Btn("Ubicar",()=>Process.Start("explorer.exe","/select,\""+file.FullName+"\""));
   panel.Children.Add(seek);
   panel.Children.Add(Pair(Line(play,clock,T("Vol.",13,dim),volume),locate));
   bool moving=false;
   long holdUntil=0;
   seek.PreviewMouseLeftButtonDown+=(_,_)=>moving=true;
   void Seek(){
    moving=false;holdUntil=Environment.TickCount64+400;
    if(mp.State==VLCState.Ended){mp.Stop();mp.Play();mp.SetPause(true);}
    mp.Time=(long)(seek.Value*mp.Length/1000);
   }
   seek.PreviewMouseLeftButtonUp+=(_,_)=>Seek();
   seek.LostMouseCapture+=(_,_)=>{if(moving)Seek();};
   seek.KeyUp+=(_,_)=>Seek();
   volume.ValueChanged+=(_,_)=>mp.Volume=(int)volume.Value;
   playback=new(){Interval=TimeSpan.FromMilliseconds(60)};
   CutControls(file,mp,seek,volume,screen,edit);
   playback.Tick+=(_,_)=>{
    if(mp!=player)return;
    if(openEditor&&mp.Length>0&&mp.IsPlaying){openEditor=false;if(Heading.Text!="Editar video")edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    if(!moving&&mp.IsPlaying&&Environment.TickCount64>=holdUntil)seek.Value=Math.Max(0,mp.Position*1000);
    play.Content=mp.IsPlaying?"Pausar":"Reproducir";
    clock.Text=TimeLabel((long)(seek.Value*mp.Length/1000))+" / "+TimeLabel(mp.Length);
   };
   screen.Loaded+=(_,_)=>{
    if(mp!=player)return;
    using var media=new Media(engine,file.FullName,FromType.FromPath);
    mp.EncounteredError+=(_,_)=>Dispatcher.InvokeAsync(()=>Tell("No se pudo reproducir este clip."));
    mp.Volume=(int)volume.Value;
    mp.Play(media);playback.Start();
   };
  }catch(Exception ex){Log.Write("Library.cs",ex);ClosePlayer();Tell("No se pudo abrir el reproductor. "+ex.Message);}
 }
}


