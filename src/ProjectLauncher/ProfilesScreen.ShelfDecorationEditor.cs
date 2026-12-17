using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The decoration editor of the Shelf (instrucción del usuario, 2026-12-17), as the Grid's widget editor: the
/// decoration is chosen and adjusted in a panel at the left, in the Shelf's look, while it shows on the base itself as
/// it will stay. An image comes from a file (the launcher's own browser, GIFs included) or from a game of the library
/// (its logo, cover or icon), with a finish (die-cut sticker, framed print or plain) and a size. A new decoration is
/// then placed with the decoration mode; an existing one keeps its place.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>What the editor asks of the Shelf underneath.</summary>
    /// <param name="X">Where a new decoration goes on the base, in millimetres.</param>
    /// <param name="Game">The game selected on the Shelf: the first one offered for its artwork.</param>
    /// <param name="Preview">Shows the decoration being edited on the base, or nothing more (null).</param>
    /// <param name="Fit">A poster moved to the nearest place of the wall the room shows whole, or null when there is none.</param>
    private sealed record ShelfDecorationHooks(float X, long? Game, Action<(ShelfDecoration Item, GridWidgetMedia? Media)?> Preview,
        Func<ShelfDecoration, GridWidgetMedia?, ShelfDecoration?> Fit, Action<long> Placed, Action<ShelfDecoration> Saved, Action Closed);

    /// <summary>While the editor is open: takes a chosen image file (the file browser's answer; the controller regression uses it too).</summary>
    private Action<string>? _shelfDecorationFile;

    private static readonly ShelfDecorationFinish[] ShelfFinishes = [ShelfDecorationFinish.Sticker, ShelfDecorationFinish.Framed, ShelfDecorationFinish.Plain];
    private static readonly ResourceKind[] ShelfDecorationArt = [ResourceKind.Logo, ResourceKind.FrontCover, ResourceKind.Icon];

    private void ShowShelfDecorationEditor(LauncherProfile profile, ShelfDecoration? existing, Control opener, ShelfDecorationHooks hooks)
    {
        var window = CreateEditWindow(EditSkin.Shelf, "ShelfDecorationEditor",
            existing is null ? T("Añadir decoración", "Add decoration") : T("Editar decoración", "Edit decoration"), opener, live: true, side: true);
        var (dialog, body, apply, cancel) = (window.Dialog, window.Body, window.Apply, window.Cancel);
        apply.Text = existing is null ? T("Colocar en la base", "Place on the base") : T("Guardar", "Save");
        bool reduceMotion = profile.Settings.Display.ReduceMotion;
        var placeable = PlaceablePackageResources();
        var kinds = new[] { GridWidgetKind.Image, GridWidgetKind.Clock, GridWidgetKind.LastGame, GridWidgetKind.PlayTime };
        string formats = T("PNG, JPEG, WebP, BMP, GIF, SVG o TGA de hasta 20 MB.", "PNG, JPEG, WebP, BMP, GIF, SVG or TGA up to 20 MB.");

        var kind = existing?.Kind ?? GridWidgetKind.Image;
        int packageIndex = existing?.Media is { } held && held.StartsWith(PackageStore.MediaPrefix, StringComparison.Ordinal)
            ? placeable.ToList().FindIndex(item => item.Media == held) : -1;
        var finish = existing is { Kind: GridWidgetKind.Image } ? existing.Finish : ShelfDecorationFinish.Sticker;
        float scale = existing?.Scale ?? 1;
        // 2026-12-17: on the base or, as a poster, on the wall where the room's views show it whole.
        var place = existing?.Place ?? ShelfDecorationPlace.Base;
        // The decoration as the preview last showed it, with its place on the wall; null there when the wall has no room.
        ShelfDecoration? shown = null;
        string wallFull = T("No queda pared a la vista donde quepa entera a este tamaño; prueba uno más pequeño.",
            "No wall in view has room for it whole at this size; try a smaller one.");
        // A size set with the triggers stays until another size is chosen.
        bool customSize = !ShelfDecorationSizes.Any(value => Math.Abs(value - scale) < 0.01f);
        // The image: 0 a file, 1 a game's artwork.
        int source = 0;
        string? filePath = null;
        long? gameId = hooks.Game;
        int art = 0;
        // The new image (decoded for the preview, and its bytes to keep), or none while the current one stays.
        (byte[] Bytes, string Extension, GridWidgetMedia Media)? picture = null;
        IReadOnlyList<GameEntry>? games = null;

        var status = new Label { Name = "ShelfDecorationStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        apply.Pressed += () =>
        {
            try
            {
                string? media = packageIndex >= 0 ? _database.Packages.StoreMedia(placeable[packageIndex].Media)
                    : picture is { } chosen ? _database.GridMedia.ImportBytes(chosen.Bytes, chosen.Extension)
                    : null;
                if (kind == GridWidgetKind.Image && media is null && existing is null)
                {
                    status.Text = source == 0 ? T("Elige primero una imagen o un GIF.", "Choose an image or a GIF first.")
                        : T("Elige un juego con esa imagen.", "Choose a game with that image.");
                    return;
                }
                if (place == ShelfDecorationPlace.Wall && shown is null)
                {
                    status.Text = wallFull;
                    return;
                }
                if (existing is null)
                {
                    long id = _database.Shelves.AddStoredDecoration(profile.Id, kind, kind == GridWidgetKind.Image ? media : null,
                        shown?.X ?? hooks.X, shown?.Y ?? 0.5f, finish, scale, place);
                    // The Shelf takes the new state first; closing then drops the preview.
                    hooks.Placed(id);
                    dialog.Hide();
                }
                else
                {
                    var saved = _database.Shelves.UpdateDecoration(profile.Id, existing.Id, kind == GridWidgetKind.Image ? media : null, finish, scale);
                    if (shown is { } moved && (moved.Place != saved.Place || moved.X != saved.X || moved.Y != saved.Y))
                        saved = _database.Shelves.PlaceDecoration(profile.Id, saved with { Place = moved.Place, X = moved.X, Y = moved.Y });
                    hooks.Saved(saved);
                    dialog.Hide();
                }
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException
                or InvalidOperationException or KeyNotFoundException)
            {
                status.Text = error is InvalidOperationException ? T("La base está llena.", "The base is full.")
                    : error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                    : T("No se pudo guardar la imagen.", "The image could not be saved.");
            }
        };
        _shelfDecorationFile = path =>
        {
            if (!IsInstanceValid(body))
                return;
            filePath = path;
            status.Text = "";
            try
            {
                string extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
                if (!GridMedia.Extensions.Contains(extension))
                    throw new InvalidDataException();
                using var file = File.OpenRead(path);
                if (file.Length is 0 or > GridMedia.SizeLimit)
                    throw new InvalidDataException();
                var bytes = new byte[(int)file.Length];
                file.ReadExactly(bytes);
                picture = (bytes, extension, DecodeGridMedia(bytes, extension, reduceMotion, widgetQuality: true, ShelfDecorationPixels)
                    ?? throw new InvalidDataException());
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or OverflowException)
            {
                picture = null;
                status.Text = (error is FileNotFoundException ? T("No se encontró el archivo. ", "The file was not found. ")
                    : T("No se pudo abrir la imagen. ", "The image could not be opened. ")) + formats;
            }
            Build("ShelfDecorationBrowse");
        };
        dialog.PopupHide += () =>
        {
            _shelfDecorationFile = null;
            hooks.Closed();
        };
        dialog.TreeExiting += () =>
        {
            if (IsInstanceValid(status) && status.GetParent() is null)
                status.QueueFree();
        };
        OpenPreferencesDialog(dialog, new Vector2I(620, 1000), Build(null));

        Control Build(string? focusName)
        {
            foreach (var child in body.GetChildren())
            {
                body.RemoveChild(child);
                if (child != status)
                    child.QueueFree();
            }
            body.AddThemeConstantOverride("separation", 12);
            var rows = new List<IEnumerable<Control?>>();

            // What it is: an image or one of the widgets; an existing decoration keeps what it is.
            Control? first = null;
            if (existing is null)
            {
                var kindCard = Card("ShelfDecorationKindCard");
                kindCard.AddChild(GridOptionHeading(T("Decoración", "Decoration"), T("Elige qué quieres en la base del librero.", "Choose what you want on the bookcase's base.")));
                var grid = new GridContainer { Name = "ShelfDecorationKinds", Columns = 2 };
                grid.AddThemeConstantOverride("h_separation", 10);
                grid.AddThemeConstantOverride("v_separation", 10);
                kindCard.AddChild(grid);
                var buttons = new List<Control>();
                var options = kinds.Select(value => (Kind: value, Package: -1, Text: value == GridWidgetKind.Image ? T("Imagen o GIF", "Image or GIF") : WidgetName(value, shelf: true)))
                    .Concat(placeable.Select((resource, index) => (Kind: GridWidgetKind.Image, Package: index, Text: resource.Text)));
                foreach (var option in options)
                {
                    bool on = option.Kind == kind && option.Package == packageIndex;
                    var button = new Button
                    {
                        Name = option.Package >= 0 ? $"ShelfDecorationPackage{option.Package}" : $"ShelfDecorationKind{option.Kind}", Text = option.Text,
                        SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 52), ClipText = true,
                        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AccessibilityName = option.Text
                    };
                    PaintChoice(button, on);
                    var picked = option;
                    button.Pressed += () =>
                    {
                        if (picked.Kind == kind && picked.Package == packageIndex)
                            return;
                        kind = picked.Kind;
                        packageIndex = picked.Package;
                        status.Text = "";
                        Build(button.Name);
                    };
                    grid.AddChild(button);
                    buttons.Add(button);
                }
                for (int index = 0; index < buttons.Count; index += 2)
                    rows.Add(buttons.Skip(index).Take(2));
                first = buttons[0];
            }

            // Where the image comes from: a file or a game of the library.
            if (kind == GridWidgetKind.Image && packageIndex < 0)
            {
                var imageCard = Card("ShelfDecorationImageCard");
                rows.Add([Stepper(imageCard, "ShelfDecorationSource", T("Imagen", "Image"), null,
                    [T("Un archivo", "A file"), T("Un juego", "A game")], source, index =>
                    {
                        source = index;
                        picture = null;
                        status.Text = "";
                        if (source == 0 && filePath is not null)
                            _shelfDecorationFile?.Invoke(filePath);
                        else
                        {
                            if (source == 1)
                                LoadGameArt();
                            Build("ShelfDecorationSource");
                        }
                    })]);
                if (source == 0)
                {
                    var row = new HBoxContainer();
                    row.AddThemeConstantOverride("separation", 16);
                    row.AddChild(GridOptionHeading(T("Archivo", "File"), filePath is not null ? System.IO.Path.GetFileName(filePath)
                        : existing is not null ? T("Se conserva la actual si no eliges otra.", "The current one is kept unless you choose another.") : formats));
                    var browse = new Button { Name = "ShelfDecorationBrowse", Text = T("Explorar…", "Browse…"), SizeFlagsVertical = SizeFlags.ShrinkCenter };
                    browse.Pressed += () => ShowFileBrowser("ShelfDecorationBrowser", T("Elegir una imagen o un GIF", "Choose an image or a GIF"), browse,
                        FileBrowserMode.OpenFile, GridMedia.Extensions, filePath is null ? null : System.IO.Path.GetDirectoryName(filePath), null,
                        path => _shelfDecorationFile?.Invoke(path));
                    row.AddChild(browse);
                    imageCard.AddChild(row);
                    rows.Add([browse]);
                }
                else
                {
                    games ??= _database.Library.ListAll(profile.Id);
                    var row = new HBoxContainer();
                    row.AddThemeConstantOverride("separation", 16);
                    row.AddChild(GridOptionHeading(T("Juego", "Game"), games.FirstOrDefault(game => game.Id == gameId)?.Title ?? T("Sin seleccionar", "None selected")));
                    var choose = new Button { Name = "ShelfDecorationGame", Text = T("Elegir juego…", "Choose game…"), SizeFlagsVertical = SizeFlags.ShrinkCenter };
                    choose.Pressed += () => ChoosePlayTimeGame(profile, gameId, choose, id =>
                    {
                        gameId = id;
                        LoadGameArt();
                        Build("ShelfDecorationGame");
                    }, EditSkin.Shelf);
                    row.AddChild(choose);
                    imageCard.AddChild(row);
                    rows.Add([choose]);
                    rows.Add([Stepper(imageCard, "ShelfDecorationArt", T("Del juego", "Of the game"), null,
                        [T("Logotipo", "Logo"), T("Carátula", "Cover"), T("Icono", "Icon")], art, index =>
                        {
                            art = index;
                            LoadGameArt();
                            Build("ShelfDecorationArt");
                        })]);
                }
            }

            // Where it goes: the bookcase's base or the wall.
            rows.Add([Stepper(Card("ShelfDecorationPlaceCard"), "ShelfDecorationPlace", T("Lugar", "Place"),
                place == ShelfDecorationPlace.Wall ? T("Solo donde la pared se ve entera desde el televisor, el librero, los vinilos o la tornamesa.",
                    "Only where the wall shows whole from the television, the bookcase, the records or the turntable.") : null,
                [T("Base del librero", "Bookcase base"), T("Pared", "Wall")], (int)place, index =>
                {
                    place = (ShelfDecorationPlace)index;
                    status.Text = "";
                    Build("ShelfDecorationPlace");
                })]);

            // The finish of an image, and the size of any decoration.
            if (kind == GridWidgetKind.Image)
                rows.Add([Stepper(Card("ShelfDecorationFinishCard"), "ShelfDecorationFinish", T("Acabado", "Finish"), FinishDescription(finish),
                    [T("Sticker troquelado", "Die-cut sticker"), T("Lámina enmarcada", "Framed print"), T("Sin borde", "No border")],
                    Array.IndexOf(ShelfFinishes, finish), index =>
                    {
                        finish = ShelfFinishes[index];
                        Build("ShelfDecorationFinish");
                    })]);
            var sizes = new List<string> { T("Pequeño", "Small"), T("Mediano", "Medium"), T("Grande", "Large") };
            if (customSize)
                sizes.Add(T("El actual", "Current"));
            int sizeIndex = customSize ? sizes.Count - 1 : Array.FindIndex(ShelfDecorationSizes, value => Math.Abs(value - scale) < 0.01f);
            rows.Add([Stepper(Card("ShelfDecorationSizeCard"), "ShelfDecorationSize", T("Tamaño", "Size"),
                T("Los gatillos lo afinan al colocarla.", "The triggers fine-tune it while placing."), [.. sizes], sizeIndex, index =>
                {
                    if (index < ShelfDecorationSizes.Length)
                        scale = ShelfDecorationSizes[index];
                    Preview();
                })]);
            body.AddChild(status);
            rows.Add([cancel, apply]);
            SetFocusRows(null, [.. rows]);
            Preview();
            var target = focusName is null ? null : rows.SelectMany(row => row).OfType<Control>().FirstOrDefault(control => control.Name == focusName && control.Visible);
            if (target is not null)
                target.GrabFocus();
            return target ?? first ?? rows.SelectMany(row => row).OfType<Control>().First();
        }

        VBoxContainer Card(string name)
        {
            var card = _display.HighContrast ? GridKit.CardBox(name) : EditKit.CardBox(EditSkin.Shelf, name);
            var inside = new VBoxContainer { Name = "Inside" };
            inside.AddThemeConstantOverride("separation", 10);
            card.AddChild(inside);
            body.AddChild(card);
            return inside;
        }

        GridStepper Stepper(VBoxContainer card, string name, string title, string? description, string[] values, int index, Action<int> changed)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(GridOptionHeading(title, description));
            var stepper = new GridStepper(name, values, Math.Max(0, index))
            {
                AccessibilityName = title, SizeFlagsVertical = SizeFlags.ShrinkCenter, ArrowColor = EditKit.Arrow(EditSkin.Shelf)
            };
            stepper.Changed += changed;
            row.AddChild(stepper);
            card.AddChild(row);
            return stepper;
        }

        string FinishDescription(ShelfDecorationFinish value) => value switch
        {
            ShelfDecorationFinish.Sticker => T("Borde blanco que sigue su silueta, con un brillo de vinilo.", "A white edge that follows its outline, with a vinyl sheen."),
            ShelfDecorationFinish.Framed => T("Con paspartú y cristal, en un marco del color del librero.", "With a mat and glass, in a frame the colour of the bookcase."),
            _ => T("La imagen tal cual, como impresa en la puerta.", "The picture as it is, as if printed on the door.")
        };

        // The chosen game's logo, cover or icon becomes the new image.
        void LoadGameArt()
        {
            picture = null;
            status.Text = "";
            if (gameId is not long game)
                return;
            try
            {
                if (_database.Resources.FindPresentationSource(game, ShelfDecorationArt[art]) is { } found
                    && _database.Resources.ReadPresentationSource(found) is { } stored
                    && GridMedia.Extensions.Contains(stored.Extension.ToLowerInvariant())
                    && DecodeGridMedia(stored.Bytes, stored.Extension.ToLowerInvariant(), reduceMotion, widgetQuality: true, ShelfDecorationPixels) is { } decoded)
                {
                    picture = (stored.Bytes, stored.Extension.ToLowerInvariant(), decoded);
                    return;
                }
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or OverflowException)
            {
                GD.Print($"Shelf decoration art unavailable: {error.GetType().Name}");
            }
            status.Text = T("Este juego no tiene esa imagen; prueba con otra o con otro juego.", "This game has no such image; try another one or another game.");
        }

        // The decoration as it would stay, on the base.
        void Preview()
        {
            string? media = packageIndex >= 0 ? placeable[packageIndex].Media : existing?.Kind == kind ? existing.Media : null;
            var fresh = kind == GridWidgetKind.Image && packageIndex < 0 ? picture?.Media : null;
            var item = (existing ?? new ShelfDecoration(0, kind, null, hooks.X, 0.5f, 1, 0)) with
            {
                Kind = kind, Media = kind == GridWidgetKind.Image ? media : null, Scale = scale, Place = place,
                Finish = kind == GridWidgetKind.Image ? finish : ShelfDecorationFinish.Plain
            };
            if (place == ShelfDecorationPlace.Wall)
            {
                // From where it was last shown on the wall, or from where it is, to the nearest place in view.
                if (shown is { Place: ShelfDecorationPlace.Wall } last)
                    item = item with { X = last.X, Y = last.Y };
                else if (existing?.Place != ShelfDecorationPlace.Wall)
                    item = item with { Y = 0.5f };
                shown = hooks.Fit(item, fresh);
                if (shown is null)
                    status.Text = wallFull;
                else if (status.Text == wallFull)
                    status.Text = "";
                item = shown ?? item;
            }
            else
            {
                if (existing?.Place != ShelfDecorationPlace.Base)
                    item = item with { X = hooks.X, Y = 0.5f };
                shown = item;
                if (status.Text == wallFull)
                    status.Text = "";
            }
            hooks.Preview((item, fresh));
        }

        void PaintChoice(Button button, bool on)
        {
            if (_display.HighContrast)
                return;
            foreach (string state in new[] { "normal", "hover", "pressed" })
                button.AddThemeStyleboxOverride(state, EditKit.Box(on ? EditKit.ShelfAmber : new Color(0.2f, 0.14f, 0.1f, state == "hover" ? 0.95f : 0.75f), 8, 1,
                    on ? EditKit.ShelfAmber : new Color(EditKit.ShelfBrass, 0.4f), 8));
            var ink = on ? new Color("2a1a0e") : new Color("f3e6d2");
            foreach (string colour in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" })
                button.AddThemeColorOverride(colour, ink);
        }
    }
}
