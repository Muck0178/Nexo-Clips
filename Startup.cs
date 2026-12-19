using System.Windows;
namespace NexoClips;

public partial class MainWindow
{
    string toolWarning = "";
    async Task InspectTools()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            Popup(Alert.Failure, "Audio por juego desactivado. Actualiza Windows.");
        if (Directory.Exists(cfg.Folder))
        foreach (var dir in new DirectoryInfo(cfg.Folder).EnumerateDirectories(".nexo-*"))
        {
            if (!Guid.TryParseExact(dir.Name[6..], "N", out _) || dir.Attributes.HasFlag(FileAttributes.ReparsePoint) || dir.GetFileSystemInfos().Any(x => x.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                continue;
            var profile = Path.Combine(dir.FullName, "profile.json");
            var reply = MessageBox.Show(this, "Grabación interrumpida del " + dir.CreationTime + ". ¿Recuperarla? Sí recupera, No envía los temporales a la Papelera y Cancelar conserva los archivos." + (File.Exists(profile) ? "" : " Sin metadatos se recuperará solo el video."), "Recuperación", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            if (reply == MessageBoxResult.Cancel)
                continue;
            if (reply == MessageBoxResult.Yes)
            {
                var p = File.Exists(profile) ? System.Text.Json.JsonSerializer.Deserialize<Profile>(File.ReadAllText(profile))! : new Profile { Desktop = 0 };
                var path = await Recorder.FinalizeMedia(dir.FullName, p, new[] { p.Desktop, p.Mic }.Where(x => x > 0).ToArray());
                Tell("Recuperada · " + path);
            }
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(dir.FullName, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        var problems = new List<string>();
        try
        {
            Tools.Path("ffprobe.exe");
        }
        catch (Exception e) { problems.Add(e.Message); }
        try
        {
            var filters = await DeliveryCopy.Tool("ffmpeg.exe", default, "-hide_banner", "-filters");
            var encoders = await DeliveryCopy.Tool("ffmpeg.exe", default, "-hide_banner", "-encoders");
            foreach (var filter in new[] { "gfxcapture", "ddagrab" })
            if (!filters.Contains(filter))
                problems.Add(filter);
            foreach (var codec in cfg.Profiles.Select(p => Hardware.Encoder(p.Codec)).Distinct())
                if (!encoders.Contains(codec))
                    problems.Add(codec);
        }
        catch (Exception e) { problems.Add(e.Message); }
        if (problems.Count > 0)
        {
            toolWarning = "Revisa la instalación de FFmpeg y ffprobe. Falta " + string.Join(", ", problems);
            Tell(toolWarning);
            Log.Write("Inicio", toolWarning);
            if (showingStudio)
                ShowPage(0);
        }
    }
}
