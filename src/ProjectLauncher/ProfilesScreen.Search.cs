using Godot;
using ProjectLauncher.Core;
using System.IO;

/// <summary>
/// The global search (R13-01): a centred universal window over the interface, the field on top and, under it, the
/// results in grids of pictures, apart in video games, music (albums and songs) and applications. It searches as you
/// type, ignoring case and accents. A game returns to the interface with that game selected (R1); an album opens in
/// Music; a song plays at once; an application opens. Back closes it and leaves the interface as it was.
/// </summary>
public partial class ProfilesScreen
{
    private const string SearchWindowName = "GlobalSearch";
    private const int SearchGameLimit = 12, SearchAlbumLimit = 12, SearchTrackLimit = 8, SearchAppLimit = 12;

    /// <summary>From the universal menu: the menu closes and the search opens over the interface.</summary>
    private void OpenSearchFromMenu(LauncherProfile profile)
    {
        var front = FrontInterface();
        ShowGlobalSearch(front?.Profile ?? profile, front is null ? null : GetViewport().GuiGetFocusOwner() ?? front.Surface, front?.Type ?? _lastInterfaceType);
    }

    private void ShowGlobalSearch(LauncherProfile profile, Control? opener, LauncherInterface? origin, string initial = "")
    {
        GridServices();
        profile = FreshProfile(profile);
        var window = CreateUniversalWindow(SearchWindowName, T("Buscar", "Search"), opener);
        window.Actions.Visible = false;
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);

        var row = new HBoxContainer { Name = "GlobalSearchRow" };
        row.AddThemeConstantOverride("separation", Px(10));
        var field = new LineEdit
        {
            Name = "GlobalSearchField", Text = initial, MaxLength = 160, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = T("Busca juegos, música y aplicaciones", "Search games, music and applications"),
            CustomMinimumSize = new Vector2(0, Px(50)), ClearButtonEnabled = true
        };
        field.AddThemeFontSizeOverride("font_size", Px(20));
        row.AddChild(field);
        var keyboard = TextEntry.KeyboardButton(field, () => Spanish);
        keyboard.Name = "GlobalSearchKeyboard";
        row.AddChild(keyboard);
        // The header holds the field, so it stays on top while the results scroll under it.
        window.Frame.AddChild(row);
        window.Frame.MoveChild(row, window.Header.GetIndex() + 1);

        var games = _library.ListAll(profile.Id);
        var albums = _database.Music.Albums();
        var apps = _database.Apps.List();
        TextEntry.SetSuggestions(field, () => games.Select(game => game.Title)
            .Concat(albums.Select(album => album.Title)).Concat(albums.Select(album => album.Artist)).Concat(apps.Select(app => app.Name)));
        TextEntry.OpenOnFocus(field);

