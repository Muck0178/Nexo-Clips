using System.Windows;
using Microsoft.Win32;
namespace NexoClips;

public partial class MainWindow
{
    void Remember()
    {
        if (!BackgroundClose || Config.FirstRun && welcome != 0)
            return;
        var rect = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        if (rect.Width < MinWidth || rect.Height < MinHeight || !double.IsFinite(rect.Left + rect.Top))
            return;
        cfg.X = rect.Left;
        cfg.Y = rect.Top;
        cfg.W = rect.Width;
        cfg.H = rect.Height;
        try
        {
            cfg.Write();
        }
        catch (Exception ex) { Log.Write("Ventana", ex); }
    }
    public void Launch()
    {
        if (cfg.W >= MinWidth && cfg.H >= MinHeight && System.Windows.Forms.Screen.AllScreens.Any(x => x.WorkingArea.Contains((int)cfg.X + 40, (int)cfg.Y + 40)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = cfg.X;
            Top = cfg.Y;
            Width = cfg.W;
            Height = cfg.H;
        }
        BeginLaunch();
        if (cfg.StartHidden && !Config.FirstRun && !showChanges)
        {
            ShowActivated = false;
            Opacity = 0;
        }
        Show();
        if (Opacity == 0)
        {
            ToTray();
            Opacity = 1;
        }
    }
    void Login(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (enable)
                key.SetValue("NexoClips", "\"" + Environment.ProcessPath + "\"");
            else
                key.DeleteValue("NexoClips", false);
            cfg.AutoStart = enable;
            Commit();
        }
        catch (Exception e) { Log.Write("Inicio", e); Tell(e.Message); ShowPage(5); }
    }
}
