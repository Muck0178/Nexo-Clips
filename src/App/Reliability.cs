namespace NexoClips;

static class Log
{
    internal static string Folder => Path.Combine(Config.Root, "logs");
    internal static void Write(string module, object message)
    {
        try
        {
            lock (typeof(Log))
            {
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, DateTime.Today.ToString("yyyy-MM-dd") + ".log");
                if (File.Exists(path) && new FileInfo(path).Length > 2097152)
                    File.Move(path, path + ".1", true);
                File.AppendAllText(path, $"{DateTime.Now:O} [{module}] {message}\n");
                foreach (var f in new DirectoryInfo(Folder).GetFiles("*.log*").Where(f => f.LastWriteTime < DateTime.Now.AddDays(-14)))
                    f.Delete();
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
public partial class MainWindow
{
    async Task SafeRun(string module, Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log.Write(module, ex); Tell(ex.Message); Popup(Alert.Failure, ex.Message); }
    }
}
