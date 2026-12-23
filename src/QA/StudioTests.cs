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
   }
   await CheckPackage(picture);Log("PNG ok");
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
   await Task.Delay(4500);
   var movie=await m.Finish().WaitAsync(TimeSpan.FromSeconds(15));
   Log(movie);await CheckPackage(movie);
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
