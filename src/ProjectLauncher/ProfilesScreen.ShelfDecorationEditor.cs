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
    /// <param name="Fit">
    /// The decoration moved, and made smaller if it must, to the nearest place inside its surface (a poster where the
    /// room's views show it whole), or null when there is none.
    /// </param>
    private sealed record ShelfDecorationHooks(float X, long? Game, Action<(ShelfDecoration Item, GridWidgetMedia? Media)?> Preview,
        Func<ShelfDecoration, GridWidgetMedia?, ShelfDecoration?> Fit, Action<long> Placed, Action<ShelfDecoration> Saved, Action Closed);

    /// <summary>While the editor is open: takes a chosen image file (the file browser's answer; the controller regression uses it too).</summary>
    private Action<string>? _shelfDecorationFile;

    private static readonly ShelfDecorationFinish[] ShelfFinishes = [ShelfDecorationFinish.Sticker, ShelfDecorationFinish.Framed, ShelfDecorationFinish.Plain];
    private static readonly ResourceKind[] ShelfDecorationArt = [ResourceKind.Logo, ResourceKind.FrontCover, ResourceKind.Icon];

    private const int WallPicture = -2;

    private void ShowShelfDecorationEditor(LauncherProfile profile, ShelfDecoration? existing, Control opener, ShelfDecorationHooks hooks)
    {
        var window = CreateEditWindow(EditSkin.Shelf, "ShelfDecorationEditor",
            existing is null ? T("Añadir decoración", "Add decoration") : T("Editar decoración", "Edit decoration"), opener, live: true, side: true);
        var (dialog, body, apply, cancel) = (window.Dialog, window.Body, window.Apply, window.Cancel);
        apply.Text = existing is null ? T("Colocar", "Place") : T("Guardar", "Save");
        bool reduceMotion = profile.Settings.Display.ReduceMotion;
        var placeable = PlaceablePackageResources();
        var kinds = new[] { GridWidgetKind.Image, GridWidgetKind.Clock, GridWidgetKind.LastGame, GridWidgetKind.PlayTime };
        string formats = T("PNG, JPEG, WebP, BMP, GIF, SVG o TGA de hasta 20 MB.", "PNG, JPEG, WebP, BMP, GIF, SVG or TGA up to 20 MB.");

        var kind = existing?.Kind ?? GridWidgetKind.Image;
        int packageIndex = existing?.Media is { } held && held.StartsWith(PackageStore.MediaPrefix, StringComparison.Ordinal)
            ? placeable.ToList().FindIndex(item => item.Media == held) : -1;
        var finish = existing is { Kind: GridWidgetKind.Image } ? existing.Finish : ShelfDecorationFinish.Sticker;
        // 2026-12-24: a picture framed on the wall, chosen as one more decoration, with its place and its frame decided.
        bool wallPicture = false;
        float scale = existing?.Scale ?? 1;
        // 2026-12-17: on the base or, as a poster, on the wall where the room's views show it whole; a clock goes where its
        // model makes sense (on top of the bookcase, or on the wall).
        var place = existing?.Place ?? ShelfDecorationPlace.Base;
        var clock = existing?.Clock ?? new ShelfClock();
        // 2026-12-17: the last game and the time played choose their model (which decides their place) and, for the
        // time played, the Grid's options. A new one starts as the most striking model.
        var look = existing?.Look ?? new ShelfWidgetLook { LastGame = ShelfLastGameModel.Stand, PlayTime = ShelfPlayTimeModel.Counter };
        string[] digitalStyles = DigitalClockStyleNames();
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
                if (shown is null)
                {
                    status.Text = NoRoom(place);
                    return;
                }
                if (existing is null)
                {
                    long id = _database.Shelves.AddStoredDecoration(profile.Id, kind, kind == GridWidgetKind.Image ? media : null,
                        shown.X, shown.Y, finish, shown.Scale, shown.Place, kind == GridWidgetKind.Clock ? clock : null,
                        ShelfStore.IsWidget(kind) ? look : null);
                    // The Shelf takes the new state first; closing then drops the preview.
                    hooks.Placed(id);
                    dialog.Hide();
                }
                else
                {
                    var saved = _database.Shelves.UpdateDecoration(profile.Id, existing.Id, kind == GridWidgetKind.Image ? media : null, finish,
                        shown.Scale, kind == GridWidgetKind.Clock ? clock : null, ShelfStore.IsWidget(kind) ? look : null);
                    if (shown.Place != saved.Place || shown.X != saved.X || shown.Y != saved.Y || shown.Rotation != saved.Rotation)
                        saved = _database.Shelves.PlaceDecoration(profile.Id, saved with { Place = shown.Place, X = shown.X, Y = shown.Y, Rotation = shown.Rotation });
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
                kindCard.AddChild(GridOptionHeading(T("Decoración", "Decoration"), T("Elige qué quieres poner en el librero.", "Choose what you want on the bookcase.")));
                var grid = new GridContainer { Name = "ShelfDecorationKinds", Columns = 2 };
                grid.AddThemeConstantOverride("h_separation", 10);
                grid.AddThemeConstantOverride("v_separation", 10);
                kindCard.AddChild(grid);
                var buttons = new List<Control>();
                var options = kinds.Select(value => (Kind: value, Package: -1, Text: value == GridWidgetKind.Image ? T("Imagen o GIF", "Image or GIF") : WidgetName(value, shelf: true)))
                    .Append((Kind: GridWidgetKind.Image, Package: WallPicture, Text: T("Cuadro en la pared", "Framed picture on the wall")))
                    .Concat(placeable.Select((resource, index) => (Kind: GridWidgetKind.Image, Package: index, Text: resource.Text)));
                foreach (var option in options)
                {
                    bool on = option.Kind == kind && option.Package == (wallPicture ? WallPicture : packageIndex);
                    var button = new Button
                    {
                        Name = option.Package >= 0 ? $"ShelfDecorationPackage{option.Package}"
                            : option.Package == WallPicture ? "ShelfDecorationKindWallPicture" : $"ShelfDecorationKind{option.Kind}", Text = option.Text,
                        SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 52), ClipText = true,
                        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AccessibilityName = option.Text
                    };
                    PaintChoice(button, on);
                    var picked = option;
                    button.Pressed += () =>
                    {
                        if (picked.Kind == kind && picked.Package == (wallPicture ? WallPicture : packageIndex))
                            return;
                        kind = picked.Kind;
                        bool framed = picked.Package == WallPicture;
                        if (framed)
                            (place, finish) = (ShelfDecorationPlace.Wall, ShelfDecorationFinish.Framed);
                        else if (wallPicture)
                            (place, finish) = (ShelfDecorationPlace.Base, ShelfDecorationFinish.Sticker);
                        wallPicture = framed;
                        packageIndex = Math.Max(-1, picked.Package);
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

            // A clock: its model, which decides where it goes, and the Grid's face it shows.
            if (kind == GridWidgetKind.Clock)
                ClockOptions(rows);

            if (ShelfStore.IsWidget(kind))
                WidgetOptions(rows);

            // Where an image goes: the bookcase's base or the wall.
            if (kind == GridWidgetKind.Image && !wallPicture)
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
            if (kind == GridWidgetKind.Image && !wallPicture)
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

        void ClockOptions(List<IEnumerable<Control?>> rows)
        {
            var card = Card("ShelfDecorationClockCard");
            rows.Add([Stepper(card, "ShelfClockModel", T("Modelo", "Model"), clock.Model switch
                {
                    ShelfClockModel.Alarm => T("Despertador con dígitos LED; se pone encima del librero.", "An alarm clock with LED digits; it stands on top of the bookcase."),
                    ShelfClockModel.Flip => T("Las cifras caen como cartas; se pone encima del librero.", "The digits fall like cards; it stands on top of the bookcase."),
                    ShelfClockModel.Screen => T("Cualquier reloj digital de la Cuadrícula en una pantalla, encima del librero.", "Any digital clock of the Grid on a screen, on top of the bookcase."),
                    ShelfClockModel.Desk => T("Cualquier esfera analógica de la Cuadrícula, encima del librero.", "Any analogue dial of the Grid, on top of the bookcase."),
                    _ => T("Cualquier esfera analógica de la Cuadrícula, colgada donde la pared se ve entera.", "Any analogue dial of the Grid, hung where the wall shows whole.")
                },
                [T("Despertador", "Alarm clock"), T("Reloj de cartas", "Card clock"), T("Pantalla", "Screen"), T("Reloj de mesa", "Desk clock"),
                    T("Reloj de pared", "Wall clock")], (int)clock.Model, index =>
                {
                    clock = clock with { Model = (ShelfClockModel)index };
                    status.Text = "";
                    Build("ShelfClockModel");
                })]);
            if (clock.IsAnalog)
            {
                // The Grid's own analogue options; colours stay as each style has them.
                AddGridAnalogOptions(() => clock.Analog,
                    (name, title, values, index, change) =>
                    {
                        var stepper = Stepper(card, name, title, null, values, index, change);
                        stepper.Wraps = name == "GridAnalogStyle" || name.StartsWith("GridAnalogTime", StringComparison.Ordinal);
                        rows.Add([stepper]);
                    },
                    (_, _, _, _) => { },
                    updated =>
                    {
                        bool restyled = updated.Style != clock.Analog.Style;
                        clock = clock with { Analog = updated };
                        if (restyled)
                            Build("GridAnalogStyle");
                        else
                            Preview();
                    });
                return;
            }
            if (clock.Model == ShelfClockModel.Screen)
            {
                var styleStepper = Stepper(card, "ShelfClockStyle", T("Estilo", "Style"), null, digitalStyles, (int)clock.Digital.Style, index =>
                {
                    clock = clock with { Digital = clock.Digital with { Style = (GridClockStyle)index } };
                    Build("ShelfClockStyle");
                });
                styleStepper.Wraps = true;
                rows.Add([styleStepper]);
            }
            rows.Add([Stepper(card, "ShelfClockFormat", T("Formato de hora", "Time format"), null,
                [T("Del sistema", "System"), T("12 horas", "12-hour"), T("24 horas", "24-hour")],
                clock.Digital.Use24Hour switch { null => 0, false => 1, true => 2 },
                index => Change(clock.Digital with { Use24Hour = index == 0 ? null : index == 2 }))]);
            var face = clock.Face;
            if (GridClock.SupportsSeconds(face.Style))
                rows.Add([Stepper(card, "ShelfClockSeconds", T("Mostrar segundos", "Show seconds"), null, [T("No", "Off"), T("Sí", "On")],
                    clock.Digital.ShowSeconds ? 1 : 0, index => Change(clock.Digital with { ShowSeconds = index == 1 }))]);
            if (face.Style == GridClockStyle.Default)
                rows.Add([Stepper(card, "ShelfClockDate", T("Mostrar fecha", "Show date"), null, [T("No", "Off"), T("Sí", "On")],
                    clock.Digital.HideDefaultDate ? 0 : 1, index => Change(clock.Digital with { HideDefaultDate = index == 0 }))]);
            if (face.Style == GridClockStyle.Minimal)
                rows.Add([Stepper(card, "ShelfClockDate", T("Mostrar fecha", "Show date"), null, [T("No", "Off"), T("Sí", "On")],
                    clock.Digital.HideMinimalDate ? 0 : 1, index => Change(clock.Digital with { HideMinimalDate = index == 0 }))]);

            void Change(GridClock updated)
            {
                clock = clock with { Digital = updated };
                Preview();
            }
        }

        void WidgetOptions(List<IEnumerable<Control?>> rows)
        {
            var card = Card("ShelfDecorationWidgetCard");
            if (kind == GridWidgetKind.LastGame)
            {
                rows.Add([Stepper(card, "ShelfLastGameModel", T("Modelo", "Model"), look.LastGame == ShelfLastGameModel.Stand
                        ? T("Su caja real en un expositor encima del librero; Confirmar lo juega e Inspeccionar abre la caja.",
                            "Its real case on a stand on top of the bookcase; Confirm plays it and Inspect opens the case.")
                        : T("Su nombre grabado en una placa de latón en la base; Confirmar lo juega.", "Its name engraved on a brass plaque on the base; Confirm plays it."),
                    [T("Placa de latón", "Brass plaque"), T("Expositor", "Stand")], (int)look.LastGame, index =>
                    {
                        look = look with { LastGame = (ShelfLastGameModel)index };
                        status.Text = "";
                        Build("ShelfLastGameModel");
                    })]);
                if (look.LastGame == ShelfLastGameModel.Stand)
                    rows.Add([Stepper(card, "ShelfLastGameCount", T("Juegos", "Games"), T("Del más reciente al más antiguo.", "From the most recent to the oldest."),
                        [T("El último", "The last one"), T("Los 3 últimos", "The last 3")], look.Count == 1 ? 0 : 1, index =>
                        {
                            look = look with { Count = index == 0 ? 1 : ShelfWidgetLook.MaxGames };
                            Preview();
                        })]);
                return;
            }
            rows.Add([Stepper(card, "ShelfPlayTimeModel", T("Modelo", "Model"), look.PlayTime switch
                {
                    ShelfPlayTimeModel.Plaque => T("Grabado en una placa de latón en la base.", "Engraved on a brass plaque on the base."),
                    ShelfPlayTimeModel.Counter => T("Cifras en rodillos, encima del librero.", "Digits on rollers, on top of the bookcase."),
                    ShelfPlayTimeModel.Scoreboard => T("Un marcador LED, encima del librero.", "An LED scoreboard, on top of the bookcase."),
                    ShelfPlayTimeModel.Screen => T("Cualquier estilo de la Cuadrícula en una pantalla, encima del librero.", "Any style of the Grid on a screen, on top of the bookcase."),
                    _ => T("Un periódico enmarcado, colgado donde la pared se ve entera.", "A framed newspaper, hung where the wall shows whole.")
                },
                [T("Placa de latón", "Brass plaque"), T("Contador mecánico", "Mechanical counter"), T("Marcador LED", "LED scoreboard"),
                    T("Pantalla", "Screen"), T("Periódico enmarcado", "Framed newspaper")], (int)look.PlayTime, index =>
                {
                    look = look with { PlayTime = (ShelfPlayTimeModel)index };
                    status.Text = "";
                    Build("ShelfPlayTimeModel");
                })]);
            var counter = look.Counter;
            if (look.PlayTime == ShelfPlayTimeModel.Screen)
            {
                var styles = Enum.GetValues<PlayTimeStyle>();
                var style = Stepper(card, "ShelfPlayTimeStyle", T("Estilo", "Style"), null, styles.Select(PlayTimeStyleName).ToArray(),
                    Array.IndexOf(styles, counter.Style), index => Change(counter with { Style = styles[index] }, "ShelfPlayTimeStyle"));
                style.Wraps = true;
                rows.Add([style]);
            }
            var periods = Enum.GetValues<PlayTimePeriod>();
            rows.Add([Stepper(card, "ShelfPlayTimePeriod", T("Periodo", "Period"), null, periods.Select(PlayTimePeriodName).ToArray(),
                Array.IndexOf(periods, counter.Period), index => Change(counter with { Period = periods[index] }, null))]);
            rows.Add([Stepper(card, "ShelfPlayTimeFormat", T("Formato", "Format"), null,
                [T("Horas", "Hours"), T("Minutos", "Minutes"), T("Segundos", "Seconds")], (int)counter.Format,
                index => Change(counter with { Format = (PlayTimeFormat)index }, null))]);
            rows.Add([Stepper(card, "ShelfPlayTimeGames", T("Juegos", "Games"), null, [T("Todos", "All"), T("Uno", "One")], counter.Specific ? 1 : 0,
                index =>
                {
                    if (index == 1 && counter.GameId is null && hooks.Game is long selectedGame)
                        Change(counter with { Specific = true, GameId = selectedGame }, "ShelfPlayTimeGames");
                    else
                        Change(counter with { Specific = index == 1 }, "ShelfPlayTimeGames");
                })]);
            if (counter.Specific)
            {
                games ??= _database.Library.ListAll(profile.Id);
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 16);
                row.AddChild(GridOptionHeading(T("Juego", "Game"), games.FirstOrDefault(game => game.Id == counter.GameId)?.Title ?? T("Sin seleccionar", "None selected")));
                var choose = new Button { Name = "ShelfPlayTimeGame", Text = T("Elegir juego…", "Choose game…"), SizeFlagsVertical = SizeFlags.ShrinkCenter };
                choose.Pressed += () => ChoosePlayTimeGame(profile, counter.GameId, choose, id => Change(look.Counter with { GameId = id }, "ShelfPlayTimeGame"),
                    EditSkin.Shelf);
                row.AddChild(choose);
                card.AddChild(row);
                rows.Add([choose]);
            }

            void Change(GridPlayTime updated, string? rebuild)
            {
                look = look with { Counter = updated };
                if (rebuild is not null)
                    Build(rebuild);
                else
                    Preview();
            }
        }

        string Shrunk() => T("Se ha reducido para que quepa entera en su sitio.", "It was made smaller to fit whole in its place.");

        // Why a decoration has no place: the wall, or a surface too small even at the smallest size.
        string NoRoom(ShelfDecorationPlace where) => where switch
        {
            ShelfDecorationPlace.Wall => wallFull,
            ShelfDecorationPlace.Top => T("No cabe encima del librero.", "It does not fit on top of the bookcase."),
            _ => T("No cabe en la base del librero.", "It does not fit on the bookcase's base.")
        };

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
            if (kind == GridWidgetKind.Clock)
                place = clock.Place;
            else if (ShelfStore.IsWidget(kind))
                place = look.PlaceFor(kind);
            else if (place == ShelfDecorationPlace.Top)
                place = ShelfDecorationPlace.Base;
            var item = (existing ?? new ShelfDecoration(0, kind, null, hooks.X, 0.5f, 1, 0)) with
            {
                Kind = kind, Media = kind == GridWidgetKind.Image ? media : null, Scale = scale, Place = place,
                Finish = kind == GridWidgetKind.Image ? finish : ShelfDecorationFinish.Plain,
                Clock = kind == GridWidgetKind.Clock ? clock : null,
                Look = ShelfStore.IsWidget(kind) ? look : null
            };
            // From where it was last shown on that surface, or from where it is, to the nearest place inside it (a poster,
            // where the room's views show it whole), smaller if it must.
            if (shown is { } last && last.Place == place)
                item = item with { X = last.X, Y = last.Y, Rotation = last.Rotation };
            else if (existing?.Place != place)
                item = item with { X = hooks.X, Y = 0.5f, Rotation = 0 };
            // The notes about room replace one another; other messages (a file that did not open) stay.
            string[] notes = [Shrunk(), .. Enum.GetValues<ShelfDecorationPlace>().Select(NoRoom)];
            shown = hooks.Fit(item, fresh);
            if (shown is null)
                status.Text = NoRoom(place);
            else if (shown.Scale < scale - 0.001f)
                status.Text = Shrunk();
            else if (notes.Contains(status.Text))
                status.Text = "";
            hooks.Preview((shown ?? item, fresh));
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
