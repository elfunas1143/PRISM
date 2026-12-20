using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int WidgetImageLimit = 2048;
    private const int WidgetAnimationPixelBudget = 16 * 1024 * 1024;
    /// <summary>
    /// The game each random game widget landed on, kept while that widget stays selected: confirming again plays it,
    /// and moving away lets the next confirmation pick again (2026-12-16).
    /// </summary>
    private readonly Dictionary<long, long> _randomPicks = [];
    private sealed record GridWidgetMedia(Texture2D[] Frames, float[] Delays, bool Transparent = false);

    /// <summary>The digital clock styles in the order of <see cref="GridClockStyle"/>, the index of the style selector.</summary>
    private string[] DigitalClockStyleNames() =>
    [
        T("Por defecto", "Default"), T("Minimalista", "Minimal"), "Flip Clock", T("LED retro", "Retro LED"), T("Circular", "Circular"),
        T("Tipográfico vertical", "Vertical typography"), T("Hora oscura", "Dark Hour"), T("Niebla", "Fog"), T("Joya preciosa", "Precious Jewel"),
        T("Línea del día", "Day line"), T("Reloj de palabras", "Word clock"), T("Panel de estación", "Station board"), T("Anillos", "Rings"),
        T("Terminal", "Terminal"), T("Dos zonas horarias", "Two time zones"), "HUD", T("Píxel 8 bits", "8-bit pixel"),
        T("Pantalla de carga", "Loading screen"), T("Marcador", "Scoreboard"), T("Nota adhesiva", "Sticky note"), T("Cielo del momento", "Sky now")
    ];

    private string WidgetName(GridWidgetKind kind, bool shelf = false) => kind switch
    {
        GridWidgetKind.Clock when shelf => T("Reloj", "Clock"),
        GridWidgetKind.Clock => T("Reloj digital", "Digital clock"),
        GridWidgetKind.AnalogClock => T("Reloj analógico", "Analog clock"),
        GridWidgetKind.LastGame => T("Último juego", "Last game"),
        GridWidgetKind.RandomGame => T("Juego aleatorio", "Random game"),
        GridWidgetKind.PlayTime => T("Tiempo jugado", "Time played"),
        GridWidgetKind.App => T("Acceso a una aplicación", "Application shortcut"),
        GridWidgetKind.Music => T("Acceso a música", "Music shortcut"),
        _ => T("Imagen o GIF", "Image or GIF")
    };

    private string WidgetText(LauncherProfile profile, GridWidget widget)
    {
        switch (widget.Kind)
        {
            case GridWidgetKind.Clock:
                var now = DateTime.Now;
                return $"{now.ToString("t", PlayCulture())}\n{now.ToString("ddd d MMM", PlayCulture())}";
            case GridWidgetKind.LastGame:
                var last = _database.Sessions.History(profile.Id, limit: 1, libraryOnly: true).FirstOrDefault();
                return last is null ? $"{WidgetName(widget.Kind)}\n{T("Todavía no hay partidas", "No sessions yet")}"
                    : $"{WidgetName(widget.Kind)}\n{last.Title}";
            case GridWidgetKind.RandomGame:
                return _randomPicks.TryGetValue(widget.Id, out long pickedId)
                    && _database.Library.ListAll(profile.Id).FirstOrDefault(game => game.Id == pickedId) is { } picked
                    ? $"{WidgetName(widget.Kind)}\n{picked.Title}" : WidgetName(widget.Kind);
            case GridWidgetKind.PlayTime:
                var total = TimeSpan.FromTicks(_database.Sessions.ByPlatform(profile.Id).Sum(platform => platform.Observed.Ticks));
                return $"{WidgetName(widget.Kind)}\n{FormatPlayTime(total)}";
            case GridWidgetKind.App:
                return widget.TargetId("app") is long app && _database.Apps.Get(app) is { } found ? found.Name : WidgetName(widget.Kind);
            case GridWidgetKind.Music:
                return widget.TargetId("album") is long album && _database.Music.Album(album) is { } albumFound ? albumFound.Title
                    : widget.TargetId("playlist") is long list && _database.Music.Playlists(profile.Id).FirstOrDefault(item => item.Id == list) is { } playlist
                        ? playlist.Name : WidgetName(widget.Kind);
            default:
                return "";
        }
    }

    private string WidgetCaption(GridWidget widget) => widget.Kind switch
    {
        GridWidgetKind.LastGame => T("Confirma para volver a jugar", "Confirm to play it again"),
        GridWidgetKind.RandomGame => T("Confirma para elegir un juego al azar", "Confirm to pick a game at random"),
        GridWidgetKind.PlayTime => T("Confirma para ver las estadísticas", "Confirm to see the statistics"),
        GridWidgetKind.Image => T("Imagen de la cuadrícula", "Grid image"),
        GridWidgetKind.App => T("Confirma para abrir la aplicación", "Confirm to open the application"),
        GridWidgetKind.Music => T("Confirma para reproducir", "Confirm to play"),
        _ => T("Widget", "Widget")
    };

    /// <summary>
    /// Loads a managed Grid image. A GIF returns all its frames and their durations, or only the first frame when the
    /// profile reduces motion.
    /// </summary>
    private (Texture2D[] Frames, float[] Delays)? LoadGridMedia(string? name, bool reduceMotion) =>
        LoadManagedMedia(name, reduceMotion, widgetQuality: false) is { } loaded ? (loaded.Frames, loaded.Delays) : null;

    /// <summary>
    /// An album's art for a sleeve or a record seen up close (the Shelf's chosen sleeve, the inspection): up to 1024 px
    /// with a fine resize and mipmaps, not the 256 px of the Grid's small pictures, which looked pixelated there.
    /// </summary>
    private Texture2D? LoadAlbumArt(string? name) => LoadManagedMedia(name, reduceMotion: true, widgetQuality: true, AlbumArtPixels)?.Frames[0];

    private const int AlbumArtPixels = 1024;

    private GridWidgetMedia? LoadManagedMedia(string? name, bool reduceMotion, bool widgetQuality, int? limit = null)
    {
        if (name is null)
            return null;
        // A package widget is a live texture; package images and the user's own are files.
        bool package = name.StartsWith(PackageStore.MediaPrefix, StringComparison.Ordinal);
        // While community content is suspended, placed package widgets and decorations are kept but not drawn.
        if (package && !LauncherFeatures.CommunityContent)
            return null;
        if ((package ? _database.Packages.Resolve(name) : _database.GridMedia.PathOf(name)) is not { } path)
            return null;
        if (package && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return RenderPackageWidget(name, path) is { } rendered ? new(rendered.Frames, rendered.Delays) : null;
        try
        {
            return DecodeGridMedia(File.ReadAllBytes(path), Path.GetExtension(path).ToLowerInvariant(), reduceMotion, widgetQuality, limit);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or OverflowException)
        {
            GD.PushWarning($"Grid image unavailable ({error.GetType().Name}).");
            return null;
        }

    }

    /// <param name="largest">The longest side in pixels at widget quality, when smaller than <see cref="WidgetImageLimit"/>.</param>
    private static GridWidgetMedia? DecodeGridMedia(byte[] bytes, string extension, bool reduceMotion, bool widgetQuality, int? largest = null)
    {
        int limit = widgetQuality ? Math.Min(WidgetImageLimit, largest ?? WidgetImageLimit) : 256;
        if (GifDecoder.IsGif(bytes))
        {
            var animation = GifDecoder.Decode(bytes);
            int count = reduceMotion ? 1 : animation.Frames.Count;
            if (widgetQuality)
            {
                // Bound the total texture size of long animations and keep the same fit for every frame.
                double pixels = (double)animation.Width * animation.Height * count;
                if (pixels > WidgetAnimationPixelBudget)
                    limit = Math.Min(limit, (int)(Math.Max(animation.Width, animation.Height) * Math.Sqrt(WidgetAnimationPixelBudget / pixels)));
            }
            var frames = new Texture2D[count];
            var delays = new float[count];
            bool transparent = false;
            for (int index = 0; index < count; index++)
            {
                var source = animation.Frames[index];
                using var frame = Image.CreateFromData(animation.Width, animation.Height, false, Image.Format.Rgba8, source.Rgba);
                transparent |= widgetQuality && !transparent && frame.DetectAlpha() != Image.AlphaMode.None;
                frames[index] = MakeTexture(frame);
                delays[index] = Math.Max(0.02f, source.DelayMilliseconds / 1000f);
            }
            return new(frames, delays, transparent);
        }

        using var image = new Image();
        if (DecodeGridStill(image, bytes, extension) != Error.Ok || image.IsEmpty())
            return null;
        if (widgetQuality && extension == ".svg")
        {
            using var scaled = new Image();
            float scale = (float)limit / Math.Max(image.GetWidth(), image.GetHeight());
            if (scaled.LoadSvgFromBuffer(bytes, scale) == Error.Ok && !scaled.IsEmpty())
                return new([MakeTexture(scaled)], [1f], scaled.DetectAlpha() != Image.AlphaMode.None);
        }
        bool hasAlpha = widgetQuality && image.DetectAlpha() != Image.AlphaMode.None;
        return new([MakeTexture(image)], [1f], hasAlpha);

        Texture2D MakeTexture(Image source)
        {
            int side = Math.Max(source.GetWidth(), source.GetHeight());
            if (side > limit)
                source.Resize(Math.Max(1, source.GetWidth() * limit / side), Math.Max(1, source.GetHeight() * limit / side),
                    widgetQuality ? Image.Interpolation.Lanczos : Image.Interpolation.Bilinear);
            if (widgetQuality)
                source.GenerateMipmaps();
            return ImageTexture.CreateFromImage(source);
        }
    }

    private static Error DecodeGridStill(Image image, byte[] bytes, string extension) => extension switch
    {
        ".png" => image.LoadPngFromBuffer(bytes),
        ".jpg" or ".jpeg" or ".jpe" or ".jfif" => image.LoadJpgFromBuffer(bytes),
        ".webp" => image.LoadWebpFromBuffer(bytes),
        ".bmp" => image.LoadBmpFromBuffer(bytes),
        ".svg" => image.LoadSvgFromBuffer(bytes),
        ".tga" => image.LoadTgaFromBuffer(bytes),
        _ => Error.FileUnrecognized
    };
}
