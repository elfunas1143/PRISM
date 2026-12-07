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
        int count = _database.GridLayouts.FolderGames(profile.Id, folder).Count;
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
        open.AddItem(T("Abrir en ventana", "Open in a window"));
        open.AddItem(T("Abrir a pantalla completa", "Open full screen"));
        open.Select(existing?.FullScreen == true ? 1 : 0);
        body.AddChild(open);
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
        apply.Pressed += () =>
        {
            GameFilter? filter = kind.GetSelectedId() == FolderAutomatic ? editor.Read() : null;
            try
            {
                long id = existing?.Id ?? 0;
                if (existing is null)
                    id = _database.GridLayouts.CreateFolder(profile.Id, name.Text, filter, open.Selected == 1, arrangement, slot);
                else
                    _database.GridLayouts.UpdateFolder(profile.Id, existing.Id, name.Text, filter, open.Selected == 1);
                dialog.Hide();
                saved(id);
            }
            catch (InvalidGridFolderException)
            {
                status.Text = T("Escribe un nombre para la carpeta.", "Enter a name for the folder.");
            }
        };
        Refresh();
        OpenPreferencesDialog(dialog, new Vector2I(580, 680), name);

        void Refresh()
        {
            filterBox.Visible = kind.GetSelectedId() == FolderAutomatic;
            BaseButton[] fields = filterBox.Visible ? [keyboard, kind, open, .. editor.Fields] : [keyboard, kind, open];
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
        var games = _database.GridLayouts.FolderGames(profile.Id, folder);
        var (dialog, body, close, cancel) = CreatePreferencesDialog("GridFolderView", folder.Name, opener);
        close.Text = T("Cerrar", "Close");
        cancel.Hide();
        close.Pressed += dialog.Hide;
        var caption = new Label { Text = FolderCaption(profile, folder), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(caption);
        var surface = new GridSurface { Name = "GridFolderTiles", CustomMinimumSize = new Vector2(0, 300), Visible = games.Count > 0 };
        body.AddChild(surface);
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
        using var fill = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        fill.Fill(new Color(0.20f, 0.32f, 0.44f));
        var byId = games.ToDictionary(game => game.Id);
        surface.Configure(games.Select(game => (GridSurface.Tile?)new GridSurface.Tile(game.Id, game.Title)).ToArray(), 0,
            GridNavigation.Vertical, preferences.TileSize, editing: false,
            id => byId.TryGetValue(id, out var game) && profile.Settings.Resources.Allows(LauncherInterface.Grid, ResourceKind.Icon)
                ? LoadPresentationArt(game.Id, ResourceKind.Icon) : null, ImageTexture.CreateFromImage(fill));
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
        OpenPreferencesDialog(dialog, new Vector2I(760, 560), games.Count > 0 ? surface.TileFor(0)! : close);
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
