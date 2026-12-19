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
  File.WriteAllLines(Path.Combine(folder,"alerts.txt"),checks);
 }
}

#endif
