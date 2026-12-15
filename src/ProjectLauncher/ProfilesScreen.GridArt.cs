using Godot;
using ProjectLauncher.Core;

/// <summary>
/// What each Grid cell shows (R3): game icons as a full picture or a logo over a background, a cared-for placeholder
/// when there is no artwork, folders (miniatures, own image or console look), widgets and shortcuts. Artwork is loaded
/// by <see cref="GridArtLoader"/> off the main thread and applied only if the tile still shows the same item.
/// </summary>
public partial class ProfilesScreen
{
    private GridArtLoader? _gridArt;
    private GridSounds? _gridSounds;
    private Font? _gridFont;

    /// <summary>Shared services kept across rebuilds, so the artwork cache survives changes of view.</summary>
    private (GridArtLoader Art, GridSounds Sounds) GridServices()
    {
        if (_gridArt is null || !IsInstanceValid(_gridArt))
        {
            _gridArt = new GridArtLoader();
            AddChild(_gridArt);
        }
        if (_gridSounds is null || !IsInstanceValid(_gridSounds))
        {
            _gridSounds = new GridSounds();
            AddChild(_gridSounds);
        }
        return (_gridArt, _gridSounds);
    }

    /// <summary>A modern sans-serif from the system for the Grid's own text; the theme font when none is installed.</summary>
    private Font GridFont(int weight = 700)
    {
        if (weight == 700 && _gridFont is not null)
            return _gridFont;
        var font = new SystemFont
        {
            FontNames = ["Nunito", "Varela Round", "Segoe UI Variable Display", "Segoe UI", "Noto Sans", "Arial"],
            FontWeight = weight, Antialiasing = TextServer.FontAntialiasing.Gray, Hinting = TextServer.Hinting.Light,
            SubpixelPositioning = TextServer.SubpixelPositioning.Auto
        };
        if (weight == 700)
            _gridFont = font;
        return font;
    }

    /// <summary>
    /// Decodes stored artwork at most <paramref name="limit"/> pixels on its longest side. Safe off the main thread: it
    /// only reads the database and files and builds an <see cref="Image"/>.
    /// </summary>
    private Image? LoadPresentationImage(long game, ResourceKind kind, int limit, int slot = 0)
    {
        try
        {
            if (_database.Resources.FindPresentationSource(game, kind, slot) is not { } source)
                return null;
            var cache = _database.Presentation;
            int generation = cache.Generation;
            if (cache.Read(source, limit) is { } cached)
            {
                var preview = DecodePresentationImage(new PresentationImage(".png", cached));
                if (preview is not null && Math.Max(preview.GetWidth(), preview.GetHeight()) == limit)
                    return preview;
                preview?.Dispose();
            }
            if (_database.Resources.ReadPresentationSource(source) is not { } stored)
                return null;
            var image = DecodePresentationImage(stored);
            if (image is null)
                return null;
            int longest = Math.Max(image.GetWidth(), image.GetHeight());
            if (longest <= limit)
                return image;
            image.Resize(Math.Max(1, image.GetWidth() * limit / longest), Math.Max(1, image.GetHeight() * limit / longest), Image.Interpolation.Bilinear);
            QueuePreviewWrite(cache, source, limit, generation, image);
            return image;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            return null;
        }
    }

