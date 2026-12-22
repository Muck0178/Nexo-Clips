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
        ShowPage(new[] { 0, 5, 3, 5, 1 }[welcome], fromGuide: true);
        var c = Card();
        var parent = (Border)c.Parent;
        Body.Children.Remove(parent);
        Body.Children.Insert(0, parent);
        var steps = new[] { "", Local("Elige la carpeta de medios", "Choose a media folder"), Local("Añade el ejecutable del juego", "Add the game executable"), Local("Personaliza los atajos", "Customize shortcuts"), Local("Selecciona la calidad", "Select quality") };
        Row(c, $"{welcome} / 4   {steps[welcome]}", Line(Btn(Local("Omitir", "Skip"), () => { welcome = 5; Guide(); }), Btn(welcome == 4 ? Local("Terminar", "Finish") : Local("Siguiente", "Next"), () => { welcome++; Guide(); }, true)));
        if (welcome == 1)
            Row(c, Local("Carpeta", "Folder"), Btn(Local("Elegir", "Choose"), ChooseFolder), cfg.Folder);
    }
}
