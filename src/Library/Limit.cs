using System.Windows;
namespace NexoClips;

public partial class MainWindow
{
    async Task CheckLimit(string latest)
    {
        var folder = cfg.Folder;
        long limit = cfg.LimitGB * 1073741824L;
        var files = await Task.Run(() => Files(count: int.MaxValue));
        if (folder != cfg.Folder)
            return;
        long excess = files.Sum(f => f.Length) - limit;
        if (excess <= 0)
            return;
        Tell(Local("La carpeta supera el límite de medios.", "Media folder exceeds the storage limit."));
        Popup(Alert.Failure, Notice.Text);
        if (!cfg.CleanOld)
            return;
        var remove = new List<FileInfo>();
        foreach (var f in files.Reverse())
        {
            if (excess <= 0)
                break;
            if (f.FullName == latest || f.FullName == editingPath || LibraryService.Favorite(f))
                continue;
            remove.Add(f);
            excess -= f.Length;
        }
        if (remove.Count > 0 && MessageBox.Show((Spanish ? $"¿Eliminar definitivamente los {remove.Count} archivos más antiguos de {folder}? Esta acción no se puede deshacer." : $"Permanently delete the {remove.Count} oldest files in {folder}? This cannot be undone."), Local("Límite de medios", "Media limit"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
        {
            foreach (var f in remove)
                DeleteLocal(f.FullName);
            if (page == 4 || page == 0)
                ShowPage(page);
        }
    }
}
