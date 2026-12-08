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
                var last = _database.Sessions.History(profile.Id, limit: 1).FirstOrDefault();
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

    private void ShowAddWidget(LauncherProfile profile, Control? opener, IReadOnlyList<GridItem?> arrangement, int? slot, Action<long> added)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridWidgetAdd", T("Añadir widget", "Add widget"), opener);
        apply.Text = T("Añadir", "Add");
        var kind = new OptionButton { Name = "GridWidgetKind", AccessibilityName = T("Widget", "Widget") };
        foreach (var value in Enum.GetValues<GridWidgetKind>())
            kind.AddItem(WidgetName(value), (int)value);
        // Widgets and decorations of installed packages.
        const int PackageItem = 100;
        var placeable = PlaceablePackageResources();
        var packageChoice = new OptionButton { Name = "GridWidgetPackage", AccessibilityName = T("Contenido comunitario", "Community content") };
        foreach (var (text, _) in placeable)
            packageChoice.AddItem(text);
        if (placeable.Count > 0)
        {
            kind.AddItem(T("Del contenido comunitario", "From community content"), PackageItem);
            packageChoice.Select(0);
        }
        kind.Select(0);
        body.AddChild(kind);
        body.AddChild(packageChoice);
        // Shortcuts: an external application, or an album or playlist of the music library.
        var apps = _database.Apps.List();
        var musicTargets = _database.Music.Albums().Select(album => ($"album:{album.Id}", T("Álbum: ", "Album: ") + album.Title))
            .Concat(_database.Music.Playlists(profile.Id).Select(list => ($"playlist:{list.Id}", T("Lista: ", "Playlist: ") + list.Name))).ToList();
        var target = new OptionButton { Name = "GridWidgetTarget", AccessibilityName = T("Destino", "Target") };
        body.AddChild(target);
        var imageBox = new VBoxContainer { Name = "GridWidgetImageBox" };
        body.AddChild(imageBox);
        imageBox.AddChild(new Label { Text = T("Archivo PNG, JPEG, WebP, BMP o GIF (hasta 20 MB)", "PNG, JPEG, WebP, BMP or GIF file (up to 20 MB)") });
        var path = new LineEdit { Name = "GridWidgetImage", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AccessibilityName = T("Ruta de la imagen o GIF", "Image or GIF path"), PlaceholderText = T("Ruta de la imagen o GIF", "Image or GIF path") };
        imageBox.AddChild(path);
        var browse = new Button { Name = "GridWidgetBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
        imageBox.AddChild(browse);
        var status = new Label { Name = "GridWidgetStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        kind.ItemSelected += _ => Refresh();
        apply.Pressed += () =>
        {
            bool fromPackage = kind.GetSelectedId() == PackageItem;
            var chosen = fromPackage ? GridWidgetKind.Image : (GridWidgetKind)kind.GetSelectedId();
            try
            {
                string? media = fromPackage ? placeable[packageChoice.Selected].Media : chosen == GridWidgetKind.Image ? path.Text : null;
                string? destination = chosen switch
                {
                    GridWidgetKind.App when apps.Count > 0 => $"app:{apps[target.Selected].Id}",
                    GridWidgetKind.Music when musicTargets.Count > 0 => musicTargets[target.Selected].Item1,
                    _ => null
                };
                if (chosen is GridWidgetKind.App or GridWidgetKind.Music && destination is null)
                {
                    status.Text = chosen == GridWidgetKind.App ? T("Añade antes una aplicación desde el menú universal → Aplicaciones.", "Add an application first from the universal menu → Applications.")
                        : T("Añade antes música desde el menú universal → Música.", "Add music first from the universal menu → Music.");
                    return;
                }
                long id = _database.GridLayouts.CreateWidget(profile.Id, chosen, media, arrangement, slot, destination);
                dialog.Hide();
                added(id);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                    : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
            }
        };
        Refresh();
        OpenPreferencesDialog(dialog, new Vector2I(520, 360), kind);

        void Refresh()
        {
            imageBox.Visible = kind.GetSelectedId() == (int)GridWidgetKind.Image;
            packageChoice.Visible = kind.GetSelectedId() == PackageItem;
            int selectedKind = kind.GetSelectedId();
            target.Clear();
            if (selectedKind == (int)GridWidgetKind.App)
                foreach (var app in apps)
                    target.AddItem(app.Name);
            else if (selectedKind == (int)GridWidgetKind.Music)
                foreach (var (_, text) in musicTargets)
                    target.AddItem(text);
            target.Visible = target.ItemCount > 0;
            if (target.Visible)
                target.Select(0);
            SetPreferencesFocus(apply, cancel, imageBox.Visible ? [kind, browse] : packageChoice.Visible ? [kind, packageChoice] : target.Visible ? [kind, target] : [kind]);
            if (imageBox.Visible)
            {
                kind.FocusNeighborBottom = kind.FocusNext = kind.GetPathTo(path);
                path.FocusNeighborTop = path.FocusPrevious = path.GetPathTo(kind);
                path.FocusNeighborBottom = path.FocusNext = path.GetPathTo(browse);
                browse.FocusNeighborTop = browse.FocusPrevious = browse.GetPathTo(path);
            }
        }
    }
}
