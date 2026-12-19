namespace NexoClips;
sealed class CaptureService{
 internal Recorder? Recorder;
 internal Profile? Running;
 internal bool Alternate;
 internal int Retries;
 internal long RetryAt;
 internal bool Recover(string error,bool single){
  if(Running?.Exe!=""||Retries>=3)return false;
  if(!Alternate&&!error.Contains("887a0026",StringComparison.OrdinalIgnoreCase)&&!error.Contains("AcquireNextFrame",StringComparison.OrdinalIgnoreCase))return false;
  Retries++;
  Alternate=Retries!=2&&single;
  RetryAt=Environment.TickCount64+Retries*600;
  return true;
 }
 internal void Stop(){
  Recorder?.Dispose();Recorder=null;Running=null;
 }
 internal bool Sync(Profile? target,IntPtr actual,IntPtr expected,bool alive){
  return !(target==Running&&(actual==0||alive&&actual==expected));
 }
 internal void Start(Profile target,IntPtr handle,int pid){
  Running=target with{};
  Recorder=new Recorder(Running,window:handle,pid:pid,graphics:Alternate&&handle==0);
 }
}