    /// <summary>A managed Grid image (folder, background, logo background) decoded off the main thread.</summary>
    private Image? LoadGridMediaImage(string? name, int limit)
    {
        if (name is null || _database.GridMedia.PathOf(name) is not { } path)
            return null;
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            var image = new Image();
            Error loaded;
            if (GifDecoder.IsGif(bytes))
            {
                var animation = GifDecoder.Decode(bytes);
                image.Dispose();
                image = Image.CreateFromData(animation.Width, animation.Height, false, Image.Format.Rgba8, animation.Frames[0].Rgba);
                loaded = Error.Ok;
            }
            else
                loaded = Path.GetExtension(path).ToLowerInvariant() switch
                {
                    ".png" => image.LoadPngFromBuffer(bytes),
                    ".jpg" => image.LoadJpgFromBuffer(bytes),
                    ".webp" => image.LoadWebpFromBuffer(bytes),
                    ".bmp" => image.LoadBmpFromBuffer(bytes),
                    _ => Error.FileUnrecognized
                };
            if (loaded != Error.Ok || image.IsEmpty())
            {
                image.Dispose();
                return null;
            }
            int longest = Math.Max(image.GetWidth(), image.GetHeight());
            if (longest > limit)
                image.Resize(Math.Max(1, image.GetWidth() * limit / longest), Math.Max(1, image.GetHeight() * limit / longest), Image.Interpolation.Bilinear);
            return image;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>The icon resolution for a tile side: sharp on large icons and 4K, light on small ones.</summary>
    private static int IconLimit(float side) => side > 300 ? 768 : side > 170 ? 512 : 320;

    /// <summary>Loads the first of <paramref name="kinds"/> the game has, then calls <paramref name="found"/>.</summary>
    private void RequestGameArt(LauncherProfile? profile, long game, ResourceKind[] kinds, int limit, Action<Texture2D?, ResourceKind?> found, int index = 0)
    {
        if (index >= kinds.Length || game <= 0 || _gridArt is null)
        {
            found(null, null);
            return;
        }
        var kind = kinds[index];
        if (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Grid, kind))
        {
            RequestGameArt(profile, game, kinds, limit, found, index + 1);
            return;
        }
        _gridArt.Request($"{game}:{(int)kind}:{limit}:{_database.Resources.Version}:{_database.Presentation.Generation}", () => LoadPresentationImage(game, kind, limit), texture =>
        {
            if (texture is not null)
                found(texture, kind);
            else
                RequestGameArt(profile, game, kinds, limit, found, index + 1);
        });
    }

    /// <summary>A soft pastel pair for a placeholder, always the same for the same title.</summary>
    private static (Color, Color) PlaceholderColors(string seed)
    {
        uint hash = 2166136261;
        foreach (char character in seed)
            hash = (hash ^ character) * 16777619;
        float hue = hash % 360 / 360f;
        return (Color.FromHsv(hue, 0.42f, 0.86f), Color.FromHsv((hue + 0.08f) % 1, 0.58f, 0.66f));
    }

    private static readonly (string Spanish, string English, string First, string Second)[] GridPalettes =
    [
        ("Nube", "Cloud", "f3f5fa", "dfe6f1"),
        ("Cielo", "Sky", "eaf5ff", "c8e2fb"),
        ("Menta", "Mint", "ebf8f2", "cdeedf"),
        ("Melocotón", "Peach", "fff2ea", "ffd8c4"),
        ("Lavanda", "Lavender", "f2edff", "dcd1fb"),
        ("Grafito", "Graphite", "2c313c", "15181f"),
        ("Noche", "Night", "1e2a45", "0c111f"),
        ("Bosque", "Forest", "21403a", "0e1f1b")
    ];

    private static readonly (string Spanish, string English, string First, string Second)[] LogoPalettes =
    [
        ("Azul", "Blue", "3a4a6b", "1d2537"),
        ("Rojo", "Red", "e25555", "952433"),
        ("Verde", "Green", "41b07f", "1f6b4a"),
        ("Morado", "Purple", "8366dd", "45318f"),
        ("Naranja", "Orange", "f39745", "c4561d"),
        ("Blanco", "White", "ffffff", "e6ebf2"),
        ("Negro", "Black", "2d2d31", "0f0f12")
    ];

