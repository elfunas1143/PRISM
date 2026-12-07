using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ShowGrid(LauncherProfile active, int page = 0, long selected = 0)
    {
        var browser = BeginInterface(active, "GridBrowser");
        var (tools, library, details) = AddInterfaceToolbar(browser, active, LauncherInterface.Grid);
        var choose = new Button { Text = T("Opciones", "Options") };
        choose.Pressed += () => _viewOptions?.Invoke(choose);
        tools.AddChild(choose);
        tools.MoveChild(choose, 1);

        var firstFocus = BuildGrid(browser, active, preview: false, page, selected, above: choose, libraryButton: library, detailsButton: details);
        if (firstFocus is not null)
            foreach (var button in tools.GetChildren().OfType<Button>())
                button.FocusNeighborBottom = button.GetPathTo(firstFocus);
        Control focus = firstFocus ?? library;
        focus.GrabFocus();
        ScheduleInterfaceTutorial(active, LauncherInterface.Grid, browser, focus, "GridTutorial",
            T("Muévete entre los juegos para ver su presentación y confirma para jugar. Opciones permite elegir la colección, abrir la ficha, cambiar de página, ajustar la vista o acceder al selector. Usa Biblioteca para importar juegos.",
                "Move between games to see their presentation and confirm to play. Options lets you choose the collection, open the game details, change pages, adjust the view or open the interface selector. Use Library to import games."));
    }

    private Control? BuildGrid(VBoxContainer browser, LauncherProfile? profile, bool preview, int page = 0, long selected = 0,
        Control? above = null, Button? libraryButton = null, Button? detailsButton = null)
    {
        GameFilter collection = GameFilter.All;
        GamePage results;
        if (preview || profile is null)
            results = _library.ListPage(page: page);
        else
        {
            collection = _database.Collections.GetGridPreferences(profile.Id).Collection;
            var matching = _database.Collections.List(profile.Id, collection);
            page = Math.Clamp(page, 0, Math.Max(0, (matching.Count - 1) / LibraryStore.PageSize));
            results = new GamePage(matching.Skip(page * LibraryStore.PageSize).Take(LibraryStore.PageSize).ToArray(),
                matching.Count > (page + 1) * LibraryStore.PageSize);
        }
        bool filtered = !collection.IsEmpty;
        bool samples = preview && results.Entries.Count == 0;
        IReadOnlyList<GameEntry> entries = samples
            ? [new(0, GameSource.Windows, "", T("Carrera nocturna", "Night race"), "Windows", ""),
                new(0, GameSource.Rom, "", T("Órbita lejana", "Distant orbit"), T("Consola", "Console"), ""),
                new(0, GameSource.Windows, "", T("Bosque de niebla", "Forest of mist"), "Windows", "")]
            : results.Entries;

        var split = new VSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        browser.AddChild(split);
        var presentation = new PanelContainer { Name = "GridPresentation", SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        split.AddChild(presentation);
        var artwork = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(0.48f, 0.48f, 0.48f)
        };
        presentation.AddChild(artwork);
        var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        inset.AddThemeConstantOverride("margin_left", 20);
        inset.AddThemeConstantOverride("margin_right", 20);
        presentation.AddChild(inset);
        var details = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        inset.AddChild(details);
        var logo = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(0, 48), Visible = false, MouseFilter = MouseFilterEnum.Ignore
        };
        details.AddChild(logo);
        var title = new Label { Name = "GridSelectionTitle", HorizontalAlignment = HorizontalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        title.AddThemeFontSizeOverride("font_size", HeadingSize);
        details.AddChild(title);
        var caption = new Label { HorizontalAlignment = HorizontalAlignment.Center, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        details.AddChild(caption);

        var tiles = new ItemList
        {
            Name = "GridTiles", MaxColumns = 0, SameColumnWidth = true, FixedColumnWidth = 114,
            FixedIconSize = new Vector2I(96, 96), IconMode = ItemList.IconModeEnum.Top,
            MaxTextLines = 2, SizeFlagsVertical = SizeFlags.ExpandFill, Visible = entries.Count > 0
        };
        split.AddChild(tiles);
        var empty = new Label
        {
            Name = "GridEmpty", Visible = entries.Count == 0, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = filtered ? T("Ningún juego coincide con la colección. Cámbiala desde Opciones → Colección.",
                "No game matches the collection. Change it from Options → Collection.") : T("Importa juegos desde Biblioteca.", "Import games from Library.")
        };
        browser.AddChild(empty);
        var bar = new HBoxContainer();
        browser.AddChild(bar);
        var show = new Button { Text = T("Ocultar presentación", "Hide presentation"), Visible = entries.Count > 0 };
        show.Pressed += TogglePresentation;
        bar.AddChild(show);
        if (!preview)
        {
            var previous = new Button { Text = T("Anterior", "Previous"), Disabled = page == 0, Visible = entries.Count > 0 };
            var next = new Button { Text = T("Siguiente", "Next"), Disabled = !results.HasMore, Visible = entries.Count > 0 };
            previous.Pressed += () => ShowGrid(profile!, page - 1);
            next.Pressed += () => ShowGrid(profile!, page + 1);
            bar.AddChild(previous);
            if (entries.Count > 0)
                bar.AddChild(new Label { Text = (page + 1).ToString() });
            bar.AddChild(next);
            bar.AddChild(new Label
            {
                Name = "GridCollection", Text = T("Colección: ", "Collection: ") + CollectionSummary(collection),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            });
        }
        if (entries.Count > 0)
            ConnectGridFocus();

        using var tileFill = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        tileFill.Fill(new Color(0.20f, 0.32f, 0.44f));
        using var fallback = ImageTexture.CreateFromImage(tileFill);
        foreach (var game in entries)
        {
            using var icon = Art(game, ResourceKind.Icon);
            tiles.AddItem(game.Title, icon ?? fallback);
        }
        tiles.ItemSelected += RenderSelection;
        if (entries.Count > 0)
        {
            int index = Math.Max(0, Array.FindIndex(entries.ToArray(), entry => entry.Id == selected));
            tiles.Select(index);
            tiles.EnsureCurrentIsVisible();
            RenderSelection(index);
        }
        else
            title.Text = filtered ? T("Colección vacía", "Empty collection") : T("Biblioteca vacía", "Library is empty");

        if (!preview)
        {
            if (libraryButton is not null)
                libraryButton.Pressed += OpenLibrary;
            var launchStatus = AddLaunchStatus(browser);
            if (detailsButton is not null)
            {
                detailsButton.Disabled = entries.Count == 0;
                detailsButton.Pressed += OpenDetails;
            }
            _viewOptions = opener =>
            {
                var actions = new List<(string Text, Action Run)>();
                if (entries.Count > 0)
                    actions.Add((show.Text, TogglePresentation));
                if (presentation.Visible && entries.Count > 0)
                {
                    actions.Add((T("Ampliar presentación", "Enlarge presentation"), () => AdjustSplit(1)));
                    actions.Add((T("Ampliar cuadrícula", "Enlarge grid"), () => AdjustSplit(-1)));
                }
                if (page > 0)
                    actions.Add((T("Página anterior", "Previous page"), () => ShowGrid(profile!, page - 1)));
                if (results.HasMore)
                    actions.Add((T("Página siguiente", "Next page"), () => ShowGrid(profile!, page + 1)));
                actions.Add((T("Colección", "Collection"), () => ShowGridCollection(profile!, opener, () => ShowGrid(profile!))));
                actions.Add((T("Cambiar de interfaz", "Switch interface"), () => ShowInterfaceSelector(profile!, opener)));
                actions.Add((T("Biblioteca de juegos", "Game library"), OpenLibrary));
                if (entries.Count > 0)
                    actions.Add((T("Ficha del juego", "Game details"), OpenDetails));
                ShowGridOptions(opener, actions);
            };
            tiles.ItemActivated += index => PlayGame(profile!, entries[(int)index], tiles, launchStatus, () => { });
        }
        return entries.Count > 0 ? tiles : null;

        void OpenDetails()
        {
            int[] selection = tiles.GetSelectedItems();
            if (selection.Length == 0)
                return;
            var game = entries[selection[0]];
            ShowMetadata(profile!, game, () => ShowGrid(profile!, page, game.Id));
        }

        void OpenLibrary()
        {
            int[] selection = tiles.GetSelectedItems();
            long game = selection.Length > 0 ? entries[selection[0]].Id : 0;
            ShowLibrary(profile!, returnTo: () => ShowGrid(profile!, page, game));
        }

        void ConnectGridFocus()
        {
            var buttons = bar.GetChildren().OfType<Button>().Where(button => !button.Disabled).ToArray();
            tiles.FocusNext = tiles.GetPathTo(buttons[0]);
            for (int index = 0; index < buttons.Length; index++)
            {
                var button = buttons[index];
                button.FocusNeighborTop = button.GetPathTo(tiles);
                button.FocusNeighborLeft = button.GetPathTo(buttons[Math.Max(0, index - 1)]);
                button.FocusNeighborRight = button.GetPathTo(buttons[Math.Min(buttons.Length - 1, index + 1)]);
            }
            tiles.GuiInput += input =>
            {
                bool down = input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true);
                bool up = input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true);
                if (!down && !up)
                    return;
                int[] selection = tiles.GetSelectedItems();
                if (selection.Length == 0)
                    return;
                Vector2 current = tiles.GetItemRect(selection[0], false).Position;
                var adjacent = Enumerable.Range(0, tiles.ItemCount)
                    .Select(index => (Index: index, Position: tiles.GetItemRect(index, false).Position))
                    .Where(tile => (down ? tile.Position.Y - current.Y : current.Y - tile.Position.Y) > 1)
                    .OrderBy(tile => Mathf.Abs(tile.Position.Y - current.Y))
                    .ThenBy(tile => Mathf.Abs(tile.Position.X - current.X))
                    .Select(tile => (int?)tile.Index).FirstOrDefault();
                tiles.AcceptEvent();
                if (adjacent is int target)
                {
                    tiles.Select(target);
                    tiles.EnsureCurrentIsVisible();
                    RenderSelection(target);
                }
                else
                {
                    (down ? buttons[0] : above)?.GrabFocus();
                }
            };
        }

        void TogglePresentation()
        {
            presentation.Visible = !presentation.Visible;
            show.Text = presentation.Visible ? T("Ocultar presentación", "Hide presentation") : T("Mostrar presentación", "Show presentation");
        }

        void AdjustSplit(int direction)
        {
            split.SplitOffsets = [split.SplitOffsets.FirstOrDefault() + direction * Math.Max(32, (int)split.Size.Y / 8)];
            split.ClampSplitOffset();
        }

        void RenderSelection(long index)
        {
            var game = entries[(int)index];
            title.Text = game.Title;
            caption.Text = samples ? T("Juego de ejemplo", "Sample game") : game.Edition.Length == 0
                ? game.Platform : $"{game.Platform} · {game.Edition}";
            using var background = Art(game, ResourceKind.Background);
            using var logoArt = Art(game, ResourceKind.Logo);
            artwork.Texture = background;
            logo.Texture = logoArt;
            logo.Visible = logoArt is not null;
        }

        ImageTexture? Art(GameEntry game, ResourceKind kind) => samples ||
            (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Grid, kind)) ? null : LoadPresentationArt(game.Id, kind);
    }

    private void ShowGridOptions(Control? opener, IReadOnlyList<(string Text, Action Run)> actions)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridOptions", T("Opciones de Cuadrícula", "Grid options"), opener);
        var options = new OptionButton();
        foreach (var action in actions)
            options.AddItem(action.Text);
        options.Select(0);
        body.AddChild(options);
        apply.Pressed += () =>
        {
            var action = actions[options.Selected].Run;
            dialog.Hide();
            action();
        };
        SetPreferencesFocus(apply, cancel, options);
        OpenPreferencesDialog(dialog, new Vector2I(460, 240), options);
    }
}
