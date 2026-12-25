using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The options of the selected game (R2): a centred universal window with the game in its header and only actions
/// about that game, in the approved order. General options (search, interface options, switching interface, settings)
/// live in the universal menu. Detailed per-game settings get their final design in R12.
/// </summary>
public partial class ProfilesScreen
{
    private void ShowGameOptions(InterfaceContext context, GameEntry game, Control? opener)
    {
        // Over the Grid the options take the Grid's look: a balloon beside the selected game (2026-12-20).
        if ((context.Type is LauncherInterface.Grid or LauncherInterface.Wii or LauncherInterface.Spiral || context.Type.IsConsole()) && !_display.HighContrast)
        {
            ShowGridGameOptions(context, game, opener);
            return;
        }
        var skin = SkinOver(context.Type);
        var window = CreateOwnWindow(skin, "GameOptions", game.Title, opener);
        var dialog = window.Dialog;
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        window.Actions.Hide();
        KeepSelection(dialog, context);
        BuildGameHeader(window, game, context.Profile, skin);
        var profile = context.Profile;
        var rows = new List<UniversalRow>();
        var indicator = AddSelection(window);

        UniversalRow Item(string name, string icon, string text, Action<UniversalRow> run, string? description = null, bool keepOpen = false,
            RowTrail trail = RowTrail.None)
        {
            var row = new UniversalRow(name, icon, text, description, trail) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.Pressed += () =>
            {
                if (!keepOpen)
                    dialog.Hide();
                run(row);
            };
            window.Body.AddChild(row);
            rows.Add(row);
            return row;
        }

        var availability = game.Availability;
        bool ready = availability is GameAvailability.Installed or GameAvailability.LocalFile or GameAvailability.SavedLink;
        if (context.Play is { } play)
            Item("GameOptionsPlay", ready ? "play" : "download",
                availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Jugar", "Play"), _ => play(),
                availability switch
                {
                    GameAvailability.NotInstalled => T($"Abre la instalación en {SourceName(game.Source)}", $"Opens the installation in {SourceName(game.Source)}"),
                    GameAvailability.MissingFile => T("No se encuentra el archivo del juego", "The game file is missing"),
                    _ => null
                });
        if (context.CanInspect() && _inspect is { } inspect)
            Item("GameOptionsInspect", "inspect", T("Inspeccionar", "Inspect"), _ => inspect(), T("Caja, disco y manual en 3D", "Case, disc and manual in 3D"));
        if (context.OpenDetails is { } details)
            Item("GameOptionsDetails", "info", T("Ficha del videojuego", "Game details"), _ => details(),
                T("Descripción, historial y metadatos", "Description, history and metadata"));
        Item("GameOptionsResources", "image", T("Imágenes y modelo 3D", "Images and 3D model"),
            _ => ShowResourceManager(context, profile, game, opener), T("Portadas, discos, formato físico, estante y modelos propios", "Covers, discs, physical format, shelf and own models"));
        Item("GameOptionsVideos", "video", T("Tráilers", "Trailers"), row =>
        {
            if (context.Videos is { } videos)
                videos(context.Surface);
            else
                ShowGameVideos(profile, game, context.ReturnToSelection());
        });
        Item("GameOptionsSoundtracks", "disc", T("Banda sonora", "Soundtrack"), _ => ShowGameSoundtracks(profile, game, context.ReturnToSelection()));
        var personal = _library.GetPersonalDetails(profile.Id, game.Id);
        Item("GameOptionsFavorite", personal.Favorite ? "star-filled" : "star",
            personal.Favorite ? T("Quitar de favoritos", "Remove from favourites") : T("Añadir a favoritos", "Add to favourites"), row =>
            {
                var current = _library.GetPersonalDetails(profile.Id, game.Id);
                _library.SavePersonalDetails(profile.Id, game.Id, current with { Favorite = !current.Favorite });
                row.Title = current.Favorite ? T("Añadir a favoritos", "Add to favourites") : T("Quitar de favoritos", "Remove from favourites");
                row.IconName = current.Favorite ? "star" : "star-filled";
            }, keepOpen: true);
        // «Organizar videojuego» is gone (2026-12-20): its actions are in Ajustes del videojuego.
        Item("GameOptionsSettings", "settings", T("Ajustes del videojuego", "Game settings"), row => ShowGameSettings(context, game, row),
            T($"Título, datos, región, emulador y su lugar en {InterfaceName(context.Type)}", $"Title, data, region, emulator and its place in {InterfaceName(context.Type)}"),
            keepOpen: true, RowTrail.Submenu);
        bool hidden = _library.IsHidden(profile.Id, game.Id);
        Item("GameOptionsHide", "options", hidden ? T("Volver a mostrar juego", "Show game again") : T("Ocultar juego", "Hide game"), _ =>
        {
            _library.SetHidden(profile.Id, game.Id, !hidden);
            context.ReturnToSelection()();
        });
        var remove = Item("GameOptionsRemove", "trash", T("Eliminar de la biblioteca", "Remove from the library"),
            row => ConfirmRemoveGame(game, row, () => context.ReturnToSelection()()), T("No desinstala el juego", "Does not uninstall the game"), keepOpen: true);
        remove.Destructive = true;

        indicator.Scope = window.Scroll;
        SetFocusCycle(rows);
        OpenPreferencesDialog(dialog, new Vector2I(600, 960), rows[0]);
    }

