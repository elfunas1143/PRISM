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
        var kinds = Enum.GetValues<GridWidgetKind>().ToList();
        var apps = _database.Apps.List();
        var musicTargets = _database.Music.Albums().Select(album => (Key: $"album:{album.Id}", Title: album.Title, Detail: album.Artist, Album: true))
            .Concat(_database.Music.Playlists(profile.Id).Select(list => (Key: $"playlist:{list.Id}", Title: list.Name,
                Detail: T($"{list.TrackCount} pistas", $"{list.TrackCount} tracks"), Album: false))).ToList();

        var kind = existing?.Kind ?? GridWidgetKind.Clock;
        var size = existing is null ? (1, 1) : (existing.Width, existing.Height);
        int targetIndex = kind == GridWidgetKind.Music ? -1 : 0;
        if (existing?.Target is { } currentTarget)
            targetIndex = existing.Kind == GridWidgetKind.App
                ? Math.Max(0, apps.ToList().FindIndex(app => $"app:{app.Id}" == currentTarget))
                : musicTargets.FindIndex(target => target.Key == currentTarget);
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
                        : musicTargets.Count > 0 ? T("Elige un álbum o una lista.", "Choose an album or playlist.")
                        : T("Añade antes música desde el menú universal → Música.", "Add music first from the universal menu → Music.");
                    return;
                }
                if (imagePath is not null && imagePreview is null)
                    return;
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
                    id = _database.GridLayouts.CreateWidget(profile.Id, kind, media, arrangement, cell, destination);
                }
                else
                {
                    id = existing.Id;
                    _database.GridLayouts.UpdateWidget(profile.Id, id, destination, media);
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
        Build(null);
        OpenPreferencesDialog(dialog, new Vector2I(1180, 760), FirstButton() ?? apply);

        Control? FirstButton() => settings.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>().FirstOrDefault(button => button.IsVisibleInTree());

        void Build(string? focusName)
        {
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
                    var (first, _) = KindColours(option.Kind);
                    foreach (string state in new[] { "normal", "hover", "pressed" })
                        button.AddThemeStyleboxOverride(state, GridKit.Box(chosen ? first : state == "hover" ? new Color(1, 1, 1, 1) : new Color(1, 1, 1, 0.75f),
                            18, chosen ? 0 : 1, GridKit.Line, 10, chosen ? 5 : 0));
                    button.AddThemeColorOverride("font_color", chosen ? Colors.White : GridKit.Ink);
                    button.AddThemeColorOverride("font_hover_color", chosen ? Colors.White : GridKit.Ink);
                    button.AddThemeColorOverride("font_focus_color", chosen ? Colors.White : GridKit.Ink);
                    button.AddThemeColorOverride("icon_normal_color", chosen ? Colors.White : first);
                    button.AddThemeColorOverride("icon_focus_color", chosen ? Colors.White : first);
                    button.AddThemeColorOverride("icon_hover_color", chosen ? Colors.White : first);
                }
                var picked = option;
                button.Pressed += () =>
                {
                    if (picked.Kind == kind && picked.Package == packageIndex)
                        return;
                    kind = picked.Kind;
                    packageIndex = picked.Package;
                    targetIndex = kind == GridWidgetKind.Music ? -1 : 0;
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

            // What it shows: an application, an album or playlist, or an image of the user's.
            if (kind is GridWidgetKind.App or GridWidgetKind.Music)
            {
                var targetCard = Card("GridWidgetTargetCard");
                if (kind == GridWidgetKind.App ? apps.Count == 0 : musicTargets.Count == 0)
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
                    var row = new HBoxContainer();
                    targetCard.AddChild(row);
                    row.AddChild(GridOptionHeading(T("Música", "Music"), targetIndex >= 0 ? musicTargets[targetIndex].Title : null));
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
            SetFocusRows(apply, [.. rows]);
            Preview();
            if (focusName is not null)
                Callable.From(() =>
                {
                    if (IsInstanceValid(settings) && settings.FindChild(focusName, true, false) is Control again && again.IsVisibleInTree())
                        again.GrabFocus();
                }).CallDeferred();
        }

        void Preview()
        {
            string? target = kind switch
            {
                GridWidgetKind.App when apps.Count > 0 => $"app:{apps[Math.Min(targetIndex, apps.Count - 1)].Id}",
                GridWidgetKind.Music when targetIndex >= 0 => musicTargets[targetIndex].Key,
                _ => null
            };
            var widget = new GridWidget(existing?.Id ?? 0, kind, packageIndex >= 0 ? placeable[packageIndex].Media : existing?.Media, size.Item1, size.Item2, target);
            tile.Bind(0, 0, GridTileKind.Widget, widget.Id, WidgetName(kind));
            var media = new Dictionary<long, GridWidgetMedia?>();
            if (imagePreview is not null)
                media[widget.Id] = imagePreview;
            BindWidgetTile(tile, widget, profile, appearance, media);
            if (kind == GridWidgetKind.Image && tile.Picture is null)
            {
                tile.Lines = [T("Imagen o GIF", "Image or GIF"), imagePath is null
                    ? T("Elige un archivo", "Choose a file") : T("Imagen no disponible", "Image unavailable")];
                tile.Ink = GridKit.Ink;
            }
            sizeCaption.Text = T($"{size.Item1} × {size.Item2} casillas", $"{size.Item1} × {size.Item2} cells");
            Place();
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

        void ChooseMusic(Control opener)
        {
            var picker = CreateGridWindow("GridWidgetMusicPicker", T("Elegir música", "Choose music"), opener);
            picker.Apply.Hide();
            var choices = new List<Control>();
            foreach (var group in musicTargets.Select((target, index) => (target, index)).GroupBy(item => item.target.Album))
            {
                picker.Body.AddChild(GridOptionHeading(group.Key ? T("Álbumes", "Albums") : T("Listas", "Playlists")));
                foreach (var (target, index) in group)
                {
                    var choice = new GridChoiceRow($"GridWidgetMusic{index}", target.Title, target.Detail, index == targetIndex, GridFont(800), GridFont());
                    choice.Pressed += () =>
                    {
                        targetIndex = index;
                        status.Text = "";
                        picker.Dialog.Hide();
                        Build("GridWidgetMusicChoose");
                    };
                    picker.Body.AddChild(choice);
                    choices.Add(choice);
                }
            }
            SetFocusRows(picker.Cancel, [.. choices.Select(choice => (IEnumerable<Control?>)[choice]), [picker.Cancel]]);
            OpenPreferencesDialog(picker.Dialog, new Vector2I(640, 620), choices.ElementAtOrDefault(targetIndex) ?? choices[0]);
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
            GridWidgetKind.Clock => "clock",
            GridWidgetKind.PlayTime => "hourglass",
            GridWidgetKind.LastGame => "play",
            GridWidgetKind.App => "apps",
            GridWidgetKind.Music => "music",
            _ => "image"
        };

        static (Color, Color) KindColours(GridWidgetKind value) => value switch
        {
            GridWidgetKind.Clock => (new Color("3a8fe8"), new Color("3a6fe0")),
            GridWidgetKind.PlayTime => (new Color("e9803f"), new Color("e0613a")),
            GridWidgetKind.LastGame => (new Color("6c5ce0"), new Color("4c3cc0")),
            GridWidgetKind.App => (new Color("4b5876"), new Color("27304a")),
            GridWidgetKind.Music => (new Color("d9507f"), new Color("9d3fd0")),
            _ => (GridKit.Accent, GridKit.Accent)
        };
    }
}
