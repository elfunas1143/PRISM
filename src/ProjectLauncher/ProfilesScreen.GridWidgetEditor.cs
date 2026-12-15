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
        var musicTargets = _database.Music.Albums().Select(album => ($"album:{album.Id}", T("Álbum: ", "Album: ") + album.Title))
            .Concat(_database.Music.Playlists(profile.Id).Select(list => ($"playlist:{list.Id}", T("Lista: ", "Playlist: ") + list.Name))).ToList();

        var kind = existing?.Kind ?? GridWidgetKind.Clock;
        var size = existing is null ? (1, 1) : (existing.Width, existing.Height);
        int targetIndex = 0;
        if (existing?.Target is { } currentTarget)
            targetIndex = existing.Kind == GridWidgetKind.App
                ? Math.Max(0, apps.ToList().FindIndex(app => $"app:{app.Id}" == currentTarget))
                : Math.Max(0, musicTargets.FindIndex(target => target.Item1 == currentTarget));
        string? imagePath = null;
        int packageIndex = -1;

        var columns = new HBoxContainer { Name = "GridWidgetColumns", SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 22);
        body.AddChild(columns);
        var settings = new VBoxContainer { Name = "GridWidgetSettings", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.1f };
        settings.AddThemeConstantOverride("separation", 12);
        columns.AddChild(settings);

        // The preview: the Grid's own background with the widget drawn by the same code as on the Grid.
        var stage = new PanelContainer { Name = "GridWidgetStage", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(420, 380) };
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
        var stageInside = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        stageInside.AddThemeConstantOverride("separation", 10);
        stage.AddChild(stageInside);
        var previewLabel = new Label
        {
            Text = T("Vista previa", "Preview"), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        previewLabel.AddThemeFontOverride("font", GridFont(800));
        bool darkStage = new Color("#" + appearance.Color).Lerp(new Color("#" + appearance.Color2), 0.5f).Luminance < 0.5f;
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
                    GridWidgetKind.Music when musicTargets.Count > 0 => musicTargets[targetIndex].Item1,
                    _ => null
                };
                if (kind is GridWidgetKind.App or GridWidgetKind.Music && destination is null)
                {
                    status.Text = kind == GridWidgetKind.App ? T("Añade antes una aplicación desde el menú universal → Aplicaciones.", "Add an application first from the universal menu → Applications.")
                        : T("Añade antes música desde el menú universal → Música.", "Add music first from the universal menu → Music.");
                    return;
                }
                string? media = fromPackage ? placeable[packageIndex].Media : kind == GridWidgetKind.Image ? imagePath : null;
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
                    : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
            }
        };

        _gridWidgetEditorFile = path =>
        {
            if (!IsInstanceValid(settings))
                return;
            imagePath = path;
            status.Text = "";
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
                    targetIndex = 0;
                    imagePath = null;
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
                string[] targets = kind == GridWidgetKind.App ? apps.Select(app => app.Name).ToArray() : musicTargets.Select(target => target.Item2).ToArray();
                var targetCard = Card("GridWidgetTargetCard");
                if (targets.Length == 0)
                    targetCard.AddChild(GridOptionHeading(kind == GridWidgetKind.App ? T("Sin aplicaciones", "No applications") : T("Sin música", "No music"),
                        kind == GridWidgetKind.App ? T("Añade antes una aplicación desde el menú universal → Aplicaciones.", "Add an application first from the universal menu → Applications.")
                            : T("Añade antes música desde el menú universal → Música.", "Add music first from the universal menu → Music.")));
                else
                    rows.Add([StepperRow(targetCard, "GridWidgetTarget", kind == GridWidgetKind.App ? T("Aplicación", "Application") : T("Música", "Music"), null,
                        targets, Math.Min(targetIndex, targets.Length - 1), index =>
                        {
                            targetIndex = index;
                            Preview();
                        })]);
            }
            if (kind == GridWidgetKind.Image && packageIndex < 0)
            {
                var imageCard = Card("GridWidgetImageCard");
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 16);
                row.AddChild(GridOptionHeading(T("Imagen o GIF", "Image or GIF"),
                    imagePath is { } chosenPath ? System.IO.Path.GetFileName(chosenPath)
                        : existing is not null ? T("Se conserva la actual si no eliges otra.", "The current one is kept unless you choose another.")
                        : T("PNG, JPEG, WebP, BMP o GIF de hasta 20 MB.", "PNG, JPEG, WebP, BMP or GIF up to 20 MB.")));
                var browse = new Button { Name = "GridWidgetBrowse", Text = T("Explorar…", "Browse…"), SizeFlagsVertical = SizeFlags.ShrinkCenter };
                browse.Pressed += () => ShowFileBrowser("GridWidgetImageBrowser", T("Elegir una imagen o un GIF", "Choose an image or a GIF"), browse,
                    FileBrowserMode.OpenFile, [".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif"], null, null, path => _gridWidgetEditorFile?.Invoke(path));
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
                GridWidgetKind.Music when musicTargets.Count > 0 => musicTargets[Math.Min(targetIndex, musicTargets.Count - 1)].Item1,
                _ => null
            };
            var widget = new GridWidget(existing?.Id ?? 0, kind, packageIndex >= 0 ? placeable[packageIndex].Media : existing?.Media, size.Item1, size.Item2, target);
            tile.Bind(0, 0, GridTileKind.Widget, widget.Id, WidgetName(kind));
            var media = new Dictionary<long, (Texture2D[] Frames, float[] Delays)?>();
            if (kind == GridWidgetKind.Image && imagePath is not null)
                media[widget.Id] = LoadMediaFile(imagePath, profile.Settings.Display.ReduceMotion);
            BindWidgetTile(tile, widget, profile, media);
            if (kind == GridWidgetKind.Image && imagePath is null && widget.Media is null)
            {
                tile.Lines = [T("Imagen o GIF", "Image or GIF"), T("Elige un archivo", "Choose a file")];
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
            float cellSide = Mathf.Min((area.X - 40) / Math.Max(3, size.Item1), (area.Y - 20) / Math.Max(2, size.Item2));
            cellSide = Mathf.Clamp(cellSide, 60, 200);
            float gap = cellSide * 0.12f;
            var tileSize = new Vector2(size.Item1 * cellSide + (size.Item1 - 1) * gap, size.Item2 * cellSide + (size.Item2 - 1) * gap);
            var goal = (area - tileSize) / 2;
            tile.Size = tileSize;
            tile.PivotOffset = tileSize / 2;
            if (_display.ReduceMotion || tile.Position == Vector2.Zero)
                tile.Position = goal;
            else
                tile.CreateTween().TweenProperty(tile, "position", goal, 0.18).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tile.Refresh();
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
            var stepper = new GridStepper(name, values, index) { AccessibilityName = title, SizeFlagsVertical = SizeFlags.ShrinkCenter };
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