    /// <summary>Colours for a console-style folder, by platform family.</summary>
    private static (Color, Color) PlatformColors(string platform)
    {
        string key = platform.ToLowerInvariant();
        (string, string) pair = key switch
        {
            _ when key.Contains("playstation") || key.Contains("ps") && key.Length <= 4 => ("2f6fdc", "1b3f8f"),
            _ when key.Contains("xbox") => ("3aa34a", "1d6b2a"),
            _ when key.Contains("nintendo") || key.Contains("switch") || key.Contains("wii") || key.Contains("game boy") || key.Contains("snes") || key.Contains("nes") => ("e4483f", "a61f2c"),
            _ when key.Contains("sega") || key.Contains("genesis") || key.Contains("mega drive") || key.Contains("dreamcast") || key.Contains("saturn") => ("2a62c4", "15367a"),
            _ when key.Contains("windows") || key.Contains("pc") || key.Contains("steam") => ("3a7bd5", "2a4d8f"),
            _ => ("6b7a99", "3b4560")
        };
        return (new Color(pair.Item1), new Color(pair.Item2));
    }

    /// <summary>Fills a game tile: style, artwork, indicators and placeholder.</summary>
    private void BindGameTile(GridTile tile, GameEntry game, LauncherProfile? profile, GridAppearance appearance,
        IReadOnlyDictionary<long, GridGameIcon> icons, bool sample = false)
    {
        int item = tile.Item;
        long id = game.Id;
        var (first, second) = PlaceholderColors(game.Title);
        tile.Fill = first;
        tile.Fill2 = second;
        tile.Gradient = true;
        tile.Lines = [game.Title];
        tile.Caption = game.Platform;
        tile.Ink = Colors.White;
        tile.Favorite = game.Personal.Favorite;
        tile.Status = game.Personal.Status;
        tile.NotInstalled = game.Availability == GameAvailability.NotInstalled;
        if (sample || _design.On("tile.g"+id+".plain") || _design.ContainsKey("tile.g"+id+".cover"))
            return;
        icons.TryGetValue(id, out var own);
        // A game's own choice wins; Auto follows the Grid's default format.
        var style = own?.Style is { } chosen && chosen != GridIconStyle.Auto ? chosen : appearance.IconStyle;
        var background = own?.Background ?? appearance.LogoBackground;
        int limit = IconLimit(tile.Size.X > 0 ? tile.Size.X : 180);
        bool Current() => IsInstanceValid(tile) && tile.Item == item && tile.GameId == id;

        void Picture(ResourceKind[] kinds, Action? none = null) => RequestGameArt(profile, id, kinds, limit, (texture, _) =>
        {
            if (!Current())
                return;
            if (texture is null)
            {
                none?.Invoke();
                return;
            }
            tile.Picture = texture;
            tile.Logo = null;
            tile.Refresh();
        });

        // The logo over a background. Automatic icons put it over the game's own wide artwork, as Cocoon does.
        void LogoOver(Action? none, bool overArtwork = false)
        {
            ApplyBackground(tile, background, Current);
            RequestGameArt(profile, id, [ResourceKind.Logo], 640, (texture, _) =>
            {
                if (!Current())
                    return;
                if (texture is null)
                {
                    none?.Invoke();
                    return;
                }
                tile.Logo = texture;
                tile.Picture = null;
                tile.Refresh();
                if (overArtwork)
                    RequestGameArt(profile, id, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card], 768, (art, _) =>
                    {
                        if (!Current() || art is null)
                            return;
                        tile.LogoBackdrop = art;
                        tile.Scrim = 0.3f;
                        tile.Refresh();
                    });
            });
        }