        var status = new Label { Name = "GlobalSearchStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        window.Body.AddChild(status);
        var results = new VBoxContainer { Name = "GlobalSearchResults", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        results.AddThemeConstantOverride("separation", Px(18));
        window.Body.AddChild(results);

        var debounce = new Godot.Timer { OneShot = true, WaitTime = 0.15 };
        window.Dialog.AddChild(debounce);
        debounce.Timeout += Render;
        field.TextChanged += _ => debounce.Start();
        field.TextSubmitted += _ =>
        {
            Render();
            if (FindChildrenIn<Button>(results).FirstOrDefault() is { } first)
                first.GrabFocus();
        };
        Render();
        OpenPreferencesDialog(window.Dialog, new Vector2I(Px(1120), Px(780)), field);

        void Render()
        {
            if (!IsInstanceValid(results))
                return;
            bool focusInResults = results.IsAncestorOf(GetViewport().GuiGetFocusOwner());
            foreach (Node old in results.GetChildren())
            {
                results.RemoveChild(old);
                old.QueueFree();
            }
            string query = field.Text.Trim();
            if (query.Length == 0)
            {
                status.Text = T("Escribe para buscar en toda la biblioteca: juegos, álbumes, canciones y aplicaciones.",
                    "Type to search the whole library: games, albums, songs and applications.");
                return;
            }
            var foundGames = SearchText.Rank(games, query, game => [game.Title, game.Edition], SearchGameLimit);
            var foundAlbums = SearchText.Rank(albums, query, album => [album.Title, album.Artist], SearchAlbumLimit);
            var foundTracks = SearchText.Rank(_database.Music.SearchTracks(query, 60), query, track => [track.Title, track.Artist], SearchTrackLimit);
            var foundApps = SearchText.Rank(apps, query, app => [app.Name], SearchAppLimit);
            int total = foundGames.Count + foundAlbums.Count + foundTracks.Count + foundApps.Count;
            status.Text = total == 0
                ? T($"Nada coincide con «{query}».", $"Nothing matches “{query}”.")
                : T($"{total} resultados para «{query}».", $"{total} results for “{query}”.");

            if (foundGames.Count > 0)
            {
                var grid = Section("GlobalSearchGames", T("Videojuegos", "Video games"), foundGames.Count);
                foreach (var game in foundGames)
                {
                    var tile = SearchTile(grid, $"SearchGame{game.Id}", game.Title, game.Platform, Px, wide: false);
                    var picture = TilePicture(tile);
                    var shown = game;
                    RequestGameArt(profile, game.Id, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], 320, (texture, _) =>
                    {
                        if (IsInstanceValid(picture))
                            picture.Texture = texture ?? UniversalIcons.Get("controller", Px(96));
                    });
                    tile.Pressed += () => ChooseGame(shown);
                }
            }
            if (foundAlbums.Count + foundTracks.Count > 0)
            {
                var grid = Section("GlobalSearchMusic", T("Música", "Music"), foundAlbums.Count + foundTracks.Count);
                foreach (var album in foundAlbums)
                {
                    var tile = SearchTile(grid, $"SearchAlbum{album.Id}", album.Title, album.Artist, Px, wide: true);
                    TilePicture(tile).Texture = MusicEntryArt(new MusicEntry(MusicEntryKind.Album, $"album:{album.Id}", album.Title, album.Artist, album));
                    var shown = album;
                    tile.Pressed += () =>
                    {
                        window.Dialog.Hide();
                        var back = SearchReturn(profile, origin);
                        ShowMusic(profile, back, shown.Section == MusicSection.Soundtracks ? MusicTab.Soundtracks : MusicTab.Albums, shown.Id);
                    };
                }
                var trackAlbums = _database.Music.TracksById(foundTracks.Select(track => track.Id)).Values.Select(track => track.AlbumId).Distinct()
                    .Select(id => _database.Music.Album(id)).OfType<MusicAlbum>().ToDictionary(album => album.Id);
                foreach (var track in foundTracks)
                {
                    trackAlbums.TryGetValue(track.AlbumId, out var album);
                    var tile = SearchTile(grid, $"SearchTrack{track.Id}", track.Title, T("Canción · ", "Song · ") + track.Artist, Px, wide: true);
                    if (album is not null)
                        TilePicture(tile).Texture = MusicEntryArt(new MusicEntry(MusicEntryKind.Album, $"album:{album.Id}", album.Title, album.Artist, album));
                    var shown = track;
                    tile.Pressed += () =>
                    {
                        var tracks = _database.Music.Tracks(shown.AlbumId);
                        int start = Math.Max(0, tracks.ToList().FindIndex(item => item.Id == shown.Id));
                        _music.Play(tracks.Select(item => item.Id).ToList(), start);
                        status.Text = T($"Reproduciendo «{shown.Title}».", $"Playing “{shown.Title}”.");
                    };
                }
            }
            if (foundApps.Count > 0)
            {
                var grid = Section("GlobalSearchApps", T("Aplicaciones", "Applications"), foundApps.Count);
                foreach (var app in foundApps)
                {
                    var tile = SearchTile(grid, $"SearchApp{app.Id}", app.Name, T("Aplicación", "Application"), Px, wide: true);
                    TilePicture(tile).Texture = AppIconTexture(app) ?? UniversalIcons.Get("apps", Px(96));
                    var shown = app;
                    tile.Pressed += () => status.Text = LaunchExternalApp(shown) ?? T($"Se abrió {shown.Name}.", $"{shown.Name} opened.");
                }
            }
            if (focusInResults)
                field.GrabFocus();
        }

        HFlowContainer Section(string name, string title, int count)
        {
            var section = new VBoxContainer { Name = name };
            section.AddThemeConstantOverride("separation", Px(8));
            results.AddChild(section);
            var heading = new Label { Name = "Heading", Text = $"{title} · {count}", ThemeTypeVariation = "UniversalHeader" };
            heading.AddThemeFontSizeOverride("font_size", Px(20));
            section.AddChild(heading);
            var grid = new HFlowContainer { Name = "Tiles", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", Px(12));
            grid.AddThemeConstantOverride("v_separation", Px(12));
            section.AddChild(grid);
            return grid;
        }

        void ChooseGame(GameEntry game)
        {
            window.Dialog.Hide();
            if (origin is { } type)
                ShowInterfaceAt(profile, type, game.Id);
            else
                ShowMetadata(profile, game, SearchReturn(profile, origin));
        }
    }

    /// <summary>A result: the picture on top (a cover is portrait, an album or an icon square) and two lines of text.</summary>
    private Button SearchTile(HFlowContainer parent, string name, string title, string caption, Func<float, int> px, bool wide)
    {
        float width = px(wide ? 150 : 136), height = wide ? width : px(184);
        var tile = new Button
        {
            Name = name, CustomMinimumSize = new Vector2(width + px(16), height + px(74)), FocusMode = FocusModeEnum.All,
            AccessibilityName = $"{title}. {caption}", TooltipText = title
        };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        column.OffsetLeft = column.OffsetTop = px(8);
        column.OffsetRight = column.OffsetBottom = -px(8);
        column.AddThemeConstantOverride("separation", px(4));
        tile.AddChild(column);
        var picture = new TextureRect
        {
            Name = "Picture", CustomMinimumSize = new Vector2(width, height), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        column.AddChild(picture);
        var label = new Label
        {
            Name = "Title", Text = title, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", px(15));
        column.AddChild(label);
        var second = new Label
        {
            Name = "Caption", Text = caption, ThemeTypeVariation = "UniversalCaption", ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        second.AddThemeFontSizeOverride("font_size", px(13));
        column.AddChild(second);
        parent.AddChild(tile);
        return tile;
    }

    private static TextureRect TilePicture(Button tile) => (TextureRect)tile.FindChild("Picture", true, false);

    /// <summary>The way back from a screen opened by the search: the interface it was opened over.</summary>
    private Action SearchReturn(LauncherProfile profile, LauncherInterface? origin)
    {
        var restore = FrontInterface()?.ReturnToSelection() ?? _lastInterfaceReturn;
        return () =>
        {
            if (restore is not null)
                restore();
            else if (origin is { } type)
                ShowInterface(FreshProfile(profile), type);
            else
                ShowStartupInterface(FreshProfile(profile));
        };
    }

    /// <summary>Opens an interface with a game selected, as the search does (R1, R13 §5).</summary>
    private void ShowInterfaceAt(LauncherProfile profile, LauncherInterface type, long game)
    {
        profile = FreshProfile(profile);
        switch (type)
        {
            case LauncherInterface.Grid: _gridEditing = false; ShowGrid(profile, -1, game); break;
            case LauncherInterface.Shelf: ShowShelf(profile, null, game); break;
            case LauncherInterface.Xmb: ShowXmb(profile, null, game); break;
        }
    }

    // --- Original icons of the external applications (R13-06) ----------------------------------------------------

    private readonly Dictionary<string, Texture2D?> _appIcons = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The application's own icon, as Windows shows it, read once and kept as a PNG in the cache (the program's
    /// file and date are its key, so an update of the program gives its new icon). Null when Windows has none.
    /// </summary>
    private Texture2D? AppIconTexture(ExternalApp app)
    {
        string stamp;
        try
        {
            stamp = File.Exists(app.Path) ? File.GetLastWriteTimeUtc(app.Path).Ticks.ToString() : Directory.Exists(app.Path) ? "folder" : "";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            stamp = "";
        }
        if (stamp.Length == 0)
            return null;
        string key = app.Path + "|" + stamp;
        if (_appIcons.TryGetValue(key, out var known))
            return known;
        Texture2D? texture = null;
        try
        {
            string folder = Path.Combine(_dataDirectory, "cache", "app-icons");
            string file = Path.Combine(folder, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)))[..24] + ".png");
            Image? image = null;
            if (File.Exists(file))
                image = Image.LoadFromFile(file);
            else if (AppIcons.Extract(app.Path) is { } pixels)
            {
                image = Image.CreateFromData(pixels.Width, pixels.Height, false, Image.Format.Rgba8, pixels.Rgba);
                Directory.CreateDirectory(folder);
                image.SavePng(file);
            }
            if (image is not null && !image.IsEmpty())
                texture = ImageTexture.CreateFromImage(image);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            GD.PushWarning($"Application icon unavailable ({error.GetType().Name}).");
        }
        _appIcons[key] = texture;
        return texture;
    }
}
