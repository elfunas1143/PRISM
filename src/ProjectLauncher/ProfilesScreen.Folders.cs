using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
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
        int count = _database.GridLayouts.FolderGames(profile.Id, folder).Count;
        return folder.Automatic
            ? T($"Carpeta automática · {count} juegos · {CollectionSummary(folder.Filter!)}", $"Automatic folder · {count} games · {CollectionSummary(folder.Filter!)}")
            : T($"Carpeta · {count} juegos", $"Folder · {count} games");
    }

    /// <summary>
    /// Creates or edits a folder (2026-12-15: every folder is manual and opens as the Grid says): its name and whether it
    /// shows thumbnails of its games or an image of its own. A new folder takes <paramref name="slot"/> when that cell is free.
    /// </summary>
    private void ShowGridFolderEditor(LauncherProfile profile, GridFolder? existing, Control? opener,
        IReadOnlyList<GridItem?>? arrangement, int? slot, Action<long> saved)
    {
        var window = CreateGridWindow("GridFolderEditor", existing is null ? T("Nueva carpeta", "New folder") : T("Editar carpeta", "Edit folder"), opener);
        var (dialog, body, apply, cancel) = (window.Dialog, window.Body, window.Apply, window.Cancel);
        apply.Text = T("Guardar", "Save");
        body.AddThemeConstantOverride("separation", 12);
        body.AddChild(GridOptionHeading(T("Nombre", "Name")));
        var name = new LineEdit { Name = "GridFolderName", Text = existing?.Name ?? "", MaxLength = GridLayouts.FolderNameLimit,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = T("Por ejemplo: Favoritos", "For example: Favourites") };
        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", 8);
        nameRow.AddChild(name);
        var keyboard = TextEntry.KeyboardButton(name, () => _language == LauncherLanguage.Spanish);
        nameRow.AddChild(keyboard);
        body.AddChild(nameRow);
        // The console look of earlier folders is shown as thumbnails.
        bool ownImage = existing?.Look == GridFolderLook.Image;
        var lookRow = new HBoxContainer();
        lookRow.AddThemeConstantOverride("separation", 16);
        lookRow.AddChild(GridOptionHeading(T("Aspecto", "Look"), T("Miniaturas de sus juegos o una imagen tuya.", "Thumbnails of its games or an image of yours.")));
        var look = new GridStepper("GridFolderLook", [T("Miniaturas", "Thumbnails"), T("Imagen propia", "Own image")], ownImage ? 1 : 0)
        {
            AccessibilityName = T("Aspecto", "Look"), SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        lookRow.AddChild(look);
        body.AddChild(lookRow);
        var lookImage = new LineEdit
        {
            Name = "GridFolderImage", SizeFlagsHorizontal = SizeFlags.ExpandFill, AccessibilityName = T("Imagen de la carpeta", "Folder image"),
            PlaceholderText = existing?.Image is null ? T("Ruta de la imagen", "Image path") : T("Imagen actual (elige otra para cambiarla)", "Current image (choose another to change it)")
        };
        var imageRow = new HBoxContainer();
        imageRow.AddThemeConstantOverride("separation", 8);
        imageRow.AddChild(lookImage);
        var lookBrowse = new Button { Name = "GridFolderBrowse", Text = T("Explorar…", "Browse…") };
        lookBrowse.Pressed += () => SelectPath(lookImage, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
        imageRow.AddChild(lookBrowse);
        body.AddChild(imageRow);
        var status = new Label { Name = "GridFolderStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        look.Changed += _ => Refresh();
        apply.Pressed += () =>
        {
            try
            {
                long id = existing?.Id ?? 0;
                var openMode = _database.Collections.GetGridPreferences(profile.Id).Appearance.FolderOpen;
                if (existing is null)
                    id = _database.GridLayouts.CreateFolder(profile.Id, name.Text, null, openMode, arrangement, slot);
                else
                    _database.GridLayouts.UpdateFolder(profile.Id, existing.Id, name.Text, null, openMode);
                var chosenLook = look.Index == 1 ? GridFolderLook.Image : GridFolderLook.Thumbnails;
                string? image = chosenLook == GridFolderLook.Image ? lookImage.Text.Trim().Length > 0 ? lookImage.Text.Trim() : existing?.Image : null;
                if (chosenLook == GridFolderLook.Image && image is null)
                    chosenLook = GridFolderLook.Thumbnails;
                _database.GridLayouts.SetFolderLook(profile.Id, id, chosenLook, image);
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
        OpenPreferencesDialog(dialog, new Vector2I(580, 520), name);

        void Refresh()
        {
            imageRow.Visible = look.Index == 1;
            SetFocusRows(apply, [name, keyboard], [look], imageRow.Visible ? [lookImage, lookBrowse] : [], [cancel, apply]);
        }
    }

    /// <summary>Opens a folder in a window or full screen, as the Grid opens every folder (2026-12-15).</summary>
    private void OpenGridFolder(LauncherProfile profile, GridFolder folder, Control? opener)
    {
        var preferences = _database.Collections.GetGridPreferences(profile.Id);
        if (preferences.Appearance.FolderOpen == GridFolderOpen.FullScreen)
        {
            ShowGrid(profile, -1, 0, folder: folder.Id);
            return;
        }
        var games = _database.GridLayouts.FolderGames(profile.Id, folder);
        var folderWindow = CreateGridWindow("GridFolderView", folder.Name, opener);
        var (dialog, body, close, cancel) = (folderWindow.Dialog, folderWindow.Body, folderWindow.Apply, folderWindow.Cancel);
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
        if (!profile.Settings.Display.HighContrast)
            frameBox.BgColor = appearance.Background == GridBackgroundKind.Solid ? new Color(appearance.Color)
                : new Color(appearance.Color).Lerp(new Color(appearance.Color2), 0.4f);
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
                _database.GridLayouts.RemoveFromFolder(folder.Id, id);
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
