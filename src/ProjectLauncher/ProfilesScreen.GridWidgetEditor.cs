using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The widget editor of the Grid (instrucción del usuario, 2026-12-15): the widget is chosen and adjusted on the left
/// with a live preview on the right, drawn as it will look on the Grid. Confirming a new one returns to edit mode with
/// the widget lifted, to place it wherever the user likes. The panel «Editar interfaz» and the edit-mode menu lead here.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>While the widget editor is open: takes a chosen image file (the file browser's answer; the controller regression uses it too).</summary>
    private Action<string>? _gridWidgetEditorFile;

    private void ShowGridWidgetEditor(LauncherProfile profile, GridWidget? existing, Control? opener, IReadOnlyList<GridItem?> arrangement, int? cell,
        Action<long> finished)
    {
        var window = CreateGridWindow("GridWidgetEditor", existing is null ? T("Añadir widget", "Add widget") : T("Editar widget", "Edit widget"), opener);
        var (dialog, body, apply, cancel) = (window.Dialog, window.Body, window.Apply, window.Cancel);
        apply.Text = existing is null ? T("Colocar en la Cuadrícula", "Place on the Grid") : T("Guardar", "Save");
        var preferences = _database.Collections.GetGridPreferences(profile.Id);
        var appearance = preferences.Appearance;

        // Widgets and decorations of community content stay hidden while it is suspended (R0).
        var placeable = PlaceablePackageResources();
        // Each clock and each game widget beside its sibling.
        var kinds = Enum.GetValues<GridWidgetKind>().OrderBy(value => value switch
        {
            GridWidgetKind.AnalogClock => (int)GridWidgetKind.Clock,
            GridWidgetKind.RandomGame => (int)GridWidgetKind.LastGame,
            _ => (int)value
        });
        var apps = _database.Apps.List();
        // What a music widget can open (2026-12-16): an album, one song or a playlist, the automatic ones included.
        // Group 0 holds the albums, 1 the songs and 2 the playlists.
        var musicAlbums = _database.Music.Albums();
        var albumTitles = musicAlbums.ToDictionary(album => album.Id, album => album.Title);
        string automatic = T("Automática", "Automatic");
        List<(string Key, string Title, string Detail, int Group)> musicTargets = musicAlbums.Select(album => (Key: $"album:{album.Id}", Title: album.Title, Detail: album.Artist, Group: 0))
            .Concat(_database.Music.AllTracks().Select(track => (Key: $"track:{track.Id}", Title: track.Title,
                Detail: string.Join(" · ", new[] { track.Artist, albumTitles.GetValueOrDefault(track.AlbumId) ?? "" }.Where(part => part.Length > 0)), Group: 1)))
            .Concat([(Key: "music:favorites", Title: T("Canciones favoritas", "Favourite songs"), Detail: automatic, Group: 2),
                (Key: "music:downloaded", Title: T("Descargadas", "Downloaded"), Detail: automatic, Group: 2)])
            .Concat(_database.Music.Playlists(profile.Id).Select(list => (Key: $"playlist:{list.Id}", Title: list.Name,
                Detail: T($"{list.TrackCount} pistas", $"{list.TrackCount} tracks"), Group: 2))).ToList();
        bool noMusic = !musicTargets.Any(target => target.Group == 1);

        var kind = existing?.Kind ?? GridWidgetKind.Clock;
        var clock = existing?.Clock ?? new GridClock();
        var analog = existing?.AnalogClock ?? new GridAnalogClock();
        var playTime = existing?.PlayTime ?? new GridPlayTime();
        var look = existing?.Look ?? new GridWidgetLook();
        IReadOnlyList<GameEntry>? playTimeGames = null;
        var size = existing is null ? (1, 1) : (existing.Width, existing.Height);
        int targetIndex = kind == GridWidgetKind.Music ? -1 : 0;
        if (existing?.Target is { } currentTarget)
            targetIndex = existing.Kind == GridWidgetKind.App
                ? Math.Max(0, apps.ToList().FindIndex(app => $"app:{app.Id}" == currentTarget))
                : musicTargets.FindIndex(target => target.Key == currentTarget);
        int musicGroup = kind == GridWidgetKind.Music && targetIndex >= 0 ? musicTargets[targetIndex].Group : 0;
        string? imagePath = null;
        byte[]? imageBytes = null;
        GridWidgetMedia? imagePreview = null;
        string imageFormats = T("PNG, JPEG (JPG, JPE, JFIF), WebP, BMP, GIF, SVG o TGA de hasta 20 MB.",
            "PNG, JPEG (JPG, JPE, JFIF), WebP, BMP, GIF, SVG or TGA up to 20 MB.");
        int packageIndex = -1;

        var columns = new HBoxContainer { Name = "GridWidgetColumns", SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 22);
        window.Scroll.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled;
        window.Scroll.FollowFocus = false;
        body.AddChild(columns);
        var settingsScroll = new ScrollContainer { Name = "GridWidgetSettingsScroll", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.1f, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        columns.AddChild(settingsScroll);
        var settings = new VBoxContainer { Name = "GridWidgetSettings", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        settings.AddThemeConstantOverride("separation", 12);
        settingsScroll.AddChild(settings);

        // The preview: the Grid's own background with the widget drawn by the same code as on the Grid.
        var viewport = GetViewportRect().Size;
        var stage = new PanelContainer { Name = "GridWidgetStage", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(Mathf.Min(420, viewport.X * 0.37f), Mathf.Clamp(viewport.Y - 190, 140, 520)),
            ClipChildren = ClipChildrenMode.AndDraw };
        var stageBox = GridKit.Box(new Color("#" + appearance.Color), 26, 0, null, 0, 6);
        stage.AddThemeStyleboxOverride("panel", stageBox);
        columns.AddChild(stage);
        var backdrop = new GridBackdrop
        {
            Name = "GridWidgetBackdrop", MouseFilter = MouseFilterEnum.Ignore, ReduceMotion = _display.ReduceMotion,
            Appearance = _display.HighContrast ? appearance with { Background = GridBackgroundKind.Solid, Color = "000000", Color2 = "000000", Dots = false, ImageMode = GridBackgroundImage.None }
                : appearance with { ImageMode = GridBackgroundImage.None }
        };
        stage.AddChild(backdrop);
        var stagePadding = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            stagePadding.AddThemeConstantOverride($"margin_{edge}", 16);
        stage.AddChild(stagePadding);
        var stageInside = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        stageInside.AddThemeConstantOverride("separation", 10);
        stagePadding.AddChild(stageInside);
        var previewLabel = new Label
        {
            Text = T("Vista previa", "Preview"), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        previewLabel.AddThemeFontOverride("font", GridFont(800));
        bool darkStage = backdrop.Dark;
        previewLabel.AddThemeColorOverride("font_color", darkStage ? Colors.White : GridKit.Ink);
        stageInside.AddChild(previewLabel);
        var holder = new Control { Name = "GridWidgetPreview", SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore };
        stageInside.AddChild(holder);
        var tile = new GridTile { Font = GridFont(), MouseFilter = MouseFilterEnum.Ignore };
        holder.AddChild(tile);
        var sizeCaption = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        sizeCaption.AddThemeColorOverride("font_color", darkStage ? new Color(1, 1, 1, 0.8f) : GridKit.InkSoft);
        stageInside.AddChild(sizeCaption);
        holder.Resized += Place;

        var status = new Label { Name = "GridWidgetStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };

        apply.Pressed += () =>
        {
            try
            {
                bool fromPackage = packageIndex >= 0;
                string? destination = kind switch
                {
                    GridWidgetKind.App when apps.Count > 0 => $"app:{apps[targetIndex].Id}",
                    GridWidgetKind.Music when targetIndex >= 0 => musicTargets[targetIndex].Key,
                    _ => null
                };
                if (kind is GridWidgetKind.App or GridWidgetKind.Music && destination is null)
                {
                    status.Text = kind == GridWidgetKind.App ? T("Añade antes una aplicación desde el menú universal → Aplicaciones.", "Add an application first from the universal menu → Applications.")
                        : !noMusic ? T("Elige un álbum, una canción o una lista.", "Choose an album, a song or a playlist.")
                        : T("Añade antes música desde el menú universal → Música.", "Add music first from the universal menu → Music.");
                    return;
                }
                if (imagePath is not null && imagePreview is null)
                    return;
                if (kind == GridWidgetKind.PlayTime && playTime.Specific && playTime.GameId is null)
                {
                    status.Text = T("Selecciona un videojuego.", "Select a game.");
                    return;
                }
                string? media = fromPackage ? placeable[packageIndex].Media
                    : imagePath is not null && imageBytes is not null ? _database.GridMedia.ImportBytes(imageBytes, System.IO.Path.GetExtension(imagePath))
                    : null;
                if (existing is null && kind == GridWidgetKind.Image && media is null)
                {
                    status.Text = T("Elige primero una imagen o un GIF.", "Choose an image or a GIF first.");
                    return;
                }
                long id;
                if (existing is null)
                {
                    id = _database.GridLayouts.CreateWidget(profile.Id, kind, media, arrangement, cell, destination,
                        clock: kind == GridWidgetKind.Clock ? clock : null, analog: kind == GridWidgetKind.AnalogClock ? analog : null,
                        playTime: kind == GridWidgetKind.PlayTime ? playTime : null, look: GridWidgetLook.Supports(kind) ? look : null);
                }
                else
                {
                    id = existing.Id;
                    _database.GridLayouts.UpdateWidget(profile.Id, id, destination, media, clock: kind == GridWidgetKind.Clock ? clock : null,
                        analog: kind == GridWidgetKind.AnalogClock ? analog : null, playTime: kind == GridWidgetKind.PlayTime ? playTime : null,
                        look: GridWidgetLook.Supports(kind) ? look : null);
                }
                if (GridWidget.Sizes(kind).Contains(size))
                    _database.GridLayouts.ResizeWidget(profile.Id, id, size.Item1, size.Item2);
                _gridSounds?.Play(GridSounds.Cue.Confirm);
                dialog.Hide();
                finished(id);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                    : T("No se pudo guardar la imagen.", "The image could not be saved.");
            }
        };

        _gridWidgetEditorFile = path =>
        {
            if (!IsInstanceValid(settings))
                return;
            imagePath = path;
            imageBytes = null;
            imagePreview = null;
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
                imagePreview = DecodeGridMedia(bytes, extension, profile.Settings.Display.ReduceMotion, widgetQuality: true)
                    ?? throw new InvalidDataException();
                imageBytes = bytes;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or OverflowException)
            {
                status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                    : T("No se pudo abrir la imagen. ", "The image could not be opened. ") + imageFormats;
            }
            Build("GridWidgetBrowse");
        };
        dialog.PopupHide += () => _gridWidgetEditorFile = null;
        dialog.TreeExiting += () =>
        {
            if (IsInstanceValid(status) && status.GetParent() is null)
                status.QueueFree();
        };
        var initialFocus = Build(null);
        AddWidgetSteps(window, settings);
        OpenPreferencesDialog(dialog, new Vector2I(1180, 760), initialFocus);

        Control Build(string? focusName)
        {
            int previousScroll = settingsScroll.ScrollVertical;
            float? previousOffset = null;
            if (focusName is not null && settings.FindChild(focusName, true, false) is Control previous)
            {
                float top = previous.GetGlobalRect().Position.Y - settingsScroll.GetGlobalRect().Position.Y;
                if (top >= 0 && top + previous.Size.Y <= settingsScroll.Size.Y)
                    previousOffset = top;
            }
            foreach (var child in settings.GetChildren())
            {
                settings.RemoveChild(child);
                // The status line outlives the rebuild: it keeps its message and is added again at the end.
                if (child != status)
                    child.QueueFree();
            }
            var rows = new List<IEnumerable<Control?>>();

            // The kinds, as large Grid-style cards with their colour; an existing widget keeps its kind.
            var kindCard = Card("GridWidgetKindCard");
            kindCard.AddChild(GridOptionHeading(T("Widget", "Widget"), existing is null ? T("Elige qué quieres ver en la Cuadrícula.", "Choose what you want to see on the Grid.") : null));
            var kindGrid = new GridContainer { Name = "GridWidgetKinds", Columns = 2 };
            kindGrid.AddThemeConstantOverride("h_separation", 10);
            kindGrid.AddThemeConstantOverride("v_separation", 10);
            kindCard.AddChild(kindGrid);
            var kindButtons = new List<Control>();
            var options = kinds.Select(value => (Kind: value, Package: -1, Text: WidgetName(value)))
                .Concat(placeable.Select((resource, index) => (Kind: GridWidgetKind.Image, Package: index, Text: resource.Text))).ToList();
            foreach (var option in options)
            {
                if (existing is not null && (option.Kind != existing.Kind || option.Package >= 0))
                    continue;
                bool chosen = option.Kind == kind && option.Package == packageIndex;
                var button = new Button
                {
                    Name = option.Package >= 0 ? $"GridWidgetPackage{option.Package}" : $"GridWidgetKind{option.Kind}", Text = option.Text,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 58), ClipText = true,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, Icon = UniversalIcons.Get(Glyph(option.Kind), 28), ExpandIcon = false
                };
                if (!_display.HighContrast)
                {
                    var first = GridKit.Tone(KindColours(option.Kind).Item1);
                    foreach (string state in new[] { "normal", "hover", "pressed" })
                        button.AddThemeStyleboxOverride(state, GridKit.Box(chosen ? first : state == "hover" ? GridKit.Hover : new Color(GridKit.Card, 0.75f),
                            18, chosen ? 0 : 1, GridKit.Line, 10, chosen ? 5 : 0));
                    button.AddThemeColorOverride("font_color", chosen ? GridKit.OnAccent : GridKit.Ink);
                    button.AddThemeColorOverride("font_hover_color", chosen ? GridKit.OnAccent : GridKit.Ink);
                    button.AddThemeColorOverride("font_focus_color", chosen ? GridKit.OnAccent : GridKit.Ink);
                    button.AddThemeColorOverride("icon_normal_color", chosen ? GridKit.OnAccent : first);
                    button.AddThemeColorOverride("icon_focus_color", chosen ? GridKit.OnAccent : first);
                    button.AddThemeColorOverride("icon_hover_color", chosen ? GridKit.OnAccent : first);
                }
                var picked = option;
                button.Pressed += () =>
                {
                    if (picked.Kind == kind && picked.Package == packageIndex)
                        return;
                    kind = picked.Kind;
                    packageIndex = picked.Package;
                    targetIndex = kind == GridWidgetKind.Music ? -1 : 0;
                    musicGroup = 0;
                    imagePath = null;
                    imageBytes = null;
                    imagePreview = null;
                    status.Text = "";
                    size = GridWidget.Sizes(kind)[0];
                    _gridSounds?.Play(GridSounds.Cue.Move);
                    Build(button.Name);
                };
                kindGrid.AddChild(button);
                kindButtons.Add(button);
            }
            for (int index = 0; index < kindButtons.Count; index += 2)
                rows.Add(kindButtons.Skip(index).Take(2));

            VBoxContainer? clockSettings = null;
            if (kind == GridWidgetKind.Clock)
            {
                clockSettings = Card("GridWidgetClockOptions");
                ClockOptions(clockSettings, rows);
            }
            if (kind == GridWidgetKind.PlayTime)
                PlayTimeOptions(rows);
            if (GridWidgetLook.Supports(kind))
            {
                var lookCard = Card("GridWidgetLookOptions");
                AddGridWidgetLookOptions(kind, () => look, apps,
                    (name, title, values, index, change) =>
                    {
                        var stepper = StepperRow(lookCard, name, title, null, values, index, change);
                        stepper.Wraps = name == "GridWidgetLook";
                        rows.Add([stepper]);
                    },
                    (name, title, initial, change) => rows.Add([ColourRow(lookCard, name, title, initial, change)]),
                    (updated, focus) =>
                    {
                        look = updated;
                        if (focus is null)
                            Preview();
                        else
                            Build(focus);
                    });
            }
            if (kind == GridWidgetKind.AnalogClock)
            {
                var analogCard = Card("GridAnalogOptions");
                clockSettings = analogCard;
                AddGridAnalogOptions(() => analog,
                    (name, title, values, index, change) =>
                    {
                        var stepper = StepperRow(analogCard, name, title, null, values, index, change);
                        stepper.Wraps = name == "GridAnalogStyle" || name.StartsWith("GridAnalogTime", StringComparison.Ordinal);
                        rows.Add([stepper]);
                    },
                    (name, title, initial, change) => rows.Add([ColourRow(analogCard, name, title, initial, change)]),
                    updated =>
                    {
                        bool styleChanged = analog.Style != updated.Style;
                        bool paletteChanged = analog.Style == GridAnalogStyle.Pixel && analog.Choice("palette", 0, 4) != updated.Choice("palette", 0, 4);
                        bool deviceChanged = analog.Style == GridAnalogStyle.GameBoy && analog.Choice("design", 0, 4) != updated.Choice("design", 0, 4);
                        analog = updated;
                        if (styleChanged)
                            Build("GridAnalogStyle");
                        else if (paletteChanged || deviceChanged)
                            Build(paletteChanged ? "GridAnalog_palette" : "GridAnalog_design");
                        else
                            Preview();
                    });
            }
            bool analogTheme = kind == GridWidgetKind.AnalogClock;
            var theme = analogTheme ? analog.Theme : kind == GridWidgetKind.Clock ? clock.Theme : null;
            if (theme is { } themed)
            {
                var themeCard = Card("GridClockThemeOptions");
                clockSettings = themeCard;
                AddGridClockThemeOptions(() => (analogTheme ? analog.Themes : clock.Themes).For(themed), analogTheme,
                    (name, title, values, index, change) =>
                    {
                        var stepper = StepperRow(themeCard, name, title, null, values, index, change);
                        stepper.Wraps = name == "GridTheme_variant";
                        rows.Add([stepper]);
                    },
                    (name, title, initial, change) => rows.Add([ColourRow(themeCard, name, title, initial, change)]),
                    (updated, focus) =>
                    {
                        if (analogTheme)
                            analog = analog with { Themes = updated };
                        else
                            clock = clock with { Themes = updated };
                        if (focus is null)
                            Preview();
                        else
                            Build(focus);
                    });
            }
            if (clockSettings is not null)
            {
                AddStyleReset(clockSettings, rows, "GridClockReset", () =>
                {
                    if (analogTheme)
                        analog = analog.ResetStyle();
                    else
                        clock = clock.ResetStyle();
                });
            }

            // What it shows: an application, an album or playlist, or an image of the user's.
            if (kind is GridWidgetKind.App or GridWidgetKind.Music)
            {
                var targetCard = Card("GridWidgetTargetCard");
                if (kind == GridWidgetKind.App ? apps.Count == 0 : noMusic)
                    targetCard.AddChild(GridOptionHeading(kind == GridWidgetKind.App ? T("Sin aplicaciones", "No applications") : T("Sin música", "No music"),
                        kind == GridWidgetKind.App ? T("Añade antes una aplicación desde el menú universal → Aplicaciones.", "Add an application first from the universal menu → Applications.")
                            : T("Añade antes música desde el menú universal → Música.", "Add music first from the universal menu → Music.")));
                else if (kind == GridWidgetKind.App)
                    rows.Add([StepperRow(targetCard, "GridWidgetTarget", T("Aplicación", "Application"), null,
                        apps.Select(app => app.Name).ToArray(), targetIndex, index =>
                        {
                            targetIndex = index;
                            Preview();
                        })]);
                else
                {
                    rows.Add([StepperRow(targetCard, "GridWidgetMusicKind", T("Reproducir", "Play"), null,
                        [T("Álbum", "Album"), T("Canción", "Song"), T("Lista de reproducción", "Playlist")], musicGroup, index =>
                        {
                            musicGroup = index;
                            if (targetIndex >= 0 && musicTargets[targetIndex].Group != index)
                                targetIndex = -1;
                            status.Text = "";
                            Build("GridWidgetMusicKind");
                        })]);
                    var row = new HBoxContainer();
                    targetCard.AddChild(row);
                    row.AddChild(GridOptionHeading(MusicGroupName(musicGroup), targetIndex >= 0 ? musicTargets[targetIndex].Title : T("Sin seleccionar", "None selected")));
                    var choose = new Button { Name = "GridWidgetMusicChoose", Text = T("Elegir…", "Choose…"), SizeFlagsVertical = SizeFlags.ShrinkCenter };
                    choose.Pressed += () => ChooseMusic(choose);
                    row.AddChild(choose);
                    rows.Add([choose]);
                }
            }
            if (kind == GridWidgetKind.Image && packageIndex < 0)
            {
                var imageCard = Card("GridWidgetImageCard");
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 16);
                row.AddChild(GridOptionHeading(T("Imagen o GIF", "Image or GIF"),
                    imagePath is { } chosenPath ? System.IO.Path.GetFileName(chosenPath)
                        : existing is not null ? T("Se conserva la actual si no eliges otra.", "The current one is kept unless you choose another.")
                        : imageFormats));
                var browse = new Button { Name = "GridWidgetBrowse", Text = T("Explorar…", "Browse…"), SizeFlagsVertical = SizeFlags.ShrinkCenter };
                browse.Pressed += () => ShowFileBrowser("GridWidgetImageBrowser", T("Elegir una imagen o un GIF", "Choose an image or a GIF"), browse,
                    FileBrowserMode.OpenFile, GridMedia.Extensions, null, null, path => _gridWidgetEditorFile?.Invoke(path));
                row.AddChild(browse);
                imageCard.AddChild(row);
                rows.Add([browse]);
            }

            // The size, in cells of the Grid, from the smallest.
            var sizes = GridWidget.Sizes(kind);
            if (sizes.Count > 1)
            {
                int at = Math.Max(0, sizes.ToList().IndexOf(size));
                rows.Add([StepperRow(Card("GridWidgetSizeCard"), "GridWidgetSize", T("Tamaño", "Size"), T("En casillas de la Cuadrícula.", "In Grid cells."),
                    sizes.Select(value => $"{value.Width} × {value.Height}").ToArray(), at, index =>
                    {
                        size = sizes[index];
                        Preview();
                    })]);
            }
            else
                size = sizes[0];
            settings.AddChild(status);
            rows.Add([cancel, apply]);
            var firstKindButton = kindButtons[0];
            // No entry control: up and down between the kind cards keep their column.
            SetFocusRows(null, [.. rows]);
            Preview();
            if (focusName is not null)
            {
                var target = rows.SelectMany(row => row).OfType<Control>()
                    .FirstOrDefault(control => control.Name == focusName && control.Visible) ?? firstKindButton;
                // The rebuilt rows have not been laid out yet. Transfer focus now and scroll after layout.
                if (_windowLayer.Active == dialog && WindowLayer.CanTakeFocus(target))
                    FocusWithoutScrolling(target);
                _ = RestoreScroll(target, previousScroll, target.Name == focusName ? previousOffset : null);
            }
            return firstKindButton;
        }

        void FocusWithoutScrolling(Control target)
        {
            settingsScroll.FollowFocus = false;
            target.GrabFocus();
            settingsScroll.FollowFocus = true;
        }

        async Task RestoreScroll(Control target, int previousScroll, float? previousOffset)
        {
            // Container minimum sizes and scrollbar bounds settle after the current input event and rebuild.
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (_windowLayer.Active != dialog || !WindowLayer.CanTakeFocus(target))
                return;
            if (!WindowLayer.CanTakeFocus(dialog.GuiGetFocusOwner()))
                FocusWithoutScrolling(target);
            if (!target.HasFocus())
                return;

            float top = target.GetGlobalRect().Position.Y - settingsScroll.GetGlobalRect().Position.Y + settingsScroll.ScrollVertical;
            int wanted = previousOffset is float offset ? Mathf.RoundToInt(top - offset) : previousScroll;
            int firstVisible = Mathf.CeilToInt(top + target.Size.Y - settingsScroll.Size.Y);
            int lastVisible = Mathf.FloorToInt(top);
            settingsScroll.ScrollVertical = Math.Min(lastVisible, Math.Max(firstVisible, wanted));
        }

        void ClockOptions(VBoxContainer card, List<IEnumerable<Control?>> rows)
        {
            rows.Add([StepperRow(card, "GridClockStyle", T("Estilo", "Style"), null,
                DigitalClockStyleNames(),
                (int)clock.Style, index =>
                {
                    clock = clock with { Style = (GridClockStyle)index };
                    Build("GridClockStyle");
                })]);
            rows.Add([StepperRow(card, "GridClockFormat", T("Formato de hora", "Time format"), null,
                [T("12 horas", "12-hour"), T("24 horas", "24-hour")], clock.Is24Hour(PlayCulture()) ? 1 : 0,
                index => Change(clock with { Use24Hour = index == 1 }))]);
            if (GridClock.SupportsSeconds(clock.Style))
                Toggle("GridClockSeconds", T("Mostrar segundos", "Show seconds"), clock.ShowSeconds, show => clock with { ShowSeconds = show });

            switch (clock.Style)
            {
                case GridClockStyle.Default:
                    Toggle("GridClockDefaultDate", T("Mostrar fecha", "Show date"), !clock.HideDefaultDate, show => clock with { HideDefaultDate = !show });
                    Colour("GridClockDefaultColor", T("Color del reloj", "Clock colour"), clock.DefaultColor, value => clock with { DefaultColor = value });
                    break;
                case GridClockStyle.Minimal:
                    Toggle("GridClockMinimalDate", T("Mostrar fecha", "Show date"), !clock.HideMinimalDate, show => clock with { HideMinimalDate = !show });
                    Background("GridClockMinimalBackground", clock.MinimalDark, dark => clock with { MinimalDark = dark });
                    break;
                case GridClockStyle.Circular:
                    Background("GridClockCircularBackground", !clock.CircularLight, dark => clock with { CircularLight = !dark });
                    Colour("GridClockRingColor", T("Color del círculo", "Ring colour"), clock.RingColor, value => clock with { RingColor = value });
                    break;
                case GridClockStyle.Vertical:
                    Colour("GridClockVerticalBackground", T("Color de fondo", "Background colour"), clock.VerticalBackground, value => clock with { VerticalBackground = value });
                    Colour("GridClockVerticalInk", T("Color de letra", "Text colour"), clock.VerticalInk, value => clock with { VerticalInk = value });
                    rows.Add([StepperRow(card, "GridClockTypeface", T("Tipografía", "Typeface"), null,
                        [T("Sin serifas", "Sans serif"), T("Con serifas", "Serif"), T("Monoespaciada", "Monospace")],
                        (int)clock.Typeface, index => Change(clock with { Typeface = (GridClockTypeface)index }))]);
                    break;
                case GridClockStyle.DualZone:
                    rows.Add([StepperRow(card, "GridClockZoneCity", T("Otra ciudad", "Other city"), null,
                        GridClockZones.Cities.Select(city => T(city.Spanish, city.English)).ToArray(), clock.ZoneCity,
                        index => Change(clock with { ZoneCity = index }))]);
                    break;
                case GridClockStyle.StickyNote:
                    rows.Add([StepperRow(card, "GridClockNotePaper", T("Color del papel", "Paper colour"), null,
                        [T("Amarillo", "Yellow"), T("Rosa", "Pink"), T("Verde", "Green"), T("Azul", "Blue")], clock.NotePaper,
                        index => Change(clock with { NotePaper = index }))]);
                    break;
            }

            void Change(GridClock updated)
            {
                clock = updated;
                Preview();
            }

            void Toggle(string name, string title, bool active, Func<bool, GridClock> update) =>
                rows.Add([StepperRow(card, name, title, null, [T("No", "Off"), T("Sí", "On")], active ? 1 : 0, index => Change(update(index == 1)))]);

            void Background(string name, bool dark, Func<bool, GridClock> update) =>
                rows.Add([StepperRow(card, name, T("Fondo", "Background"), null, [T("Blanco", "White"), T("Negro", "Black")],
                    dark ? 1 : 0, index => Change(update(index == 1)))]);

            void Colour(string name, string title, string initial, Func<string, GridClock> update) =>
                rows.Add([ColourRow(card, name, title, initial, value => Change(update(value)))]);
        }

        GridSwatch ColourRow(VBoxContainer card, string name, string title, string initial, Action<string> change)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(GridOptionHeading(title, null));
            string selected = initial;
            var swatch = new GridSwatch(name, new Color(selected), new Color(selected), "#" + selected.ToUpperInvariant())
            {
                AccessibilityName = title + " #" + selected.ToUpperInvariant(),
                CustomMinimumSize = new Vector2(126, 42),
                SizeFlagsVertical = SizeFlags.ShrinkCenter
            };
            swatch.Pressed += () => ShowGridColor(title, selected, swatch, value =>
            {
                selected = value;
                swatch.SetColours(new Color(value), new Color(value));
                swatch.TooltipText = "#" + value.ToUpperInvariant();
                swatch.AccessibilityName = title + " " + swatch.TooltipText;
                change(value);
            });
            row.AddChild(swatch);
            card.AddChild(row);
            return swatch;
        }

        void Preview()
        {
            string? target = kind switch
            {
                GridWidgetKind.App when apps.Count > 0 => $"app:{apps[Math.Min(targetIndex, apps.Count - 1)].Id}",
                GridWidgetKind.Music when targetIndex >= 0 => musicTargets[targetIndex].Key,
                _ => null
            };
            var widget = new GridWidget(existing?.Id ?? 0, kind, packageIndex >= 0 ? placeable[packageIndex].Media : existing?.Media, size.Item1, size.Item2, target,
                kind == GridWidgetKind.Clock ? clock : null, kind == GridWidgetKind.AnalogClock ? analog : null,
                kind == GridWidgetKind.PlayTime ? playTime : null, GridWidgetLook.Supports(kind) ? look : null);
            tile.Bind(0, 0, GridTileKind.Widget, widget.Id, WidgetName(kind));
            var media = new Dictionary<long, GridWidgetMedia?>();
            if (imagePreview is not null)
                media[widget.Id] = imagePreview;
            BindWidgetTile(tile, widget, profile, appearance, media);
            if (kind == GridWidgetKind.Image && tile.Picture is null)
            {
                tile.Lines = [T("Imagen o GIF", "Image or GIF"), imagePath is null
                    ? T("Elige un archivo", "Choose a file") : T("Imagen no disponible", "Image unavailable")];
                tile.Ink = GridPalette.Usual.Ink;
            }
            sizeCaption.Text = T($"{size.Item1} × {size.Item2} casillas", $"{size.Item1} × {size.Item2} cells");
            Place();
        }

        void PlayTimeOptions(List<IEnumerable<Control?>> rows)
        {
            var card = Card("GridPlayTimeOptions");
            var styles = Enum.GetValues<PlayTimeStyle>();
            var style = StepperRow(card, "GridPlayTimeStyle", T("Estilo", "Style"), null,
                [.. styles.Select(PlayTimeStyleName)], Array.IndexOf(styles, playTime.Style), index =>
                {
                    playTime = playTime with { Style = styles[index] };
                    Build("GridPlayTimeStyle");
                });
            style.Wraps = true;
            rows.Add([style]);
            rows.Add([StepperRow(card, "GridPlayTimeScope", T("Tiempo jugado", "Time played"), null,
                [T("General", "Library"), T("Específico", "Specific game")], playTime.Specific ? 1 : 0, index =>
                {
                    playTime = playTime with { Specific = index == 1 };
                    status.Text = "";
                    Build("GridPlayTimeScope");
                })]);
            if (playTime.Specific)
            {
                playTimeGames ??= _database.Library.ListAll(profile.Id);
                var game = playTimeGames.FirstOrDefault(game => game.Id == playTime.GameId);
                var choose = new GridChoiceRow("GridPlayTimeChoose", T("Elegir videojuego…", "Choose game…"),
                    game?.Title ?? T("Sin seleccionar", "None selected"), false, GridFont(800), GridFont());
                choose.Pressed += () => ChoosePlayTimeGame(profile, playTime.GameId, choose, id =>
                {
                    playTime = playTime with { GameId = id };
                    status.Text = "";
                    Build("GridPlayTimeChoose");
                });
                card.AddChild(choose);
                rows.Add([choose]);
            }
            rows.Add([StepperRow(card, "GridPlayTimePeriod", T("Periodo", "Period"), null,
                [.. Enum.GetValues<PlayTimePeriod>().Select(PlayTimePeriodName)], (int)playTime.Period,
                index => Update(playTime with { Period = (PlayTimePeriod)index }))]);
            rows.Add([StepperRow(card, "GridPlayTimeFormat", T("Formato", "Format"), null,
                [T("Horas", "Hours"), T("Horas y minutos", "Hours and minutes"), T("Horas, min y seg", "Hours, min and sec")],
                (int)playTime.Format, index =>
                {
                    playTime = playTime with { Format = (PlayTimeFormat)index };
                    Build("GridPlayTimeFormat");
                })]);
            Toggle("Title", T("Mostrar título", "Show title"), playTime.ShowTitle, value => playTime with { ShowTitle = value });
            Toggle("PeriodLabel", T("Mostrar periodo", "Show period"), playTime.ShowPeriod, value => playTime with { ShowPeriod = value });
            // Name, image and logo come from the chosen game, so a library-wide counter hides them.
            if (playTime.Specific)
            {
                Toggle("Name", T("Mostrar nombre del videojuego", "Show game name"), playTime.ShowName, value => playTime with { ShowName = value });
                Toggle("Image", T("Mostrar imagen del videojuego", "Show game image"), playTime.ShowImage, value => playTime with { ShowImage = value });
                Toggle("Logo", T("Usar logotipo", "Use logo"), playTime.UseLogo, value => playTime with { UseLogo = value });
            }

            AddPlayTimeVisualOptions(() => playTime,
                (name, label, values, index, change) => rows.Add([StepperRow(card, name, label, null, values, index, change)]),
                (name, label, value, change) => rows.Add([ColourRow(card, name, label, value, change)]),
                (name, label, value, change) =>
                {
                    card.AddChild(GridOptionHeading(label));
                    var field = new LineEdit { Name = name, Text = value, MaxLength = 44, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                    field.TextChanged += value => change(value);
                    var row = new HBoxContainer();
                    row.AddChild(field);
                    card.AddChild(row);
                    rows.Add([field]);
                },
                (updated, focus) =>
                {
                    playTime = updated;
                    if (focus is null)
                        Preview();
                    else
                        Build(focus);
                });
            AddStyleReset(card, rows, "GridPlayTimeReset", () => playTime = playTime.ResetStyle());

            void Update(GridPlayTime updated)
            {
                playTime = updated;
                Preview();
            }

            void Toggle(string name, string title, bool active, Func<bool, GridPlayTime> update) =>
                rows.Add([StepperRow(card, "GridPlayTime" + name, title, null, [T("No", "Off"), T("Sí", "On")],
                    active ? 1 : 0, index => Update(update(index == 1)))]);
        }

        void AddStyleReset(VBoxContainer card, List<IEnumerable<Control?>> rows, string name, Action reset)
        {
            var button = new Button { Name = name, Text = T("Restablecer estilo", "Reset style") };
            button.Pressed += () =>
            {
                reset();
                Build(name);
            };
            card.AddChild(button);
            rows.Add([button]);
        }

        // The tile keeps the Grid's cell proportions, as large as fits, centred on the stage.
        void Place()
        {
            if (!IsInstanceValid(holder))
                return;
            var area = holder.Size;
            float width = size.Item1 + (size.Item1 - 1) * 0.12f;
            float height = size.Item2 + (size.Item2 - 1) * 0.12f;
            float cellSide = Mathf.Clamp(Mathf.Min((area.X - 24) / Math.Max(3, width), (area.Y - 24) / Math.Max(2, height)), 0, 200);
            float gap = cellSide * 0.12f;
            var tileSize = new Vector2(size.Item1 * cellSide + (size.Item1 - 1) * gap, size.Item2 * cellSide + (size.Item2 - 1) * gap);
            var goal = (area - tileSize) / 2;
            tile.Size = tileSize;
            tile.PivotOffset = tileSize / 2;
            tile.Position = goal;
            tile.Refresh();
        }

        string MusicGroupName(int group) => group switch
        {
            1 => T("Canción", "Song"),
            2 => T("Lista de reproducción", "Playlist"),
            _ => T("Álbum", "Album")
        };

        // Albums, songs or playlists, as the type above says, with a search: a library can hold thousands of songs.
        void ChooseMusic(Control opener)
        {
            const int shown = 200;
            var picker = CreateGridWindow("GridWidgetMusicPicker", MusicGroupName(musicGroup), opener);
            picker.Apply.Hide();
            var header = new HBoxContainer();
            header.AddThemeConstantOverride("separation", 10);
            picker.Body.AddChild(header);
            var search = new LineEdit
            {
                Name = "GridWidgetMusicSearch", PlaceholderText = T("Buscar por nombre", "Search by name"),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, ClearButtonEnabled = true
            };
            header.AddChild(search);
            var results = new VBoxContainer();
            results.AddThemeConstantOverride("separation", 6);
            picker.Body.AddChild(results);
            search.TextChanged += _ => Fill();
            OpenPreferencesDialog(picker.Dialog, new Vector2I(640, 620), Fill() ?? search);

            Control? Fill()
            {
                foreach (var control in results.GetChildren())
                {
                    results.RemoveChild(control);
                    control.QueueFree();
                }
                var rows = new List<IEnumerable<Control?>> { new Control[] { search } };
                string query = search.Text.Trim();
                var matches = musicTargets.Select((target, index) => (target, index))
                    .Where(item => item.target.Group == musicGroup && (query.Length == 0 || Matches(item.target.Title) || Matches(item.target.Detail))).ToList();
                Control? focus = null;
                foreach (var (target, index) in matches.Take(shown))
                {
                    var choice = new GridChoiceRow($"GridWidgetMusic{index}", target.Title, target.Detail, index == targetIndex, GridFont(800), GridFont());
                    choice.Pressed += () =>
                    {
                        targetIndex = index;
                        status.Text = "";
                        picker.Dialog.Hide();
                        Build("GridWidgetMusicChoose");
                    };
                    results.AddChild(choice);
                    rows.Add([choice]);
                    if (index == targetIndex || focus is null)
                        focus = choice;
                }
                if (matches.Count == 0)
                    results.AddChild(GridOptionHeading(T("Sin resultados", "No results")));
                else if (matches.Count > shown)
                    results.AddChild(GridOptionHeading(T($"Se muestran {shown} de {matches.Count}. Escribe para afinar la búsqueda.",
                        $"Showing {shown} of {matches.Count}. Type to narrow the search.")));
                SetFocusRows(picker.Cancel, [.. rows, [picker.Cancel]]);
                return focus;

                bool Matches(string text) => PlayCulture().CompareInfo.IndexOf(text, query,
                    System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
            }
        }

        VBoxContainer Card(string name)
        {
            var card = GridKit.CardBox(name);
            var inside = new VBoxContainer { Name = "Inside" };
            inside.AddThemeConstantOverride("separation", 10);
            card.AddChild(inside);
            settings.AddChild(card);
            return inside;
        }

        GridStepper StepperRow(VBoxContainer card, string name, string title, string? description, string[] values, int index, Action<int> changed)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(GridOptionHeading(title, description));
            var stepper = new GridStepper(name, values, index) { AccessibilityName = title, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                CustomMinimumSize = new Vector2(Mathf.Clamp(viewport.X * 0.18f, 120, 220), 0) };
            stepper.Changed += changed;
            row.AddChild(stepper);
            card.AddChild(row);
            return stepper;
        }

        static string Glyph(GridWidgetKind value) => value switch
        {
            GridWidgetKind.Clock or GridWidgetKind.AnalogClock => "clock",
            GridWidgetKind.PlayTime => "hourglass",
            GridWidgetKind.LastGame => "play",
            GridWidgetKind.RandomGame => "shuffle",
            GridWidgetKind.App => "apps",
            GridWidgetKind.Music => "music",
            _ => "image"
        };

        static (Color, Color) KindColours(GridWidgetKind value) => value switch
        {
            GridWidgetKind.Clock => (new Color("3a8fe8"), new Color("3a6fe0")),
            GridWidgetKind.AnalogClock => (new Color("48658e"), new Color("304567")),
            GridWidgetKind.PlayTime => (new Color("e9803f"), new Color("e0613a")),
            GridWidgetKind.LastGame => (new Color("6c5ce0"), new Color("4c3cc0")),
            GridWidgetKind.RandomGame => (RandomGameFill, RandomGameFill2),
            GridWidgetKind.App => (new Color("4b5876"), new Color("27304a")),
            GridWidgetKind.Music => (new Color("d9507f"), new Color("9d3fd0")),
            _ => (GridKit.Accent, GridKit.Accent)
        };
    }
}
