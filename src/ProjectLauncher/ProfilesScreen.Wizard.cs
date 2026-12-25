using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R15: the setup assistant and the profile settings, as full screens, one step each (canvas approved 2026-12-23):
/// «Ficha» (name, language, avatar, or restoring a backup) with the profile taking shape at the left, «Escaparate» (the
/// interfaces, one large with its options and all of them in a strip that grows with them), «Secciones» (appearance,
/// resources and metadata, applied at once) and «Resumen» (every choice, which goes back to its step). It is repeatable
/// from Settings.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Shows a page of the open assistant (used by the capture galleries).</summary>
    private Action<int>? _wizardShowPage;

    private static readonly Dictionary<LauncherInterface, ImageTexture?> InterfacePictures = [];

    /// <summary>A real picture of an interface, with the test library; one without a picture shows its drawing.</summary>
    private static Texture2D? InterfacePicture(LauncherInterface type)
    {
        if (InterfacePictures.TryGetValue(type, out var kept) && (kept is null || IsInstanceValid(kept)))
            return kept;
        using var stream = typeof(ProfilesScreen).Assembly.GetManifestResourceStream($"Branding.interface-{type.ToString().ToLowerInvariant()}.jpg");
        ImageTexture? texture = null;
        if (stream is not null)
        {
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            var image = new Image();
            if (image.LoadJpgFromBuffer(memory.ToArray()) == Error.Ok)
            {
                image.GenerateMipmaps();
                texture = ImageTexture.CreateFromImage(image);
            }
        }
        return InterfacePictures[type] = texture;
    }

    private string InterfaceAbout(LauncherInterface type) => type switch
    {
        LauncherInterface.Shelf => T("Tus cajas en estantes 3D: tómalas, ábrelas e inspecciónalas.", "Your boxes on 3D shelves: take them, open them and inspect them."),
        LauncherInterface.Panel => T("El panel verde de la primera Xbox: orbe, barras y cada juego en un círculo.", "The green dashboard of the first Xbox: orb, bars and each game in a circle."),
        LauncherInterface.Wii => T("Los canales de la Wii: cada juego se anima en su cuadro y se abre en grande.", "The channels of the Wii: each game moves in its square and opens large."),
        LauncherInterface.Spiral => T("El menú de la Dreamcast: iconos que flotan, discos y una tarjeta con su propia pantalla.", "The menu of the Dreamcast: floating icons, discs and a memory card with a screen of its own."),
        LauncherInterface.Spectrum => T("El menú de la primera PlayStation: arcoíris, tarjetas de memoria y un visor de sonido.", "The menu of the first PlayStation: rainbows, memory cards and a sound viewer."),
        LauncherInterface.Towers => T("El menú de la PlayStation 2: luces en la oscuridad y una ciudad con tus horas de juego.", "The menu of the PlayStation 2: lights in the dark and a city of your hours played."),
        LauncherInterface.Plaza => T("El menú de la Wii U: iconos grandes, inicio rápido y una plaza llena de gente.", "The menu of the Wii U: large icons, quick start and a square full of people."),
        LauncherInterface.Cube => T("El menú de la GameCube: un cubo de cristal y un calendario con tus partidas.", "The menu of the GameCube: a glass cube and a calendar of your sessions."),
        LauncherInterface.Ship => T("El panel de la Saturn: una nave en la que tus juegos son planetas.", "The dashboard of the Saturn: a ship in which your games are planets."),
        LauncherInterface.Bubbles => T("El menú de la PlayStation Vita: burbujas, y ventanas que se despegan como una hoja.", "The menu of the PlayStation Vita: bubbles, and windows that peel off like a sheet."),
        LauncherInterface.Xmb => T("Categorías en horizontal y elementos en vertical, con música y vídeo.", "Categories across and items down, with music and video."),
        _ => T("Tus juegos en mosaicos, con la presentación del seleccionado. Estilo consola actual.", "Your games as tiles, with the selected one presented. A modern console style.")
    };

    private static string ResourceIcon(ResourceKind kind) => kind switch
    {
        ResourceKind.Icon => "prism-grid", ResourceKind.Logo => "letter", ResourceKind.Card => "video", ResourceKind.Background => "image", ResourceKind.Screenshot => "fullscreen",
        ResourceKind.Music => "music", ResourceKind.Spine => "shelf", ResourceKind.Disc => "disc", ResourceKind.Manual or ResourceKind.Booklet => "document", _ => "collection"
    };

    /// <param name="onlyInterfaces">Only the page of the interfaces, on its own and with its own Save (instrucción del usuario, 2026-12-24).</param>
    private void ShowEditor(LauncherProfile? editing = null, LauncherProfile? previous = null, bool repeat = false, Action? back = null, bool onlyInterfaces = false)
    {
        bool newProfile = editing is null && (previous is not null || back is not null);
        var settings = editing?.Settings ?? new ProfileSettings(_language, LauncherInterface.Grid, LauncherInterface.Grid);
        _language = settings.Language;
        // ---- The draft: nothing is saved until the last step ----
        string nameDraft = editing?.Name ?? "";
        var avatar = editing is null ? ProfileAvatar.Initial : _store.GetAvatar(editing.Id);
        var originalAvatar = avatar;
        var enabledInterfaces = settings.Interfaces;
        var startupChoice = settings.StartupInterface;
        var focusedInterface = startupChoice;
        var display = settings.Display;
        var resourceSettings = settings.Resources;
        MetadataPreferences originalMetadata = _database.Metadata.Preferences;
        MetadataPreferences metadata = previous is null ? originalMetadata with { Mode = MetadataMode.Automatic } : originalMetadata;
        bool withMetadata = !newProfile;
        int page = 0, section = 0;
        // A choice opened from the summary goes straight back to it (user's instruction, 2026-12-24).
        bool revising = false;
        Action? leave = back ?? (previous is null ? null : () => ReturnToLauncher(previous));

        var (ui, board) = BeginPrism("SetupWizard", leave);
        var screen = _interfaceBrowser!;
        var pages = new Control?[4];
        // The language changes every text, so a page is built again when it is shown.
        Control Page(int index)
        {
            if (pages[index] is { } old)
            {
                board.RemoveChild(old);
                old.QueueFree();
            }
            var page = pages[index] = new Control { Name = $"WizardPage{index}", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
            board.AddChild(page);
            page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            return page;
        }
        string[] StepNames() => [T("Perfil", "Profile"), T("Interfaces", "Interfaces"), T("Apariencia y contenido", "Appearance and content"), T("Listo", "Done")];
        HBoxContainer Steps(int index)
        {
            var steps = ui.Steps("WizardProgress", StepNames(), index);
            steps.AccessibilityName = T($"Paso {index + 1} de 4 · {StepNames()[index]}", $"Step {index + 1} of 4 · {StepNames()[index]}");
            return steps;
        }
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "WizardStatus");
        status.HorizontalAlignment = HorizontalAlignment.Center;
        status.VerticalAlignment = VerticalAlignment.Center;

        HBoxContainer Footer(Button first, Button last)
        {
            var row = ui.Row(16, "WizardFooter");
            row.AddChild(first);
            status.GetParent()?.RemoveChild(status);
            row.AddChild(status);
            row.AddChild(last);
            last.SizeFlagsVertical = first.SizeFlagsVertical = SizeFlags.ShrinkEnd;
            return row;
        }
        Button PreviousButton()
        {
            var button = ui.Back_("WizardPrevious", T("Atrás", "Previous"));
            button.Pressed += () => ShowPage(page - 1);
            // From the summary there is one way on: the summary itself.
            button.Visible = !revising;
            return button;
        }
        Button NextButton()
        {
            var button = ui.Button("WizardNext", revising ? T("Volver al resumen", "Back to summary") : T("Siguiente", "Next"), revising ? "prism-tick" : "prism-next", PrismButton.Main, 60, 22, 22,
                iconRight: true, padLeft: 32, padRight: 22);
            button.Pressed += () => ShowPage(revising ? 3 : page + 1);
            return button;
        }

        // The panel at the left of the first and the last step: the profile inside the prism.
        (PrismHex Avatar, Label Name, Label Note) ProfilePanel(Control page, float edge)
        {
            var panel = new Control { Name = "WizardProfilePanel", MouseFilter = MouseFilterEnum.Ignore };
            ui.Pin(page, panel, 0, 0, null, 0);
            panel.OffsetRight = ui.Px(600);
            var facets = new PrismFacets(ui, 600, 1050).Face(ui.PanelTop, 300, 480, 0, 307, 0, 0, 600, 0, 600, 307).Face(ui.PanelMid, 300, 480, 0, 307, 0, 1050, 300, 1050)
                .Face(ui.PanelDark, 300, 480, 600, 307, 600, 1050, 300, 1050).Edge(ui.Stroke, 3, 0, 307, 300, 480, 600, 307).Edge(ui.Stroke, 3, 300, edge, 300, 1050);
            panel.AddChild(facets);
            facets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            ui.At(panel, ui.Brand(), 72, 52);
            // The centre of the hexagon stays where the faces meet, whatever the shape of the window.
            var middle = new Control { AnchorTop = 480 / 1050f, AnchorBottom = 480 / 1050f, MouseFilter = MouseFilterEnum.Ignore };
            panel.AddChild(middle);
            var hex = new PrismHex(ui, 308, 352) { Name = "WizardAvatarPreview", Frame = 16 };
            ui.At(middle, hex, 146, -176, 308, 352);
            var texts = ui.Column(10);
            ui.At(middle, texts, 40, edge < 830 ? 204 : 200, 520);
            var shown = ui.Label("", 44, 700, line: 60, align: HorizontalAlignment.Center, cut: true, name: "WizardShownName");
            texts.AddChild(shown);
            var note = ui.Label("", 22, 400, ui.Soft, 32, wrap: true, align: HorizontalAlignment.Center);
            texts.AddChild(note);
            return (hex, shown, note);
        }
        void PaintProfile((PrismHex Avatar, Label Name, Label Note) panel, string note)
        {
            string shown = nameDraft.Trim();
            panel.Name.Text = shown.Length > 0 ? shown : T("Tu nombre", "Your name");
            panel.Name.AddThemeColorOverride("font_color", shown.Length > 0 ? ui.Text : ui.Contrast ? ui.Fainter : new Color("#B3A3DD"));
            panel.Note.Text = note;
            FillAvatar(ui, panel.Avatar, avatar, shown, 352);
        }
        VBoxContainer RightColumn(Control page, float left, float padLeft, float padTop)
        {
            var column = ui.Column();
            ui.Pin(page, column, left + padLeft, padTop, 72, 82);
            return column;
        }

        // ---- 1. Profile ----
        (PrismHex Avatar, Label Name, Label Note) profilePanel = default;
        Action<Control?> focusProfile = _ => { };
        void BuildProfile()
        {
            var page = Page(0);
            profilePanel = ProfilePanel(page, 800);
            var column = RightColumn(page, 600, 72, 56);
            column.AddChild(Steps(0));
            var scroll = ui.Scroll("WizardScroll0", bar: false);
            column.AddChild(ScrollRoom(ui, scroll));
            var content = ui.Column();
            SetWide(content);
            var inset = ui.Inset(content, 6, 0, 6, 8);
            SetWide(inset);
            scroll.AddChild(inset);
            content.AddChild(ui.Gap(44));
            content.AddChild(ui.Label(newProfile ? T("Nuevo perfil", "New profile")
                : editing is null || repeat ? T("Configura tu perfil", "Set up your profile") : T("Ajustes del perfil", "Profile settings"), 50, 700, line: 64, name: "WizardTitle"));
            content.AddChild(ui.Gap(8));
            var about = ui.Label(T("Tu idioma, tu nombre y tu avatar. Cada perfil guarda sus propios ajustes; la biblioteca se comparte.",
                "Your language, your name and your avatar. Each profile keeps its own settings; the library is shared."), 21, 400, ui.Dim, 32, wrap: true, name: "WizardSubtitle");
            about.CustomMinimumSize = ui.V(780, 0);
            about.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            content.AddChild(about);
            content.AddChild(ui.Gap(36));
            var first = ui.Row(24);
            content.AddChild(first);
            var name = ui.Input("WizardName", nameDraft, T("Nombre del perfil", "Profile name"), 64, 24, padLeft: 22);
            name.MaxLength = 64;
            name.Editable = editing is null;
            var nameField = ui.Field(T("Nombre", "Name"), name, 10, "WizardNameLabel");
            nameField.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            first.AddChild(nameField);
            name.TextChanged += text =>
            {
                nameDraft = text;
                status.Text = "";
                PaintProfile(profilePanel, "");
            };
            var language = new PrismSegments(ui, "WizardLanguage", ["Español", "English"], System.Array.IndexOf(Languages, _language), 64, 21, 6, 6, even: true)
                { CustomMinimumSize = new Vector2(ui.Px(320), ui.Ph(64)) };
            first.AddChild(ui.Field(T("Idioma", "Language"), language, 10, "WizardLanguageLabel"));
            language.Picked += index =>
            {
                _language = Languages[index];
                BuildProfile();
                ShowPage(0, focus: false);
                focusProfile(FindChildrenIn<Button>(pages[0]!).First(button => button.Name == $"WizardLanguage{index}"));
            };
            content.AddChild(ui.Gap(32));
            content.AddChild(ui.Label(T("Avatar", "Avatar"), 20, 700, ui.Soft, 28, name: "WizardAvatarLabel"));
            content.AddChild(ui.Gap(14));
            var grid = new GridContainer { Name = "WizardAvatarTiles", Columns = 6, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", 0);
            grid.AddThemeConstantOverride("v_separation", ui.Pi(16));
            content.AddChild(grid);
            var tiles = new List<(AvatarPreset Preset, PrismCard Tile, PrismHex Hex)>();
            foreach (var preset in AvatarPresets)
            {
                var tile = new PrismCard($"WizardAvatarTile_{preset.Key}") { TooltipText = T(preset.Spanish, preset.English), AccessibilityName = T(preset.Spanish, preset.English),
                    CustomMinimumSize = ui.V(112, 128), SizeFlagsHorizontal = SizeFlags.Expand | SizeFlags.ShrinkCenter };
                foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
                    tile.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
                var hex = new PrismHex(ui, 112, 128) { Fill = preset.Top, FillEnd = preset.Bottom, Icon = preset.Icon };
                tile.AddChild(hex);
                hex.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                grid.AddChild(tile);
                tiles.Add((preset, tile, hex));
                tile.Pressed += () =>
                {
                    avatar = new ProfileAvatar(preset.Key, null);
                    PaintAvatar();
                };
                tile.FocusEntered += PaintAvatar;
                tile.FocusExited += PaintAvatar;
            }
            content.AddChild(ui.Gap(24));
            var more = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
            foreach (string gap in new[] { "h_separation", "v_separation" })
                more.AddThemeConstantOverride(gap, ui.Pi(16));
            content.AddChild(more);
            var choose = ui.Button("WizardAvatar", T("Elegir avatar", "Choose avatar"), "image", height: 56);
            var characters = ui.Button("WizardCharacterAvatars", T("Avatares de personajes", "Character avatars"), "collection", height: 56);
            var restore = ui.Button("WizardRestore", T("Restaurar respaldo", "Restore backup"), "backup", height: 56);
            restore.Visible = !newProfile && (previous is null || repeat);
            foreach (var button in new[] { choose, characters, restore })
                more.AddChild(button);
            void Take(ProfileAvatar picked)
            {
                avatar = picked;
                PaintAvatar();
            }
            choose.Pressed += () => ShowAvatarPicker(nameDraft, avatar, Take, choose);
            characters.Pressed += () => ShowCharacterAvatars(avatar, Take, characters);
            restore.Pressed += () => ShowDataTools(previous);
            void PaintAvatar()
            {
                foreach (var (preset, tile, hex) in tiles)
                {
                    bool chosen = preset.Key == avatar.Preset, focused = tile.HasFocus();
                    hex.Frame = chosen ? 20 : focused ? 14 : 8;
                    hex.FrameColor = chosen ? focused ? ui.Main : ui.FocusRing : focused ? ui.Main : ui.Edge;
                    hex.QueueRedraw();
                }
                PaintProfile(profilePanel, "");
            }
            PaintAvatar();
            var exit = previous is null && back is null ? ui.Button("WizardExit", T("Salir", "Exit"), "prism-exit", height: 60, size: 22, padLeft: 20, padRight: 28)
                : ui.Back_("WizardLeave", T("Volver", "Back"));
            exit.Pressed += () =>
            {
                if (leave is not null)
                    leave();
                else
                    QuitWithFade();
            };
            var next = NextButton();
            exit.Visible = !revising;
            column.AddChild(Footer(exit, next));
            focusProfile = target =>
            {
                SetFocusRows(target ?? (name.Editable ? name : language.Options[language.Selected]), [name, .. language.Options], tiles.Take(6).Select(tile => tile.Tile),
                    tiles.Skip(6).Select(tile => tile.Tile), [choose, characters, restore], [exit, next]);
                (target ?? (name.Editable ? name : language.Options[language.Selected])).GrabFocus();
            };
        }

        // LB / RB and Q / E: the next interface, or the next option of the panel at the left.
        Action<int>? step = null;

        // The button that saves: the one of the last step, or of the only page.
        Button save = null!;

        // ---- 2. Interfaces ----
        Action focusInterfaces = () => { };
        void BuildInterfaces()
        {
            var page = Page(1);
            var facet = new PrismFacets(ui, 1680, 1050).Face(ui.Contrast ? ui.Back : new Color("#211B38"), 456, 466, 0, 203, 0, 0, 1263, 0);
            page.AddChild(facet);
            facet.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            // With large texts the title takes the room of the line under it, which keeps the usual size.
            float small = Math.Max(1, ui.TextScale / 1.1f);
            if (!onlyInterfaces)
                ui.Pin(page, Steps(1), 72, 44, 72, null);
            ui.Pin(page, ui.Label(T("Elige tus interfaces", "Choose your interfaces"), 50, 700, line: 64, name: "WizardTitle"), 72, 108, 72, null);
            ui.Pin(page, ui.Label(T("Activa las que quieras usar y prueba cada una con su vista previa real. Siempre podrás cambiar de interfaz desde el menú universal.",
                "Enable the ones you want and try each with its real preview. You can always switch interface from the universal menu."), 21 / small, 400, ui.Dim, 32 / small, cut: true, name: "WizardSubtitle"),
                72, ui.TextScale > 1 ? 108 + 64 * ui.TextScale : 178, 72, null);
            var large = new PrismPicture(ui, null, 768, 432, 20);
            large.Edge(6, ui.Contrast ? ui.Edge : new Color("#AA8DF0"));
            ui.At(page, large, 72, 238, 768, 432);
            var side = ui.Column();
            ui.Pin(page, side, 896, 238, 72, null);
            side.CustomMinimumSize = new Vector2(0, ui.Px(432));
            var title = ui.Label("", 46, 700, line: 58, cut: true, name: "WizardInterfaceName");
            side.AddChild(title);
            side.AddChild(ui.Gap(8));
            var about = ui.Label("", 22, 400, ui.Dim, 34, wrap: true, name: "WizardInterfaceAbout");
            side.AddChild(about);
            side.AddChild(PrismUi.Spring(vertical: true));
            // With large texts the three rows are lower, so they stay over the strip.
            float rowHeight = ui.TextScale > 1.2f ? 62 : 76;
            var use = new PrismToggle(ui, "WizardUse", T("Usar esta interfaz", "Use this interface"), null, false, rowHeight, 23, 22, 500);
            var begin = new PrismCard("WizardStartup", ui.Px(rowHeight));
            ui.Paint(begin, ui.Card, ui.Edge, ui.Text);
            begin.Pad(ui, 22, 8, 22, 8);
            var beginRow = ui.Row(18);
            begin.Content.AddChild(beginRow);
            beginRow.AddChild(ui.Label(T("Abrir PRISM aquí", "Open PRISM here"), 23, 500, cut: true));
            var badge = ui.Panel(Colors.Transparent, 12, 2, ui.Edge, 14);
            badge.CustomMinimumSize = new Vector2(0, ui.Ph(44));
            badge.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var badgeRow = ui.Row(8);
            badge.AddChild(badgeRow);
            var star = ui.Icon("prism-star", 22);
            badgeRow.AddChild(star);
            var badgeText = ui.Label("", 18, 500);
            badgeRow.AddChild(badgeText);
            beginRow.AddChild(badge);
            var preview = ui.Centered("WizardPreview", T("Vista previa", "Preview"), "prism-play", rowHeight, 23, 22, 18);
            ui.Paint(preview, ui.Card, ui.Contrast ? ui.Edge : new Color("#AA8DF0"), ui.Text);
            foreach (Control row in new Control[] { use, begin, preview })
            {
                if (side.GetChild(-1) != row && row != use)
                    side.AddChild(ui.Gap(ui.TextScale > 1.2f ? 8 : 14));
                side.AddChild(row);
            }
            // The strip: as many interfaces as there are, and it moves sideways with the selection.
            var strip = ui.Scroll("WizardInterfaces", horizontal: true);
            ui.Pin(page, strip, 66, 698, 0, null);
            strip.OffsetBottom = ui.Px(698 + 196);
            // In a window too small for its texts, the strip goes under the options wherever they end.
            side.Resized += () =>
            {
                float top = Math.Max(ui.Px(698), ui.Px(238) + side.Size.Y + 2);
                (strip.OffsetTop, strip.OffsetBottom) = (top, top + ui.Px(196));
            };
            var thumbs = ui.Row(18);
            strip.AddChild(ui.Inset(thumbs, 6, 17, 72, 6));
            var cards = new List<(LauncherInterface Type, PrismCard Card, PrismPicture Picture, Control Tick, Control Star, Control Outline)>();
            foreach (var type in Interfaces)
            {
                var card = new PrismCard($"WizardCard{type}") { AccessibilityName = InterfaceName(type), CustomMinimumSize = ui.V(214, 0) };
                foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
                    card.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
                var column = ui.Column(8);
                card.Content.AddChild(column);
                var picture = new PrismPicture(ui, InterfacePicture(type), 214, 120, 12);
                column.AddChild(picture);
                if (InterfacePicture(type) is null)
                {
                    var sketch = new InterfaceSketch(type, ui.Stroke);
                    picture.AddChild(sketch);
                    sketch.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                }
                var outline = new Panel { MouseFilter = MouseFilterEnum.Ignore };
                picture.AddChild(outline);
                outline.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                var tick = new PrismHex(ui, 32, 36) { Whole = true, Fill = ui.Main, Icon = "prism-tick", IconSize = 20, IconColor = ui.Ink };
                ui.At(picture, tick, 174, 8, 32, 36);
                var name = ui.Row(8);
                column.AddChild(name);
                name.AddChild(ui.Label(InterfaceName(type), 20, 500, line: 28));
                var starts = ui.Icon("prism-star-full", 22, ui.Main);
                name.AddChild(starts);
                thumbs.AddChild(card);
                cards.Add((type, card, picture, tick, starts, outline));
                card.FocusEntered += () =>
                {
                    focusedInterface = type;
                    PaintInterfaces();
                };
                // On its own page, choosing an interface turns it on or off at once; in the steps it goes to its options.
                card.Pressed += () =>
                {
                    if (onlyInterfaces)
                        Use(!enabledInterfaces.HasFlag(type));
                    else
                        use.GrabFocus();
                };
            }
            void PaintInterfaces()
            {
                bool on = enabledInterfaces.HasFlag(focusedInterface), starts = startupChoice == focusedInterface;
                large.Show(InterfacePicture(focusedInterface));
                title.Text = InterfaceName(focusedInterface);
                about.Text = InterfaceAbout(focusedInterface);
                use.Set(on);
                badge.AddThemeStyleboxOverride("panel", ui.Box(Colors.Transparent, 12, 2, starts ? ui.Main : ui.Edge, 14));
                star.Texture = UniversalIcons.Get(starts ? "prism-star-full" : "prism-star", ui.Pi(22));
                star.Modulate = starts ? ui.Main : ui.Text;
                badgeText.Text = starts ? T("Inicio", "Startup") : T("Elegir", "Choose");
                badgeText.AddThemeColorOverride("font_color", starts ? ui.Main : ui.Text);
                foreach (var (type, card, picture, tick, own, outline) in cards)
                {
                    bool active = enabledInterfaces.HasFlag(type), front = type == focusedInterface;
                    tick.Visible = active;
                    own.Visible = type == startupChoice;
                    picture.Fade = active || front ? 1 : 0.6f;
                    var line = ui.Box(Colors.Transparent, front ? 16 : 14, front ? 5 : 2, front ? ui.FocusRing : ui.Edge);
                    line.DrawCenter = false;
                    line.SetExpandMarginAll(ui.Px(front ? 5 : 2));
                    outline.AddThemeStyleboxOverride("panel", line);
                    card.FocusNeighborTop = card.GetPathTo(preview);
                }
                // Up and down from the options go to the interface in view.
                var current = cards.First(each => each.Type == focusedInterface).Card;
                preview.FocusNeighborBottom = preview.GetPathTo(current);
            }
            use.Toggled += Use;
            void Use(bool on)
            {
                var changed = on ? enabledInterfaces | focusedInterface : enabledInterfaces & ~focusedInterface;
                // At least one stays; without the one that starts, the first active takes its place.
                if (changed == 0)
                    status.Text = T("Activa al menos una interfaz.", "Enable at least one interface.");
                else
                {
                    enabledInterfaces = changed;
                    status.Text = "";
                    if (!enabledInterfaces.HasFlag(startupChoice))
                        startupChoice = Interfaces.First(type => enabledInterfaces.HasFlag(type));
                }
                PaintInterfaces();
            }
            begin.Pressed += () =>
            {
                enabledInterfaces |= focusedInterface;
                startupChoice = focusedInterface;
                status.Text = "";
                PaintInterfaces();
            };
            preview.Pressed += () => ShowInterfacePreview(focusedInterface, editing, display, preview, chosen =>
            {
                enabledInterfaces |= chosen;
                focusedInterface = chosen;
                status.Text = "";
                PaintInterfaces();
            });
            var before = PreviousButton();
            var next = NextButton();
            if (onlyInterfaces)
            {
                before = ui.Back_("WizardPrevious", T("Cancelar", "Cancel"));
                before.Pressed += () => leave?.Invoke();
                next = save = ui.Button("WizardSave", T("Guardar", "Save"), "prism-tick", PrismButton.Main, 60, 22, 22, padLeft: 28, padRight: 34);
                save.Pressed += Save;
            }
            ui.Pin(page, Footer(before, next), 72, null, 72, 82);
            PaintInterfaces();
            SetFocusRows(next, [use], [begin], [preview], cards.Select(card => card.Card), [before, next]);
            PaintInterfaces();
            focusInterfaces = () => cards.First(card => card.Type == focusedInterface).Card.GrabFocus();
            step = by => cards[Math.Clamp(cards.FindIndex(card => card.Type == focusedInterface) + by, 0, cards.Count - 1)].Card.GrabFocus();
        }

        // ---- 3. Appearance and content ----
        Action focusContent = () => { };
        void BuildContent()
        {
            var page = Page(2);
            var panel = new Control { MouseFilter = MouseFilterEnum.Ignore };
            ui.Pin(page, panel, 0, 0, null, 0);
            panel.OffsetRight = ui.Px(ui.SideWidth);
            var facets = new PrismFacets(ui, 440, 1050).Face(ui.PanelMid, 0, 0, 440, 0, 440, 1050, 0, 1050).Face(ui.PanelLight, 220, 800, 0, 673, 0, 0, 440, 0, 440, 673)
                .Face(ui.PanelDark, 220, 800, 440, 673, 440, 1050, 220, 1050).Edge(ui.Stroke, 3, 0, 673, 220, 800, 440, 673).Edge(ui.Stroke, 3, 220, 800, 220, 1050);
            panel.AddChild(facets);
            facets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var left = ui.Column();
            ui.Pin(panel, left, 24, 48, 24, null);
            left.AddChild(ui.Inset(ui.Label(T("Apariencia y contenido", "Appearance and content"), 40, 700, line: 50, wrap: true, name: "WizardTitle"), 24, 0, 24, 0));
            left.AddChild(ui.Gap(32));
            var tabs = ui.Column(10);
            left.AddChild(tabs);
            string SourcesText() => metadata.Sources.HasFlag(MetadataSources.LocalLibrary) && metadata.Sources.HasFlag(MetadataSources.Wikidata)
                ? T("Biblioteca local y Wikidata", "Local library and Wikidata") : metadata.Sources.HasFlag(MetadataSources.LocalLibrary) ? T("Biblioteca local", "Local library") : "Wikidata";
            int Allowed() => WizardKinds.Count(kind => ResourceStore.Uses(enabledInterfaces, kind) && resourceSettings.Includes(kind));
            string[] About() =>
            [
                T($"Texto al {display.TextPercent} %", $"Text at {display.TextPercent}%") + $" · {FpsText(display.Fps)}\n" + (display.HighContrast ? T("Alto contraste", "High contrast") : T("Contraste normal", "Normal contrast"))
                    + (display.ReduceMotion ? T(", sin animaciones", ", no animations") : T(", con animaciones", ", with animations")),
                ModeName(resourceSettings.Mode) + "\n" + T($"{Allowed()} de {WizardKinds.Length} tipos de recurso", $"{Allowed()} of {WizardKinds.Length} kinds"),
                ModeLabel(metadata.Mode) + "\n" + SourcesText()
            ];
            var tab = new List<PrismCard>
            {
                ui.Choice("WizardAppearance", T("Apariencia", "Appearance"), About()[0], false, "palette", tab: true),
                ui.Choice("WizardResources", T("Recursos y descargas", "Resources and downloads"), About()[1], false, "image", tab: true)
            };
            if (withMetadata)
                tab.Add(ui.Choice("WizardMetadata", T("Metadatos", "Metadata"), About()[2], false, "document", tab: true));
            section = Math.Min(section, tab.Count - 1);
            foreach (var each in tab)
                tabs.AddChild(each);
            void RefreshTabs()
            {
                for (int index = 0; index < tab.Count; index++)
                {
                    tab[index].GetNode<Label>(tab[index].GetPathTo(FindChildrenIn<Label>(tab[index]).First(label => label.Name == "About"))).Text = About()[index];
                    ui.MarkCard(tab[index], index == section, Colors.Transparent, border: false);
                }
            }

            var column = RightColumn(page, ui.SideWidth, 56, 48);
            column.AddChild(Steps(2));
            column.AddChild(ui.Gap(36));
            var heading = ui.Label("", 44, 700, line: 56, name: "WizardSection");
            column.AddChild(heading);
            column.AddChild(ui.Gap(18));
            var scroll = ui.Scroll("WizardScroll2", bar: false);
            column.AddChild(ScrollRoom(ui, scroll));
            var holder = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            scroll.AddChild(holder);
            var before = PreviousButton();
            var next = NextButton();
            column.AddChild(Footer(before, next));
            var rows = new List<IEnumerable<Control?>>();
            // The kinds of resource are a grid with cards that cannot be chosen: they have their own ways.
            Action? wireKinds = null;
            void Open(int index)
            {
                section = index;
                foreach (var old in holder.GetChildren())
                {
                    holder.RemoveChild(old);
                    old.QueueFree();
                }
                rows.Clear();
                wireKinds = null;
                heading.Text = index switch { 0 => T("Apariencia", "Appearance"), 1 => T("Recursos y descargas", "Resources and downloads"), _ => T("Metadatos", "Metadata") };
                Control body = index switch { 0 => AppearanceSection(), 1 => ResourcesSection(), _ => MetadataSection() };
                var inset = ui.Inset(body, 6, 6, 6, 6);
                SetWide(inset);
                holder.AddChild(inset);
                scroll.ScrollVertical = 0;
                RefreshTabs();
                Wire();
            }
            void Wire()
            {
                SetFocusRows(next, [.. rows, [before, next]]);
                wireKinds?.Invoke();
                foreach (var each in tab)
                {
                    int own = tab.IndexOf(each);
                    each.FocusNeighborTop = each.GetPathTo(tab[Math.Max(0, own - 1)]);
                    each.FocusNeighborBottom = each.GetPathTo(own < tab.Count - 1 ? tab[own + 1] : before.Visible ? before : next);
                    each.FocusNeighborLeft = each.GetPathTo(each);
                    each.FocusNeighborRight = each.GetPathTo(rows.SelectMany(row => row).First(control => control is { FocusMode: FocusModeEnum.All })!);
                }
                foreach (var row in rows)
                    if (row.FirstOrDefault() is { } first)
                        first.FocusNeighborLeft = first.GetPathTo(tab[section]);
                before.FocusNeighborLeft = before.GetPathTo(tab[section]);
                if (!before.Visible)
                    next.FocusNeighborLeft = next.GetPathTo(tab[section]);
            }
            for (int index = 0; index < tab.Count; index++)
            {
                int own = index;
                tab[index].Pressed += () => Open(own);
            }

            Control AppearanceSection()
            {
                var body = ui.Row(ui.TextScale > 1.2f ? 14 : 36, "WizardAppearanceSection");
                var options = ui.Column(20);
                options.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                body.AddChild(options);
                var preset = new PrismSegments(ui, "AppearancePreset", [T("Estándar", "Standard"), T("Lectura", "Reading"), T("Bajo consumo", "Low power"), T("Personalizado", "Custom")], 0);
                options.AddChild(ui.Field(T("Preajuste", "Preset"), preset));
                var text = new PrismSegments(ui, "AppearanceText", [.. TextSizes.Select(value => $"{value} %")], 0);
                options.AddChild(ui.Field(T("Tamaño del texto", "Text size"), text));
                var fps = new PrismSegments(ui, "AppearanceFps", [.. FrameRates.Select(value => value == 0 ? T("Ilimitado", "Unlimited") : value.ToString())], 0);
                options.AddChild(ui.Field(T("Límite de FPS", "FPS limit"), fps));
                var contrast = new PrismToggle(ui, "AppearanceContrast", T("Alto contraste", "High contrast"), T("Fondo negro, texto blanco y foco amarillo.", "Black background, white text and yellow focus."), false);
                options.AddChild(contrast);
                var motion = new PrismToggle(ui, "AppearanceMotion", T("Reducir movimiento", "Reduce motion"), T("Quita las animaciones de los menús.", "Removes the animations of the menus."), false);
                options.AddChild(motion);
                var sample = new PanelContainer { Name = "AppearanceSample", ClipContents = true, CustomMinimumSize = ui.V(ui.TextScale > 1.2f ? 230 : 420, 596), SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore };
                body.AddChild(sample);
                void Paint()
                {
                    int at = System.Array.IndexOf(AppearancePresets, display);
                    preset.Select(at < 0 ? AppearancePresets.Length : at);
                    text.Select(System.Array.IndexOf(TextSizes, display.TextPercent));
                    fps.Select(System.Array.IndexOf(FrameRates, display.Fps));
                    contrast.Set(display.HighContrast);
                    motion.Set(display.ReduceMotion);
                    foreach (var old in sample.GetChildren())
                    {
                        sample.RemoveChild(old);
                        old.QueueFree();
                    }
                    bool strong = display.HighContrast;
                    // The sample shows the draft: its own text size, whatever the one of the screen.
                    float own = display.TextPercent / 100f / ui.TextScale;
                    sample.AddThemeStyleboxOverride("panel", ui.Box(strong ? Colors.Black : ui.Card, 18, 2, strong ? Colors.White : ui.Edge));
                    var stack = ui.Column();
                    sample.AddChild(stack);
                    var picture = new PrismPicture(ui, InterfacePicture(LauncherInterface.Grid), 0, 0, 16) { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill, Top = 0, FlatFoot = true };
                    stack.AddChild(picture);
                    var words = ui.Column(10);
                    stack.AddChild(ui.Inset(words, 24, 22, 24, 24));
                    var dim = strong ? Colors.White : ui.Dim;
                    words.AddChild(ui.Label("Hollow Knight", 32 * own, 700, Colors.White, 40 * own));
                    words.AddChild(ui.Label(T("Así se leerán los textos de PRISM.", "This is how the texts of PRISM will read."), 20 * own, 400, dim, 28 * own, wrap: true));
                    var play = ui.Panel(strong ? new Color("#FFFF00") : ui.Main, 12, padX: 28, padY: 13);
                    play.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
                    play.AddChild(ui.Label(T("Jugar", "Play"), 20 * own, 700, strong ? Colors.Black : new Color("#13111E")));
                    words.AddChild(play);
                    words.AddChild(ui.Label($"{FpsText(display.Fps)} · " + (display.ReduceMotion ? T("sin animaciones", "no animations") : T("con animaciones", "with animations")), 16, 400, dim, 22));
                    RefreshTabs();
                }
                preset.Picked += index =>
                {
                    if (index < AppearancePresets.Length)
                        display = AppearancePresets[index];
                    Paint();
                };
                text.Picked += index => { display = display with { TextPercent = TextSizes[index] }; Paint(); };
                fps.Picked += index => { display = display with { Fps = FrameRates[index] }; Paint(); };
                contrast.Toggled += on => { display = display with { HighContrast = on }; Paint(); };
                motion.Toggled += on => { display = display with { ReduceMotion = on }; Paint(); };
                Paint();
                rows.AddRange([preset.Options, text.Options, fps.Options, [contrast], [motion]]);
                return body;
            }

            Control ResourcesSection()
            {
                var body = ui.Column(20, "WizardResourcesSection");
                var modes = ui.Row(14);
                PrismCard[] cards =
                [
                    ui.Choice("ResourceModeOnDemand", ModeName(ResourceDownloadMode.OnDemand), T("Cada imagen se descarga cuando hace falta.", "Each picture is downloaded when it is needed."), false),
                    ui.Choice("ResourceModePrefetch", ModeName(ResourceDownloadMode.Prefetch), T("Se descarga todo por adelantado, en segundo plano.", "Everything is downloaded beforehand, in the background."), false)
                ];
                foreach (var card in cards)
                {
                    SetWide(card);
                    modes.AddChild(card);
                }
                body.AddChild(ui.Field(T("Modo de descarga", "Download mode"), modes));
                var caption = ui.Row(8);
                caption.AddChild(ui.Label(T("Qué se descarga", "What is downloaded"), 20, 700, ui.Soft, 28));
                var count = ui.Label("", 20, 500, ui.Faint, 28, name: "ResourceCount");
                caption.AddChild(count);
                var kinds = ui.Column(8);
                body.AddChild(kinds);
                kinds.AddChild(caption);
                var grid = new GridContainer { Name = "ResourceKinds", Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                grid.AddThemeConstantOverride("h_separation", ui.Pi(12));
                grid.AddThemeConstantOverride("v_separation", ui.Pi(12));
                kinds.AddChild(grid);
                var note_ = ui.Note("storage", T("Calculando espacio local…", "Calculating local storage…"), "LocalStorageEstimate");
                int estimate = 0;
                var types = new List<(ResourceKind Kind, PrismCard Card, PrismHex Hex, Label Title, Label Note)>();
                foreach (var kind in WizardKinds)
                {
                    var card = new PrismCard($"Resource{kind}", ui.Px(82)) { AccessibilityName = ResourceName(kind) };
                    SetWide(card);
                    card.Pad(ui, 16, 6, 14, 6);
                    var row = ui.Row(14);
                    card.Content.AddChild(row);
                    var hex = new PrismHex(ui, 48, 54) { Whole = true, Icon = ResourceIcon(kind), IconSize = 26 };
                    row.AddChild(hex);
                    var words = ui.Column();
                    words.Alignment = BoxContainer.AlignmentMode.Center;
                    SetWide(words);
                    row.AddChild(words);
                    var title = ui.Label(ResourceName(kind), 19, 700, line: 25, cut: true);
                    var note = ui.Label("", 15, 400, line: 20, cut: true);
                    words.AddChild(title);
                    words.AddChild(note);
                    grid.AddChild(card);
                    types.Add((kind, card, hex, title, note));
                    card.Pressed += () =>
                    {
                        resourceSettings = resourceSettings with { Kinds = resourceSettings.Kinds ^ ResourcePreferences.Bit(kind) };
                        Paint();
                    };
                }
                body.AddChild(note_);
                void Paint()
                {
                    for (int index = 0; index < cards.Length; index++)
                        ui.MarkCard(cards[index], (int)resourceSettings.Mode == index);
                    count.Text = T($"{Allowed()} de {WizardKinds.Length}", $"{Allowed()} of {WizardKinds.Length}");
                    foreach (var (kind, card, hex, title, note) in types)
                    {
                        bool used = ResourceStore.Uses(enabledInterfaces, kind), on = used && resourceSettings.Includes(kind);
                        card.Disabled = !used;
                        card.FocusMode = used ? FocusModeEnum.All : FocusModeEnum.None;
                        ui.Paint(card, on ? ui.CardOn : used ? ui.Card : ui.Window, on ? ui.Stroke : used ? ui.Edge : ui.EdgeLow, ui.Text, 14);
                        var ink = on ? ui.Text : used ? ui.Dim : ui.Fainter;
                        title.AddThemeColorOverride("font_color", ink);
                        note.AddThemeColorOverride("font_color", on ? ui.Soft : used ? ui.Dim : ui.Fainter);
                        note.Text = on ? T("Se descarga", "Downloaded") : used ? T("No se descarga", "Not downloaded")
                            : T("Solo la usa ", "Only used by ") + string.Join(T(" y ", " and "), Interfaces.Where(type => ResourceStore.Uses(type, kind)).Select(InterfaceName));
                        (hex.Fill, hex.IconColor) = (on ? ui.Main : ui.Muted, on ? ui.Ink : ink);
                        hex.QueueRedraw();
                    }
                    RefreshTabs();
                    _ = Estimate();
                }
                async Task Estimate()
                {
                    int current = ++estimate;
                    var (draft, interfaces) = (resourceSettings, enabledInterfaces);
                    string text;
                    try { text = await ResourceEstimate(editing, interfaces, draft); }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Setup storage estimate failed ({error.GetType().Name}).");
                        text = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
                    }
                    if (IsInstanceValid(note_) && current == estimate)
                        FindChildrenIn<Label>(note_).First().Text = text;
                }
                for (int index = 0; index < cards.Length; index++)
                {
                    int own = index;
                    cards[index].Pressed += () =>
                    {
                        resourceSettings = resourceSettings with { Mode = (ResourceDownloadMode)own };
                        Paint();
                    };
                }
                Paint();
                rows.Add(cards);
                rows.AddRange(types.Select(type => (Control)type.Card).Chunk(4).Select(row => row.Where(card => card.FocusMode == FocusModeEnum.All)).Where(row => row.Any()));
                wireKinds = () =>
                {
                    bool Free(int at) => at >= 0 && at < types.Count && types[at].Card.FocusMode == FocusModeEnum.All;
                    // Straight up or down when that card can be chosen; otherwise the nearest one of that line, then the next line.
                    int? Line(int from, int by)
                    {
                        for (int line = from / 4 + by; line >= 0 && line * 4 < types.Count; line += by)
                            if (Enumerable.Range(line * 4, 4).Where(Free).OrderBy(at => Math.Abs(at % 4 - from % 4)).Select(at => (int?)at).FirstOrDefault() is { } found)
                                return found;
                        return null;
                    }
                    for (int at = 0; at < types.Count; at++)
                    {
                        if (!Free(at))
                            continue;
                        var card = types[at].Card;
                        int line = at / 4 * 4;
                        int before_ = Enumerable.Range(line, at - line).Where(Free).DefaultIfEmpty(-1).Last(), after = Enumerable.Range(at + 1, line + 3 - at).Where(Free).DefaultIfEmpty(-1).First();
                        card.FocusNeighborLeft = card.GetPathTo(before_ < 0 ? tab[section] : types[before_].Card);
                        card.FocusNeighborRight = card.GetPathTo(after < 0 ? card : types[after].Card);
                        card.FocusNeighborTop = card.GetPathTo(Line(at, -1) is { } above ? types[above].Card : cards[at % 4 / 2]);
                        card.FocusNeighborBottom = card.GetPathTo(Line(at, 1) is { } below ? types[below].Card : at % 4 < 2 && before.Visible ? before : next);
                    }
                    for (int each = 0; each < cards.Length; each++)
                        if (Line(each * 2 - 4, 1) is { } first)
                            cards[each].FocusNeighborBottom = cards[each].GetPathTo(types[first].Card);
                    foreach (var (button, column) in new[] { (before, 0), (next, 3) })
                        if (Line(((types.Count + 3) / 4) * 4 + column, -1) is { } last)
                            button.FocusNeighborTop = button.GetPathTo(types[last].Card);
                };
                return body;
            }

            Control MetadataSection()
            {
                var body = ui.Column(24, "WizardMetadataSection");
                var when = ui.Row(14);
                MetadataMode[] order = [MetadataMode.Automatic, MetadataMode.OnRequest, MetadataMode.Disabled];
                string[] about = [T("Se busca al añadir un juego.", "Searches when a game is added."), T("Se busca cuando tú lo pides.", "Searches when you ask for it."), T("No se busca nada.", "Nothing is searched.")];
                var cards = order.Select((mode, index) => ui.Choice($"MetadataMode{mode}", ModeLabel(mode), about[index], false)).ToArray();
                foreach (var card in cards)
                {
                    SetWide(card);
                    when.AddChild(card);
                }
                body.AddChild(ui.Field(T("Cuándo buscar", "When to search"), when));
                var sources = ui.Row(14);
                var local = new PrismToggle(ui, "LocalSource", T("Biblioteca local", "Local library"), T("Propone fichas guardadas de otras ediciones.", "Suggests saved details of other editions."), false);
                var remote = new PrismToggle(ui, "WikidataSource", "Wikidata", T("Recibe el título de búsqueda.", "Receives the search title."), false);
                foreach (var toggle in new[] { local, remote })
                {
                    SetWide(toggle);
                    sources.AddChild(toggle);
                }
                body.AddChild(ui.Field(T("Fuentes activas", "Enabled sources"), sources));
                var priority = new PrismSegments(ui, "SourceOrder", [T("Biblioteca local primero", "Local library first"), T("Wikidata primero", "Wikidata first")], 0);
                body.AddChild(ui.Field(T("Orden de las sugerencias", "Suggestion order"), priority));
                body.AddChild(ui.Note("info", T("El ajuste es compartido por todos los perfiles. Tú confirmas cada coincidencia.", "Every profile shares this setting. You approve each match.")));
                void Paint()
                {
                    for (int index = 0; index < cards.Length; index++)
                        ui.MarkCard(cards[index], metadata.Mode == order[index]);
                    local.Set(metadata.Sources.HasFlag(MetadataSources.LocalLibrary));
                    remote.Set(metadata.Sources.HasFlag(MetadataSources.Wikidata));
                    priority.Select(metadata.PreferLocal ? 0 : 1);
                    priority.Enable(metadata.Sources == (MetadataSources.LocalLibrary | MetadataSources.Wikidata));
                    RefreshTabs();
                }
                void Source(MetadataSources source, bool on)
                {
                    var changed = on ? metadata.Sources | source : metadata.Sources & ~source;
                    status.Text = changed == 0 ? T("Selecciona al menos una fuente.", "Select at least one source.") : "";
                    if (changed != 0)
                        metadata = metadata with { Sources = changed };
                    Paint();
                    rows[2] = priority.Options.Where(option => option.FocusMode == FocusModeEnum.All);
                    Wire();
                }
                for (int index = 0; index < cards.Length; index++)
                {
                    int own = index;
                    cards[index].Pressed += () => { metadata = metadata with { Mode = order[own] }; Paint(); };
                }
                local.Toggled += on => Source(MetadataSources.LocalLibrary, on);
                remote.Toggled += on => Source(MetadataSources.Wikidata, on);
                priority.Picked += index => { metadata = metadata with { PreferLocal = index == 0 }; Paint(); };
                Paint();
                rows.AddRange([cards, [local, remote], priority.Options.Where(option => option.FocusMode == FocusModeEnum.All)]);
                return body;
            }
            Open(section);
            focusContent = () => tab[section].GrabFocus();
            step = by =>
            {
                int to = Math.Clamp(section + by, 0, tab.Count - 1);
                if (to != section)
                    Open(to);
                tab[to].GrabFocus();
            };
        }

        // ---- 4. Summary ----
        void BuildDone()
        {
            var page = Page(3);
            var panel = ProfilePanel(page, 830);
            panel.Avatar.Name = "WizardSummaryAvatar";
            PaintProfile(panel, T($"Empieza en {InterfaceName(startupChoice)}", $"Starts in {InterfaceName(startupChoice)}"));
            var column = RightColumn(page, 600, 72, 56);
            column.AddChild(Steps(3));
            column.AddChild(ui.Gap(44));
            column.AddChild(ui.Label(T("Todo listo", "All set"), 50, 700, line: 64, name: "WizardTitle"));
            column.AddChild(ui.Gap(8));
            column.AddChild(ui.Label(T("Revisa tu elección y guarda el perfil.", "Check your choices and save the profile."), 21, 400, ui.Dim, 32, name: "WizardSubtitle"));
            column.AddChild(ui.Gap(22));
            var scroll = ui.Scroll("WizardScroll3", bar: false);
            column.AddChild(ScrollRoom(ui, scroll));
            var summary = ui.Column(14, "WizardSummary");
            SetWide(summary);
            var inset = ui.Inset(summary, 6, 6, 6, 6);
            SetWide(inset);
            scroll.AddChild(inset);
            var facts = new List<Control>();
            void Revise(int index)
            {
                revising = true;
                ShowPage(index);
            }
            PrismCard Fact(string name, string icon, string caption, string value, Action change)
            {
                var card = new PrismCard(name, ui.Px(84)) { AccessibilityName = T("Cambiar ", "Change ") + caption };
                ui.Paint(card, ui.Card, ui.EdgeLow, ui.Text, 16);
                card.Pad(ui, 18, 8, 22, 8);
                var row = ui.Row(18);
                card.Content.AddChild(row);
                row.AddChild(new PrismHex(ui, 48, 54) { Whole = true, Fill = ui.Badge, Icon = icon, IconSize = 26, IconColor = ui.Text });
                var words = ui.Column();
                words.Alignment = BoxContainer.AlignmentMode.Center;
                SetWide(words);
                row.AddChild(words);
                words.AddChild(ui.Label(caption, 17, 400, ui.Faint, 23));
                words.AddChild(ui.Label(value, 22, 700, line: 30, cut: true));
                row.AddChild(ui.Icon("edit", 24, ui.Faint));
                card.Pressed += change;
                facts.Add(card);
                return card;
            }
            void ToSection(int index)
            {
                section = index;
                Revise(2);
            }
            summary.AddChild(Fact("WizardFactLanguage", "globe", T("Idioma", "Language"), _language == LauncherLanguage.Spanish ? "Español" : "English", () => Revise(0)));
            var active = Interfaces.Where(type => enabledInterfaces.HasFlag(type)).ToList();
            var chosen = new PrismCard("WizardFactInterfaces") { AccessibilityName = T("Cambiar interfaces", "Change interfaces") };
            ui.Paint(chosen, ui.Card, ui.EdgeLow, ui.Text, 16);
            chosen.Pad(ui, 18, 16, 22, 18);
            var stack = ui.Column(10);
            chosen.Content.AddChild(stack);
            var top = ui.Row(18);
            stack.AddChild(top);
            top.AddChild(ui.Label(active.Count == 1 ? T("1 interfaz activa", "1 active interface") : T($"{active.Count} interfaces activas", $"{active.Count} active interfaces"), 17, 400, ui.Faint, 23, cut: true));
            top.AddChild(ui.Icon("edit", 24, ui.Faint));
            var pictures = ui.Row(16);
            stack.AddChild(pictures);
            // The one that starts always among the ones in view; from five on, three and how many more.
            var shown = (active.Count > 4 ? active.OrderByDescending(type => type == startupChoice).Take(3) : active).ToList();
            foreach (var type in shown)
            {
                bool starts = type == startupChoice;
                var tile = ui.Column(8);
                tile.Name = $"WizardChosen{type}";
                pictures.AddChild(tile);
                var picture = new PrismPicture(ui, InterfacePicture(type), 210, 118, 12);
                picture.Edge(3, starts ? ui.Main : ui.Edge);
                tile.AddChild(picture);
                var name = ui.Row(8);
                tile.AddChild(name);
                name.AddChild(ui.Label(InterfaceName(type), 20, 700, line: 28));
                if (starts)
                    name.AddChild(ui.Icon("prism-star-full", 20, ui.Main));
            }
            if (active.Count > 4)
            {
                var rest = ui.Column(8);
                pictures.AddChild(rest);
                var box = ui.Panel(ui.Muted, 12, 3, ui.Edge);
                box.CustomMinimumSize = ui.V(210, 118);
                box.AddChild(ui.Label($"+{active.Count - 3}", 40, 700, ui.Soft, align: HorizontalAlignment.Center));
                rest.AddChild(box);
                rest.AddChild(ui.Label(T("Otras interfaces", "Other interfaces"), 20, 700, line: 28));
            }
            chosen.Pressed += () => Revise(1);
            facts.Add(chosen);
            summary.AddChild(chosen);
            summary.AddChild(Fact("WizardFactAppearance", "palette", T("Apariencia", "Appearance"), T($"Texto al {display.TextPercent} %", $"Text at {display.TextPercent}%") + $" · {FpsText(display.Fps)} · "
                + (display.HighContrast ? T("Alto contraste", "High contrast") : T("Contraste normal", "Normal contrast")) + (display.ReduceMotion ? T(" · Menos movimiento", " · Reduced motion") : ""), () => ToSection(0)));
            int kinds = WizardKinds.Count(kind => ResourceStore.Uses(enabledInterfaces, kind) && resourceSettings.Includes(kind));
            summary.AddChild(Fact("WizardFactResources", "image", T("Recursos y descargas", "Resources and downloads"),
                $"{ModeName(resourceSettings.Mode)} · " + T($"{kinds} de {WizardKinds.Length} tipos", $"{kinds} of {WizardKinds.Length} kinds"), () => ToSection(1)));
            if (withMetadata)
                summary.AddChild(Fact("WizardFactMetadata", "document", T("Metadatos", "Metadata"), ModeLabel(metadata.Mode), () => ToSection(2)));
            var before = PreviousButton();
            save = ui.Button("WizardSave", T("Guardar perfil", "Save profile"), "prism-tick", PrismButton.Main, 64, 24, 26, padLeft: 32, padRight: 40, radius: 16);
            save.Pressed += Save;
            column.AddChild(Footer(before, save));
            SetFocusRows(save, [.. facts.Select(fact => (IEnumerable<Control?>)[fact]), [before, save]]);
        }

        _wizardShowPage = index => ShowPage(index, focus: false);
        screen.AddChild(new ScreenInput
        {
            Name = "WizardInput",
            Handler = input =>
            {
                if (step is not { } move || _windowLayer.Count > 0 || !screen.IsVisibleInTree() || GetViewport().GuiGetFocusOwner() is LineEdit || PairStep(input) is not (var by and not 0))
                    return;
                GetViewport().SetInputAsHandled();
                move(by);
            }
        });
        _screenHints = () =>
        {
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            var hints = new List<ControlHint> { new(controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter", T("Confirmar", "Confirm"), null) };
            if (step is { } move)
                hints.Add(new(PairKeys("Q", "E"), page == 1 ? T("Cambiar de interfaz", "Change interface") : T("Cambiar de apartado", "Change section"), () => move(1)));
            if (_back is { } goBack)
                hints.Add(new(controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc", revising ? T("Volver al resumen", "Back to summary") : T("Volver", "Back"), goBack));
            return hints;
        };

        void ShowPage(int index, bool focus = true)
        {
            index = Math.Clamp(index, 0, 3);
            page = index;
            status.Text = "";
            screen.SetMeta("step", index + 1);
            // Back goes to the previous step; on the first one it leaves (when there is somewhere to go back to).
            revising &= index < 3;
            step = null;
            _back = onlyInterfaces ? leave : revising ? () => ShowPage(3) : index > 0 ? () => ShowPage(page - 1) : leave;
            switch (index)
            {
                case 0: BuildProfile(); break;
                case 1: BuildInterfaces(); break;
                case 2: BuildContent(); break;
                default: BuildDone(); break;
            }
            // One step at a time: the others are built again, with the draft, when they are shown.
            for (int each = 0; each < 4; each++)
                if (each != index && pages[each] is { } other)
                {
                    pages[each] = null;
                    board.RemoveChild(other);
                    other.QueueFree();
                }
            pages[index]!.Visible = true;
            RefreshInputHints();
            if (!focus)
                return;
            switch (index)
            {
                case 0: focusProfile(null); break;
                case 1: focusInterfaces(); break;
                case 2: focusContent(); break;
                default: save.GrabFocus(); break;
            }
        }

        void Save()
        {
            if (string.IsNullOrWhiteSpace(nameDraft))
            {
                ShowPage(0);
                status.Text = T("Escribe un nombre para el perfil.", "Enter a profile name.");
                return;
            }
            var updated = new ProfileSettings(_language, enabledInterfaces, startupChoice) { Display = display, Resources = resourceSettings, Intros = editing?.Settings.Intros ?? true };
            if (editing is not null && ResourceKinds.Any(kind => settings.Resources.Allows(settings.Interfaces, kind)
                && !updated.Resources.Allows(updated.Interfaces, kind)))
                ConfirmDisabledResources(Persist, save);
            else
                Persist(false);

            void Persist(bool cleanDisabled)
            {
                try
                {
                    MetadataPreferences? selected = metadata == originalMetadata ? null : metadata;
                    if (editing is null)
                    {
                        long id = _store.CreateAndActivate(nameDraft, updated, metadataPreferences: selected);
                        if (avatar != ProfileAvatar.Initial)
                            _store.SetAvatar(id, avatar);
                        _music.Stop();
                        _music.LoadPreferences();
                    }
                    else
                    {
                        _store.UpdateSettings(editing.Id, updated, cleanDisabled, metadataPreferences: selected);
                        if (!ReferenceEquals(avatar, originalAvatar))
                            _store.SetAvatar(editing.Id, avatar);
                    }
                    var active = _store.GetActiveProfile()!;
                    _wizardShowPage = null;
                    // Leaving Settings never goes back to an interface just turned off, but to the startup one.
                    if (editing is not null && _lastInterfaceType is { } last && !updated.Interfaces.HasFlag(last))
                    {
                        _lastInterfaceReturn = () => ShowStartupInterface(_store.GetActiveProfile() ?? active);
                        _menuReturn = null;
                        if (_settingsExit is not null)
                            _settingsExit = (_lastInterfaceReturn, null);
                    }
                    if (editing is null)
                        ShowStartupInterface(active);
                    else
                        ReturnToLauncher(active);
                }
                catch (Exception error)
                {
                    GD.PushError($"Profile save failed ({error.GetType().Name}).");
                    status.Text = T("No se pudo guardar el perfil.", "Could not save the profile.");
                }
            }
        }

        ShowPage(onlyInterfaces ? 1 : 0);
    }

    private string FpsText(int fps) => fps == 0 ? T("FPS sin límite", "No FPS limit") : $"{fps} FPS";

    private string ModeName(ResourceDownloadMode mode) => mode == ResourceDownloadMode.OnDemand ? T("Bajo demanda", "On demand") : T("Descarga anticipada", "Prefetch");

    /// <summary>Puts an avatar in a hexagon: its picture, the initial of the name on its colour, or a figure without a name.</summary>
    private void FillAvatar(PrismUi ui, PrismHex hex, ProfileAvatar avatar, string name, float height)
    {
        (hex.Picture, hex.Icon, hex.Letter, hex.FillEnd) = (null, null, null, null);
        if (AvatarPresets.FirstOrDefault(preset => preset.Key == avatar.Preset) is { } own)
            (hex.Fill, hex.FillEnd, hex.Icon) = (own.Top, own.Bottom, own.Icon);
        else if (AvatarTexture(avatar, ui.Pi(height), 0) is { } picture)
            hex.Picture = picture;
        else if (name.Trim().Length > 0)
            (hex.Fill, hex.Letter, hex.LetterSize) = (AvatarColor(name), Initial(name), height * 0.375f);
        else
            (hex.Fill, hex.Icon) = (ui.Contrast ? ui.Muted : new Color("#3A2E63"), "user");
        hex.QueueRedraw();
    }

    /// <summary>What the resources of a draft take on disk and what is queued for them, read in the background.</summary>
    private async Task<string> ResourceEstimate(LauncherProfile? profile, LauncherInterface interfaces, ResourcePreferences draft)
    {
        var (usage, remaining, unknown, count) = await Task.Run(() =>
        {
            var usage = _database.Resources.Usage(interfaces, preferences: draft);
            var pending = profile is null ? [] : _database.Downloads.List(profile)
                .Where(item => draft.Allows(interfaces, item.Kind)).ToArray();
            long remaining = pending.Sum(item => Math.Max(0, (item.TotalBytes ?? 0) - item.ReceivedBytes));
            return (usage, remaining, pending.Count(item => item.TotalBytes is null), pending.Length);
        });
        string used = T($"Espacio local: {FormatUsage(usage)}", $"Local storage: {FormatUsage(usage)}");
        return used + "\n" + (count == 0 ? T("Sin descargas en cola para esta selección.", "No queued downloads for this selection.")
            : T($"Cola: {FormatBytes(remaining)} pendientes de tamaño conocido · Sin tamaño: {unknown}",
                $"Queue: {FormatBytes(remaining)} remaining of known size · Unknown size: {unknown}"));
    }
}
