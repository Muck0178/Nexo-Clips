using System.Windows;
namespace NexoClips;

public partial class MainWindow
{
    string toolWarning = "";
    async Task InspectTools()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            Popup(Alert.Failure, Local("Audio por juego desactivado. Actualiza Windows.", "Per-game audio disabled. Update Windows."));
        if (Directory.Exists(cfg.Folder))
        foreach (var dir in new DirectoryInfo(cfg.Folder).EnumerateDirectories(".nexo-*"))
        {
            if (!Guid.TryParseExact(dir.Name[6..], "N", out _) || dir.Attributes.HasFlag(FileAttributes.ReparsePoint) || dir.GetFileSystemInfos().Any(x => x.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                continue;
            var profile = Path.Combine(dir.FullName, "profile.json");
            var reply = MessageBox.Show(this, Local("Grabación interrumpida del ", "Interrupted recording from ") + dir.CreationTime + Local(". ¿Recuperarla? Sí recupera, No envía los temporales a la Papelera y Cancelar conserva los archivos.", ". Recover it? Yes restores it, No moves temporary files to the Recycle Bin and Cancel keeps the files.") + (File.Exists(profile) ? "" : Local(" Sin metadatos se recuperará solo el video.", " Only video can be recovered without metadata.")), Local("Recuperación", "Recovery"), MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            if (reply == MessageBoxResult.Cancel)
                continue;
            if (reply == MessageBoxResult.Yes)
            {
                var p = File.Exists(profile) ? System.Text.Json.JsonSerializer.Deserialize<Profile>(File.ReadAllText(profile))! : new Profile { Desktop = 0 };
                var path = await Recorder.FinalizeMedia(dir.FullName, p, new[] { p.Desktop, p.Mic }.Where(x => x > 0).ToArray());
                Tell(Local("Recuperada · ", "Recovered · ") + path);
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
            toolWarning = Local("Revisa la instalación de FFmpeg y ffprobe. Falta ", "Check FFmpeg and ffprobe installation. Missing ") + string.Join(", ", problems);
            Tell(toolWarning);
            Log.Write("Inicio", toolWarning);
            if (showingStudio)
                ShowPage(0);
        }
    }
}
