using System.Windows;
using System.Windows.Controls;
namespace NexoClips;

public partial class MainWindow
{
    void SystemPanel()
    {
        var box = Card();
        box.Children.Add(T(Local("Estado del sistema", "System status"), 16, "White", true));
        void Test(string label, Func<bool> test, string hint)
        {
            bool ok = false;
            try
            {
                ok = test();
            }
            catch (Exception e) { Log.Write(label, e); }
            Row(box, label, Mono(ok ? "OK" : Local("Falla", "Failed"), 13, ok ? dim : accent), ok ? "" : hint);
        }
        Test(Local("FFmpeg y ffprobe", "FFmpeg and ffprobe"), () => toolWarning == "" && File.Exists(Tools.Path("ffmpeg.exe")) && File.Exists(Tools.Path("ffprobe.exe")), Local("Instala la compilación completa de FFmpeg con gfxcapture.", "Install the full FFmpeg build with gfxcapture."));
        Test("GPU · " + Hardware.Default, () => !Hardware.Default.StartsWith("CPU"), Local("Comprueba el controlador gráfico o usa CPU.", "Check your graphics driver or use CPU."));
        Test(Local("Codificador · ", "Encoder · ") + Current.Codec, () => Current.Codec.StartsWith("CPU") || Current.Codec.Split()[0] == Hardware.Default.Split()[0], Local("Selecciona CPU H.264 o el fabricante correcto.", "Choose CPU H.264 or the correct GPU vendor."));
        Test(Local("Atajos", "Shortcuts"), () => shortcuts.Count >= 4, Local("Cambia las combinaciones ocupadas.", "Change the shortcuts in use."));
        Test("Audio", () => new[] { true, false }.All(mic =>
        {
            if ((mic ? Current.Mic : Current.Desktop) == 0)
                return true;
            using var device = Endpoint.Resolve(mic, mic ? Current.MicrophoneId : Current.OutputId);
            return device != null;
        }), Local("Actualiza los dispositivos en Audio.", "Refresh devices in Audio."));
        Test(Local("Carpeta de medios", "Media folder"), () => Directory.CreateDirectory(cfg.Folder).Exists, Local("Elige otra carpeta.", "Choose another folder."));
        Test(Local("Espacio libre", "Free space"), () => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(cfg.Folder))!).AvailableFreeSpace >= 5368709120, Local("Libera espacio hasta superar 5 GB.", "Free up at least 5 GB."));
        Test("Windows · " + Environment.OSVersion.Version, () => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041), Local("Actualiza Windows para capturar el audio por juego.", "Update Windows to capture per-game audio."));
    }
}
