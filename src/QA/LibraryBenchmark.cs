#if QA
using System.Windows.Controls;
using System.Threading;
namespace NexoClips;

public partial class MainWindow
{
    internal async Task BenchmarkLibrary(string dir, string log)
    {
        var files = LibraryService.Files(dir, count: 12);
        if (files.Length != 12) throw new Exception("Expected 12 synthetic videos");
        for (int pass = 0; pass < 3; pass++)
        {
            var watch = Stopwatch.StartNew();
            var labels = files.Select(_ => new TextBlock()).ToArray();
            await Task.WhenAll(files.Select((f,i) => DurationLabel(f, labels[i], CancellationToken.None)));
            if (labels.Any(l => l.Text != "00:00:16")) throw new Exception("Missing duration");
            File.AppendAllText(log, $"{Updates.Current} pass {pass}: {watch.Elapsed.TotalMilliseconds:F2} ms\n");
        }
    }
}
#endif
