global using static NexoClips.SourceService;
using System.Runtime.InteropServices;
using System.Text;
namespace NexoClips;

static class SourceService
{
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h, out int id);
    delegate bool Visit(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback, IntPtr state);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder buffer, int length);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attr, out int value, int size);
    internal sealed record Source(IntPtr Handle, int Pid, string Exe, string Title)
    {
        public bool Open
        {
            get
            {
                GetWindowThreadProcessId(Handle, out int id);
                return id == Pid && id != 0;
            }
        }
    }
    internal static List<Source> Windows(bool includeSelf = false)
    {
        var result = new List<Source>();
        EnumWindows((w, _) =>
        {
            try
            {
                GetWindowThreadProcessId(w, out int id);
                if (!includeSelf && id == Environment.ProcessId || !IsWindowVisible(w))
                    return true;
                if (DwmGetWindowAttribute(w, 14, out int hidden, 4) == 0 && hidden != 0)
                    return true;
                var buffer = new StringBuilder(512);
                if (GetWindowText(w, buffer, buffer.Capacity) == 0)
                    return true;
                using var app = Process.GetProcessById(id);
                if (app.ProcessName != "ApplicationFrameHost" && buffer.ToString() == "Program Manager")
                    return true;
                result.Add(new(w, id, app.ProcessName, buffer.ToString()));
            }
            catch { }
            return true;
        }, 0);
        return result;
    }
    internal static List<Source> Scan(Profile[] profiles)
    {
        List<Source> found = [];
        foreach (var profile in profiles)
        foreach (var app in Process.GetProcessesByName(profile.Exe))
        {
            using (app)
            {
                try
                {
                    var p = Matches(profile, app) ? profile : null;
                    if (p != null && app.MainWindowHandle != 0)
                        found.Add(new(app.MainWindowHandle, app.Id, p.Exe, p.Name));
                }
                catch { }
            }
        }
        return found;
    }
    static bool Matches(Profile profile, Process app)
    {
        try
        {
            return app.ProcessName.Equals(profile.Exe, StringComparison.OrdinalIgnoreCase) &&
         (profile.ExePath == "" || profile.ExePath.Equals(app.MainModule?.FileName, StringComparison.OrdinalIgnoreCase));
        }
        catch { return false; }
    }
    internal static (IntPtr window, int pid) Locate(Profile profile)
    {
        var apps = Process.GetProcessesByName(profile.Exe);
        try
        {
            foreach (var app in apps)
            {
                try
                {
                    if (Matches(profile, app) && app.MainWindowHandle != 0)
                        return (app.MainWindowHandle, app.Id);
                }
                catch { }
            }
        }
        finally { foreach (var app in apps) app.Dispose(); }
        return default;
    }
}