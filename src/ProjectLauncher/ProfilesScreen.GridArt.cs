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
    private GridTypography _gridFontTypography;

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
        if (weight == 700 && _gridFont is not null && _gridFontTypography == _gridTypography)
            return _gridFont;
        // Personalizar Cuadrícula › Texto (2026-12-20): rounded, classic with serifs, or condensed.
        string[] names = _gridTypography switch
        {
            GridTypography.Classic => ["Georgia", "Cambria", "Constantia", "Times New Roman", "Noto Serif"],
            GridTypography.Condensed => ["Bahnschrift SemiCondensed", "Bahnschrift", "Arial Narrow", "Segoe UI", "Noto Sans"],
            _ => ["Nunito", "Varela Round", "Segoe UI Variable Display", "Segoe UI", "Noto Sans", "Arial"]
        };
        var font = new SystemFont
        {
            FontNames = names,
            FontWeight = weight, Antialiasing = TextServer.FontAntialiasing.Gray, Hinting = TextServer.Hinting.Light,
            SubpixelPositioning = TextServer.SubpixelPositioning.Auto
        };
        if (weight == 700)
        {
            _gridFont = font;
            _gridFontTypography = _gridTypography;
        }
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
                loaded = DecodeGridStill(image, bytes, Path.GetExtension(path).ToLowerInvariant());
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

    /// <summary>
    /// Loads the first of <paramref name="kinds"/> the game has, then calls <paramref name="found"/>. With a profile, only the
    /// kinds its Grid shows; the library and the game details pass none.
    /// </summary>
    private void RequestGameArt(LauncherProfile? profile, long game, ResourceKind[] kinds, int limit, Action<Texture2D?, ResourceKind?> found, int index = 0)
    {
        // The library and the game details use the loader too, also when the Grid has not been opened yet
        // (starting on the Shelf or the XMB, 2026-12-18): without it, no picture was ever loaded.
        if (_gridArt is null || !IsInstanceValid(_gridArt))
            GridServices();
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
        if (sample)
            return;
        icons.TryGetValue(id, out var own);
        // A game's own choice wins; Auto follows the Grid's default format.
        var style = own?.Style is { } chosen && chosen != GridIconStyle.Auto ? chosen : appearance.IconStyle;
        int limit = IconLimit(tile.Size.X > 0 ? tile.Size.X : 180);
        bool Current() => IsInstanceValid(tile) && tile.Item == item && tile.GameId == id;

        void Picture(ResourceKind[] kinds, Action? none = null, bool overGrid = false) => RequestGameArt(profile, id, kinds, limit, (texture, _) =>
        {
            if (!Current())
                return;
            if (texture is null)
            {
                none?.Invoke();
                return;
            }
            if (overGrid)
                ApplyGridTileFill(tile, appearance);
            tile.PictureOverFill = overGrid;
            tile.Picture = texture;
            tile.Logo = null;
            tile.Refresh();
        });

        // The logo over a screenshot of the game (2026-12-15); without one, its wide artwork, then the Grid's background.
        void LogoOver(Action? none)
        {
            RequestGameArt(profile, id, [ResourceKind.Logo], 640, (texture, _) =>
            {
                if (!Current())
                    return;
                if (texture is null)
                {
                    none?.Invoke();
                    return;
                }
                ApplyGridTileFill(tile, appearance);
                tile.Logo = texture;
                tile.Picture = null;
                tile.Refresh();
                RequestGameArt(profile, id, [ResourceKind.Screenshot, ResourceKind.Background, ResourceKind.Card], 768, (art, _) =>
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
                // Without a logo the name is written over the screenshot or the Grid's background.
                LogoOver(() =>
                {
                    ApplyGridTileFill(tile, appearance);
                    tile.Lines = [game.Title];
                    tile.Refresh();
                    RequestGameArt(profile, id, [ResourceKind.Screenshot, ResourceKind.Background], 768, (art, _) =>
                    {
                        if (!Current() || art is null)
                            return;
                        tile.LogoBackdrop = art;
                        tile.Scrim = 0.45f;
                        tile.Ink = Colors.White;
                        tile.Refresh();
                    });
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
                }), overGrid: true);
                break;
        }
    }

    /// <summary>Fills a folder tile with miniatures or its own image (the console look of earlier folders shows miniatures).</summary>
    private void BindFolderTile(GridTile tile, GridFolder folder, LauncherProfile profile, IReadOnlyList<GameEntry> contents)
    {
        int item = tile.Item;
        long id = folder.Id;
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

    private static readonly Color RandomGameFill = new("f0a23a");
    private static readonly Color RandomGameFill2 = new("d9534f");
    private static readonly ResourceKind[] RandomGameArt = [ResourceKind.Background, ResourceKind.Card, ResourceKind.Screenshot, ResourceKind.FrontCover];

    /// <summary>The songs a music widget plays: its album, its song or its playlist, the automatic ones included.</summary>
    private long[] MusicWidgetTracks(GridWidget widget, long profileId) => widget.Target switch
    {
        "music:favorites" => [.. _database.Music.TracksById(_database.Music.FavoriteTracks(profileId)).Values.Select(track => track.Id)],
        "music:downloaded" => [.. _database.Music.DownloadedTracks().Select(track => track.Id)],
        _ when widget.TargetId("album") is long album => [.. _database.Music.Tracks(album).Select(track => track.Id)],
        _ when widget.TargetId("track") is long track && _database.Music.Track(track) is not null => [track],
        _ when widget.TargetId("playlist") is long list => [.. _database.Music.PlaylistTracks(list).Select(track => track.Id)],
        _ => []
    };

    private static void ApplyGridTileFill(GridTile tile, GridAppearance appearance)
    {
        tile.Fill = new Color(appearance.Color);
        tile.Fill2 = appearance.Background == GridBackgroundKind.Solid ? tile.Fill : new Color(appearance.Color2);
        tile.Gradient = appearance.Background != GridBackgroundKind.Solid;
        tile.Ink = (tile.Fill.Luminance + tile.Fill2.Luminance) / 2 > 0.62f ? new Color("27304a") : Colors.White;
    }

    /// <summary>Fills a widget tile: clock, last game, time played, picture, application or music shortcut.</summary>
    private void BindWidgetTile(GridTile tile, GridWidget widget, LauncherProfile profile, GridAppearance appearance,
        Dictionary<long, GridWidgetMedia?> media)
    {
        int item = tile.Item;
        bool Current() => IsInstanceValid(tile) && tile.Item == item && tile.WidgetId == widget.Id;
        tile.Gradient = true;
        tile.Ink = Colors.White;
        switch (widget.Kind)
        {
            case GridWidgetKind.Clock:
                var clock = widget.Clock ?? new GridClock();
                tile.Fill2 = new Color(clock.DefaultColor);
                tile.Fill = clock.DefaultColor == "3a6fe0" ? new Color("5ab8f5") : tile.Fill2.Lightened(0.23f);
                tile.Ink = (tile.Fill.Luminance + tile.Fill2.Luminance) / 2 > 0.55f ? new Color("151c2b") : Colors.White;
                tile.Glyph = UniversalIcons.Get("clock", 128);
                tile.SetClock(new GridClockFace(clock, PlayCulture(), profile.Settings.Display.ReduceMotion));
                break;
            case GridWidgetKind.AnalogClock:
                var analog = widget.AnalogClock ?? new GridAnalogClock();
                tile.SetAnalogClock(new GridAnalogFace(analog, PlayCulture(), profile.Settings.Display.ReduceMotion));
                break;
            case GridWidgetKind.PlayTime:
                BindPlayTime(tile, widget, profile);
                break;
            case GridWidgetKind.LastGame:
                var last = _database.Sessions.History(profile.Id, limit: 1, libraryOnly: true).FirstOrDefault();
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
            case GridWidgetKind.RandomGame:
                // Like the last game: a game's wide artwork with two lines. The one it landed on, or any game as a teaser.
                tile.Fill = RandomGameFill;
                tile.Fill2 = RandomGameFill2;
                tile.Glyph = UniversalIcons.Get("shuffle", 64);
                var library = _database.Library.ListAll(profile.Id);
                var shown = _randomPicks.TryGetValue(widget.Id, out long pickId) ? library.FirstOrDefault(game => game.Id == pickId) : null;
                tile.Lines = shown is not null ? [T("¡Te toca!", "Your pick!"), shown.Title]
                    : [WidgetName(widget.Kind), library.Count == 0 ? T("Todavía no hay juegos", "No games yet") : T("Confirma para elegir", "Confirm to pick")];
                tile.Title = string.Join("\n", tile.Lines);
                shown ??= library.Count > 0 ? library[Random.Shared.Next(library.Count)] : null;
                if (shown is not null)
                    RequestGameArt(profile, shown.Id, RandomGameArt, 768, (texture, _) =>
                    {
                        if (!Current() || texture is null || tile.Shuffling)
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
                tile.AppBadge = true;
                // The application's own icon fills the tile over the Grid's background, as a game's icon does.
                if (app is not null && AppIconTexture(app) is { } appIcon)
                {
                    ApplyGridTileFill(tile, appearance);
                    tile.Picture = appIcon;
                    tile.PictureOverFill = true;
                    tile.Lines = [];
                }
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
                else if (widget.TargetId("track") is long trackId && _database.Music.Track(trackId) is { } song)
                {
                    tile.Lines = [song.Artist.Length > 0 ? song.Artist : T("Canción", "Song"), song.Title];
                    tile.Title = song.Title;
                    if (_database.Music.Album(song.AlbumId)?.Cover is { } songCover && _gridArt is not null)
                        _gridArt.Request("media:" + songCover, () => LoadGridMediaImage(songCover, 768), texture =>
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
                else if (widget.Target is "music:favorites" or "music:downloaded")
                {
                    string name = widget.Target == "music:favorites" ? T("Canciones favoritas", "Favourite songs") : T("Descargadas", "Downloaded");
                    tile.Lines = [T("Lista", "Playlist"), name];
                    tile.Title = name;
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
                    media[widget.Id] = frames = LoadManagedMedia(widget.Media, profile.Settings.Display.ReduceMotion, widgetQuality: true);
                if (frames is { } loaded)
                {
                    tile.PictureOverFill = loaded.Transparent;
                    if (loaded.Transparent)
                        ApplyGridTileFill(tile, appearance);
                    tile.Animate(loaded.Frames, loaded.Delays);
                }
                break;
        }
        BindWidgetDesign(tile, widget, profile);
        tile.Refresh();
    }
}
