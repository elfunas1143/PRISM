using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int WidgetIconLimit = 256;

    private string WidgetName(GridWidgetKind kind) => kind switch
    {
        GridWidgetKind.Clock => T("Reloj", "Clock"),
        GridWidgetKind.LastGame => T("Último juego", "Last game"),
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
    private (Texture2D[] Frames, float[] Delays)? LoadGridMedia(string? name, bool reduceMotion)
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
            return RenderPackageWidget(name, path);
        return LoadMediaFile(path, reduceMotion);
    }

    /// <summary>Loads an image or GIF file (the widget editor's preview reads the chosen file before it is copied).</summary>
    private static (Texture2D[] Frames, float[] Delays)? LoadMediaFile(string path, bool reduceMotion)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (GifDecoder.IsGif(bytes))
            {
                var animation = GifDecoder.Decode(bytes);
                int count = reduceMotion ? 1 : animation.Frames.Count;
                var frames = new Texture2D[count];
                var delays = new float[count];
                for (int index = 0; index < count; index++)
                {
                    using var frame = Image.CreateFromData(animation.Width, animation.Height, false, Image.Format.Rgba8, animation.Frames[index].Rgba);
                    Shrink(frame);
                    frames[index] = ImageTexture.CreateFromImage(frame);
                    delays[index] = Math.Max(0.02f, animation.Frames[index].DelayMilliseconds / 1000f);
                }
                return (frames, delays);
            }
            using var image = new Image();
            var loaded = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".png" => image.LoadPngFromBuffer(bytes),
                ".jpg" => image.LoadJpgFromBuffer(bytes),
                ".webp" => image.LoadWebpFromBuffer(bytes),
                ".bmp" => image.LoadBmpFromBuffer(bytes),
                _ => Error.FileUnrecognized
            };
            if (loaded != Error.Ok)
                return null;
            Shrink(image);
            return ([ImageTexture.CreateFromImage(image)], [1f]);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            GD.PushWarning($"Grid image unavailable ({error.GetType().Name}).");
            return null;
        }

        static void Shrink(Image image)
        {
            int side = Math.Max(image.GetWidth(), image.GetHeight());
            if (side > WidgetIconLimit)
                image.Resize(Math.Max(1, image.GetWidth() * WidgetIconLimit / side), Math.Max(1, image.GetHeight() * WidgetIconLimit / side));
        }
    }
}
