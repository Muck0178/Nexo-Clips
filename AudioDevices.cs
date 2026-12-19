using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using System.Windows.Controls;
namespace NexoClips;

record Endpoint(string Id, string Label)
{
    public override string ToString() => Label;
    public static List<Endpoint> List(bool mic)
    {
        var result = new List<Endpoint> { new("", "Predeterminado de Windows") };
        using var enumerator = new MMDeviceEnumerator();
        foreach (var device in enumerator.EnumerateAudioEndPoints(mic ? DataFlow.Capture : DataFlow.Render, DeviceState.Active))
        {
            using (device)
            {
                try
                {
                    result.Add(new(device.ID, device.FriendlyName));
                }
                catch (COMException) { }
            }
        }
        return result;
    }
    public static MMDevice Resolve(bool mic, string id)
    {
        using var enumerator = new MMDeviceEnumerator();
        var flow = mic ? DataFlow.Capture : DataFlow.Render;
        var device = id == "" ? enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia) : enumerator.GetDevice(id);
        if (device.State == DeviceState.Active && device.DataFlow == flow)
            return device;
        device.Dispose();
        throw new InvalidOperationException("Dispositivo desconectado.");
    }
}
public partial class MainWindow
{
    void DevicePanel(StackPanel panel, Profile profile)
    {
        Row(panel, Strings.Texto109, Btn(Strings.Texto110, () => ShowPage(2)), "Conecta el dispositivo y actualiza la lista.");
        void Select(bool mic)
        {
            try
            {
                var devices = Endpoint.List(mic);
                string id = mic ? profile.MicrophoneId : profile.OutputId;
                var selected = devices.Find(d => d.Id == id);
                if (selected == null)
                {
                    selected = new(id, "Dispositivo desconectado");
                    devices.Add(selected);
                }
                var chooser = Choice(devices, selected, d =>
                {
                    if (mic)
                        profile.MicrophoneId = d.Id;
                    else
                        profile.OutputId = d.Id;
                    Commit(true);
                }, 340);
                chooser.ToolTip = selected.Label;
                Row(panel, mic ? "Entrada de micrófono" : "Salida que se graba", chooser);
            }
            catch (Exception ex) { panel.Children.Add(T(Strings.Texto111 + ex.Message, 13, "#F3B449")); }
        }
        Select(true);
        if (profile.Exe == "")
            Select(false);
        else
            panel.Children.Add(T(Strings.Texto112 + profile.Exe + ".exe, aunque cambies de auriculares.", 13, dim));
    }
}
