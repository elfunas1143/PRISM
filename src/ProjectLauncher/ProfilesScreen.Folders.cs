using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int FolderManual = 0;
    private const int FolderAutomatic = 1;

    private static ImageTexture CreateFolderIcon()
    {
        using var image = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        image.FillRect(new Rect2I(6, 12, 22, 8), new Color(0.80f, 0.58f, 0.20f));
        image.FillRect(new Rect2I(6, 18, 52, 36), new Color(0.93f, 0.71f, 0.29f));
        image.FillRect(new Rect2I(6, 24, 52, 2), new Color(0.80f, 0.58f, 0.20f));
        return ImageTexture.CreateFromImage(image);
    }

    private string FolderCaption(LauncherProfile profile, GridFolder folder)
    {
        int count = DesignFolderGames(profile.Id, folder).Count;
        return folder.Automatic
            ? T($"Carpeta automática · {count} juegos · {CollectionSummary(folder.Filter!)}", $"Automatic folder · {count} games · {CollectionSummary(folder.Filter!)}")
            : T($"Carpeta · {count} juegos", $"Folder · {count} games");
    }

    /// <summary>Creates or edits a folder. A new folder takes <paramref name="slot"/> when that cell is free.</summary>
    private void ShowGridFolderEditor(LauncherProfile profile, GridFolder? existing, Control? opener,
        IReadOnlyList<GridItem?>? arrangement, int? slot, Action<long> saved)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridFolderEditor",
            existing is null ? T("Nueva carpeta", "New folder") : T("Editar carpeta", "Edit folder"), opener);
        apply.Text = T("Guardar", "Save");
        body.AddChild(new Label { Text = T("Nombre", "Name") });
        var name = new LineEdit { Name = "GridFolderName", Text = existing?.Name ?? "", MaxLength = GridLayouts.FolderNameLimit,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var nameRow = new HBoxContainer();
        nameRow.AddChild(name);
        var keyboard = TextEntry.KeyboardButton(name, () => _language == LauncherLanguage.Spanish);
        nameRow.AddChild(keyboard);
        body.AddChild(nameRow);
        var kind = new OptionButton { Name = "GridFolderKind", AccessibilityName = T("Tipo", "Type") };
        kind.AddItem(T("Manual: contiene los juegos que metas en ella", "Manual: holds the games you put in it"), FolderManual);
        kind.AddItem(T("Automática: muestra los juegos de un filtro", "Automatic: shows the games of a filter"), FolderAutomatic);
        kind.Select(existing?.Automatic == true ? 1 : 0);
        body.AddChild(kind);
        var open = new OptionButton { Name = "GridFolderOpen", AccessibilityName = T("Al abrirla", "When opened") };
        open.AddItem(T("Abrir expandida dentro de la cuadrícula", "Open expanded inside the grid"), (int)GridFolderOpen.Inline);
        open.AddItem(T("Abrir en ventana", "Open in a window"), (int)GridFolderOpen.Window);
        open.AddItem(T("Abrir a pantalla completa", "Open full screen"), (int)GridFolderOpen.FullScreen);
        var defaultOpen = _database.Collections.GetGridPreferences(profile.Id).Appearance.FolderOpen;
        open.Select(open.GetItemIndex((int)(existing?.Open ?? defaultOpen)));
        body.AddChild(open);
        var look = new OptionButton { Name = "GridFolderLook", AccessibilityName = T("Aspecto", "Look") };
        look.AddItem(T("Aspecto: miniaturas de sus juegos", "Look: thumbnails of its games"), (int)GridFolderLook.Thumbnails);
        look.AddItem(T("Aspecto: imagen propia", "Look: own image"), (int)GridFolderLook.Image);
        look.AddItem(T("Aspecto: carpeta de consola", "Look: console folder"), (int)GridFolderLook.Platform);
        look.Select(look.GetItemIndex((int)(existing?.Look ?? GridFolderLook.Thumbnails)));
        body.AddChild(look);
        var lookImage = new LineEdit
        {
            Name = "GridFolderImage", SizeFlagsHorizontal = SizeFlags.ExpandFill, AccessibilityName = T("Imagen de la carpeta", "Folder image"),
            PlaceholderText = existing?.Image is null ? T("Ruta de la imagen", "Image path") : T("Imagen actual (elige otra para cambiarla)", "Current image (choose another to change it)")
        };
        body.AddChild(lookImage);
        var lookBrowse = new Button { Name = "GridFolderBrowse", Text = T("Explorar…", "Browse…") };
        lookBrowse.Pressed += () => SelectPath(lookImage, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
        body.AddChild(lookBrowse);
        var platforms = _database.Library.ListAll(profile.Id).Select(game => game.Platform).Where(value => value.Length > 0).Distinct().Order().ToList();
        var lookPlatform = new OptionButton { Name = "GridFolderPlatform", AccessibilityName = T("Consola", "Console") };
        foreach (var platform in platforms.DefaultIfEmpty("Windows"))
            lookPlatform.AddItem(platform);
        int platformIndex = existing?.Platform is { } chosenPlatform ? platforms.IndexOf(chosenPlatform) : -1;
        lookPlatform.Select(Math.Max(0, platformIndex));
        body.AddChild(lookPlatform);
        var filterBox = new VBoxContainer { Name = "GridFolderFilter" };
        body.AddChild(filterBox);
        var editor = AddFilterEditor(filterBox, existing?.Filter ?? GameFilter.All, "Folder");
        var status = new Label { Name = "GridFolderStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        if (existing is { Automatic: false })
            body.AddChild(new Label
            {
                Text = T("Si la conviertes en automática, sus juegos volverán a la cuadrícula.", "If you make it automatic, its games return to the grid."),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        kind.ItemSelected += _ => Refresh();
        look.ItemSelected += _ => Refresh();
        apply.Pressed += () =>
        {
            GameFilter? filter = kind.GetSelectedId() == FolderAutomatic ? editor.Read() : null;
            try
            {
                long id = existing?.Id ?? 0;
                var openMode = (GridFolderOpen)open.GetSelectedId();
                if (existing is null)
                    id = _database.GridLayouts.CreateFolder(profile.Id, name.Text, filter, openMode, arrangement, slot);
                else
                    _database.GridLayouts.UpdateFolder(profile.Id, existing.Id, name.Text, filter, openMode);
                var chosenLook = (GridFolderLook)look.GetSelectedId();
                string? image = chosenLook == GridFolderLook.Image ? lookImage.Text.Trim().Length > 0 ? lookImage.Text.Trim() : existing?.Image : null;
                if (chosenLook == GridFolderLook.Image && image is null)
                    chosenLook = GridFolderLook.Thumbnails;
                _database.GridLayouts.SetFolderLook(profile.Id, id, chosenLook, image,
                    chosenLook == GridFolderLook.Platform ? lookPlatform.GetItemText(lookPlatform.Selected) : null);
                dialog.Hide();
                saved(id);
            }
            catch (InvalidGridFolderException)
            {
                status.Text = T("Escribe un nombre para la carpeta.", "Enter a name for the folder.");
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                status.Text = T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
            }
        };
        Refresh();
        OpenPreferencesDialog(dialog, new Vector2I(580, 680), name);

        void Refresh()
        {
            filterBox.Visible = kind.GetSelectedId() == FolderAutomatic;
            lookImage.Visible = lookBrowse.Visible = look.GetSelectedId() == (int)GridFolderLook.Image;
            lookPlatform.Visible = look.GetSelectedId() == (int)GridFolderLook.Platform;
            var lookFields = new List<BaseButton> { look };
            if (lookBrowse.Visible)
                lookFields.Add(lookBrowse);
            if (lookPlatform.Visible)
                lookFields.Add(lookPlatform);
            BaseButton[] fields = filterBox.Visible ? [keyboard, kind, open, .. lookFields, .. editor.Fields] : [keyboard, kind, open, .. lookFields];
            SetPreferencesFocus(apply, cancel, fields);
            name.FocusNeighborBottom = name.FocusNext = name.GetPathTo(kind);
            name.FocusNeighborRight = name.GetPathTo(keyboard);
            kind.FocusNeighborTop = kind.FocusPrevious = kind.GetPathTo(name);
        }
    }

    private void OpenGridFolder(LauncherProfile profile, GridFolder folder, Control? opener)
    {
        if (folder.FullScreen)
        {
            ShowGrid(profile, -1, 0, folder: folder.Id);
            return;
        }
        var preferences = _database.Collections.GetGridPreferences(profile.Id);
        var games = DesignFolderGames(profile.Id, folder);
        var (dialog, body, close, cancel) = CreatePreferencesDialog("GridFolderView", folder.Name, opener);
        close.Text = T("Cerrar", "Close");
        cancel.Hide();
        close.Pressed += dialog.Hide;
        var caption = new Label { Text = FolderCaption(profile, folder), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(caption);
        // The folder keeps the Grid's look inside the window: its background colours and rounded icons.
        var appearance = preferences.Appearance;
        var viewport = GetViewportRect().Size;
        var frame = new PanelContainer { Name = "GridFolderFrame", Visible = games.Count > 0 };
        var frameBox = new StyleBoxFlat { BgColor = new Color(appearance.Color), AntiAliasing = true };
        if (appearance.Background is GridBackgroundKind.Gradient or GridBackgroundKind.Solid && !profile.Settings.Display.HighContrast)
            frameBox.BgColor = new Color(appearance.Color).Lerp(new Color(appearance.Color2), 0.4f);
        else
            frameBox.BgColor = new Color("eef2f8");
        frameBox.SetCornerRadiusAll(22);
        frame.AddThemeStyleboxOverride("panel", frameBox);
        var surface = new GridSurface
        {
            Name = "GridFolderTiles", AccessibilityName = folder.Name, CustomMinimumSize = new Vector2(Mathf.Min(viewport.X * 0.6f - 120, 1100), Mathf.Clamp(viewport.Y * 0.45f, 240, 620)),
            IconScale = Mathf.Clamp(viewport.Y / 1080f, 0.55f, 2.4f) * 0.8f, TileFont = GridFont(), ReduceMotion = profile.Settings.Display.ReduceMotion,
            Indicators = appearance.Indicators, Sounds = appearance.Sounds && _controls.Sounds ? GridServices().Sounds : null
        };
        var styleKey="tile.f"+folder.Id+".";
        if(_design.ContainsKey(styleKey+"columns"))surface.ColumnsOverride=_design.Number(styleKey+"columns",2,1,4);
        if(_design.On(styleKey+"animation"))surface.ReduceMotion=true;
        frame.AddChild(surface);
        body.AddChild(frame);
        if (games.Count == 0)
            body.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = folder.Automatic ? T("Ningún juego coincide con el filtro de la carpeta.", "No game matches the folder filter.")
                    : T("La carpeta está vacía. En la cuadrícula, usa Opciones → Mover a carpeta, o en Editar diseño suelta un juego sobre ella.",
                        "The folder is empty. In the grid, use Options → Move to folder, or drop a game on it in Edit layout.")
            });
        var status = AddLaunchStatus(body);
        Button? takeOut = null;
        if (!folder.Automatic && games.Count > 0)
        {
            takeOut = new Button { Name = "GridFolderTakeOut", Text = T("Sacar de la carpeta", "Take out of the folder") };
            body.AddChild(takeOut);
        }
        var byId = games.ToDictionary(game => game.Id);
        var icons = _database.GridLayouts.GameIcons(profile.Id);
        surface.Binder = (tile, cell) =>
        {
            if (byId.TryGetValue(cell.Id, out var game))
                BindGameTile(tile, game, profile, appearance, icons);
        };
        surface.Configure(games.Select(game => (GridSurface.Tile?)new GridSurface.Tile(game.Id, game.Title)).ToArray(),
            GridNavigation.Vertical, preferences.TileSize, editing: false);
        int lastSlot = 0;
        surface.Focused += slot => lastSlot = slot;
        surface.Activated += slot =>
        {
            if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game))
                PlayGame(profile, game, GetViewport().GuiGetFocusOwner() ?? surface, status, () => { });
        };
        surface.EdgeReached += side =>
        {
            if (side == GridSurface.Side.Down)
                (takeOut ?? close).GrabFocus();
        };
        if (takeOut is not null)
        {
            takeOut.Pressed += () =>
            {
                if (surface.GameAt(lastSlot) is not { } id)
                    return;
                TakeOutOfDesignFolder(folder.Id,id);
                dialog.Hide();
                OpenGridFolder(profile, folder, opener);
            };
            takeOut.FocusNeighborBottom = takeOut.FocusNext = takeOut.GetPathTo(close);
            close.FocusNeighborTop = close.FocusPrevious = close.GetPathTo(takeOut);
            takeOut.GuiInput += input =>
            {
                if (!input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true) || games.Count == 0)
                    return;
                takeOut.AcceptEvent();
                surface.FocusSlot(lastSlot);
            };
        }
        close.GuiInput += input =>
        {
            if (takeOut is not null || !input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true) || games.Count == 0)
                return;
            close.AcceptEvent();
            surface.FocusSlot(lastSlot);
        };
        // The window is as wide as the folder's grid, so its icons are never cut at the right edge.
        var tiles = surface.CustomMinimumSize;
        OpenPreferencesDialog(dialog, new Vector2I(Math.Max(760, (int)tiles.X + 120), Math.Max(560, (int)tiles.Y + 260)),
            games.Count > 0 ? surface.TileFor(0)! : close);
    }

    private void ShowMoveToFolder(LauncherProfile profile, GameEntry game, IReadOnlyList<GridFolder> folders, Control? opener, Action moved)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridMoveToFolder", T("Mover a carpeta", "Move to folder"), opener);
        apply.Text = T("Mover", "Move");
        body.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var choice = new OptionButton { Name = "GridMoveFolder", AccessibilityName = T("Carpeta", "Folder") };
        foreach (var folder in folders)
            choice.AddItem(folder.Name);
        choice.Select(0);
        body.AddChild(choice);
        apply.Pressed += () =>
        {
            _database.GridLayouts.AddToFolder(profile.Id, folders[choice.Selected].Id, game.Id);
            dialog.Hide();
            moved();
        };
        SetPreferencesFocus(apply, cancel, choice);
        OpenPreferencesDialog(dialog, new Vector2I(460, 260), choice);
    }
}
