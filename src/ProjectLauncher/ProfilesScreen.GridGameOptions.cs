using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The game options over the Grid (2026-12-20): a light balloon beside the selected game instead of the dark list in the
/// centre. On top the cover, name, platform and state; a large Jugar; Inspeccionar, Ficha and Tráilers as three buttons;
/// then the list with Favorito as a switch. «Ajustes del videojuego» opens inside the same balloon with the game's data
/// and, under «En la Cuadrícula», what «Organizar videojuego» offered before (that entry no longer exists).
/// The buttons keep the names of the universal window (GameOptionsPlay, GameOptionsSettings…).
/// </summary>
public partial class ProfilesScreen
{
    private void ShowGridGameOptions(InterfaceContext context, GameEntry game, Control? opener)
    {
        var profile = context.Profile;
        var window = CreateGridWindow("GameOptions", game.Title, opener);
        var dialog = window.Dialog;
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        window.Actions.Hide();
        window.Header.Visible = false;
        if (context.Surface is GridSurface surface && surface.SelectedScreenRect() is { } beside)
            dialog.SetMeta(WindowBesideMeta, beside);
        KeepSelection(dialog, context);
        var body = window.Body;
        body.AddThemeConstantOverride("separation", 8);
        int unit = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        int Px(float value) => (int)Math.Round(value * unit / 16f);
        bool settingsPage = false;

        Build(focusName: null);
        OpenPreferencesDialog(dialog, new Vector2I(Px(470), Px(980)), FirstFocus() ?? window.Cancel);

        Control? FirstFocus() => body.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>()
            .FirstOrDefault(button => button.IsVisibleInTree() && button.FocusMode != Control.FocusModeEnum.None);

        // Back inside Ajustes returns to the options; from the options it closes the balloon.
        _windowBack[dialog.GetInstanceId()] = () =>
        {
            if (!settingsPage)
                return false;
            settingsPage = false;
            Build("GameOptionsSettings");
            return true;
        };

        void Build(string? focusName)
        {
            foreach (var child in body.GetChildren())
            {
                body.RemoveChild(child);
                child.QueueFree();
            }
            var rows = new List<IEnumerable<Control?>>();
            // On Ajustes it is not a popup for Godot, whose own Back closed the window before it could return to the options.
            dialog.PopupWindow = !settingsPage;
            if (settingsPage)
                BuildSettings(rows);
            else
                BuildOptions(rows);
            SetFocusRows(null, [.. rows]);
            Callable.From(() =>
            {
                if (!IsInstanceValid(body))
                    return;
                var target = focusName is not null && body.FindChild(focusName, true, false) is Control named && named.IsVisibleInTree() ? named : FirstFocus();
                target?.GrabFocus();
                FitWindow(dialog);
            }).CallDeferred();
        }

        void BuildOptions(List<IEnumerable<Control?>> rows)
        {
            // The header: cover, name, platform, state and a heart when it is a favourite.
            var personal = _library.GetPersonalDetails(profile.Id, game.Id);
            var header = new HBoxContainer { Name = "GameOptionsHeader" };
            header.AddThemeConstantOverride("separation", Px(12));
            var art = LoadPresentationArt(game.Id, ResourceKind.FrontCover) ?? LoadPresentationArt(game.Id, ResourceKind.Icon)
                ?? LoadPresentationArt(game.Id, ResourceKind.Card);
            var cover = new TextureRect
            {
                Name = "GameOptionsCover", Texture = art ?? UniversalIcons.Get("disc", Px(48)), CustomMinimumSize = new Vector2(Px(58), Px(76)),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                Material = GridTile.MaskFor(new Vector2(Px(58), Px(76)), Px(8))
            };
            header.AddChild(cover);
            var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            words.AddThemeConstantOverride("separation", Px(6));
            var title = new Label { Name = "GameOptionsTitle", Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            title.AddThemeFontOverride("font", GridFont(800));
            title.AddThemeFontSizeOverride("font_size", Px(19));
            title.AddThemeColorOverride("font_color", GridKit.Ink);
            words.AddChild(title);
            var chips = new HFlowContainer();
            chips.AddThemeConstantOverride("h_separation", Px(6));
            string state = game.Availability switch
            {
                GameAvailability.Installed => T("Instalado", "Installed"),
                GameAvailability.NotInstalled => T("No instalado", "Not installed"),
                GameAvailability.MissingFile => T("Archivo no encontrado", "File not found"),
                GameAvailability.SavedLink => T("Enlace guardado", "Saved link"),
                _ => T("Listo para jugar", "Ready to play")
            };
            chips.AddChild(Chip("GameOptionsPlatform", game.Platform));
            chips.AddChild(Chip("GameOptionsState", state));
            if (personal.Favorite)
                chips.AddChild(Chip("GameOptionsHeart", "♥", new Color("ff4f7a")));
            words.AddChild(chips);
            header.AddChild(words);
            body.AddChild(header);

            // Jugar, large and focused first.
            var availability = game.Availability;
            if (context.Play is { } play)
            {
                var playButton = new Button
                {
                    Name = "GameOptionsPlay", Text = "▶  " + (availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Jugar", "Play")),
                    CustomMinimumSize = new Vector2(0, Px(50)), FocusMode = FocusModeEnum.All
                };
                PaintGridButton(playButton, GridKit.Accent, GridKit.OnAccent, 40, Px(16));
                playButton.AddThemeStyleboxOverride("focus", GridKit.Focus(40, Px(16)));
                playButton.AddThemeFontOverride("font", GridFont(800));
                playButton.AddThemeFontSizeOverride("font_size", Px(17));
                playButton.Pressed += () =>
                {
                    dialog.Hide();
                    play();
                };
                body.AddChild(playButton);
                rows.Add([playButton]);
            }

            // Inspeccionar, Ficha and Tráilers as three buttons.
            var quick = new HBoxContainer { Name = "GameOptionsQuick" };
            quick.AddThemeConstantOverride("separation", Px(8));
            var quickButtons = new List<Control>();
            if (context.CanInspect() && _inspect is { } inspect)
                quickButtons.Add(Quick(quick, "GameOptionsInspect", "inspect", new Color("8f6bf0"), T("Inspeccionar", "Inspect"), () => { dialog.Hide(); inspect(); }));
            if (context.OpenDetails is { } details)
                quickButtons.Add(Quick(quick, "GameOptionsDetails", "info", new Color("4f7cf0"), T("Ficha", "Details"), () => { dialog.Hide(); details(); }));
            quickButtons.Add(Quick(quick, "GameOptionsVideos", "video", new Color("ef5d7a"), T("Tráilers", "Trailers"), () =>
            {
                dialog.Hide();
                // The same videos window as everywhere (2026-12-24): the Grid's older player opened here.
                (context.Videos ?? (_ => ShowGameVideos(profile, game, context.ReturnToSelection())))(context.Surface);
            }));
            body.AddChild(quick);
            rows.Add(quickButtons);

            rows.Add([Row("GameOptionsResources", "image", new Color("2bb5a0"), T("Imágenes y modelo 3D", "Images and 3D model"),
                T("Portadas, discos, formato físico y modelos", "Covers, discs, physical format and models"), false, () =>
                {
                    dialog.Hide();
                    ShowResourceManager(context, profile, game, opener);
                })]);
            rows.Add([Row("GameOptionsSoundtracks", "disc", new Color("f0a028"), T("Banda sonora", "Soundtrack"), null, false, () =>
            {
                dialog.Hide();
                ShowGameSoundtracks(profile, game, context.ReturnToSelection());
            })]);
            // Favorito as a switch: it changes in place.
            var favorite = Row("GameOptionsFavorite", personal.Favorite ? "star-filled" : "star", new Color("ff4f7a"), T("Favorito", "Favourite"), null, false, () => { });
            var toggle = new CheckButton { Name = "FavoriteSwitch", ButtonPressed = personal.Favorite, FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkCenter };
            foreach (string look in new[] { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" })
                toggle.AddThemeStyleboxOverride(look, new StyleBoxEmpty());
            ((HBoxContainer)favorite.GetChild(0)).AddChild(toggle);
            favorite.Pressed += () =>
            {
                var current = _library.GetPersonalDetails(profile.Id, game.Id);
                _library.SavePersonalDetails(profile.Id, game.Id, current with { Favorite = !current.Favorite });
                toggle.ButtonPressed = !current.Favorite;
                favorite.AccessibilityName = T("Favorito: ", "Favourite: ") + (!current.Favorite ? T("sí", "on") : T("no", "off"));
            };
            rows.Add([favorite]);
            rows.Add([Row("GameOptionsSettings", "settings", new Color("7c8496"), T("Ajustes del videojuego", "Game settings"),
                T("Título, datos, región, emulador y su lugar en la Cuadrícula", "Title, data, region, emulator and its place in the Grid"), true, () =>
                {
                    settingsPage = true;
                    Build(null);
                })]);
            bool hidden = _library.IsHidden(profile.Id, game.Id);
            rows.Add([Row("GameOptionsHide", "options", new Color("7c8496"), hidden ? T("Volver a mostrar juego", "Show game again") : T("Ocultar juego", "Hide game"),
                null, false, () =>
                {
                    dialog.Hide();
                    _library.SetHidden(profile.Id, game.Id, !hidden);
                    context.ReturnToSelection()();
                })]);
            var remove = Row("GameOptionsRemove", "trash", new Color("e5484d"), T("Eliminar de la biblioteca", "Remove from the library"),
                T("No desinstala el juego", "Does not uninstall the game"), false, () => { });
            remove.Pressed += () => ConfirmRemoveGame(game, remove, () => context.ReturnToSelection()());
            remove.AddThemeColorOverride("font_color", GridKit.Danger);
            foreach (var label in remove.FindChildren("Title", "Label", true, false).OfType<Label>())
                label.AddThemeColorOverride("font_color", GridKit.Danger);
            rows.Add([remove]);
        }

        void BuildSettings(List<IEnumerable<Control?>> rows)
        {
            // A back arrow with the title and the game under it.
            var top = new HBoxContainer { Name = "GameSettingsTop" };
            top.AddThemeConstantOverride("separation", Px(10));
            var back = new Button { Name = "GameSettingsBack", Text = "‹", CustomMinimumSize = new Vector2(Px(40), Px(40)), AccessibilityName = T("Volver", "Back") };
            PaintGridButton(back, GridKit.Track, GridKit.Ink, 40, 0);
            back.AddThemeStyleboxOverride("focus", GridKit.Focus(40, 0));
            back.AddThemeFontSizeOverride("font_size", Px(24));
            back.Pressed += () =>
            {
                settingsPage = false;
                Build("GameOptionsSettings");
            };
            top.AddChild(back);
            var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            words.AddThemeConstantOverride("separation", 0);
            var heading = new Label { Name = "GameSettingsTitle", Text = T("Ajustes del videojuego", "Game settings") };
            heading.AddThemeFontOverride("font", GridFont(800));
            heading.AddThemeFontSizeOverride("font_size", Px(19));
            heading.AddThemeColorOverride("font_color", GridKit.Ink);
            words.AddChild(heading);
            words.AddChild(new Label { Text = $"{game.Title} · {game.Platform}", ThemeTypeVariation = "UniversalCaption" });
            top.AddChild(words);
            body.AddChild(top);
            rows.Add([back]);

            body.AddChild(Section(T("DATOS DEL JUEGO", "GAME DATA")));
            var data = new GridContainer { Name = "GameSettingsData", Columns = 2 };
            data.AddThemeConstantOverride("h_separation", Px(8));
            data.AddThemeConstantOverride("v_separation", Px(8));
            body.AddChild(data);
            var cards = new List<Control>
            {
                Card(data, "GameSettingsTitleEdit", "text", new Color("4f7cf0"), T("Editar título", "Edit title"), null, from =>
                {
                    CloseAllWindows();
                    ShowTitleEditor(game, BackToGameSettings(context, game));
                }),
                Card(data, "GameSettingsMetadata", "document", new Color("4f7cf0"), T("Editar metadatos", "Edit metadata"), T("Género, fecha, desarrollador…", "Genre, date, developer…"),
                    from => ShowMetadataEditor(game, from, () => { })),
                Card(data, "GameSettingsPersonal", "star", new Color("f0a028"), T("Mis datos del juego", "My game details"), T("Favorito, valoración y estado", "Favourite, rating and status"),
                    from => ShowPersonalGameDetails(profile, game, from, _ => { })),
                Card(data, "GameSettingsRegion", "globe", new Color("2bb5a0"), T("Región del arte", "Artwork region"), T("Solo para este juego", "For this game only"),
                    from => ShowArtworkRegion(game, from))
            };
            if (game.Source == GameSource.Rom)
            {
                var summary = new Label { Visible = false };
                body.AddChild(summary);
                cards.Add(Card(data, "GameSettingsEmulator", "chip", new Color("8f6bf0"), T("Emulador", "Emulator"), game.Platform, from => ShowGameEmulator(game, from, summary)));
            }
            for (int index = 0; index < cards.Count; index += 2)
                rows.Add(cards.Skip(index).Take(2));

            body.AddChild(Section(T("EN LA CUADRÍCULA", "IN THE GRID")));
            // The icon of this game alone: like the rest, its full image or its logo.
            var icons = _database.GridLayouts.GameIcons(profile.Id);
            var own = icons.TryGetValue(game.Id, out var chosen) ? chosen : null;
            GridIconStyle[] styles = [GridIconStyle.Auto, GridIconStyle.Image, GridIconStyle.Logo];
            var iconCard = new PanelContainer { Name = "GameSettingsIconCard" };
            iconCard.AddThemeStyleboxOverride("panel", GridKit.Box(GridKit.Card, Px(14), 1, GridKit.Line, Px(12), 2));
            var iconColumn = new VBoxContainer();
            iconColumn.AddThemeConstantOverride("separation", Px(8));
            iconCard.AddChild(iconColumn);
            iconColumn.AddChild(GridOptionHeading(T("Icono en la Cuadrícula", "Icon in the Grid"), T("Solo para este juego", "For this game only")));
            var segments = new GridStepper("GameSettingsIcon", [T("Como el resto", "Like the rest"), T("Imagen completa", "Full image"), T("Logotipo", "Logo")],
                Math.Max(0, Array.IndexOf(styles, own?.Style ?? GridIconStyle.Auto))) { Segmented = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, AccessibilityName = T("Icono en la Cuadrícula", "Icon in the Grid") };
            var none = new StyleBoxEmpty();
            foreach (string stateName in new[] { "normal", "hover", "pressed", "hover_pressed" })
                segments.AddThemeStyleboxOverride(stateName, none);
            segments.AddThemeStyleboxOverride("focus", GridKit.Focus(16, 2));
            segments.AddThemeFontOverride("font", GridFont(700));
            segments.AddThemeFontSizeOverride("font_size", Px(13));
            segments.Changed += index =>
            {
                _database.GridLayouts.SetGameIcon(profile.Id, game.Id, styles[index], own?.Background);
                _gridSounds?.Play(GridSounds.Cue.Move);
            };
            iconColumn.AddChild(segments);
            body.AddChild(iconCard);
            rows.Add([segments]);

            // What «Organizar videojuego» offered: move to a folder, add to a collection, leave the folder…
            var organize = GameOrganizeActions(context, game);
            var place = new GridContainer { Name = "GameSettingsPlace", Columns = 2 };
            place.AddThemeConstantOverride("h_separation", Px(8));
            place.AddThemeConstantOverride("v_separation", Px(8));
            body.AddChild(place);
            var placeCards = new List<Control>();
            int at = 0;
            foreach (var (text, run) in organize)
            {
                string icon = text.Contains(T("colección", "collection"), StringComparison.OrdinalIgnoreCase) ? "star"
                    : text.Contains(T("Sacar", "Take"), StringComparison.OrdinalIgnoreCase) ? "options" : "move";
                var color = icon == "star" ? new Color("8f6bf0") : new Color("f0a028");
                // The icon's format is chosen above; its own window also has the background.
                bool iconWindow = text.StartsWith(T("Icono en la Cuadrícula", "Icon in the Grid"), StringComparison.Ordinal);
                if (iconWindow)
                    (icon, color) = ("image", new Color("2bb5a0"));
                placeCards.Add(Card(place, $"GameSettingsOrganize{at++}", icon, color,
                    iconWindow ? T("Fondo del icono", "Icon background") : text.TrimEnd('…'), null, _ =>
                {
                    CloseAllWindows();
                    run();
                }, accessible: text));
            }
            for (int index = 0; index < placeCards.Count; index += 2)
                rows.Add(placeCards.Skip(index).Take(2));
        }

        Label Chip(string name, string text, Color? colour = null)
        {
            var chip = new Label { Name = name, Text = text };
            chip.AddThemeStyleboxOverride("normal", GridKit.Box(GridKit.Track, 40, 0, null, Px(9), Px(2)));
            chip.AddThemeFontOverride("font", GridFont(700));
            chip.AddThemeFontSizeOverride("font_size", Px(12));
            chip.AddThemeColorOverride("font_color", colour ?? GridKit.Ink);
            return chip;
        }

        Label Section(string text)
        {
            var label = new Label { Text = text };
            label.AddThemeFontOverride("font", GridFont(800));
            label.AddThemeFontSizeOverride("font_size", Px(11));
            label.AddThemeColorOverride("font_color", new Color(GridKit.Ink, 0.55f));
            return label;
        }

        // An icon in a soft tinted square.
        Control Glyph(string icon, Color tint, int side)
        {
            if (tint != new Color("e5484d"))
                tint = GridKit.Tone(tint);
            var square = new PanelContainer { CustomMinimumSize = new Vector2(side, side), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            square.AddThemeStyleboxOverride("panel", GridKit.Box(new Color(tint, 0.14f), side / 3, 0, null, 0));
            square.AddChild(new TextureRect
            {
                Texture = UniversalIcons.Get(icon, side), Modulate = tint, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(side * 0.56f, side * 0.56f),
                SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore
            });
            return square;
        }

        Button Quick(HBoxContainer parent, string name, string icon, Color tint, string text, Action run)
        {
            var button = new Button { Name = name, AccessibilityName = text, TooltipText = text, CustomMinimumSize = new Vector2(0, Px(74)),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.All };
            Paint(button);
            var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
            column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            column.AddThemeConstantOverride("separation", Px(4));
            var glyph = Glyph(icon, tint, Px(32));
            glyph.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            column.AddChild(glyph);
            var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeFontOverride("font", GridFont(700));
            label.AddThemeFontSizeOverride("font_size", Px(13));
            label.AddThemeColorOverride("font_color", GridKit.Ink);
            column.AddChild(label);
            button.AddChild(column);
            button.Pressed += run;
            parent.AddChild(button);
            return button;
        }

        // A row of the list: icon, title, an optional line under it, and › when it opens more.
        Button Row(string name, string icon, Color tint, string text, string? description, bool more, Action run)
        {
            var button = new Button { Name = name, AccessibilityName = text, CustomMinimumSize = new Vector2(0, Px(description is null ? 46 : 56)),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.All };
            Paint(button);
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            line.OffsetLeft = Px(10);
            line.OffsetRight = -Px(12);
            line.AddThemeConstantOverride("separation", Px(10));
            line.AddChild(Glyph(icon, tint, Px(30)));
            var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
            words.AddThemeConstantOverride("separation", 0);
            var title = new Label { Name = "Title", Text = text, MouseFilter = MouseFilterEnum.Ignore };
            title.AddThemeFontOverride("font", GridFont(800));
            title.AddThemeFontSizeOverride("font_size", Px(14));
            title.AddThemeColorOverride("font_color", GridKit.Ink);
            words.AddChild(title);
            if (description is { Length: > 0 })
            {
                var caption = new Label { Text = description, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
                caption.AddThemeFontSizeOverride("font_size", Px(12));
                caption.AddThemeColorOverride("font_color", new Color(GridKit.Ink, 0.6f));
                words.AddChild(caption);
            }
            line.AddChild(words);
            if (more)
            {
                var arrow = new Label { Text = "›", VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
                arrow.AddThemeFontSizeOverride("font_size", Px(22));
                arrow.AddThemeColorOverride("font_color", new Color(GridKit.Ink, 0.45f));
                line.AddChild(arrow);
            }
            button.AddChild(line);
            button.Pressed += run;
            body.AddChild(button);
            return button;
        }

        Button Card(GridContainer parent, string name, string icon, Color tint, string text, string? description, Action<Button> run, string? accessible = null)
        {
            var button = new Button { Name = name, AccessibilityName = accessible ?? text, CustomMinimumSize = new Vector2(0, Px(58)),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.All };
            Paint(button);
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            line.OffsetLeft = Px(10);
            line.OffsetRight = -Px(8);
            line.AddThemeConstantOverride("separation", Px(8));
            line.AddChild(Glyph(icon, tint, Px(28)));
            var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
            words.AddThemeConstantOverride("separation", 0);
            var title = new Label { Name = "Title", Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
            title.AddThemeFontOverride("font", GridFont(800));
            title.AddThemeFontSizeOverride("font_size", Px(13));
            title.AddThemeColorOverride("font_color", GridKit.Ink);
            words.AddChild(title);
            if (description is { Length: > 0 })
            {
                var caption = new Label { Text = description, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
                caption.AddThemeFontSizeOverride("font_size", Px(11));
                caption.AddThemeColorOverride("font_color", new Color(GridKit.Ink, 0.6f));
                words.AddChild(caption);
            }
            line.AddChild(words);
            button.AddChild(line);
            button.Pressed += () => run(button);
            parent.AddChild(button);
            return button;
        }

        void Paint(Button button)
        {
            button.AddThemeStyleboxOverride("normal", GridKit.Box(GridKit.Card, Px(14), 1, GridKit.Line, Px(8), 2));
            button.AddThemeStyleboxOverride("hover", GridKit.Box(GridKit.Hover, Px(14), 1, GridKit.Line, Px(8), 2));
            button.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Pressed, Px(14), 1, GridKit.Line, Px(8), 2));
            button.AddThemeStyleboxOverride("hover_pressed", GridKit.Box(GridKit.Pressed, Px(14), 1, GridKit.Line, Px(8), 2));
            button.AddThemeStyleboxOverride("focus", GridKit.Focus(Px(14), Px(8)));
        }
    }
}
