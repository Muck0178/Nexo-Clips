using System.Windows;
namespace NexoClips;
public partial class MainWindow {
 string toolWarning="";
 async Task InspectTools(){
  var problems=new List<string>();
  try{Tools.Path("ffprobe.exe");}catch(Exception e){problems.Add(e.Message);}
  try{
   var filters=await DeliveryCopy.Tool("ffmpeg.exe",default,"-hide_banner","-filters");
   var encoders=await DeliveryCopy.Tool("ffmpeg.exe",default,"-hide_banner","-encoders");
   foreach(var filter in new[]{"gfxcapture","ddagrab"})if(!filters.Contains(filter))problems.Add(filter);
   foreach(var codec in cfg.Profiles.Select(p=>p.Codec.StartsWith("CPU")?"libx264":p.Codec.Contains("HEVC")?"hevc_nvenc":"h264_nvenc").Distinct())
    if(!encoders.Contains(codec))problems.Add(codec);
  }catch(Exception e){problems.Add(e.Message);}
  if(problems.Count>0){
   toolWarning="Revisa la instalación de FFmpeg y ffprobe. Falta "+string.Join(", ",problems);
   Tell(toolWarning);Log.Write("Inicio",toolWarning);if(showingStudio)ShowPage(0);
  }
 }
}
