using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using System.Threading;
using LibVLCSharp.Shared;
using MediaPlayer = LibVLCSharp.Shared.MediaPlayer;
using LibVLCSharp.WPF;
namespace NexoClips;

public partial class MainWindow
{
    CancellationTokenSource? previews;
    int playerVersion;
    Task<LibVLC>? initializing;
    internal static void PreparePlayer()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64");
        Core.Initialize(directory);
        using var cache = new LibVLC("--reset-plugins-cache", "--no-metadata-network-access");
    }
    long releaseEngineAt;
    Task releasingPlayers = Task.CompletedTask;
    Task<LibVLC> GetPlayerEngine()
    {
        releaseEngineAt = Environment.TickCount64 + 120_000;
        if (initializing is { IsFaulted: true }) initializing = null;
        var prior = releasingPlayers;
        return initializing ??= Task.Run(async () =>
        {
            await prior.ConfigureAwait(false);
            Core.Initialize(Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64"));
            return new LibVLC("--no-video-title-show", "--no-snapshot-preview", "--no-metadata-network-access", "--file-caching=100", "--no-sub-autodetect-file");
        });
    }

    async Task WarmPlayer() => await GetPlayerEngine();

    void ReleaseIdleEngine(long now)
    {
        if (initializing != null && player == null && !viewingMedia && now >= releaseEngineAt)
            DisposeEngine();
    }

    void DisposeEngine()
    {
        if (initializing is not { } task) return;
        initializing = null;
        var prior = releasingPlayers;
        releasingPlayers = Task.Run(async () =>
        {
            try
            {
                await prior.ConfigureAwait(false);
                (await task.ConfigureAwait(false)).Dispose();
            }
            catch (Exception ex) { Log.Write("LibVLC", ex); }
        });
    }
    static async Task ReleasePlayer(Task previous, MediaPlayer old)
    {
        // Stop can wait for decoder threads. Never block the WPF message pump.
        await previous.ConfigureAwait(false);
        try
        {
            using (old) old.Stop();
        }
        catch (Exception ex) { Log.Write("LibVLC", ex); }
    }
    MediaPlayer? player, microphonePlayer;
    VideoView? view;
    DispatcherTimer? playback;
    TextBox? librarySearch;
    int libraryPage;
    const int PageSize = 48;
    bool viewingMedia;
    Action<Key>? playbackKey;
    readonly DispatcherTimer searchTimer = new() { Interval = TimeSpan.FromMilliseconds(260) };

    void LibraryKeys(object sender, KeyEventArgs e)
    {
        if (UpdateBlocked || editing != 0 || e.Handled) return;
        if (Keyboard.Modifiers != ModifierKeys.None || !viewingMedia || Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return;
        if (e.Key == Key.Escape)
        {
            ShowPage(page);
            e.Handled = true;
        }
        else if (playbackKey != null && e.Key is Key.Space or Key.Left or Key.Right or Key.M &&
                 Keyboard.FocusedElement is not (ComboBox or Slider or TextBox))
        {
            if (!e.IsRepeat || e.Key is Key.Left or Key.Right) playbackKey(e.Key);
            e.Handled = true;
        }
    }

    void ApplySearch()
    {
        searchTimer.Stop();
        if (UpdateBlocked || librarySearch is not { } box || page != 4 || viewingMedia) return;
        int caret = box.CaretIndex;
        bool active = box.IsKeyboardFocusWithin;
        if (searchText == box.Text) return;
        searchText = box.Text;
        libraryPage = 0;
        ShowPage(4);
        if (active && librarySearch != null)
        {
            var next = librarySearch;
            _ = Dispatcher.InvokeAsync(() =>
            {
                if (next != librarySearch || UpdateBlocked) return;
                next.Focus();
                next.CaretIndex = Math.Min(caret, next.Text.Length);
            }, DispatcherPriority.Loaded);
        }
    }

    void ClosePlayer()
    {
        StopHover();
        recentList = null;
        refreshOnRestore = false;
        loadVisibleTiles = null;
        searchTimer.Stop();
        librarySearch = null;
        playbackKey = null;
        viewingMedia = false;
        playerVersion++;
        previews?.Cancel();
        previews?.Dispose();
        previews = null;
        playback?.Stop();
        playback = null;
        if (microphonePlayer is { } secondary)
        {
            microphonePlayer = null;
            var prior = releasingPlayers;
            releasingPlayers = Task.Run(() => ReleasePlayer(prior, secondary));
        }
        var old = player;
        if (old != null) releaseEngineAt = Environment.TickCount64 + 120_000;
        player = null;
        var screen = view;
        view = null;
        if (screen != null)
        {
            screen.MediaPlayer = null;
            screen.Dispose();
        }
        if (old != null)
        {
            var previous = releasingPlayers;
            releasingPlayers = Task.Run(() => ReleasePlayer(previous, old));
        }
    }
    readonly LibraryService library = new();
    async Task Preview(FileInfo f, Image image, CancellationToken token)
    {
        var result = await library.Preview(f, token);
        if (!token.IsCancellationRequested)
            image.Source = result;
    }
    FileInfo[] Files(string category = "Todos", int count = 100) => LibraryService.Files(cfg.Folder, category, count);
    string searchText = "", sort = "Fecha";
    static readonly SemaphoreSlim probeSlots = new(2);
    async Task DurationLabel(FileInfo f, TextBlock label, CancellationToken token)
    {
        if (library.Duration(f) is string hit) { label.Text = hit; return; }
        await probeSlots.WaitAsync(token);
        try
        {
            var value = await DeliveryCopy.Tool("ffprobe.exe", token, "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", f.FullName);
            if (double.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out double seconds))
            {
                token.ThrowIfCancellationRequested();
                label.Text = TimeLabel((long)(seconds * 1000));
                library.RememberDuration(f, label.Text);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Log.Write(Local("Duración", "Duration"), e); }
        finally { probeSlots.Release(); }
    }
    void Share(FileInfo f)
    {
        if (cfg.Webhook == "")
        {
            Tell(Local("Configura un webhook en Discord.", "Set up a webhook in Discord."));
            return;
        }
        if (MessageBox.Show(this, Local("¿Enviar ", "Send ") + f.Name + Local(" al canal configurado en Discord?", " to the configured Discord channel?"), Local("Compartir", "Share"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            Upload(f.FullName);
    }
    bool favoritesOnly;
    string filter = "Todos";
    StackPanel? recentList;
    bool refreshOnRestore;

    void RefreshMedia()
    {
        if (viewingMedia || page is not (0 or 4)) return;
        if (!IsVisible || WindowState == WindowState.Minimized || UpdateBlocked)
        {
            refreshOnRestore = true;
            return;
        }
        refreshOnRestore = false;
        if (page == 0)
        {
            if (recentList != null) Recent(recentList);
        }
        else ShowPage(4);
    }

    void Recent(StackPanel list)
    {
        recentList = list;
        if (BackgroundClose && (!IsVisible || WindowState == WindowState.Minimized || UpdateBlocked))
        {
            refreshOnRestore = true;
            return;
        }
        previews?.Cancel();
        previews?.Dispose();
        previews = new();
        var token = previews.Token;
        _ = SafeRun("Recent", () => RecentAsync(list, token));
    }

    async Task RecentAsync(StackPanel list, CancellationToken token)
    {
        try
        {
            int version = playerVersion;
            string folder = cfg.Folder;
            var items = await Task.Run(() => LibraryService.Files(folder, count: 12));
            if (version != playerVersion || token.IsCancellationRequested) return;
            list.Children.Clear();
            if (items.Length == 0)
            {
                var message = new StackPanel { Margin = new(0, 28, 0, 0) };
                message.Children.Add(T(Strings.Texto79, 15, "White", true));
                message.Children.Add(T(Strings.Texto80, 13, dim));
                var path = Mono(cfg.Folder, 12, dim);
                path.Margin = new(0, 16, 0, 15);
                message.Children.Add(path);
                message.Children.Add(Btn(Strings.Texto53, ChooseFolder));
                list.Children.Add(message);
                return;
            }
            var tiles = new List<(FileInfo f, Image image)>();
            foreach (var f in items)
            {
                var img = new Image { Stretch = Stretch.UniformToFill };
                tiles.Add((f, img));
                var thumbnail = new Grid
                {
                    Width = cfg.Compact ? 68 : 82, Height = cfg.Compact ? 42 : 50,
                    Background = ColorOf("#151617"), ClipToBounds = true, Margin = new(0, 0, 9, 0),
                    Children = { img }
                };
                DockPanel.SetDock(thumbnail, Dock.Left);
                var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var title = T(Path.GetFileNameWithoutExtension(f.Name), 12, "White", true);
                title.TextTrimming = TextTrimming.CharacterEllipsis;
                title.TextWrapping = TextWrapping.NoWrap;
                labels.Children.Add(title);
                labels.Children.Add(T($"{DisplayOption(Category(f))}  ·  {f.LastWriteTime:HH:mm}", 11, dim));
                var b = Btn("", () => PlayClip(f));
                EnableFileDrag(b, () => new[] { f });
                b.Content = new DockPanel { Children = { thumbnail, labels } };
                b.Padding = new(4);
                b.BorderBrush = ColorOf("#383A3C");
                b.ToolTip = f.Name;
                System.Windows.Automation.AutomationProperties.SetName(b, f.Name);
                b.Margin = new(0, 0, 6, 0);
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                if (Category(f) != "Fotos")
                {
                    var edit = Btn("", () => PlayClip(f, true));
                    edit.Content = Glyph("\uE70F", 14);
                    edit.Padding = new(7);
                    edit.Margin = new(0, 0, 4, 0);
                    edit.ToolTip = Local("Editar video", "Edit video");
                    System.Windows.Automation.AutomationProperties.SetName(edit, (string)edit.ToolTip);
                    actions.Children.Add(edit);
                }
                actions.Children.Add(RemoveButton(f, true));
                var row = Pair(b, actions);
                row.Margin = new(0, 0, 0, 6);
                list.Children.Add(row);
            }
            try
            {
                await Task.WhenAll(tiles.Select(item => Preview(item.f, item.image, token)));
            }
            catch (OperationCanceledException) { }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception e) { Tell(e.Message); }
    }
    internal static void DeleteLocal(string path)
    {
        File.Delete(path);
        RemoveKind(path);
    }
    Button RemoveButton(FileInfo file, bool compact)
    {
        var button = Btn(Strings.Texto81, () =>
        {
            if (editingPath == file.FullName)
            {
                Tell(Strings.Texto82);
                return;
            }
            if (MessageBox.Show(this, Local("¿Eliminar definitivamente este archivo? No se podrá recuperar desde la Papelera.\n\n", "Permanently delete this file? It cannot be recovered from the Recycle Bin.\n\n") + file.FullName, Local("Eliminar definitivamente", "Delete permanently"),
             MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            ClosePlayer();
            Body.Children.Clear();
            int version = playerVersion;
            _ = SafeRun("Delete", async () =>
            {
                try
                {
                    await releasingPlayers.WaitAsync(TimeSpan.FromSeconds(8));
                    DeleteLocal(file.FullName);
                    library.Forget(file);
                    Tell(Strings.Texto83 + file.Name);
                }
                catch (Exception ex) { Log.Write("Library.cs", ex); Tell(Strings.Texto85 + ex.Message); }
                finally { if (playerVersion == version) ShowPage(page); }
            });
        });
        button.ToolTip = Local("Eliminar definitivamente · ", "Delete permanently · ") + file.Name;
        System.Windows.Automation.AutomationProperties.SetName(button, Local("Eliminar ", "Delete ") + file.Name);
        if (compact)
        {
            button.Content = Glyph("\uE74D", 15);
            button.Padding = new(8);
            button.VerticalAlignment = VerticalAlignment.Center;
        }
        return button;
    }
    void ChooseFolder()
    {
        var d = new Microsoft.Win32.OpenFolderDialog();
        if (d.ShowDialog() == true)
        {
            cfg.Folder = d.FolderName;
            Commit(true);
        }
    }
    void Library() => _ = SafeRun("Library", () => LibraryAsync());
    async Task LibraryAsync()
    {
        var c = Card();
        var favorites = Btn(Local("Favoritos", "Favorites"), () => { favoritesOnly = !favoritesOnly; libraryPage = 0; ShowPage(4); }, favoritesOnly);
        var categories = Choice(new[] { "Todos", "Clips", "Grabaciones", "Fotos" }, filter, v => { filter = v; libraryPage = 0; ShowPage(4); }, 130);
        System.Windows.Automation.AutomationProperties.SetName(categories, Local("Tipo de captura", "Capture type"));
        var toolbar = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (FrameworkElement item in new FrameworkElement[] { categories, favorites,
            Btn(Strings.Texto87, () => ShowPage(4)), Btn(Strings.Texto68, () => Open(Directory.CreateDirectory(cfg.Folder).FullName)) })
        {
            item.Margin = new(0, 0, 7, 4);
            toolbar.Children.Add(item);
        }
        c.Children.Add(toolbar);
        var location = T(cfg.Folder, 12, dim);
        location.TextWrapping = TextWrapping.NoWrap;
        location.TextTrimming = TextTrimming.CharacterEllipsis;
        location.ToolTip = cfg.Folder;
        location.Margin = new(0, 3, 0, 3);
        c.Children.Add(location);
        try
        {
            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool onlyStars = favoritesOnly;
            var search = librarySearch = new TextBox { Text = searchText, Width = 196, Foreground = Brushes.White, Background = ColorOf("#171819"), Padding = new(6), VerticalContentAlignment = VerticalAlignment.Center, BorderThickness = new(0), Height = 32 };
            var find = Btn("", () => { search.Focus(); search.SelectAll(); });
            find.ToolTip = Local("Buscar en la biblioteca", "Search library");
            System.Windows.Automation.AutomationProperties.SetName(find, (string)find.ToolTip);
            System.Windows.Automation.AutomationProperties.SetName(search, (string)find.ToolTip);
            find.Content = Glyph("\uE721", 16);
            find.Width = find.Height = 32;
            find.Padding = new(0);
            var field = new StackPanel { Orientation = Orientation.Horizontal };
            field.Children.Add(find);
            field.Children.Add(search);
            var searchBox = new Border { BorderThickness = new(1), BorderBrush = ColorOf("#545556"), CornerRadius = new(3), Child = field };
            search.IsKeyboardFocusedChanged += (_, _) => searchBox.BorderBrush = ColorOf(search.IsKeyboardFocused ? accent : "#545556");
            var clear = Btn(Local("Limpiar", "Clear"), () => { search.Clear(); ApplySearch(); });
            clear.IsEnabled = search.Text.Length != 0;
            search.TextChanged += (_, _) =>
            {
                clear.IsEnabled = search.Text.Length != 0;
                searchTimer.Stop();
                searchTimer.Start();
            };
            search.KeyDown += (_, e) =>
            {
                if (e.Key is not (Key.Escape or Key.Enter)) return;
                if (e.Key == Key.Escape) search.Clear();
                ApplySearch();
                e.Handled = true;
            };
            var erase = Btn(Local("Eliminar selección", "Delete selection"), () => { });
            erase.IsEnabled = false;
            erase.Visibility = Visibility.Collapsed;
            FileInfo[] visibleFiles = [];
            erase.Click += (_, _) =>
            {
                if (MessageBox.Show(this, (Spanish ? $"¿Eliminar definitivamente {selected.Count} archivos? Esta acción no se puede deshacer." : $"Permanently delete {selected.Count} files? This cannot be undone."), Local("Biblioteca", "Library"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return;
                try
                {
                    foreach (var entry in visibleFiles.Where(item => selected.Contains(item.FullName)))
                    {
                        var path = entry.FullName;
                        if (path != editingPath)
                        {
                            var current = new FileInfo(path);
                            if (!current.Exists || current.Length != entry.Length || current.LastWriteTimeUtc != entry.LastWriteTimeUtc)
                                throw new IOException(Local("El archivo cambió. Actualiza la biblioteca.", "The file changed. Refresh the library."));
                            DeleteLocal(path);
                            library.Forget(new FileInfo(path));
                        }
                    }
                }
                catch (Exception ex) { Log.Write("Borrado", ex); Tell(ex.Message); }
                ShowPage(4);
            };
            Row(c, Local("Nombre o juego", "Name or game"), Line(searchBox, clear, Choice(new[] { "Fecha", "Tamaño", "Juego" }, sort, x => { sort = x; libraryPage = 0; ShowPage(4); }, 110)));
            int version = playerVersion;
            var (folder, category, query, ordering) = (cfg.Folder, filter, searchText, sort);
            var matches = await Task.Run(() =>
            {
                var term = query.Trim();
                var source = LibraryService.MediaFiles(folder, category)
                    .Where(f => f.Name.Contains(term, StringComparison.OrdinalIgnoreCase) && (!onlyStars || LibraryService.Favorite(f)));
                return (ordering switch
                {
                    "Tamaño" => source.OrderByDescending(f => f.Length).ThenByDescending(f => f.LastWriteTimeUtc),
                    "Juego" => source.OrderBy(f => f.Name.Replace("Grabación - ", "").Replace("Recording - ", "")).ThenByDescending(f => f.LastWriteTimeUtc),
                    _ => source.OrderByDescending(f => f.LastWriteTimeUtc)
                }).ToArray();
            });
            if (playerVersion != version) return;
            var reveal = revealMedia;
            revealMedia = null;
            if (reveal != null)
            {
                int index = Array.FindIndex(matches, f => f.FullName.Equals(reveal, StringComparison.OrdinalIgnoreCase));
                if (index >= 0) libraryPage = index / PageSize;
            }
            int pages = Math.Max(1, (matches.Length + PageSize - 1) / PageSize);
            libraryPage = Math.Clamp(libraryPage, 0, pages - 1);
            var files = matches.Skip(libraryPage * PageSize).Take(PageSize).ToArray();
            visibleFiles = files;
            var tiles = new List<(Button check, Button star, Button tile, FileInfo file)>();
            int anchor = -1;
            var mark = Btn("", () => { });
            var all = Btn("", () => { });
            void UpdateSelection()
            {
                bool any = selected.Count > 0;
                all.Content = any ? Local("Deseleccionar", "Clear selection") : Local("Seleccionar página", "Select page");
                mark.Visibility = erase.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                mark.Content = files.Any(f => selected.Contains(f.FullName) && !LibraryService.Favorite(f))
                    ? Local("Añadir a favoritos", "Add to favorites") : Local("Quitar de favoritos", "Remove favorites");
                erase.Content = Local("Eliminar", "Delete") + $" ({selected.Count})";
                erase.IsEnabled = any;
                foreach (var (check, star, tile, item) in tiles)
                {
                    bool chosen = selected.Contains(item.FullName);
                    check.Content = Glyph(chosen ? "\uE73A" : "\uE739", 16, chosen ? accent : "White");
                    tile.Background = ColorOf(chosen ? "#503C1B" : "#232527");
                    bool on = LibraryService.Favorite(item);
                    star.Content = Glyph(on ? "\uE735" : "\uE734", 16, on ? accent : "White");
                    star.ToolTip = on ? Local("Quitar de favoritos", "Remove favorite") : Local("Añadir a favoritos", "Add favorite");
                }
            }
            void FavoriteItems(FileInfo[] chosen)
            {
                try
                {
                    LibraryService.SetFavorites(chosen, chosen.Any(item => !LibraryService.Favorite(item)));
                    if (onlyStars) ShowPage(4);
                    else UpdateSelection();
                }
                catch (Exception ex) { Tell(ex.Message); }
            }
            void SelectTile(int index)
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && anchor >= 0)
                {
                    for (int i = Math.Min(anchor, index); i <= Math.Max(anchor, index); i++) selected.Add(files[i].FullName);
                }
                else if (!selected.Add(files[index].FullName)) selected.Remove(files[index].FullName);
                anchor = index;
                UpdateSelection();
            }
            mark.Click += (_, _) => FavoriteItems(files.Where(f => selected.Contains(f.FullName)).ToArray());
            all.Click += (_, _) =>
            {
                if (selected.Count == 0) selected.UnionWith(files.Select(f => f.FullName));
                else selected.Clear();
                anchor = -1;
                UpdateSelection();
            };
            if (matches.Length > 0)
            {
                var previous = Btn(Local("Anterior", "Previous"), () => { libraryPage--; ShowPage(4); });
                var next = Btn(Local("Siguiente", "Next"), () => { libraryPage++; ShowPage(4); });
                previous.IsEnabled = libraryPage > 0;
                next.IsEnabled = libraryPage + 1 < pages;
                var count = Mono($"{libraryPage * PageSize + 1}–{libraryPage * PageSize + files.Length} / {matches.Length}", 13, dim);
                var controls = Line(previous, Mono($"{libraryPage + 1} / {pages}"), next);
                controls.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
                c.Children.Add(Pair(Line(count, all, mark, erase), controls));
            }
            if (files.Length == 0)
            {
                var blank = Card();
                blank.Children.Add(T(onlyStars ? Local("No hay favoritos para este filtro.", "No favorites match this filter.") : Strings.Texto88, 15, "White", true));
                return;
            }
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = Body.ActualWidth >= 740 ? 3 : 2 };
            grid.SizeChanged += (_, _) => grid.Columns = grid.ActualWidth >= 740 ? 3 : 2;
            Body.Children.Add(grid);
            var items = new List<(int index, FileInfo file, Image thumbnail, TextBlock? length)>();
            previews = new();
            var token = previews.Token;
            foreach (var f in files)
            {
                var card = new StackPanel();
                var frame = new Grid { Background = ColorOf("#151617"), ClipToBounds = true };
                frame.SizeChanged += (_, e) => { if (e.WidthChanged) frame.Height = frame.ActualWidth * 9 / 16; };
                var image = new Image { Stretch = Stretch.UniformToFill };
                TextBlock? length = null;
                frame.Children.Add(image);
                if (Category(f) != "Fotos")
                    frame.Children.Add(new Border { Background = ColorOf("#202122"), CornerRadius = new(3), Width = 44, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { FontFamily = new("Segoe MDL2 Assets"), Text = "\uE768", FontSize = 19, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
                card.Children.Add(frame);
                var caption = T(Path.GetFileNameWithoutExtension(f.Name), 14, "White", true);
                caption.TextWrapping = TextWrapping.NoWrap;
                caption.TextTrimming = TextTrimming.CharacterEllipsis;
                caption.Margin = new(5, 9, 40, 4);
                card.Children.Add(caption);
                var weight = f.Length < 104858 ? $"{Math.Max(1, f.Length / 1024)} KB" : $"{f.Length / 1048576.0:N1} MB";
                var info = T($"{DisplayOption(Category(f))}   ·   {f.LastWriteTime:dd/MM HH:mm}   ·   {weight}", 12, dim);
                info.TextWrapping = TextWrapping.NoWrap;
                info.TextTrimming = TextTrimming.CharacterEllipsis;
                info.Margin = new(5, 0, 40, 5);
                card.Children.Add(info);
                int index = tiles.Count;
                var button = Btn("", () =>
                {
                    if (selected.Count > 0 || (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0) SelectTile(index);
                    else PlayClip(f);
                });
                EnableFileDrag(button, () => selected.Contains(f.FullName)
                    ? files.Where(item => selected.Contains(item.FullName)) : new[] { f });
                button.Content = card;
                button.ToolTip = f.Name;
                button.Padding = new(6);
                button.Margin = new(0, 0, 10, 12);
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.Background = ColorOf("#232527");
                button.BorderBrush = ColorOf("#383A3C");
                var tile = new Grid();
                tile.Children.Add(button);
                var rename = Btn("", () => RenameFromLibrary(f));
                rename.ToolTip = Local("Cambiar nombre", "Rename") + " · " + f.Name;
                System.Windows.Automation.AutomationProperties.SetName(rename, (string)rename.ToolTip);
                rename.Content = Glyph("\uE70F", 14);
                rename.Padding = new(8);
                rename.HorizontalAlignment = HorizontalAlignment.Right;
                rename.VerticalAlignment = VerticalAlignment.Bottom;
                rename.Margin = new(0, 0, 23, 29);
                tile.Children.Add(rename);
                Button TileButton(int offset, Action action)
                {
                    var b = Btn("", action);
                    b.HorizontalAlignment = HorizontalAlignment.Right;
                    b.VerticalAlignment = VerticalAlignment.Top;
                    b.Margin = new(0, 14, offset, 0);
                    b.Padding = new(8);
                    tile.Children.Add(b);
                    return b;
                }
                var check = TileButton(100, () => SelectTile(index));
                check.ToolTip = Local("Seleccionar", "Select") + " · " + f.Name;
                var star = TileButton(62, () => FavoriteItems([f]));
                tiles.Add((check, star, button, f));
                if (Category(f) != "Fotos")
                {
                    if (cfg.HoverPreview) EnableHover(button, frame, f);
                    length = Mono("", 12);
                    length.Background = Brushes.Black;
                    length.HorizontalAlignment = HorizontalAlignment.Right;
                    length.VerticalAlignment = VerticalAlignment.Bottom;
                    length.Margin = new(6);
                    frame.Children.Add(length);
                    var cut = Btn(Strings.Texto41, () => PlayClip(f, true));
                    cut.HorizontalAlignment = HorizontalAlignment.Left;
                    cut.VerticalAlignment = VerticalAlignment.Top;
                    cut.Margin = new(14, 14, 0, 0);
                    cut.Padding = new(10, 6, 10, 6);
                    tile.Children.Add(cut);
                }
                var remove = RemoveButton(f, true);
                remove.HorizontalAlignment = HorizontalAlignment.Right;
                remove.VerticalAlignment = VerticalAlignment.Top;
                remove.Margin = new(0, 14, 24, 0);
                tile.Children.Add(remove);
                grid.Children.Add(tile);
                items.Add((index, f, image, length));
                if (f.FullName.Equals(reveal, StringComparison.OrdinalIgnoreCase))
                {
                    caption.Foreground = ColorOf(accent);
                    tile.Loaded += (_, _) => { if (version == playerVersion) tile.BringIntoView(); };
                }
                if ((index + 1) % 10 == 0)
                {
                    await Dispatcher.Yield(DispatcherPriority.Background);
                    if (token.IsCancellationRequested) return;
                }
            }
            UpdateSelection();
            // Load the viewport and one row ahead, rather than spawning tools for 48 files.
            loadVisibleTiles = () =>
            {
                if (token.IsCancellationRequested || WindowState == WindowState.Minimized || !grid.IsLoaded || !grid.IsVisible || grid.ActualHeight <= 0) return;
                double row = grid.ActualHeight / Math.Ceiling((double)files.Length / grid.Columns);
                double top = grid.TranslatePoint(new Point(), Scroll).Y;
                for (int i = 0; i < items.Count;)
                {
                    var (index, file, image, duration) = items[i];
                    double y = top + (index / grid.Columns) * row;
                    if (y < -2 * row || y > Scroll.ViewportHeight + row) { i++; continue; }
                    items.RemoveAt(i);
                    _ = SafeRun("Thumbnail", () => Preview(file, image, token));
                    if (duration != null) _ = SafeRun("Duration", () => DurationLabel(file, duration, token));
                }
                if (items.Count == 0) loadVisibleTiles = null;
            };
            grid.SizeChanged += (_, _) => loadVisibleTiles?.Invoke();
            await Dispatcher.Yield(DispatcherPriority.Loaded);
            if (!token.IsCancellationRequested) loadVisibleTiles?.Invoke();
        }
        catch (Exception ex) { Log.Write("Library.cs", ex); Tell(ex.Message); }
    }
    static string TimeLabel(long ms) => TimeSpan.FromMilliseconds(Math.Max(0, ms)).ToString(@"hh\:mm\:ss");
    void PlayClip(FileInfo file, bool openEditor = false) => _ = SafeRun(Local("Reproductor", "Player"), () => PlayAsync(file, openEditor));
    async Task PlayAsync(FileInfo file, bool openEditor)
    {
        showingStudio = false;
        StopPreview();
        ClosePlayer();
        viewingMedia = true;
        Body.Children.Clear();
        Scroll.ScrollToTop();
        Heading.Text = Local("Vista previa", "Preview");
        var top = Card();
        var edit = Btn(Strings.Texto41, () => { }, true);
        if (Category(file) == "Fotos")
            edit.Visibility = Visibility.Collapsed;
        Row(top, Path.GetFileNameWithoutExtension(file.Name), Line(edit, Btn(Local("Enviar a Discord", "Send to Discord"), () => Share(file)), RemoveButton(file, false), Btn(page == 0 ? Local("Volver al estudio", "Back to Studio") : Local("Volver a biblioteca", "Back to Library"), () => ShowPage(page))), file.LastWriteTime.ToString("g"));
        try
        {
            if (Category(file) == "Fotos")
            {
                var image = LoadPhoto(file);
                Body.Children.Add(new Image { Source = image, Height = Math.Clamp(ActualHeight - 385, 260, 750), Stretch = Stretch.Uniform });
                Row(Card(), $"{image.PixelWidth} × {image.PixelHeight} px", Btn(Strings.Texto89, () => Process.Start("explorer.exe", "/select,\"" + file.FullName + "\"")), file.FullName);
                return;
            }
            var version = playerVersion;
            var ready = GetPlayerEngine();
            if (!ready.IsCompleted)
                Tell(Local("Preparando reproductor…", "Preparing player…"));
            var engine = await ready;
            if (version != playerVersion)
                return;
            if (Notice.Text == Local("Preparando reproductor…", "Preparing player…"))
                Tell(file.Name);
            var mp = player = new MediaPlayer(engine);
            var screen = view = new VideoView { MediaPlayer = mp, Height = Math.Clamp(ActualHeight - 422, 200, 760) };
            Body.Children.Add(screen);
            var panel = Card();
            var seek = new Slider { Minimum = 0, Maximum = 1000, Margin = new(0, 0, 0, 9) };
            var volume = new Slider { Minimum = 0, Maximum = 100, Value = Math.Clamp(cfg.PlaybackVolume, 0, 100), Width = 90, VerticalAlignment = VerticalAlignment.Center };
            var clock = Mono("00:00 / 00:00", 13, dim);
            var play = Btn(Strings.Texto90, () =>
            {
                if (mp.State == VLCState.Ended)
                {
                    mp.Stop();
                    mp.Play();
                }
                else if (mp.IsPlaying)
                    mp.SetPause(true);
                else
                    mp.Play();
            }, true);
            var locate = Btn(Strings.Texto89, () => Process.Start("explorer.exe", "/select,\"" + file.FullName + "\""));
            var shortcutsHint = Local("Espacio · Pausa     ← / → · 5 s     M · Silencio     Esc · Volver",
                "Space · Play / pause     ← / → · 5 s     M · Mute     Esc · Back");
            play.ToolTip = shortcutsHint;
            double audibleVolume = volume.Value > 0 ? volume.Value : 70;
            playback = new() { Interval = TimeSpan.FromMilliseconds(60) };
            var times = Markers(file);
            if (times.Length == 0) panel.Children.Add(seek);
            else AddMarkedTimeline(panel, seek, mp, times);
            var transport = Line(play, clock, T(Strings.Texto91, 13, dim), volume);
            panel.Children.Add(Pair(transport, locate));
            volume.ValueChanged += (_, _) =>
            {
                if (mp != player) return;
                cfg.PlaybackVolume = (int)volume.Value;
                if (volume.Value > 0) audibleVolume = volume.Value;
                mp.Volume = cfg.PlaybackVolume;
            };
            BindTimeline(mp, seek, play, volume, clock, () => audibleVolume, out var jump, out var seeking);
            if (times.Length > 0) AddMarkerPicker(transport, mp, times, jump);
            CutControls(file, mp, seek, volume, screen, edit, engine, jump, seeking);
            playback.Tick += (_, _) =>
            {
                if (mp != player)
                    return;
                if (openEditor && mp.Length > 0 && mp.IsPlaying)
                {
                    openEditor = false;
                    if (Heading.Text != Local("Editar video", "Edit video"))
                        edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                var action = mp.IsPlaying ? Local("Pausar", "Pause") : Local("Reproducir", "Play");
                if (!Equals(play.Content, action)) play.Content = action;
            };
            screen.Loaded += (_, _) =>
            {
                if (mp != player)
                    return;
                using var media = new Media(engine, file.FullName, FromType.FromPath);
                mp.EncounteredError += (_, _) => Dispatcher.InvokeAsync(() => { if (mp == player) Tell(Strings.Texto92); });
                mp.Volume = (int)volume.Value;
                Tell(shortcutsHint);
                media.AddOption(":file-caching=100");
                if (!IsVisible || WindowState == WindowState.Minimized) media.AddOption(":start-paused");
                mp.Play(media);
                if (IsVisible && WindowState != WindowState.Minimized) playback.Start();
            };
        }
        catch (Exception ex) { Log.Write("Library.cs", ex); ClosePlayer(); Tell(Strings.Texto93 + ex.Message); }
    }
}


