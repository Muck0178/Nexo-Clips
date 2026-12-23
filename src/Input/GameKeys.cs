using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
namespace NexoClips;

public partial class MainWindow
{
    readonly DispatcherTimer keyTimer = new() { Interval = TimeSpan.FromMilliseconds(24) };
    readonly long[] lastPress = new long[ShortcutCount + 1];
    bool exiting;
    public bool BackgroundClose
    {
        get; set;
    }
    void ToTray()
    {
        StopHover();
        CancelKey();
        player?.SetPause(true);
        tray.Visible = true;
        Hide();
    }
    void Quit()
    {
        exiting = true;
        Close();
        exiting = false;
    }
    void Trigger(int id, string via = "Windows")
    {
        if (UpdateBlocked || editing != 0 || selecting || id < 1 || id > ShortcutCount)
            return;
        var now = Environment.TickCount64;
        if (now - lastPress[id] < 240)
            return;
        lastPress[id] = now;
        Status(Shortcut(BindingFor(id)) + " · " + via + (id == 1 ? (rec == null ? Local(" · Sin captura", " · No capture") : Local(" · Guardar clip", " · Save clip")) : ""));
        if (id == 6) { AddMarker(); return; }
        if (id == 5) { ToggleOverlay(); return; }
        if (id == 4) CloseOverlay(true);
        if (id == 1)
            Save();
        else if (id == 2)
            Toggle();
        else if (id == 3)
            Record();
        else if (id == 4)
            Photo();

    }
    void GameKeys()
    {
        if (editing != 0 || selecting || IsActive || !cfg.GameKeys)
            return;
        for (int id = 1; id <= ShortcutCount; id++)
        {
            if (!shortcuts.TryGetValue(id, out var chord)) continue;
            bool pressed = Down(chord.key);
            bool edge = pressed && !held[id];
            held[id] = pressed;
            if (!edge)
                continue;
            int mods = (Down(18) ? 1 : 0) | (Down(17) ? 2 : 0) | (Down(16) ? 4 : 0) | (Down(91) || Down(92) ? 8 : 0);
            if (chord.mods == mods)
                Trigger(id, Local("Compatibilidad", "Compatibility"));
        }
    }
}
