using System.Net.Http;
using System.Text.Json;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace NexoClips;

enum MediaKind { Clip,Movie,Photo }
static class DiscordHook {
 static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(10)};
 static readonly SemaphoreSlim gate=new(1);
 public static string Validate(string value){
  var match=Regex.Match(value.Trim(),@"\Ahttps://(?:canary\.|ptb\.)?discord(?:app)?\.com/api/(?:v\d+/)?webhooks/([0-9]{15,22}/[a-zA-Z0-9_.-]{25,200})(?:\?wait=(?:true|false))?\z");
  if(!match.Success)throw new ArgumentException("Usa la URL de un webhook de Discord válido.");
  return "https://discord.com/api/webhooks/"+match.Groups[1].Value+"?wait=true";
 }
 public static string Seal(string url)=>Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Validate(url)),null,DataProtectionScope.CurrentUser));
 public static string Read(string secret)=>Validate(Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(secret),null,DataProtectionScope.CurrentUser)));
 const string Sender="Nexo Clips";
 static readonly Lazy<byte[]> png=new(()=>{
  using var source=typeof(DiscordHook).Assembly.GetManifestResourceStream("Nexo.ico")!;
  using var logo=new System.Drawing.Icon(source,64,64);
  using var image=logo.ToBitmap();
  using var bytes=new MemoryStream();
  image.Save(bytes,System.Drawing.Imaging.ImageFormat.Png);
  return bytes.ToArray();
 });
 internal static string AvatarBody()=>JsonSerializer.Serialize(new{avatar="data:image/png;base64,"+Convert.ToBase64String(png.Value)});
 static string? applied;
 static async Task<bool> ApplyLogo(string url,CancellationToken token){
  string endpoint=new Uri(url).GetLeftPart(UriPartial.Path);
  string fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint+AvatarBody())));
  if(applied==fingerprint)return true;
  string marker=Path.Combine(Config.Root,"avatar.sha256");
  try{if(File.Exists(marker)&&File.ReadAllText(marker)==fingerprint){applied=fingerprint;return true;}}catch(IOException){}
  try{
   using var body=new StringContent(AvatarBody(),Encoding.UTF8,"application/json");
   using var result=await client.PatchAsync(endpoint,body,token);
   if(!result.IsSuccessStatusCode)return false;
  }catch(HttpRequestException){return false;}
  applied=fingerprint;
  try{Directory.CreateDirectory(Config.Root);File.WriteAllText(marker,fingerprint);}catch(IOException){}catch(UnauthorizedAccessException){}
  return true;
 }
 internal static MultipartFormDataContent Package(string path){
   var form=new MultipartFormDataContent();
   form.Add(new StringContent(JsonSerializer.Serialize(new{username=Sender}),Encoding.UTF8,"application/json"),"payload_json");
   var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,true);
   form.Add(new StreamContent(file),"files[0]","Nexo-"+Guid.NewGuid().ToString("N")[..8]+Path.GetExtension(path));
   return form;
 }
 public static async Task<string> Send(string secret,string path,int mb,bool fluid,bool avatar,CancellationToken cancel){
  await gate.WaitAsync(cancel);
  string? folder=null;
  try{
   long budget=mb*1000000L;
   if(mb>0&&new FileInfo(path).Length>budget){
    folder=Directory.CreateTempSubdirectory("NexoShare-").FullName;
    path=await DeliveryCopy.Create(path,folder,budget,cancel,fluid);
   }

   string url=Read(secret);
   bool logo=!avatar||await ApplyLogo(url,cancel);
   for(int attempt=1;;attempt++){
   using var form=Package(path);
   using var response=await client.PostAsync(url,form,cancel);
   if((int)response.StatusCode==429&&attempt<3){
    var retry=response.Headers.RetryAfter;
    var delay=retry?.Delta??(retry?.Date-DateTimeOffset.UtcNow)??TimeSpan.FromSeconds(attempt);
    await Task.Delay(delay>TimeSpan.Zero?delay:TimeSpan.FromMilliseconds(200),cancel);continue;
   }
   if(response.IsSuccessStatusCode)return logo?"Enviado a Discord":"Enviado a Discord · Logo pendiente";
   return (int)response.StatusCode switch{
    413=>"Discord rechazó el archivo por su tamaño",429=>"Discord limitó la frecuencia de envíos",
    400 when (await response.Content.ReadAsStringAsync(cancel)).Contains("40005")=>"El archivo supera el límite de Discord",
    _=>"Discord rechazó el envío (HTTP "+(int)response.StatusCode+")"
   };
  }}finally{gate.Release();if(folder!=null)try{Directory.Delete(folder,true);}catch{}}

 }
}
public partial class MainWindow {
 CancellationTokenSource transfers=new();
 int pending;
 string delivery="";
 void Saved(string path,MediaKind kind){
  if(cfg.LimitGB>0)_=SafeRun("Espacio",()=>CheckLimit(path));
  Tell("Guardado   /   "+Path.GetFileName(path));
  if(cfg.Webhook!="" && (kind switch{MediaKind.Movie=>cfg.SendMovies,MediaKind.Photo=>cfg.SendPhotos,_=>cfg.SendClips}))Upload(path);
  if((page==4||page==0)&&player==null){filter="Todos";ShowPage(page);}
 }
 void Upload(string path)=>_=SafeRun("Upload",()=>UploadAsync(path));
 async Task UploadAsync(string path){
  var token=transfers.Token;pending++;Update();
  try{delivery=await DiscordHook.Send(cfg.Webhook,path,cfg.DeliveryMB,cfg.Fluid,cfg.ApplyAvatar,token);}
  catch(OperationCanceledException){delivery=token.IsCancellationRequested?"Envío cancelado":"Tiempo agotado en Discord";}
  catch(InvalidDataException e){delivery=e.Message;}
  catch{delivery="No se pudo enviar a Discord";}
  finally{pending--;Update();}
  if(!token.IsCancellationRequested){
   Tell(delivery+"   /   "+Path.GetFileName(path));
   if(!delivery.StartsWith("Enviado"))Popup(Alert.Failure,delivery+" · Archivo local conservado");
  }
 }
 void CancelUploads(){transfers.Cancel();transfers.Dispose();transfers=new();}
 void DiscordPanel(){
  var c=Card();
  c.Children.Add(T("Webhook de Discord",17,"White",true));
  c.Children.Add(T("Los mensajes se envían como Nexo Clips. Si está activado, el primer envío configura el logo como avatar del webhook compartido.",13,dim));
  c.Children.Add(T("Cada categoría activada publica los archivos nuevos en el canal del webhook. Comparte solo contenido propio o autorizado. Revisa el escritorio, el audio y el micrófono antes de activar los envíos.",13,dim));
  var secret=new PasswordBox{Width=355,Background=ColorOf("#151617"),Foreground=Brushes.White,BorderBrush=ColorOf("#545556"),Padding=new(8),MaxLength=512};
  Row(c,cfg.Webhook==""?"URL del webhook":"Reemplazar webhook",secret,"Clave cifrada para este usuario de Windows.");
  Row(c,cfg.Webhook==""?"Sin configurar":"Webhook guardado",Line(Btn("Guardar URL",()=>{
   var sealedUrl=DiscordHook.Seal(secret.Password);
   CancelUploads();cfg.Webhook=sealedUrl;cfg.SendClips=cfg.SendPhotos=cfg.SendMovies=false;delivery="";secret.Clear();Commit(true);
  },true),Btn("Quitar",()=>{
   CancelUploads();cfg.Webhook="";cfg.SendClips=cfg.SendPhotos=cfg.SendMovies=false;delivery="";Commit(true);
  })));
  var options=Card();options.IsEnabled=cfg.Webhook!="";
  options.Children.Add(T("Envío automático",16,"White",true));
  void Switch(bool on){if(!on)CancelUploads();Commit();}
  Row(options,"Aplicar avatar de Nexo",Flag(cfg.ApplyAvatar,x=>{cfg.ApplyAvatar=x;Commit();}));
  Row(options,"Priorizar",Choice(new[]{"Resolución","Fluidez"},cfg.Fluid?"Fluidez":"Resolución",x=>{cfg.Fluid=x=="Fluidez";Commit();}));
  Row(options,"Tamaño de la copia",Choice(new[]{"Original","9 MB","19 MB","24 MB","49 MB","99 MB"},cfg.DeliveryMB==0?"Original":cfg.DeliveryMB+" MB",v=>{cfg.DeliveryMB=v=="Original"?0:int.Parse(v.Split(' ')[0]);Commit();}),"Si se supera el tamaño, se comprime una copia temporal. Usa CPU.");
  Row(options,"Clips",Flag(cfg.SendClips,v=>{cfg.SendClips=v;Switch(v);}),"Al guardar el historial de repetición.");
  Row(options,"Grabaciones",Flag(cfg.SendMovies,v=>{cfg.SendMovies=v;Switch(v);}),"Al detener la grabación manual.");
  Row(options,"Fotos",Flag(cfg.SendPhotos,v=>{cfg.SendPhotos=v;Switch(v);}),"Se publica la región seleccionada del escritorio.");
  options.Children.Add(T("El archivo original se conserva aunque el canal rechace su tamaño. Desactivar una categoría cancela todos los envíos pendientes.",12,dim));
  if(pending>0)Row(options,"Transferencias",Btn("Cancelar envíos",CancelUploads));
 }
}
