using System.Text.Json;
using System.Text.RegularExpressions;

namespace NexoClips;

sealed partial class LibraryService
{
    // The original recorder encodes the type in the name. Keep only exceptions
    // locally, with size and timestamp to avoid misclassifying a replacement.
    sealed record Kind(string Category, long Size, long Modified, bool Favorite = false, long[]? Markers = null);
    static readonly object namesLock = new();
    static string? loadedIndex;
    static Dictionary<string, Kind> kinds = new(StringComparer.OrdinalIgnoreCase);
    static string IndexPath => Path.Combine(Config.Root, "media-kinds.json");

    static void LoadKinds()
    {
        if (loadedIndex == IndexPath) return;
        var data = File.Exists(IndexPath)
            ? JsonSerializer.Deserialize<Dictionary<string, Kind>>(File.ReadAllText(IndexPath))
            : null;
        kinds = new(data ?? new(), StringComparer.OrdinalIgnoreCase);
        loadedIndex = IndexPath;
    }

    static string DefaultCategory(string name) =>
        name.StartsWith("Grabación - ", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Recording - ", StringComparison.OrdinalIgnoreCase) ? "Grabaciones" : "Clips";

    internal static string Category(FileInfo file)
    {
        if (file.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase)) return "Fotos";
        lock (namesLock)
        {
            try
            {
                LoadKinds();
                if (kinds.TryGetValue(file.FullName, out var value) && file.Exists &&
                    value.Size == file.Length && value.Modified == file.LastWriteTimeUtc.Ticks)
                    return value.Category;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                Log.Write("Media index", e);
            }
        }
        return DefaultCategory(file.Name);
    }

    internal static bool Favorite(FileInfo file)
    {
        lock (namesLock)
        {
            try { LoadKinds(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                Log.Write("Favorites", e);
                return false;
            }
            return kinds.TryGetValue(file.FullName, out var item) && item.Favorite &&
                file.Exists && item.Size == file.Length && item.Modified == file.LastWriteTimeUtc.Ticks;
        }
    }

    internal static long[] Markers(FileInfo file)
    {
        lock (namesLock)
        {
            try
            {
                LoadKinds();
                if (kinds.TryGetValue(file.FullName, out var entry) && file.Exists &&
                    entry.Size == file.Length && entry.Modified == file.LastWriteTimeUtc.Ticks)
                    return entry.Markers ?? [];
            }
            catch (Exception ex) { Log.Write("Markers", ex); }
            return [];
        }
    }

    internal static void StoreMarkers(FileInfo file, IEnumerable<long> values)
    {
        var marks = values.Where(ms => ms >= 0 && ms < TimeSpan.MaxValue.TotalMilliseconds)
            .Distinct().Order().ToArray();
        if (marks.Length == 0) return;
        lock (namesLock)
        {
            LoadKinds();
            var next = new Dictionary<string, Kind>(kinds, StringComparer.OrdinalIgnoreCase);
            next[file.FullName] = new Kind(Category(file), file.Length, file.LastWriteTimeUtc.Ticks, Favorite(file), marks);
            SaveKinds(next);
        }
    }

    internal static void SetFavorites(IEnumerable<FileInfo> files, bool favorite)
    {
        lock (namesLock)
        {
            LoadKinds();
            var next = new Dictionary<string, Kind>(kinds, StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                var current = new FileInfo(file.FullName);
                if (!current.Exists || current.Length != file.Length || current.LastWriteTimeUtc != file.LastWriteTimeUtc)
                    throw new IOException(Local("Actualiza la biblioteca.", "Refresh the library."));
                var category = Category(current);
                var marks = Markers(current);
                if (marks.Length > 0 || favorite || (category != "Fotos" && category != DefaultCategory(file.Name)))
                    next[file.FullName] = new Kind(category, file.Length, file.LastWriteTimeUtc.Ticks, favorite, marks);
                else next.Remove(file.FullName);
            }
            SaveKinds(next);
        }
    }

    static void SaveKinds(Dictionary<string, Kind> next)
    {
        Directory.CreateDirectory(Config.Root);
        File.WriteAllText(IndexPath + ".tmp", JsonSerializer.Serialize(next));
        File.Move(IndexPath + ".tmp", IndexPath, true);
        kinds = next;
    }

    internal static void RemoveKind(string path)
    {
        lock (namesLock)
        {
            try
            {
                LoadKinds();
                if (!kinds.ContainsKey(path)) return;
                var next = new Dictionary<string, Kind>(kinds, StringComparer.OrdinalIgnoreCase);
                next.Remove(path);
                SaveKinds(next);
            }
            catch (Exception e) { Log.Write("Media index", e); }
        }
    }

    internal static string RenameMedia(FileInfo source, string input)
    {
        string stem = input.Trim();
        string ext = source.Extension;
        if (ext.ToLowerInvariant() is not (".mp4" or ".mkv" or ".png"))
            throw new ArgumentException(Local("Formato no compatible.", "Unsupported media format."));
        if (stem.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) stem = stem[..^ext.Length].TrimEnd();
        string name = stem + ext;
        if (stem.Length == 0 || stem.EndsWith('.') || name.Length > 255 ||
            stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.Contains(".tmp.", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(stem, @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(?:\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new ArgumentException(Local("Elige un nombre válido para Windows.", "Choose a valid Windows file name."));

        string path = Path.Combine(source.DirectoryName!, name);
        lock (namesLock)
        {
            var current = new FileInfo(source.FullName);
            if (!current.Exists || current.Length != source.Length || current.LastWriteTimeUtc != source.LastWriteTimeUtc)
                throw new IOException(Local("El archivo cambió. Actualiza la biblioteca.", "The file changed. Refresh the library."));
            if (source.Name == name) return source.FullName;
            if ((!path.Equals(source.FullName, StringComparison.OrdinalIgnoreCase) && File.Exists(path)) || Directory.Exists(path))
                throw new IOException(Local("Ya existe un archivo con ese nombre.", "A file with that name already exists."));

            LoadKinds();
            string category = Category(current);
            var previous = kinds;
            var next = new Dictionary<string, Kind>(kinds, StringComparer.OrdinalIgnoreCase);
            bool changed = next.Remove(source.FullName);
            changed |= next.Remove(path);
            bool favorite = Favorite(current);
            var marks = Markers(current);
            if (marks.Length > 0 || favorite || (category != "Fotos" && DefaultCategory(name) != category))
            {
                next[path] = new Kind(category, current.Length, current.LastWriteTimeUtc.Ticks, favorite, marks);
                changed = true;
            }
            if (changed) SaveKinds(next);
            try { File.Move(source.FullName, path); }
            catch
            {
                if (changed) SaveKinds(previous);
                throw;
            }
            return path;
        }
    }
}
