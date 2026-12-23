using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NexoClips;

public partial class MainWindow
{
    internal static DataObject DragFiles(IEnumerable<FileInfo> files)
    {
        var paths = new System.Collections.Specialized.StringCollection();
        foreach (var file in files)
        {
            var current = new FileInfo(file.FullName);
            if (!current.Exists || current.Length != file.Length || current.LastWriteTimeUtc != file.LastWriteTimeUtc)
                throw new IOException(Local("El archivo cambió. Actualiza la biblioteca.", "The file changed. Refresh the library."));
            paths.Add(file.FullName);
        }
        var data = new DataObject();
        data.SetFileDropList(paths);
        return data;
    }

    void EnableFileDrag(Button tile, Func<IEnumerable<FileInfo>> files)
    {
        Point? start = null;
        tile.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(this);
        tile.PreviewMouseLeftButtonUp += (_, _) => start = null;
        tile.LostMouseCapture += (_, _) => start = null;
        tile.PreviewMouseMove += (_, e) =>
        {
            if (start is not Point from || !tile.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed ||
                UpdateBlocked || selecting) return;
            var delta = e.GetPosition(this) - from;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            start = null;
            e.Handled = true;
            tile.ReleaseMouseCapture();
            StopHover();
            try
            {
                // Only offer copy. Explorer may otherwise move the original out of the library.
                DragDrop.DoDragDrop(tile, DragFiles(files()), DragDropEffects.Copy);
            }
            catch (Exception ex) { Tell(ex.Message); }
        };
    }
}
