using System.Windows;
using System.Windows.Controls;
namespace NexoClips;

public partial class MainWindow
{
    int welcome;
    void Intro()
    {
        if (!Config.FirstRun)
            return;
        welcome = 1;
        Guide();
    }
    void Guide()
    {
        if (welcome == 0)
            return;
        if (welcome > 4)
        {
            welcome = 0;
            Commit();
            ShowPage(0);
            return;
        }
        settingsTab = welcome==3 ? 1 : 0;
        ShowPage(new[] { 0, 5, 3, 5, 1 }[welcome]);
        var c = Card();
        var parent = (Border)c.Parent;
        Body.Children.Remove(parent);
        Body.Children.Insert(0, parent);
        var steps = new[] { "", "Elige la carpeta de medios", "Añade el ejecutable del juego", "Personaliza los atajos", "Selecciona la calidad" };
        Row(c, $"{welcome} / 4   {steps[welcome]}", Line(Btn("Omitir", () => { welcome = 5; Guide(); }), Btn(welcome == 4 ? "Terminar" : "Siguiente", () => { welcome++; Guide(); }, true)));
        if (welcome == 1)
            Row(c, "Carpeta", Btn("Elegir", ChooseFolder), cfg.Folder);
    }
}
