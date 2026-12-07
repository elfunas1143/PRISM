using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ShowXmb(LauncherProfile active, string? platform = null, long selected = 0)
    {
        var browser = BeginInterface(active, "XmbBrowser");
        var (tools, library, details) = AddInterfaceToolbar(browser, active, LauncherInterface.Xmb);
        var selector = new Button { Text = T("Interfaces", "Interfaces") };
        selector.Pressed += () => ShowInterfaceSelector(active, selector);
        tools.AddChild(selector);
        tools.MoveChild(selector, 1);
        var buttons = tools.GetChildren().OfType<Button>().ToArray();
        Control surface = BuildXmb(browser, active, active.Settings.Display, preview: false, platform, selected, buttons, library, details);
        ConnectInterfaceToolbar(tools, surface);
        browser.AddChild(new Label { Text = T("↑ desde el primer juego · Barra superior", "↑ from the first game · Toolbar") });
        surface.GrabFocus();
        ScheduleInterfaceTutorial(active, LauncherInterface.Xmb, browser, surface, "XmbTutorial",
            T("Confirma para jugar. Pulsa arriba desde el primer juego para enfocar Interfaces. Usa izquierda y derecha para recorrer la barra, donde Ficha abre los datos del juego. Pulsa abajo para regresar al juego o arriba para saltar al último.",
                "Confirm to play. Press up from the first game to focus Interfaces. Use left and right to move along the toolbar, where Details opens the game information. Press down to return to the game or up to jump to the last game."));
    }

    private Control BuildXmb(VBoxContainer browser, LauncherProfile? profile, DisplayPreferences display, bool preview,
        string? initialPlatform = null, long initialGame = 0, Button[]? toolbar = null, Button? libraryButton = null, Button? detailsButton = null)
    {
        string[] platforms = _library.ListPlatforms().ToArray();
        bool samples = preview && platforms.Length == 0;
        if (samples)
            platforms = [T("Consola", "Console"), "Windows"];

        var surface = new PanelContainer { Name = "XmbNavigation", FocusMode = FocusModeEnum.All, SizeFlagsVertical = SizeFlags.ExpandFill };
        browser.AddChild(surface);
        Label? launchStatus = preview ? null : AddLaunchStatus(browser);
        var waves = new ColorRect { MouseFilter = MouseFilterEnum.Ignore };
        using (var shader = new Shader { Code = XmbWaves })
        using (var material = new ShaderMaterial { Shader = shader })
        {
            material.SetShaderParameter("motion", display.ReduceMotion ? 0f : 1f);
            material.SetShaderParameter("contrast", display.HighContrast ? 1f : 0f);
            waves.Material = material;
        }
        surface.AddChild(waves);
        var background = new TextureRect
        {
            Name = "XmbBackground", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(0.35f, 0.35f, 0.35f)
        };
        surface.AddChild(background);
        var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            inset.AddThemeConstantOverride($"margin_{side}", 10);
        surface.AddChild(inset);
        var frame = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        inset.AddChild(frame);
        var categories = new HBoxContainer { Name = "XmbPlatforms", MouseFilter = MouseFilterEnum.Ignore };
        frame.AddChild(categories);
        var categorySlots = MakeSlots(categories, Math.Min(3, platforms.Length));
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        frame.AddChild(columns);
        var playlist = new VBoxContainer { Name = "XmbGames", SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore };
        columns.AddChild(playlist);
        var gameSlots = MakeSlots(playlist, 3);
        var presentation = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore };
        columns.AddChild(presentation);
        var art = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, Visible = false
        };
        presentation.AddChild(art);
        var title = new Label { Name = "XmbSelectedTitle", HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        presentation.AddChild(title);
        var subtitle = new Label { Name = "XmbSelectedPlatform", HorizontalAlignment = HorizontalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
        presentation.AddChild(subtitle);

        var timer = new Godot.Timer { Name = "XmbPresentationDelay", OneShot = true, WaitTime = 3 };
        surface.AddChild(timer);
        var library = new Dictionary<string, IReadOnlyList<GameEntry>>();
        IReadOnlyList<GameEntry> games = [];
        int category = Math.Max(0, Array.IndexOf(platforms, initialPlatform));
        int current = 0;
        var categoryIndexes = new int[categorySlots.Length];
        var gameIndexes = new int[gameSlots.Length];
        if (libraryButton is not null)
            libraryButton.Pressed += () => ShowLibrary(profile!, returnTo: ReturnToSelection());
        if (toolbar is not null)
        {
            using var outline = new StyleBoxFlat
            {
                DrawCenter = false, BorderColor = display.HighContrast ? Colors.Yellow : Colors.LightSkyBlue,
                BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2
            };
            foreach (var button in toolbar)
            {
                button.AddThemeStyleboxOverride("focus", outline);
                button.GuiInput += input =>
                {
                    if (!input.IsActionPressed("ui_up", exactMatch: true))
                        return;
                    button.AcceptEvent();
                    if (games.Count > 0 && current != games.Count - 1)
                        SelectGame(games.Count - 1);
                    surface.GrabFocus();
                };
            }
        }

        for (int index = 0; index < categorySlots.Length; index++)
        {
            int slot = index;
            categorySlots[index].Pressed += () =>
            {
                surface.GrabFocus();
                if (categoryIndexes[slot] != category)
                    SelectCategory(categoryIndexes[slot]);
                else
                    categorySlots[slot].SetPressedNoSignal(true);
            };
        }
        for (int index = 0; index < gameSlots.Length; index++)
        {
            int slot = index;
            gameSlots[index].Pressed += () =>
            {
                surface.GrabFocus();
                if (current == gameIndexes[slot])
                {
                    gameSlots[slot].SetPressedNoSignal(true);
                    OpenGame();
                }
                else
                    SelectGame(gameIndexes[slot]);
            };
        }

        timer.Timeout += () =>
        {
            using var texture = Art(games[current], ResourceKind.Background);
            background.Texture = texture;
        };

        surface.GuiInput += input =>
        {
            if (toolbar is not null && current == 0 && input.IsActionPressed("ui_up", exactMatch: true))
            {
                surface.AcceptEvent();
                toolbar[0].GrabFocus();
                return;
            }
            if (platforms.Length == 0)
                return;
            if (input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true))
                MoveCategory(-1);
            else if (input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true))
                MoveCategory(1);
            else if (input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true))
                MoveGame(-1);
            else if (input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true))
                MoveGame(1);
            else if (input.IsActionPressed("ui_accept"))
            {
                surface.AcceptEvent();
                OpenGame();
                return;
            }
            else
                return;
            surface.AcceptEvent();
        };

        if (platforms.Length > 0)
            SelectCategory(category, initialGame);
        else
        {
            foreach (var button in gameSlots)
                button.Hide();
            title.Text = T("Biblioteca vacía", "Library is empty");
            subtitle.Text = T("Importa juegos desde Biblioteca.", "Import games from Library.");
        }
        if (detailsButton is not null)
        {
            detailsButton.Disabled = platforms.Length == 0;
            detailsButton.Pressed += () => OpenDetails();
            _inspect = () =>
            {
                if (games.Count > 0)
                    ShowInspection(profile!, games[current], GetViewport().GuiGetFocusOwner() ?? surface);
            };
        }
        return surface;

        void MoveCategory(int step)
        {
            if (platforms.Length > 1)
                SelectCategory(Wrap(category + step, platforms.Length));
        }

        void MoveGame(int step)
        {
            if (games.Count > 1)
                SelectGame(Wrap(current + step, games.Count));
        }

        void SelectCategory(int index, long restoreGame = 0)
        {
            category = index;
            string platform = platforms[category];
            if (!library.TryGetValue(platform, out var entries))
            {
                entries = samples
                    ? [new(0, GameSource.Rom, "", T("Órbita lejana", "Distant orbit"), platform, ""),
                        new(0, GameSource.Windows, "", T("Carrera nocturna", "Night race"), platform, "")]
                    : _library.ListByPlatform(platform);
                library.Add(platform, entries);
            }
            games = entries;
            RenderSlots(categorySlots, categoryIndexes, category, platforms.Length, item => platforms[item]);
            int restore = restoreGame == 0 ? 0 : Enumerable.Range(0, games.Count).FirstOrDefault(item => games[item].Id == restoreGame);
            SelectGame(restore);
        }

        void SelectGame(int index)
        {
            timer.Stop();
            background.Texture = null;
            current = index;
            RenderSlots(gameSlots, gameIndexes, current, games.Count, item => games[item].Title);
            var game = games.Count > 0 ? games[current] : null;
            title.Text = game?.Title ?? T("Sin juegos en esta plataforma", "No games on this platform");
            subtitle.Text = samples ? T("Juegos de ejemplo", "Sample games") : platforms[category];
            using var image = game is null ? null : Art(game, ResourceKind.Logo) ?? Art(game, ResourceKind.Card);
            art.Texture = image;
            art.Visible = image is not null;
            if (game is not null)
                timer.Start();
        }

        void OpenGame()
        {
            if (preview || games.Count == 0 || launchStatus is null)
                return;
            PlayGame(profile!, games[current], surface, launchStatus, () => { });
        }

        void OpenDetails()
        {
            if (preview || games.Count == 0)
                return;
            ShowMetadata(profile!, games[current], ReturnToSelection());
        }

        Action ReturnToSelection()
        {
            string? platform = platforms.Length > 0 ? platforms[category] : null;
            long selected = games.Count > 0 ? games[current].Id : 0;
            return () => ShowXmb(profile!, platform, selected);
        }

        ImageTexture? Art(GameEntry game, ResourceKind kind) => samples ||
            (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Xmb, kind)) ? null : LoadPresentationArt(game.Id, kind);
    }

    private static Button[] MakeSlots(Container parent, int count)
    {
        var slots = new Button[count];
        for (int index = 0; index < count; index++)
        {
            var button = new Button { FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ToggleMode = true };
            slots[index] = button;
            parent.AddChild(button);
        }
        return slots;
    }

    private static void RenderSlots(Button[] buttons, int[] indexes, int selected, int count, Func<int, string> text)
    {
        int visible = Math.Min(count, buttons.Length);
        for (int slot = 0; slot < buttons.Length; slot++)
        {
            var button = buttons[slot];
            button.Visible = slot < visible;
            if (!button.Visible)
                continue;
            int item = Wrap(selected + slot - (visible - 1) / 2, count);
            indexes[slot] = item;
            button.Text = text(item);
            button.SetPressedNoSignal(item == selected);
        }
    }

    private static int Wrap(int index, int count) => (index % count + count) % count;

    private const string XmbWaves = """
        shader_type canvas_item;
        uniform float motion = 1.0;
        uniform float contrast = 0.0;
        void fragment() {
            vec3 base = mix(vec3(0.035, 0.075, 0.125), vec3(0.09, 0.15, 0.20), UV.y);
            float y = UV.y - 0.6 - sin(UV.x * 5.0 + TIME * motion * 0.48) * 0.10;
            float lines = exp(-abs(y) * 130.0) + exp(-abs(y + 0.04) * 115.0) * 0.50;
            COLOR = vec4(mix(base + lines * vec3(0.04, 0.15, 0.20), vec3(0.0), contrast), 1.0);
        }
        """;
}
