#if QA
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace NexoClips;

public partial class MainWindow {
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out System.Drawing.Rectangle bounds);
 internal async Task CheckNotifications(string folder){
  timer.Stop();
  var checks=new List<string>();
  foreach(bool mic in new[]{true,false}){
   var endpoints=Endpoint.List(mic).Skip(1).ToList();
   foreach(var endpoint in endpoints){
    using var device=Endpoint.Resolve(mic,endpoint.Id);
    if(device.ID!=endpoint.Id)throw new Exception("Identificador de audio incorrecto");
   }
   checks.Add($"{(mic?"Inputs":"Outputs")}={endpoints.Count}");
  }
  cfg.Corner="Arriba a la izquierda";cfg.ToastSeconds=2;
  var display=System.Windows.Forms.Screen.PrimaryScreen!;
  var before=GetForegroundWindow();
  Popup(Alert.Preview,"Así se verán los avisos durante el juego.",display);
  await Task.Delay(400);
  if(toast==null || !toast.IsVisible)throw new Exception(Notice.Text);
  var id=new WindowInteropHelper(toast).Handle;
  GetWindowRect(id,out var rect);
  checks.Add($"Position={rect.Left-display.WorkingArea.Left},{rect.Top-display.WorkingArea.Top} foregroundUnchanged={before==GetForegroundWindow()} active={toast.IsActive}");
  var bmp=new RenderTargetBitmap(362,92,96,96,PixelFormats.Pbgra32);
  bmp.Render((Visual)toast.Content);
  var png=new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(bmp));
  using(var f=File.Create(Path.Combine(folder,"toast.png")))png.Save(f);
  await Task.Delay(1900);
  checks.Add($"Dismissed={!toast.IsVisible}");
  cfg.Notify=false;Popup(Alert.Saved,"Prueba",display);
  checks.Add($"Disabled={!toast.IsVisible}");
  cfg.Notify=true;cfg.ToastSeconds=1;
  Popup(Alert.Preview,"Prueba 1",display);Popup(Alert.Preview,"Prueba 2",display);Popup(Alert.Preview,"Prueba 2",display);
  Popup(Alert.Failure,"Prueba de prioridad",display);
  if(toast.Queued!=2)throw new Exception("Merge");
  await Task.Delay(1200);
  if(toast.CurrentKind!=Alert.Failure)throw new Exception("Priority");
  await Task.Delay(2200);
  checks.Add($"Queue={!toast.IsVisible}");
  await CheckClipSaveFeedback(folder,display,checks);
  var indicator=new ClipToast();
  foreach(var style in new[]{"Discreto","Normal","Completo"}){
   cfg.Hud=style;
   foreach(int size in new[]{75,100,150}){
    cfg.HudSize=size;
    indicator.RenderHud(cfg,display,true,"00:00:01","Game");
    double single = indicator.Width;
    indicator.RenderHud(cfg,display,true,"00:00:01","Game","00:01:20","Game");
    if(indicator.Width < single*2 || indicator.Height>55) throw new Exception($"Combined HUD {style}/{size}: {single} to {indicator.Width} x {indicator.Height}");
    foreach(bool recording in new[]{true,false}){
     indicator.RenderHud(cfg,display,recording,"00:00:01",new string('x',250));
     if(indicator.IsActive||!indicator.IsVisible||indicator.Width<15||indicator.Width>550||indicator.Height>55)
      throw new Exception($"HUD {style}: {indicator.Width} x {indicator.Height}");
    }
   }
  }
  indicator.Close();checks.Add("HUD OK");
  File.WriteAllLines(Path.Combine(folder,"alerts.txt"),checks);
 }
}

#endif
