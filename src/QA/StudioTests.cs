#if QA
using System.Drawing;
using System.Net.Http;
namespace NexoClips;

static class StudioTests {
 static async Task CheckPackage(string path){
  using var data=DeliveryService.Package(path);
  var payload=data.Single(x=>x.Headers.ContentDisposition!.Name!.Contains("payload_json"));
  using var json=System.Text.Json.JsonDocument.Parse(await payload.ReadAsStringAsync());
  if(json.RootElement.GetProperty("username").GetString()!="Nexo Clips"||!data.Any(x=>x.Headers.ContentDisposition!.Name!.Contains("files[0]")))throw new InvalidDataException();
  using var avatar=System.Text.Json.JsonDocument.Parse(DeliveryService.AvatarBody());
  var uri=avatar.RootElement.GetProperty("avatar").GetString()!;
  using var png=new MemoryStream(Convert.FromBase64String(uri.Split(',')[1]));
  using var icon=new Bitmap(png);
  if(!uri.StartsWith("data:image/png;base64,")||icon.Width!=64||icon.Height!=64)throw new InvalidDataException("Logo");
  using var output=new MemoryStream();
  await data.CopyToAsync(output);
  if(output.Length<=new FileInfo(path).Length)throw new InvalidDataException();
 }
 internal static async Task Run(){
  string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"NexoStudioTests")).FullName;
  string report=Path.Combine(dir,"result.txt");
  File.WriteAllText(report,"");
  void Log(string text)=>File.AppendAllText(report,text+"\n");
  try{
   var picture=Path.Combine(dir,"Foto - Test.png");
   var bmp=new Bitmap(420,300);using(var g=Graphics.FromImage(bmp)){g.Clear(Color.DimGray);g.FillRectangle(Brushes.Orange,20,20,300,160);}
   using(var picker=new RegionSelector(bmp)){
    using var img=picker.TestCrop();
    if(img.Width!=300||img.Height!=160||img.GetPixel(5,5).ToArgb()!=Color.Orange.ToArgb())throw new Exception("Crop failed");
    img.Save(picture,System.Drawing.Imaging.ImageFormat.Png);
    int attempts=0;
    bool copied=await MainWindow.CopyScreenshot(img,data=>{
     if(++attempts==1)throw new System.Runtime.InteropServices.ExternalException("Busy");
     if(data.GetImage() is not Bitmap image || image.Size!=img.Size || image.GetPixel(4,4)!=img.GetPixel(4,4))
       throw new Exception("Bad clipboard image");
    });
    if(!copied || attempts!=2) throw new Exception("Clipboard retry failed");
    if(await MainWindow.CopyScreenshot(img,_=>throw new System.Runtime.InteropServices.ExternalException("Busy")))
       throw new Exception("Clipboard unexpectedly available");
    if(!File.Exists(picture))throw new Exception("PNG missing");
    Log("Clipboard image, retry and fallback OK");
   }
   await CheckPackage(picture);Log("PNG ok");
   var cache=new LibraryService();
   var sample=new FileInfo(picture);
   var first=await cache.Preview(sample,default);
   if(first==null||cache.CachedBytes<=0||!ReferenceEquals(first,await cache.Preview(sample,default)))throw new Exception("Missing thumbnail cache hit");
   cache.TrimMemory(0);
   if(cache.Count!=0||cache.CachedBytes!=0)throw new Exception("Thumbnail trim failed");
   Log("Thumbnail cache hit and eviction OK");
   var photo=ReportPhoto.Encode(picture);
   if(ReportPhoto.Preview(photo).PixelWidth!=300)throw new InvalidDataException("Photo preview");
   using var payload=System.Text.Json.JsonDocument.Parse(BugReports.Payload("","Test",photo));
   if(!payload.RootElement.GetProperty("photo").GetBytesFromBase64().SequenceEqual(photo))throw new InvalidDataException("Photo upload");
   Log("Photo encoding and draft OK");
   string disposable=Path.Combine(dir,"DeleteTest-"+Guid.NewGuid().ToString("N")+".png");
   File.Copy(picture,disposable);
   MainWindow.DeleteLocal(disposable);
   if(File.Exists(disposable))throw new IOException("Delete failed");
   Log("Delete OK");
   var p=new Profile{Seconds=2,Rate=4,Fps=30,Mic=50};
   using var r=new Recorder(p,true);
   var m=new Recorder(p,true,destination:dir);
   await Task.Delay(1100);
   long mark=m.MarkMoment();
   await Task.Delay(3400);
   m.MarkMoment();
   var movie=await m.Finish().WaitAsync(TimeSpan.FromSeconds(15));
   Log(movie);await CheckPackage(movie);
   if(LibraryService.Markers(new FileInfo(movie)).Length!=2)throw new Exception("Finalized recording markers");
   var cut=await MainWindow.ExportCut(new FileInfo(movie),500,2300,100,default);
   if(!LibraryService.Markers(new FileInfo(cut)).SequenceEqual(new long[]{mark-500}))throw new Exception("Trim marker offset");
   var files=MainWindow.DragFiles([new FileInfo(movie),new FileInfo(cut)]).GetFileDropList();
   if(files.Count!=2 || files[0]!=movie || files[1]!=cut || !File.Exists(movie))throw new Exception("File drag payload");
   Log("Recording markers, precise trim and file drag OK");
   if(!await DeliveryCopy.Dual(movie,default)) throw new Exception("Missing recording track");
   foreach(int gain in new[]{0,50})Log("Cut "+gain+" "+await MainWindow.ExportCut(new FileInfo(movie),500,2000,gain,default));
   if(!File.Exists(movie))throw new IOException("Missing original");
   if(r.ReusedSegments==0)throw new Exception("Replay segment reuse");
   Log("Recycled segments "+r.ReusedSegments);
   var frame=await r.Snapshot().WaitAsync(TimeSpan.FromSeconds(6));
   Log("Snapshot "+frame.PixelWidth);
   var clip=await r.Save(dir);
   Log(clip);await CheckPackage(clip);
   if(!await DeliveryCopy.Dual(clip,default))throw new InvalidDataException("Missing second track");
   var tones=Path.Combine(dir,"tones.mp4");
   await DeliveryCopy.Tool("ffmpeg.exe",default,"-y","-i",clip,"-f","lavfi","-i","sine=frequency=440:duration=3","-f","lavfi","-i","sine=frequency=880:duration=3","-map","0:v","-map","1:a","-map","2:a","-c:v","copy","-c:a","aac","-shortest",tones);
   foreach(var (pc,mic) in new[]{(0,100),(100,0),(50,150)})
    Log($"Mix {pc}/{mic} "+await MainWindow.ExportCut(new FileInfo(tones),100,1500,pc,default,microphone:mic));
   await AudioAndSpeedTests.Run(tones,dir,Log);
   Log("3 multipart packages ok");
   var copyDir=Directory.CreateTempSubdirectory("NexoTestCopy-").FullName;
   try{
    var result=await DeliveryCopy.Create(movie,copyDir,1000000,default);
    Log("Video copy bytes "+new FileInfo(result).Length);
    Log("Image copy bytes "+new FileInfo(await DeliveryCopy.Create(picture,copyDir,1000000,default)).Length);
   }finally{Directory.Delete(copyDir,true);}
  }catch(Exception ex){Log(ex.ToString());}
 }
}

#endif
