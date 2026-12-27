using System.Windows;
namespace NexoClips;

public partial class App : Application
{
    System.Threading.Mutex? instance;
    protected override async void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Contains("--prepare-player"))
        {
            try
            {
                NexoClips.MainWindow.PreparePlayer();
                Shutdown(0);
            }
            catch (Exception ex) { Log.Write("Caché VLC", ex); Shutdown(1); }
            return;
        }


#if QA
  var audioBench = Array.FindIndex(e.Args, arg => arg is "--prepared-audio-benchmark" or "--replay-audio-benchmark");
  if (audioBench >= 0)
  {
      if (audioBench + 2 >= e.Args.Length) { Shutdown(2); return; }
      ShutdownMode = ShutdownMode.OnExplicitShutdown;
      var output = Directory.CreateDirectory(Path.GetFullPath(e.Args[audioBench + 2])).FullName;
      Config.Root = Path.Combine(output, "settings");
      try { await PreparedAudioTests.Run(Path.GetFullPath(e.Args[audioBench + 1]), output, e.Args[audioBench] == "--replay-audio-benchmark"); Shutdown(0); }
      catch (Exception ex) { File.AppendAllText(Path.Combine(output, "benchmark.txt"), ex.ToString()); Shutdown(1); }
      return;
  }
  var longMedia = Array.IndexOf(e.Args, "--long-media-test");
  if (longMedia >= 0)
  {
      if (longMedia + 1 >= e.Args.Length) { Shutdown(2); return; }
      ShutdownMode = ShutdownMode.OnExplicitShutdown;
      var output = Directory.CreateDirectory(Path.GetFullPath(e.Args[longMedia + 1])).FullName;
      Config.Root = Path.Combine(output, "settings");
      try { await LongMediaTests.Run(output); Shutdown(0); }
      catch (Exception ex) { File.AppendAllText(Path.Combine(output, "long-media.txt"), ex.ToString()); Shutdown(1); }
      return;
  }
  var saveBenchmark = Array.IndexOf(e.Args, "--save-benchmark");
  if (saveBenchmark >= 0)
  {
      if (saveBenchmark + 1 >= e.Args.Length) { Shutdown(2); return; }
      ShutdownMode = ShutdownMode.OnExplicitShutdown;
      var output = Directory.CreateDirectory(Path.GetFullPath(e.Args[saveBenchmark + 1])).FullName;
      Config.Root = Path.Combine(output, "settings");
      try { await NexoClips.MainWindow.CheckClipSaveBenchmark(output); Shutdown(0); }
      catch (Exception ex) { File.AppendAllText(Path.Combine(output, "save.txt"), ex.ToString()); Shutdown(1); }
      return;
  }
  var design = Array.IndexOf(e.Args, "--design-test");
  if (design >= 0)
  {
      if (design + 1 >= e.Args.Length) { Shutdown(2); return; }
      ShutdownMode = ShutdownMode.OnExplicitShutdown;
      var output = Directory.CreateDirectory(Path.GetFullPath(e.Args[design + 1])).FullName;
      Config.Root = Path.Combine(output, "settings");
      var log = Path.Combine(output, "design.txt");
      try
      {
          var window = new MainWindow();
          try { await window.CheckDesign(output); }
          finally { window.Close(); }
          File.WriteAllText(log, "OK");
          Shutdown(0);
      }
      catch (Exception ex) { File.WriteAllText(log, ex.ToString()); Shutdown(1); }
      return;
  }
  if(e.Args.Length>0)Config.Root=Path.Combine(Path.GetTempPath(),"NexoQASandbox");
  if(e.Args.Contains("--performance-test")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   var dir=Path.Combine(Path.GetTempPath(),"NexoTests");
   Directory.CreateDirectory(dir);
   var log=Path.Combine(dir,"performance.txt");
   try { await Recorder.Benchmark(log); }
   catch(Exception ex){File.WriteAllText(log,ex.ToString());}
   Shutdown();return;
  }
  if(e.Args.Contains("--library-benchmark")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   var dir=Path.Combine(Path.GetTempPath(),"NexoBenchmark");
   Directory.CreateDirectory(dir);
   Config.Root=Path.Combine(dir,"settings");
   var log=Path.Combine(dir,"result.txt");
   try{var w=new MainWindow();await w.BenchmarkLibrary(dir,log);w.Close();}
   catch(Exception ex){File.AppendAllText(log,ex.ToString());}
   Shutdown();return;
  }
  if(e.Args.Contains("--recovery-test")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   var log=Path.Combine(Path.GetTempPath(),"nexo-recovery.txt");
   try{var w=new MainWindow();await w.CheckRecovery();w.Close();File.WriteAllText(log,"OK");}
   catch(Exception ex){File.WriteAllText(log,ex.ToString());}
   Shutdown();return;
  }
  if(e.Args.Contains("--source-test")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   var log=Path.Combine(Path.GetTempPath(),"nexo-source-check.txt");
   try{var w=new MainWindow();w.TestSources();w.Close();File.WriteAllText(log,"OK");}
   catch(Exception ex){File.WriteAllText(log,ex.ToString());}
   Shutdown();return;
  }
  if(e.Args.Contains("--studio-test")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   await StudioTests.Run();Shutdown();return;
  }
  if(e.Args.Contains("--alert-test")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   var d=Path.Combine(Path.GetTempPath(),"NexoTests");Directory.CreateDirectory(d);
   try{var w=new MainWindow();await w.CheckNotifications(d);w.Close();}
   catch(Exception ex){File.WriteAllText(Path.Combine(d,"alerts.txt"),ex.ToString());}
   Shutdown();return;
  }
  if(e.Args.Contains("--integration")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   var d=Path.Combine(Path.GetTempPath(),"NexoTests");Directory.CreateDirectory(d);
   try{var w=new MainWindow();await w.Integration(d);w.Close();}
   catch(Exception ex){File.AppendAllText(Path.Combine(d,"integration.txt"),ex.ToString());}
   Shutdown();return;
  }
  if(e.Args.Contains("--ui-test")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   try{var win=new MainWindow();await win.CheckPages(e.Args.Contains("--sample"));win.Close();}
   catch(Exception ex){File.WriteAllText(Path.Combine(Path.GetTempPath(),"nexo-ui-error.txt"),ex.ToString());}
   Shutdown();return;
  }
  if(e.Args.Contains("--test")){
   ShutdownMode=ShutdownMode.OnExplicitShutdown;
   var dir=Path.Combine(Path.GetTempPath(),"NexoTests");
   Directory.CreateDirectory(dir);
   try{
    foreach(string codec in Hardware.Codecs.Where(x=>x.StartsWith("CPU")||x.Split()[0]==Hardware.Default.Split()[0])){
     using var recorder=new Recorder(new(){Name=codec,Codec=codec,Seconds=3,Desktop=100,Mic=codec=="NVENC HEVC"?60:0,Rate=4,Container=codec=="CPU H.264"?"mkv":"mp4"},true);
     await Task.Delay(5500);
     if(recorder.Error!=null)throw new Exception(recorder.Error);
     File.AppendAllText(Path.Combine(dir,"result.txt"),await recorder.Save(dir)+"\n");
    }
   }catch(Exception ex){File.AppendAllText(Path.Combine(dir,"result.txt"),ex.ToString());}
   Shutdown();return;
  }

#endif
        await Task.CompletedTask;
        instance = new System.Threading.Mutex(true, "Local\\NexoClipsDesktop", out bool first);
        if (!first)
        {
            MessageBox.Show(Local("Nexo Clips ya está abierto. Revisa la bandeja del sistema.", "Nexo Clips is already open. Check the system tray."));
            Shutdown();
            return;
        }
        base.OnStartup(e);
        new MainWindow { BackgroundClose = true }.Launch();
    }
}
