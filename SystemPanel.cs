using System.Windows;
using System.Windows.Controls;
namespace NexoClips;

public partial class MainWindow
{
    void SystemPanel()
    {
        var box = Card();
        box.Children.Add(T("Estado del sistema", 16, "White", true));
        void Test(string label, Func<bool> test, string hint)
        {
            bool ok = false;
            try
            {
                ok = test();
            }
            catch (Exception e) { Log.Write(label, e); }
            Row(box, label, Mono(ok ? "OK" : "Falla", 13, ok ? dim : accent), ok ? "" : hint);
        }
        Test("FFmpeg y ffprobe", () => toolWarning == "" && File.Exists(Tools.Path("ffmpeg.exe")) && File.Exists(Tools.Path("ffprobe.exe")), "Instala la compilación completa de FFmpeg con gfxcapture.");
        Test("GPU · " + Hardware.Default, () => !Hardware.Default.StartsWith("CPU"), "Comprueba el controlador gráfico o usa CPU.");
        Test("Codificador · " + Current.Codec, () => Current.Codec.StartsWith("CPU") || Current.Codec.Split()[0] == Hardware.Default.Split()[0], "Selecciona CPU H.264 o el fabricante correcto.");
        Test("Atajos", () => shortcuts.Count >= 5, "Cambia las combinaciones ocupadas.");
        Test("Audio", () => new[] { true, false }.All(mic =>
        {
            if ((mic ? Current.Mic : Current.Desktop) == 0)
                return true;
            using var device = Endpoint.Resolve(mic, mic ? Current.MicrophoneId : Current.OutputId);
            return device != null;
        }), "Actualiza los dispositivos en Audio.");
        Test("Carpeta de medios", () => Directory.CreateDirectory(cfg.Folder).Exists, "Elige otra carpeta.");
        Test("Espacio libre", () => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(cfg.Folder))!).AvailableFreeSpace >= 5368709120, "Libera espacio hasta superar 5 GB.");
        Test("Windows · " + Environment.OSVersion.Version, () => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041), "Actualiza Windows para capturar el audio por juego.");
    }
}