        switch (style)
        {
            case GridIconStyle.Image:
                Picture([ResourceKind.Icon, ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Background, ResourceKind.Screenshot]);
                break;
            case GridIconStyle.Logo:
                // Without a logo the name is written over the chosen background.
                LogoOver(() =>
                {
                    tile.Lines = [game.Title];
                    tile.Refresh();
                });
                break;
            default:
                Picture([ResourceKind.Icon], () => LogoOver(() =>
                {
                    // Back to the placeholder colours when there is no logo either, then any wide picture.
                    tile.Fill = first;
                    tile.Fill2 = second;
                    tile.Gradient = true;
                    tile.LogoBackdrop = null;
                    tile.Refresh();
                    Picture([ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Background, ResourceKind.Screenshot]);
                }, overArtwork: true));
                break;
        }
    }

    private void ApplyBackground(GridTile tile, GridIconBackground background, Func<bool> current)
    {
        tile.Fill = new Color(background.Color);
        tile.Fill2 = new Color(background.Color2);
        tile.Gradient = background.Kind != GridIconBackgroundKind.Solid;
        tile.Ink = (tile.Fill.Luminance + tile.Fill2.Luminance) / 2 > 0.62f ? new Color("27304a") : Colors.White;
        if (background is { Kind: GridIconBackgroundKind.Image, Image: { } media } && _gridArt is not null)
            _gridArt.Request("media:" + media, () => LoadGridMediaImage(media, 768), texture =>
            {
                if (!current())
                    return;
                tile.LogoBackdrop = texture;
                tile.Refresh();
            });
        tile.Refresh();
    }

    /// <summary>Fills a folder tile with miniatures, its own image or a console look.</summary>
    private void BindFolderTile(GridTile tile, GridFolder folder, LauncherProfile profile, IReadOnlyList<GameEntry> contents)
    {
        int item = tile.Item;
        long id = folder.Id;
        if(_design.ContainsKey("tile.f"+id+".cover"))return;
        bool Current() => IsInstanceValid(tile) && tile.Item == item && tile.FolderId == id;
        tile.Glyph = UniversalIcons.Get("folder", 64);
        tile.Fill = new Color("e9eef6");
        tile.Fill2 = new Color("cfd9e8");
        tile.Gradient = true;
        tile.Ink = new Color("27304a");
        tile.Lines = [folder.Name];
        tile.Caption = T($"{contents.Count} juegos", $"{contents.Count} games");
        switch (folder.Look)
        {
            case GridFolderLook.Image when folder.Image is { } media && _gridArt is not null:
                _gridArt.Request("media:" + media, () => LoadGridMediaImage(media, 768), texture =>
                {
                    if (!Current())
                        return;
                    tile.Picture = texture;
                    tile.Refresh();
                });
                break;
            case GridFolderLook.Platform:
                var (first, second) = PlatformColors(folder.Platform ?? folder.Name);
                tile.Fill = first;
                tile.Fill2 = second;
                tile.Ink = Colors.White;
                tile.Lines = [folder.Platform is { Length: > 0 } platform ? platform : folder.Name];
                tile.Caption = folder.Name;
                break;
            default:
                var thumbnails = new Texture2D?[Math.Min(4, contents.Count)];
                tile.Thumbnails = thumbnails;
                for (int index = 0; index < thumbnails.Length; index++)
                {
                    int at = index;
                    RequestGameArt(profile, contents[index].Id, [ResourceKind.Icon, ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Background], 256,
                        (texture, _) =>
                        {
                            if (!Current())
                                return;
                            thumbnails[at] = texture;
                            tile.Refresh();
                        });
                }
                break;
        }
        tile.Refresh();
    }

    /// <summary>Fills a widget tile: clock, last game, time played, picture, application or music shortcut.</summary>
    private void BindWidgetTile(GridTile tile, GridWidget widget, LauncherProfile profile, Dictionary<long, (Texture2D[] Frames, float[] Delays)?> media)
    {
        int item = tile.Item;
        bool Current() => IsInstanceValid(tile) && tile.Item == item && tile.WidgetId == widget.Id;
        tile.Gradient = true;
        tile.Ink = Colors.White;
        switch (widget.Kind)
        {
            case GridWidgetKind.Clock:
                var now = DateTime.Now;
                tile.Fill = new Color("5ab8f5");
                tile.Fill2 = new Color("3a6fe0");
                tile.Glyph = UniversalIcons.Get("clock", 64);
                tile.Lines = [now.ToString("dddd d MMM", PlayCulture()), now.ToString("t", PlayCulture())];
                tile.Title = string.Join("\n", tile.Lines.Reverse());
                break;
            case GridWidgetKind.PlayTime:
                var total = TimeSpan.FromTicks(_database.Sessions.ByPlatform(profile.Id).Sum(platform => platform.Observed.Ticks));
                tile.Fill = new Color("f6a04d");
                tile.Fill2 = new Color("e0613a");
                tile.Glyph = UniversalIcons.Get("hourglass", 64);
                tile.Lines = [WidgetName(widget.Kind), FormatPlayTime(total)];
                tile.Title = string.Join("\n", tile.Lines);
                break;
            case GridWidgetKind.LastGame:
                var last = _database.Sessions.History(profile.Id, limit: 1).FirstOrDefault();
                tile.Fill = new Color("7c6cf0");
                tile.Fill2 = new Color("4c3cc0");
                tile.Glyph = UniversalIcons.Get("play", 64);
                tile.Lines = last is null ? [WidgetName(widget.Kind), T("Todavía no hay partidas", "No sessions yet")]
                    : [T("Continuar", "Jump back in"), last.Title];
                tile.Title = string.Join("\n", tile.Lines);
                if (last is not null)
                    RequestGameArt(profile, last.GameId, [ResourceKind.Background, ResourceKind.Card, ResourceKind.Screenshot, ResourceKind.FrontCover], 768,
                        (texture, _) =>
                        {
                            if (!Current() || texture is null)
                                return;
                            tile.Picture = texture;
                            tile.Refresh();
                        });
                break;
            case GridWidgetKind.App:
                var app = widget.TargetId("app") is long appId ? _database.Apps.Get(appId) : null;
                tile.Fill = new Color("4b5876");
                tile.Fill2 = new Color("27304a");
                tile.Glyph = UniversalIcons.Get("apps", 64);
                tile.Lines = [T("Aplicación", "Application"), app?.Name ?? T("No disponible", "Unavailable")];
                tile.Title = app?.Name ?? T("Aplicación", "Application");
                break;
            case GridWidgetKind.Music:
                tile.Fill = new Color("ef5f8f");
                tile.Fill2 = new Color("9d3fd0");
                tile.Glyph = UniversalIcons.Get("music", 64);
                if (widget.TargetId("album") is long albumId && _database.Music.Album(albumId) is { } album)
                {
                    tile.Lines = [album.Artist.Length > 0 ? album.Artist : T("Álbum", "Album"), album.Title];
                    tile.Title = album.Title;
                    if (album.Cover is { } cover && _gridArt is not null)
                        _gridArt.Request("media:" + cover, () => LoadGridMediaImage(cover, 768), texture =>
                        {
                            if (!Current() || texture is null)
                                return;
                            tile.Picture = texture;
                            tile.Refresh();
                        });
                }
                else if (widget.TargetId("playlist") is long listId && _database.Music.Playlists(profile.Id).FirstOrDefault(list => list.Id == listId) is { } playlist)
                {
                    tile.Lines = [T("Lista", "Playlist"), playlist.Name];
                    tile.Title = playlist.Name;
                }
                else
                {
                    tile.Lines = [T("Música", "Music"), T("No disponible", "Unavailable")];
                    tile.Title = T("Música", "Music");
                }
                break;
            default:
                tile.Fill = new Color("e9eef6");
                tile.Fill2 = new Color("cfd9e8");
                if (!media.TryGetValue(widget.Id, out var frames))
                    media[widget.Id] = frames = LoadGridMedia(widget.Media, profile.Settings.Display.ReduceMotion);
                if (frames is { } loaded)
                    tile.Animate(loaded.Frames, loaded.Delays);
                break;
        }
        tile.Refresh();
    }
}