    /// <summary>
    /// How the game can be organised from its options: what the interface offers for it (move it, its folder, its
    /// presentation, leaving the collection shown) plus adding it to a collection, which every game of the library
    /// can do in every interface. Without collections yet, that option creates one with the game in it.
    /// </summary>
    private List<(string Text, Action Run)> GameOrganizeActions(InterfaceContext context, GameEntry game)
    {
        var organize = (context.InterfaceActions?.Invoke(context.Surface).Game ?? []).ToList();
        string add = T("Añadir a una colección…", "Add to a collection…");
        if (organize.Any(item => item.Text == add))
            return organize;
        long profileId = context.Profile.Id;
        organize.Add((add, () =>
        {
            var opener = GetViewport().GuiGetFocusOwner() ?? context.Surface;
            var reopen = context.ReturnToSelection();
            // Any collection takes any game, even outside its filter, never twice (2026-12-15).
            var all = _database.UserCollections.List(profileId).ToArray();
            if (all.Length > 0)
                ShowAddToCollection(profileId, opener, game, all, reopen);
            else
                ShowCollectionEditor(profileId, opener, null, id =>
                {
                    _database.UserCollections.Add(profileId, id, game.Id);
                    reopen();
                });
        }));
        return organize;
    }

    /// <summary>The header of a game window: its cover or icon, the title, the real platform, the store and its state.</summary>
    private void BuildGameHeader(UniversalWindow window, GameEntry game, LauncherProfile profile, EditSkin? skin = null)
    {
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        var art = LoadPresentationArt(game.Id, ResourceKind.FrontCover) ?? LoadPresentationArt(game.Id, ResourceKind.Icon)
            ?? LoadPresentationArt(game.Id, ResourceKind.Card);
        var cover = new PanelContainer { Name = "GameOptionsCover", CustomMinimumSize = new Vector2(font * 4.5f, font * 6f), ClipContents = true };
        var frame = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.06f) };
        frame.SetCornerRadiusAll(skin is EditSkin.Xmb or EditSkin.Panel ? 0 : skin == EditSkin.Shelf ? 4 : 10);
        if (skin == EditSkin.Shelf)
        {
            frame.BorderColor = EditKit.ShelfBrass;
            frame.SetBorderWidthAll(2);
            frame.SetContentMarginAll(2);
        }
        cover.AddThemeStyleboxOverride("panel", frame);
        cover.AddChild(new TextureRect
        {
            Texture = art ?? UniversalIcons.Get("disc", font * 3), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = art is null ? TextureRect.StretchModeEnum.KeepCentered : TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate = art is null ? new Color(1, 1, 1, 0.5f) : Colors.White
        });
        window.Header.AddChild(cover);
        window.Header.MoveChild(cover, 0);
        var words = (Control)window.Title.GetParent();
        var details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        details.AddThemeConstantOverride("separation", 2);
        words.RemoveChild(window.Title);
        details.AddChild(window.Title);
        string state = game.Availability switch
        {
            GameAvailability.Installed => T("Instalado", "Installed"),
            GameAvailability.NotInstalled => T("No instalado", "Not installed"),
            GameAvailability.MissingFile => T("Archivo no encontrado", "File not found"),
            GameAvailability.SavedLink => T("Enlace guardado", "Saved link"),
            _ => T("Listo para jugar", "Ready to play")
        };
        details.AddChild(new Label { Name = "GameOptionsPlatform", Text = $"{game.Platform} · {SourceName(game.Source)}", ThemeTypeVariation = "UniversalCaption",
            AutowrapMode = TextServer.AutowrapMode.WordSmart });
        details.AddChild(new Label { Name = "GameOptionsState", Text = state, ThemeTypeVariation = "UniversalCaption" });
        window.Header.AddChild(details);
    }

    /// <summary>A selection highlight for a list of rows in a universal window; set its scope once the rows exist.</summary>
    private SelectionIndicator AddSelection(UniversalWindow window)
    {
        var holder = window.Scroll.GetParent<Control>();
        var area = new Control { Name = "SelectionArea", SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        int index = window.Scroll.GetIndex();
        holder.RemoveChild(window.Scroll);
        holder.AddChild(area);
        holder.MoveChild(area, index);
        var indicator = new SelectionIndicator { Name = "Selection", ThemeTypeVariation = "SelectionIndicator", ReduceMotion = _display.ReduceMotion };
        area.AddChild(indicator);
        area.AddChild(window.Scroll);
        window.Scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // The area has no minimum of its own: the body decides how tall the window is.
        area.CustomMinimumSize = Vector2.Zero;
        return indicator;
    }

    /// <summary>A secondary window of rows over the game options: each row closes both windows and runs.</summary>
    private void ShowGameActionList(string name, string title, IReadOnlyList<(string Text, Action Run)> actions, Control opener)
    {
        var window = CreateOwnWindow(SkinOver(FrontInterface()?.Type) is EditSkin.Grid ? null : SkinOver(FrontInterface()?.Type), name, title, opener);
        window.Apply.Hide();
        window.Cancel.Text = T("Volver", "Back");
        var indicator = AddSelection(window);
        var rows = new List<Control>();
        int index = 0;
        foreach (var (text, run) in actions)
        {
            var row = new UniversalRow($"{name}{index++}", "move", text) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.Pressed += () =>
            {
                CloseAllWindows();
                run();
            };
            window.Body.AddChild(row);
            rows.Add(row);
        }
        indicator.Scope = window.Scroll;
        rows.Add(window.Cancel);
        SetFocusCycle(rows);
        OpenPreferencesDialog(window.Dialog, new Vector2I(480, 560), rows[0]);
    }

    /// <summary>The game's own settings: its title and metadata, the artwork region, the emulator, personal details.</summary>
    private void ShowGameSettings(InterfaceContext context, GameEntry game, Control opener)
    {
        var skin = SkinOver(context.Type);
        var window = CreateOwnWindow(skin, "GameSettings", T("Ajustes del videojuego", "Game settings"), opener);
        window.Apply.Hide();
        window.Cancel.Text = T("Volver", "Back");
        var indicator = AddSelection(window);
        var rows = new List<Control>();
        var profile = context.Profile;
        void Item(string name, string icon, string text, string? description, Action<UniversalRow> run)
        {
            var row = new UniversalRow(name, icon, text, description) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.Pressed += () => run(row);
            window.Body.AddChild(row);
            rows.Add(row);
        }
        Item("GameSettingsTitle", "text", T("Editar título", "Edit title"), null, _ =>
        {
            CloseAllWindows();
            ShowTitleEditor(game, BackToGameSettings(context, game));
        });
        Item("GameSettingsMetadata", "document", T("Editar metadatos", "Edit metadata"), T("Género, fecha, desarrollador…", "Genre, date, developer…"),
            row => ShowMetadataEditor(game, row, () => { }));
        Item("GameSettingsPersonal", "star", T("Mis datos del juego", "My game details"), T("Favorito, valoración y estado", "Favourite, rating and status"),
            row => ShowPersonalGameDetails(profile, game, row, _ => { }));
        Item("GameSettingsRegion", "globe", T("Región del arte", "Artwork region"), T("Solo para este juego", "For this game only"),
            row => ShowArtworkRegion(game, row));
        if (game.Source == GameSource.Rom)
        {
            var summary = new Label { Visible = false };
            window.Body.AddChild(summary);
            Item("GameSettingsEmulator", "chip", T("Emulador", "Emulator"), game.Platform, row => ShowGameEmulator(game, row, summary));
        }
        // What «Organizar videojuego» offered: its place in the interface and its collections.
        var organize = GameOrganizeActions(context, game);
        if (organize.Count > 0)
        {
            window.Body.AddChild(OwnHeading(skin, "GameSettingsPlace", T("En ", "In ") + InterfaceName(context.Type)));
            int index = 0;
            foreach (var (text, run) in organize)
                Item($"GameSettingsOrganize{index++}", "move", text, null, _ =>
                {
                    CloseAllWindows();
                    run();
                });
        }
        indicator.Scope = window.Scroll;
        rows.Add(window.Cancel);
        SetFocusCycle(rows);
        OpenPreferencesDialog(window.Dialog, new Vector2I(500, 620), rows[0]);
    }

    /// <param name="removed">Where to go once the game is gone (the interface reloads without it).</param>
    private void ConfirmRemoveGame(GameEntry game, Control opener, Action removed)
    {
        var exclude = new PrismToggle(NewPrism(), "GameRemoveExclude", T("Excluir de futuras detecciones e importaciones", "Exclude from future scans and imports"), null, false, 60, 19, 18, 500);
        ShowConfirm("GameRemoveConfirm", T("¿Eliminar de la biblioteca?", "Remove from the library?"),
            T($"«{game.Title}» se quitará de PRISM con su ficha, recursos, vídeos, estadísticas y posición en las interfaces. "
              + "El juego no se desinstala y sus archivos no se tocan.",
              $"\"{game.Title}\" will be removed from PRISM with its details, resources, videos, statistics and place in the interfaces. "
              + "The game is not uninstalled and its files are not touched."),
            T("Eliminar", "Remove"), () =>
            {
                try
                {
                    _library.Remove(game.Id, exclude.ButtonPressed);
                    GD.Print($"Game removed from the library: {game.Id}.");
                }
                catch (Exception error) when (error is KeyNotFoundException or Microsoft.Data.Sqlite.SqliteException)
                {
                    GD.PushWarning($"Game removal failed ({error.GetType().Name}).");
                    ShowNotice("GameRemoveProblem", NoticeKind.Error, T("No se pudo eliminar", "Could not remove"),
                        T("El juego sigue en la biblioteca.", "The game is still in the library."), error.Message, null);
                    return;
                }
                CloseAllWindows();
                // The interface reloads without the game; its neighbour takes the selection.
                removed();
            }, opener, choice: exclude);
    }

    private void ShowGameExclusions(Control opener)
    {
        var window = CreateUniversalWindow("GameExclusions", T("Lista de exclusión", "Exclusion list"), opener);
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        var rows = new List<Control>();
        foreach (var game in _library.Exclusions())
        {
            var row = new UniversalRow("GameExclusion", "gamepad", game.Title, SourceName(game.Source));
            row.Pressed += () => ShowConfirm("GameExclusionConfirm", T("¿Quitar de la lista de exclusión?", "Remove from the exclusion list?"),
                T("El juego podrá volver a aparecer al detectarlo o importarlo.", "The game can appear again when scanned or imported."),
                T("Quitar exclusión", "Remove exclusion"), () =>
                {
                    _library.RemoveExclusion(game);
                    window.Dialog.Hide();
                    Callable.From(() => { if (WindowLayer.CanTakeFocus(opener)) ShowGameExclusions(opener); }).CallDeferred();
                }, row, destructive: false, icon: "refresh");
            window.Body.AddChild(row);
            rows.Add(row);
        }
        if (rows.Count == 0)
            window.Body.AddChild(new Label { Text = T("No hay juegos excluidos.", "No games are excluded.") });
        rows.Add(window.Cancel);
        SetFocusCycle(rows);
        OpenPreferencesDialog(window.Dialog, new Vector2I(580, 620), rows[0]);
    }

    /// <summary>Closes every universal window (the innermost first), back to the interface.</summary>
    /// <summary>After changing the title: the interface again with the game selected and its options open.</summary>
    private Action BackToGameSettings(InterfaceContext context, GameEntry game)
    {
        var restore = context.ReturnToSelection();
        return () =>
        {
            restore();
            Callable.From(() =>
            {
                if (_interface is { } now && _windowLayer.Count == 0 && now.SelectedGame() is { } shown && shown.Id == game.Id)
                    ShowGameOptions(now, shown, now.Surface);
            }).CallDeferred();
        };
    }

    private void CloseAllWindows()
    {
        for (int guard = 0; guard < 16 && _windowLayer.Active is { } window; guard++)
            window.Hide();
    }
}
