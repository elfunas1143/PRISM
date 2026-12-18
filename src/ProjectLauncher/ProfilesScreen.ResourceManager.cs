using Godot;
using ProjectLauncher.Core;
using System.IO;

/// <summary>
/// The resource manager (R7, revised after the user's review): a full-screen view, not a floating window. A breadcrumb
/// and the game's title, one card per resource the physical format has (with its current image) and the lock of the
/// game; on the left, what the game wears now («En tu estante», with where it came from and its neighbours' spines);
/// on the right, every version the providers found, the best match first, with region, type, provider and quality,
/// filters, the enlarged preview that compares, and the confirmation before replacing. «Conjuntos» applies a whole
/// edition (front, back, spine and discs of one region) at once. The provider settings live in the universal menu.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>A place the manager can fill: a game resource (a disc by its number) or an artwork of a soundtrack album.</summary>
    private sealed record ManagerTarget(string Name, ArtworkRequest Request, float Aspect, bool Round, ArtworkQuery Query,
        Func<Texture2D?> Current, Func<bool> HasCurrent, Action<string, Stream, string?, ResourceOrigin?> Store, Action? Remove,
        Func<ResourceOrigin?> Origin, string? Note = null, bool OnShelf = false)
    {
        /// <summary>The game's resources that using this one removes: a full cover and its front, spine and back exclude each other.</summary>
        public Func<IReadOnlyList<ResourceKind>>? Displaced { get; init; }
        /// <summary>The share of a full cover's width this part takes, to offer full covers here (0: not offered).</summary>
        public float WholeShare { get; init; }
        /// <summary>Whether the part is the right side of a full cover (the front) or the left one (the back).</summary>
        public bool WholeOnRight { get; init; }
        /// <summary>Album art: whether the image in use was set by the automatic search (not the user's choice).</summary>
        public Func<bool>? IsAutomatic { get; init; }
        /// <summary>Album art: the automatic choice for this part (it stops being the user's), and for the whole album.</summary>
        public Func<CancellationToken, Task<string>>? Automatic { get; init; }
        public Func<CancellationToken, Task<string>>? AutomaticAlbum { get; init; }
    }

    /// <summary>A full cover replaces its front, spine and back, and each of those replaces the full cover.</summary>
    private static ResourceKind[] CoverRivals(ResourceKind kind) => kind switch
    {
        ResourceKind.FullCover => [ResourceKind.FrontCover, ResourceKind.Spine, ResourceKind.BackCover],
        ResourceKind.FrontCover or ResourceKind.BackCover or ResourceKind.Spine => [ResourceKind.FullCover],
        _ => []
    };

    /// <summary>«la portada, el lomo y la contraportada»: the resources a change removes, for its confirmation.</summary>
    private string DisplacedText(IReadOnlyList<ResourceKind> kinds)
    {
        var names = kinds.Select(kind => kind switch
        {
            ResourceKind.FrontCover => T("la portada", "the front cover"),
            ResourceKind.Spine => T("el lomo", "the spine"),
            ResourceKind.BackCover => T("la contraportada", "the back cover"),
            ResourceKind.FullCover => T("la carátula completa", "the full cover"),
            _ => ResourceName(kind)
        }).ToList();
        string joined = names.Count <= 1 ? names.FirstOrDefault() ?? ""
            : string.Join(", ", names.Take(names.Count - 1)) + T(" y ", " and ") + names[^1];
        return names.Count == 1 ? T($"Al aplicarla se eliminará {joined} que ya descargaste.", $"Applying it removes {joined} you already downloaded.")
            : T($"Al aplicarla se eliminarán {joined} que ya descargaste.", $"Applying it removes {joined} you already downloaded.");
    }

    /// <summary>Whether a tab of the manager has its image, and who chose it.</summary>
    private enum ManagerTabState { None, Missing, Present, Automatic, Chosen }

    /// <summary>The interface whose categories the manager shows (all by default); kept for the session.</summary>
    private LauncherInterface _resourceInterfaceFilter = LauncherInterface.All;

    /// <summary>The regression replaces the file browser of «From a file…» with this.</summary>
    private Func<string?>? _resourceFileOverride;

    /// <summary>The regression and the gallery replace the network with these (they never reach a real provider).</summary>
    private Func<ArtworkQuery, ArtworkRequest, ArtworkSearchResult>? _artworkSearchOverride;
    private Func<ArtworkCandidate, bool, (byte[] Bytes, string Extension)>? _artworkFetchOverride;
    private Func<ArtworkQuery, IReadOnlyList<ArtworkSet>>? _artworkSetsOverride;

    private static readonly string[] DisplayConsoles =
    [
        "PlayStation", "PlayStation 2", "PlayStation 3", "PlayStation 4", "PlayStation 5", "PSP", "PlayStation Vita",
        "Nintendo 64", "GameCube", "Wii", "Wii U", "Nintendo Switch", "Nintendo DS", "Nintendo 3DS",
        "Xbox", "Xbox 360", "Xbox One", "Xbox Series X|S"
    ];

    // ---- The look of the reference: deep navy, soft cards, white focus ring ----
    private static readonly Color ManagerBackground = new("0b1020");
    private static readonly Color ManagerCard = new(1, 1, 1, 0.045f);
    private static readonly Color ManagerCardBorder = new(1, 1, 1, 0.08f);
    private static readonly Color ManagerSelected = new("1c2646");
    private static readonly Color ManagerAccent = new("5a67f2");
    private static readonly Color ManagerMuted = new(0.72f, 0.75f, 0.84f);

    private static StyleBoxFlat Rounded(Color background, int radius, Color? border = null, int width = 0, int padding = 0)
    {
        var box = new StyleBoxFlat
        {
            BgColor = background, BorderColor = border ?? Colors.Transparent,
            CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
            BorderWidthLeft = width, BorderWidthTop = width, BorderWidthRight = width, BorderWidthBottom = width,
            ContentMarginLeft = padding, ContentMarginRight = padding, ContentMarginTop = padding, ContentMarginBottom = padding
        };
        return box;
    }

    /// <summary>A card style for a button: soft fill, lighter on hover, a white ring with a glow when focused.</summary>
    private string PcPresentationName(PcPresentation presentation) => presentation switch
    {
        PcPresentation.BigBox => T("Big Box de PC", "PC big box"),
        PcPresentation.Booklet => T("Folleto digital", "Digital booklet"),
        _ => T("Caja de DVD", "DVD case")
    };

    private static void CardStyle(Button button, int radius = 12, bool toggle = false)
    {
        button.AddThemeStyleboxOverride("normal", Rounded(ManagerCard, radius, ManagerCardBorder, 1, 8));
        button.AddThemeStyleboxOverride("hover", Rounded(new Color(1, 1, 1, 0.08f), radius, new Color(1, 1, 1, 0.14f), 1, 8));
        var pressed = Rounded(toggle ? ManagerSelected : new Color(1, 1, 1, 0.1f), radius, new Color(0.55f, 0.63f, 1, 0.6f), 1, 8);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("hover_pressed", pressed);
        button.AddThemeStyleboxOverride("disabled", Rounded(new Color(1, 1, 1, 0.02f), radius, ManagerCardBorder, 1, 8));
        var focus = Rounded(Colors.Transparent, radius, Colors.White, 2);
        focus.DrawCenter = false;
        focus.ShadowColor = new Color(0.47f, 0.55f, 1, 0.35f);
        focus.ShadowSize = 10;
        focus.ExpandMarginLeft = focus.ExpandMarginTop = focus.ExpandMarginRight = focus.ExpandMarginBottom = 2;
        button.AddThemeStyleboxOverride("focus", focus);
    }

    private Label ManagerText(string text, int size, Color? color = null, bool bold = false, bool caps = false, string? name = null)
    {
        var font = new FontVariation { BaseFont = GetThemeDefaultFont() };
        if (bold)
            font.VariationEmbolden = 0.55f;
        if (caps)
            font.SpacingGlyph = 2;
        var label = new Label
        {
            Text = caps ? text.ToUpper(System.Globalization.CultureInfo.CurrentCulture) : text,
            LabelSettings = new LabelSettings { Font = font, FontSize = Math.Max(10, size * Math.Max(16, Theme?.DefaultFontSize ?? 16) / 16), FontColor = color ?? Colors.White },
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        if (name is not null)
            label.Name = name;
        return label;
    }

    private PanelContainer Pill(string text, Color background, Color foreground, string? name = null)
    {
        var pill = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        if (name is not null)
            pill.Name = name;
        var style = Rounded(background, 999);
        style.ContentMarginLeft = style.ContentMarginRight = 9;
        style.ContentMarginTop = style.ContentMarginBottom = 2;
        pill.AddThemeStyleboxOverride("panel", style);
        var label = ManagerText(text, 12, foreground, bold: true, caps: text.Length > 4);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.MouseFilter = Control.MouseFilterEnum.Ignore;
        pill.AddChild(label);
        return pill;
    }

    /// <summary>The images of a record (2026-12-12): the same manager, with the four pictures of an album as its tabs.</summary>
    private void ShowAlbumResources(InterfaceContext context, MusicAlbum album, Control? opener) =>
        ShowResourceManager(context, context.Profile, new GameEntry(0, GameSource.Rom, "", album.Title, "", ""), opener, album: album);

    private void ShowResourceManager(InterfaceContext context, LauncherProfile profile, GameEntry game, Control? opener,
        ResourceKind? select = null, MusicAlbum? album = null)
    {
        var window = CreateUniversalWindow("ResourceManager", album is null ? T($"Recursos · {game.Title}", $"Resources · {game.Title}")
            : T($"Imágenes · {album.Title}", $"Images · {album.Title}"), opener);
        var dialog = window.Dialog;
        window.Header.Hide();
        window.Actions.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        window.Body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        // The page fills the screen; only the versions and the tabs scroll.
        window.Scroll.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled;
        window.Scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        window.Body.AddThemeConstantOverride("separation", 14);
        // Full screen: the deep navy of the reference with a soft glow at the top.
        if (window.Frame.GetParent()?.GetParent() is PanelContainer panel)
        {
            panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = ManagerBackground });
            var glow = new TextureRect
            {
                Name = "ManagerGlow", MouseFilter = Control.MouseFilterEnum.Ignore, StretchMode = TextureRect.StretchModeEnum.Scale,
                Texture = new GradientTexture2D
                {
                    Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.35f, 0), FillTo = new Vector2(1.05f, 0.9f),
                    Gradient = new Gradient { Colors = [new Color(0.16f, 0.22f, 0.45f, 0.55f), new Color(0.04f, 0.06f, 0.13f, 0)], Offsets = [0, 1] }
                }
            };
            panel.AddChild(glow);
            panel.MoveChild(glow, 0);
            if (window.Frame.GetParent() is MarginContainer margin)
                foreach (string edge in new[] { "left", "right" })
                    margin.AddThemeConstantOverride($"margin_{edge}", Math.Max(24, ScaledWidth(40)));
        }
        bool changed = false;
        dialog.PopupHide += () =>
        {
            // The change shows at once in the interface underneath (Grid, Shelf or XMB), on the same game.
            if (changed)
                Callable.From(() => context.ReturnToSelection()()).CallDeferred();
        };

        var details = _database.Metadata.GetDetails(game.Id);
        string? displayPlatform = _database.Shelves.DisplayPlatform(game.Id);
        string shownPlatform = displayPlatform ?? game.Platform;
        string albumSection = album?.Kind.Section() == MusicSection.Soundtracks ? T("Bandas sonoras", "Soundtracks") : T("Álbumes", "Albums");
        var crumbs = ManagerText(album is null ? T($"Cajas y manuales › {shownPlatform} › {game.Title}", $"Box art & manuals › {shownPlatform} › {game.Title}")
            : T($"Vinilos › {albumSection} › {album.Title}", $"Records › {albumSection} › {album.Title}"),
            13, ManagerMuted, bold: true, caps: true, name: "ResourceCrumbs");
        window.Body.AddChild(crumbs);
        window.Body.AddChild(ManagerText(game.Title, 44, bold: true, name: "ResourceTitle"));

        // Two levels of tabs for a game (instrucción del usuario, 2026-12-18): the groups (box, media, the interfaces'
        // pictures, more) between the trigger glyphs, with the «Interfaz» filter at their right; below, the tabs of the
        // group between the LB / RB glyphs, with «3 / 12». An album has only its three tabs. The glyphs are buttons too.
        Button Glyph(string name)
        {
            var glyph = new Button { Name = name, FocusMode = Control.FocusModeEnum.None, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                CustomMinimumSize = new Vector2(ScaledWidth(46), ScaledWidth(34)) };
            glyph.AddThemeStyleboxOverride("normal", Rounded(new Color(1, 1, 1, 0.1f), 8, new Color(1, 1, 1, 0.24f), 1, 4));
            glyph.AddThemeStyleboxOverride("hover", Rounded(new Color(1, 1, 1, 0.18f), 8, new Color(1, 1, 1, 0.4f), 1, 4));
            glyph.AddThemeStyleboxOverride("pressed", Rounded(new Color(1, 1, 1, 0.26f), 8, new Color(1, 1, 1, 0.5f), 1, 4));
            return glyph;
        }
        var groupsBar = new HBoxContainer { Name = "ResourceGroupsBar", Visible = album is null };
        groupsBar.AddThemeConstantOverride("separation", 10);
        window.Body.AddChild(groupsBar);
        var groupPrevious = Glyph("ResourceGroupPrevious");
        groupsBar.AddChild(groupPrevious);
        var groupsRow = new HBoxContainer { Name = "ResourceGroups" };
        groupsRow.AddThemeConstantOverride("separation", 8);
        groupsBar.AddChild(groupsRow);
        var groupNext = Glyph("ResourceGroupNext");
        groupsBar.AddChild(groupNext);
        groupsBar.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        // Only the categories one interface uses; the one in use says so (instrucción del usuario, 2026-12-18).
        LauncherInterface[] interfaceChoices = [LauncherInterface.All, LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb];
        var interfaceFilter = new OptionButton
        {
            Name = "ResourceInterfaceFilter", AccessibilityName = T("Categorías de la interfaz", "Categories of the interface"), FitToLongestItem = false,
            CustomMinimumSize = new Vector2(ScaledWidth(290), ScaledWidth(44)),
            TooltipText = T("Muestra solo las categorías que usa una interfaz en su pantalla.", "Shows only the categories an interface uses on its screen.")
        };
        foreach (var choice in interfaceChoices)
        {
            string name = choice == LauncherInterface.All ? T("Todas las interfaces", "All interfaces") : InterfaceName(choice);
            interfaceFilter.AddItem(choice == context.Type ? T($"{name} (En uso)", $"{name} (In use)") : name);
        }
        interfaceFilter.Select(Math.Max(0, Array.IndexOf(interfaceChoices, _resourceInterfaceFilter)));
        CardStyle(interfaceFilter, 999);
        groupsBar.AddChild(interfaceFilter);

        var tabsBar = new HBoxContainer { Name = "ResourceTabsBar" };
        tabsBar.AddThemeConstantOverride("separation", 12);
        window.Body.AddChild(tabsBar);
        var tabPrevious = Glyph("ResourceStepPrevious");
        tabsBar.AddChild(tabPrevious);
        var tabsScroll = new ScrollContainer
        {
            Name = "ResourceTabsScroll", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true, CustomMinimumSize = new Vector2(0, ScaledWidth(66))
        };
        tabsBar.AddChild(tabsScroll);
        var tabsRow = new HBoxContainer { Name = "ResourceTabs" };
        tabsRow.AddThemeConstantOverride("separation", 10);
        tabsScroll.AddChild(tabsRow);
        var tabCounter = ManagerText("", 14, ManagerMuted, bold: true, name: "ResourceTabCounter");
        tabCounter.AutowrapMode = TextServer.AutowrapMode.Off;
        tabCounter.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        tabsBar.AddChild(tabCounter);
        var tabNext = Glyph("ResourceStepNext");
        tabsBar.AddChild(tabNext);
        void PaintGlyphs()
        {
            if (!IsInstanceValid(tabPrevious))
                return;
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            tabPrevious.Text = controller ? LauncherInput.ButtonName(JoyButton.LeftShoulder, symbols) : "Q";
            tabNext.Text = controller ? LauncherInput.ButtonName(JoyButton.RightShoulder, symbols) : "E";
            groupPrevious.Text = controller ? LauncherInput.TriggerName(true, symbols) : "A";
            groupNext.Text = controller ? LauncherInput.TriggerName(false, symbols) : "D";
            tabPrevious.TooltipText = T("Pestaña anterior", "Previous tab");
            tabNext.TooltipText = T("Pestaña siguiente", "Next tab");
            groupPrevious.TooltipText = T("Grupo anterior", "Previous group");
            groupNext.TooltipText = T("Grupo siguiente", "Next group");
        }
        PaintGlyphs();
        InputKindChanged += PaintGlyphs;
        dialog.TreeExiting += () => InputKindChanged -= PaintGlyphs;

        // Each PC game chooses its own presentation, whatever the default of Settings › Artwork: the DVD case, the PC
        // big box or the digital booklet (instrucción del usuario, 2026-12-18; before, a big box or booklet switch).
        OptionButton? boxButton = null;
        PcPresentation[] presentations = [PcPresentation.Dvd, PcPresentation.BigBox, PcPresentation.Booklet];
        if (album is null && PhysicalFormats.IsPc(game))
        {
            boxButton = new OptionButton
            {
                Name = "ResourcePcBox", AccessibilityName = T("Presentación del juego de PC", "PC game presentation"),
                Icon = UniversalIcons.Get("shelf", 22), CustomMinimumSize = new Vector2(ScaledWidth(260), ScaledWidth(58)), FitToLongestItem = false,
                TooltipText = T("Caja de DVD, Big Box de PC o folleto digital. Solo para este juego, sea cual sea el ajuste general.",
                    "DVD case, PC big box or digital booklet. Only for this game, whatever the general setting.")
            };
            foreach (var presentation in presentations)
                boxButton.AddItem(PcPresentationName(presentation));
            // A format from the game's metadata or the format tab (a jewel case) is none of the three until one is chosen.
            string currentKey = _database.PhysicalFormats.Assign(game).Format.Key;
            boxButton.Select(Array.FindIndex(presentations, presentation => PhysicalFormats.PcFormatKey(presentation) == currentKey));
            CardStyle(boxButton);
            tabsBar.AddChild(boxButton);
        }

        var page = new VBoxContainer { Name = "ResourcePage", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 10);
        window.Body.AddChild(page);
        // The screen covers the launcher's hint bar: the same hints, at its own foot.
        var hintRow = new HBoxContainer { Name = "ResourceHints", Alignment = BoxContainer.AlignmentMode.End, MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, ScaledWidth(30)) };
        window.Body.AddChild(hintRow);
        _windowHintRows[dialog.GetInstanceId()] = hintRow;
        dialog.TreeExiting += () => _windowHintRows.Remove(dialog.GetInstanceId());
        var group = new ButtonGroup();
        var tabButtons = new List<Button>();
        var tabGroups = new List<ResourceGroup>();
        var tabStates = new List<Func<ManagerTabState>?>();
        int current = -1;
        var tabActions = new List<Action>();
        IReadOnlyList<ResourceTab> tabs = [];
        // Results already found in this visit, per tab: flipping between tabs does not search again.
        var found = new Dictionary<string, ArtworkSearchResult>(StringComparer.Ordinal);
        var thumbnails = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        CancellationTokenSource? activeSearch = null;
        dialog.PopupHide += () => activeSearch?.Cancel();
        Func<bool>? back = null;
        _windowBack[dialog.GetInstanceId()] = () => back?.Invoke() ?? false;
        // What the open tab offers the hints and the filters key: set by a tab of versions, cleared by the others.
        Action? toggleFilters = null;
        Func<string>? confirmHint = null;
        // The game's resources, read once per painting of the tabs' states.
        IReadOnlyList<GameResource>? storedNow = null;

        string GroupName(ResourceGroup value) => value switch
        {
            ResourceGroup.Box => T("Caja", "Box"),
            ResourceGroup.Media => T("Soportes", "Media"),
            ResourceGroup.Screen => T("Pantalla", "Screen"),
            _ => T("Más", "More")
        };

        void BuildTabs(string? keep)
        {
            // Out of the tree first, so the new tabs keep their names.
            foreach (var row in new Container[] { tabsRow, groupsRow })
                foreach (var child in row.GetChildren())
                {
                    row.RemoveChild(child);
                    child.QueueFree();
                }
            tabButtons.Clear();
            tabActions.Clear();
            tabGroups.Clear();
            tabStates.Clear();
            if (album is not null)
            {
                foreach (var (art, name) in new[] { (MusicArt.Cover, T("Portada", "Front cover")), (MusicArt.Back, T("Contraportada", "Back cover")),
                    (MusicArt.Vinyl, T("Arte del vinilo", "Vinyl art")) })
                {
                    var target = AlbumTarget(album, art, name);
                    AddTab($"ResourceTabAlbum{art}", name, target.Current(), () => ShowResourceTab(AlbumTarget(album, art, name)), null, ResourceGroup.More,
                        () => !target.HasCurrent() ? ManagerTabState.Missing : target.IsAutomatic?.Invoke() == true ? ManagerTabState.Automatic : ManagerTabState.Chosen);
                }
                SelectNamed(keep);
                return;
            }
            var assignment = _database.PhysicalFormats.Assign(game);
            tabs = ResourceCatalog.Tabs(assignment);
            var shown = interfaceChoices[Math.Max(0, interfaceFilter.Selected)];
            // The Grid and the XMB draw the 3D box unless this profile turned it off there (instrucción del usuario,
            // 2026-12-18): the Grid's «Cajas 3D» of its presentation, the XMB's «Caja o formato físico» for this game.
            bool cases = shown switch
            {
                LauncherInterface.Grid => _database.Collections.GetGridPreferences(profile.Id).Appearance is { ShowCases: true, Distribution: GridDistribution.Presentation },
                LauncherInterface.Xmb => _database.Xmb.Effective(profile.Id, game.Id) == XmbRepresentation.Physical,
                _ => false
            };
            // Sets fill the box: they belong to whichever interface draws it.
            if (tabs.Any(tab => tab.Kind == ResourceKind.FrontCover) && assignment.Format.Key != PhysicalFormats.CodeCardKey
                && (shown is LauncherInterface.All or LauncherInterface.Shelf || cases))
                AddTab("ResourceTabSets", T("Conjuntos", "Sets"), UniversalIcons.Get("sets", 30), () => ShowSetsTab(), null, ResourceGroup.Box, null);
            foreach (var part in Enum.GetValues<ResourceGroup>())
                for (int index = 0; index < tabs.Count; index++)
                {
                    var tab = tabs[index];
                    if (ResourceCatalog.Group(tab.Kind) != part || !ResourceCatalog.ShownIn(shown, tab.Kind, cases))
                        continue;
                    var art = tab.Kind == ResourceKind.Music ? null : LoadPresentationArt(game.Id, tab.Kind, tab.Slot);
                    AddTab($"ResourceTab{index}", tab.Name(_language), art, () => ShowResourceTab(GameTarget(tab)), tab.Kind, part, () => GameState(tab));
                }
            var albums = _database.Music.GameAlbums(game.Id);
            if (albums.Count > 0)
                AddTab("ResourceTabSoundtrack", T("Banda sonora", "Soundtrack"), UniversalIcons.Get("music", 30), () => ShowSoundtrackTab(albums), null, ResourceGroup.More, null);
            AddTab("ResourceTabFormat", T("Formato y estante", "Format and shelf"), UniversalIcons.Get("shelf", 30), ShowFormatTab, null, ResourceGroup.More, null);
            foreach (var part in tabGroups.Distinct())
            {
                var button = new Button { Name = $"ResourceGroup{part}", Text = GroupName(part), ToggleMode = true, AccessibilityName = GroupName(part),
                    CustomMinimumSize = new Vector2(ScaledWidth(120), ScaledWidth(44)) };
                CardStyle(button, 999, toggle: true);
                button.Pressed += () => Select(tabGroups.IndexOf(part));
                groupsRow.AddChild(button);
            }
            SelectNamed(keep);
        }

        // A game's tab: an image of its own (or, for a later disc, the first disc's label) or nothing yet.
        ManagerTabState GameState(ResourceTab tab)
        {
            storedNow ??= _database.Resources.List(game.Id);
            bool Has(int slot) => storedNow.Any(item => item.Kind == tab.Kind && item.Slot == slot && item.Present);
            return Has(tab.Slot) || tab.Kind == ResourceKind.Disc && tab.Slot > 0 && Has(0) ? ManagerTabState.Present : ManagerTabState.Missing;
        }

        void AddTab(string name, string text, Texture2D? art, Action open, ResourceKind? kind, ResourceGroup part, Func<ManagerTabState>? state)
        {
            var button = new Button
            {
                Name = name, Text = text, ToggleMode = true, ButtonGroup = group, Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(ScaledWidth(kind is null ? 150 : 170), ScaledWidth(58)), ExpandIcon = false,
                Icon = art is null ? null : ThumbnailIcon(art, ScaledWidth(40)), AccessibilityName = text
            };
            CardStyle(button, 10, toggle: true);
            int index = tabButtons.Count;
            button.Pressed += () => Select(index);
            tabsRow.AddChild(button);
            tabButtons.Add(button);
            tabActions.Add(open);
            tabGroups.Add(part);
            tabStates.Add(state);
        }

        // Whether each tab has its image: a ring when it is missing, a dot when it has one (blue: chosen by the
        // automatic search; green: chosen by you). Said in the tooltip and to screen readers too.
        void PaintTabStates()
        {
            storedNow = null;
            for (int index = 0; index < tabButtons.Count; index++)
            {
                var button = tabButtons[index];
                var state = tabStates[index]?.Invoke() ?? ManagerTabState.None;
                var dot = button.GetNodeOrNull<Panel>("ResourceTabState");
                if (state == ManagerTabState.None)
                {
                    if (dot is not null)
                        dot.Visible = false;
                    continue;
                }
                if (dot is null)
                {
                    int side = Math.Max(10, ScaledWidth(12));
                    dot = new Panel { Name = "ResourceTabState", MouseFilter = Control.MouseFilterEnum.Ignore };
                    button.AddChild(dot);
                    dot.SetAnchorsPreset(Control.LayoutPreset.TopRight);
                    dot.OffsetLeft = -side - 8;
                    dot.OffsetRight = -8;
                    dot.OffsetTop = 8;
                    dot.OffsetBottom = 8 + side;
                }
                dot.Visible = true;
                var color = state switch
                {
                    ManagerTabState.Automatic => ManagerAccent,
                    ManagerTabState.Chosen => new Color(0.36f, 0.82f, 0.52f),
                    ManagerTabState.Present => new Color(1, 1, 1, 0.85f),
                    _ => Colors.Transparent
                };
                dot.AddThemeStyleboxOverride("panel", Rounded(color, 999, state == ManagerTabState.Missing ? new Color(1, 0.72f, 0.3f) : null,
                    state == ManagerTabState.Missing ? 2 : 0));
                string said = state switch
                {
                    ManagerTabState.Missing => T("Falta la imagen", "No image yet"),
                    ManagerTabState.Automatic => T("Elegida automáticamente", "Chosen automatically"),
                    ManagerTabState.Chosen => T("Elegida por ti", "Chosen by you"),
                    _ => T("Con imagen", "Has an image")
                };
                dot.SetMeta("state", (int)state);
                button.TooltipText = said;
                button.AccessibilityName = $"{button.Text} · {said}";
            }
        }

        void SelectNamed(string? name)
        {
            int index = name is null ? -1 : tabButtons.FindIndex(button => button.Name == name);
            Select(Math.Max(0, index));
        }

        void Select(int index)
        {
            if (index < 0 || index >= tabButtons.Count)
                return;
            activeSearch?.Cancel();
            current = index;
            back = null;
            toggleFilters = null;
            confirmHint = null;
            // Without signals the button group does not release the others, so each tab is set here. Only the tabs of
            // the tab's group are shown.
            for (int other = 0; other < tabButtons.Count; other++)
            {
                tabButtons[other].SetPressedNoSignal(other == index);
                tabButtons[other].Visible = tabGroups[other] == tabGroups[index];
            }
            // The row's ends stop the focus: past them Left / Right would drop to the column below («Desde un archivo…»).
            var shown = tabButtons.Where(button => button.Visible).ToList();
            foreach (var button in shown)
            {
                button.FocusNeighborLeft = button == shown[0] ? new NodePath(".") : new NodePath();
                button.FocusNeighborRight = button == shown[^1] ? new NodePath(".") : new NodePath();
            }
            foreach (var button in groupsRow.GetChildren().OfType<Button>())
                button.SetPressedNoSignal(button.Name == $"ResourceGroup{tabGroups[index]}");
            tabCounter.Text = $"{index + 1} / {tabButtons.Count}";
            bool several = tabButtons.Count > 1;
            tabPrevious.Visible = tabNext.Visible = tabCounter.Visible = several;
            groupPrevious.Visible = groupNext.Visible = groupsRow.GetChildCount() > 1;
            PaintTabStates();
            foreach (var child in page.GetChildren())
            {
                page.RemoveChild(child);
                child.QueueFree();
            }
            tabActions[index]();
        }

        void Step(int step)
        {
            if (tabButtons.Count == 0)
                return;
            Select((current + step + tabButtons.Count) % tabButtons.Count);
            tabButtons[current].GrabFocus();
        }

        // To the first tab of the previous or next group.
        void StepGroup(int step)
        {
            var groups = tabGroups.Distinct().ToList();
            if (album is not null || groups.Count < 2 || current < 0)
                return;
            int at = groups.IndexOf(tabGroups[current]);
            Select(tabGroups.IndexOf(groups[(at + step + groups.Count) % groups.Count]));
            tabButtons[current].GrabFocus();
        }
        tabPrevious.Pressed += () => Step(-1);
        tabNext.Pressed += () => Step(1);
        groupPrevious.Pressed += () => StepGroup(-1);
        groupNext.Pressed += () => StepGroup(1);
        interfaceFilter.ItemSelected += choice =>
        {
            _resourceInterfaceFilter = interfaceChoices[(int)choice];
            // The tab stays when the interface uses it; otherwise the first of the ones left.
            BuildTabs(current >= 0 && current < tabButtons.Count ? tabButtons[current].Name : null);
            interfaceFilter.GrabFocus();
        };

        // LB / RB (and Q / E or Page Up / Page Down) change tab, as in the PS5 pickers; LT / RT (A / D) change
        // group; F (or the view options button) opens the filters. Q and E only while nothing is being typed.
        bool leftTrigger = false, rightTrigger = false;
        dialog.WindowInput += input =>
        {
            bool typing = dialog.GuiGetFocusOwner() is LineEdit or TextEdit;
            bool filtersKey = input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F, CtrlPressed: false, AltPressed: false } && !typing
                || input is InputEventJoypadButton { Pressed: true } pressed && pressed.ButtonIndex == LauncherInput.Button(ShortcutAction.ViewOptions);
            if (filtersKey && toggleFilters is { } toggle)
            {
                dialog.SetInputAsHandled();
                toggle();
                return;
            }
            if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight } trigger)
            {
                bool left = trigger.Axis == JoyAxis.TriggerLeft;
                bool held = left ? leftTrigger : rightTrigger;
                if (trigger.AxisValue > 0.6f && !held)
                {
                    if (left)
                        leftTrigger = true;
                    else
                        rightTrigger = true;
                    if (album is null)
                    {
                        dialog.SetInputAsHandled();
                        StepGroup(left ? -1 : 1);
                    }
                }
                else if (trigger.AxisValue < 0.3f)
                {
                    if (left)
                        leftTrigger = false;
                    else
                        rightTrigger = false;
                }
                return;
            }
            int groupStep = typing ? 0 : input switch
            {
                InputEventKey { Pressed: true, Echo: false, ShiftPressed: false, CtrlPressed: false, AltPressed: false, MetaPressed: false, Keycode: Key.A } => -1,
                InputEventKey { Pressed: true, Echo: false, ShiftPressed: false, CtrlPressed: false, AltPressed: false, MetaPressed: false, Keycode: Key.D } => 1,
                _ => 0
            };
            if (groupStep != 0)
            {
                dialog.SetInputAsHandled();
                StepGroup(groupStep);
                return;
            }
            int step = input switch
            {
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } => -1,
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } => 1,
                InputEventKey { Pressed: true, Echo: false, Keycode: Key.Pageup } => -1,
                InputEventKey { Pressed: true, Echo: false, Keycode: Key.Pagedown } => 1,
                InputEventKey { Pressed: true, Echo: false, ShiftPressed: false, CtrlPressed: false, AltPressed: false, MetaPressed: false, Keycode: Key.Q } when !typing => -1,
                InputEventKey { Pressed: true, Echo: false, ShiftPressed: false, CtrlPressed: false, AltPressed: false, MetaPressed: false, Keycode: Key.E } when !typing => 1,
                _ => 0
            };
            if (step == 0 || tabButtons.Count == 0)
                return;
            dialog.SetInputAsHandled();
            Step(step);
        };

        // The hints at the foot of the screen, with the device in use (instrucción del usuario, 2026-12-18).
        _windowHints[dialog.GetInstanceId()] = () =>
        {
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            var hints = new List<ControlHint>();
            if (tabButtons.Count > 1)
                hints.Add(new(controller ? $"{LauncherInput.ButtonName(JoyButton.LeftShoulder, symbols)} {LauncherInput.ButtonName(JoyButton.RightShoulder, symbols)}" : "Q E",
                    T("Pestaña", "Tab"), () => Step(1)));
            if (album is null && groupsRow.GetChildCount() > 1)
                hints.Add(new(controller ? $"{LauncherInput.TriggerName(true, symbols)} {LauncherInput.TriggerName(false, symbols)}" : "A D",
                    T("Grupo", "Group"), () => StepGroup(1)));
            if (toggleFilters is { } filters)
                hints.Add(new(controller ? HintKey(ShortcutAction.ViewOptions) : "F", T("Filtros", "Filters"), filters));
            hints.Add(new(controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter", confirmHint?.Invoke() ?? T("Seleccionar", "Select"), null));
            hints.Add(new(controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc", back is null ? T("Cerrar", "Close") : T("Volver", "Back"), null));
            return hints;
        };
        dialog.PopupHide += () => _windowHints.Remove(dialog.GetInstanceId());

        ArtworkQuery QueryFor(string part) => new(game.Title, shownPlatform, game.SteamAppId, Part: part,
            OtherPlatform: displayPlatform is null ? "" : game.Platform, Region: details.Region);

        ManagerTarget GameTarget(ResourceTab tab)
        {
            bool HasOwn() => _database.Resources.List(game.Id).Any(item => item.Kind == tab.Kind && item.Slot == tab.Slot);
            string? note = tab.Kind == ResourceKind.Disc && tab.Slot > 0 && !HasOwn()
                ? T("Sin etiqueta propia: usa la del disco 1.", "No label of its own: it uses disc 1's.") : null;
            // A full cover kept from before and the parts exclude each other: a front, spine or back removes it.
            float? whole = ResourceCatalog.FullCoverAspect(_database.PhysicalFormats.Assign(game));
            ResourceKind[] rivals = whole is null ? [] : CoverRivals(tab.Kind);
            IReadOnlyList<ResourceKind> Displaced()
            {
                var have = _database.Resources.List(game.Id);
                return [.. rivals.Where(kind => have.Any(item => item.Kind == kind && item.Slot == 0))];
            }
            // The inside of the case shows a background: it is searched as one (user's decision, 2026-12-12).
            var request = ArtworkRequest.For(tab.Kind == ResourceKind.Interior ? ResourceKind.Background : tab.Kind);
            return new ManagerTarget(tab.Name(_language), request, tab.Aspect, tab.Round, QueryFor(SearchPart(tab)),
                () => tab.Kind == ResourceKind.Music ? null : LoadPresentationArt(game.Id, tab.Kind, tab.Slot),
                HasOwn,
                (name, input, source, origin) =>
                {
                    if (tab.Kind == ResourceKind.Screenshot)
                    {
                        // Screenshots add up; the others replace.
                        string file = Path.Combine(_dataDirectory, "cache", "artwork", Guid.NewGuid().ToString("N") + Path.GetExtension(name));
                        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                        using (var output = File.Create(file))
                            input.CopyTo(output);
                        try { _database.Resources.Import(game.Id, tab.Kind, file); }
                        finally { File.Delete(file); }
                    }
                    else
                        _database.Resources.ImportAt(game.Id, tab.Kind, tab.Slot, name, input, source, origin);
                    foreach (var rival in Displaced())
                        _database.Resources.Remove(game.Id, rival, 0);
                },
                () => _database.Resources.Remove(game.Id, tab.Kind, tab.Slot),
                () => _database.Resources.Origin(game.Id, tab.Kind, tab.Slot), note,
                tab.Kind is ResourceKind.FrontCover or ResourceKind.BackCover or ResourceKind.Spine or ResourceKind.FullCover)
            {
                Displaced = rivals.Length == 0 ? null : (Func<IReadOnlyList<ResourceKind>>)Displaced,
                // The full covers are offered on the front and back too; the part is cut out of the one used.
                WholeShare = whole is not null && tab.Kind is ResourceKind.FrontCover or ResourceKind.BackCover ? Math.Clamp(tab.Aspect / whole.Value, 0.2f, 0.6f) : 0,
                WholeOnRight = tab.Kind == ResourceKind.FrontCover
            };
        }

        void ShowSoundtrackTab(IReadOnlyList<MusicAlbum> albums)
        {
            var sub = new HFlowContainer { Name = "ResourceAlbumArt" };
            page.AddChild(sub);
            var inner = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            page.AddChild(inner);
            var subGroup = new ButtonGroup();
            int count = 0;
            foreach (var album in albums)
            {
                foreach (var (art, spanish, english) in new[] { (MusicArt.Cover, "portada", "front"), (MusicArt.Back, "contraportada", "back") })
                {
                    var button = new Button { Name = $"ResourceAlbum{count++}", ToggleMode = true, ButtonGroup = subGroup,
                        Text = T($"{album.Title} · {spanish}", $"{album.Title} · {english}") };
                    CardStyle(button, 10, toggle: true);
                    sub.AddChild(button);
                    button.Pressed += () =>
                    {
                        foreach (var child in inner.GetChildren())
                            child.QueueFree();
                        ShowResourceTab(AlbumTarget(album, art), inner);
                    };
                }
            }
            if (sub.GetChildCount() > 0 && sub.GetChild(0) is Button first)
            {
                first.ButtonPressed = true;
                first.EmitSignal(BaseButton.SignalName.Pressed);
            }
        }

        // The album's own manager titles each part by its tab; a game's soundtrack tab, by the album.
        ManagerTarget AlbumTarget(MusicAlbum album, MusicArt art, string? name = null)
        {
            string? Stored()
            {
                var now = _database.Music.Album(album.Id) ?? album;
                return art switch { MusicArt.Back => now.Back, MusicArt.Vinyl => now.Vinyl, _ => now.Cover };
            }
            // The web search is told which part it looks for; the music providers know it from the request.
            string part = art switch { MusicArt.Back => "back cover", MusicArt.Vinyl => "vinyl record disc", _ => "album cover" };
            return new ManagerTarget(name ?? album.Title, ArtworkRequest.ForAlbum(art), 1, art == MusicArt.Vinyl,
                new ArtworkQuery(album.Title, Artist: album.Artist, Part: part),
                () => Stored() is { } media && _database.GridMedia.PathOf(media) is { } path ? LoadLocalTexture(path) : null,
                () => Stored() is not null,
                (name, input, _, origin) =>
                {
                    string file = Path.Combine(_dataDirectory, "cache", "artwork", Guid.NewGuid().ToString("N") + Path.GetExtension(name));
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    using (var output = File.Create(file))
                        input.CopyTo(output);
                    // Chosen here by the user: the automatic search keeps it.
                    try { _database.Music.SetArt(album.Id, art, file, new MusicArtOrigin(true, origin?.Provider, origin?.Image, origin?.Label)); }
                    finally { File.Delete(file); }
                    // A record of another origin: the description of the previous one no longer applies.
                    if (art == MusicArt.Vinyl)
                        ForgetVinylArchive(album.Id);
                    PlayingAlbumChanged(album.Id);
                },
                () =>
                {
                    _database.Music.SetArt(album.Id, art, null);
                    if (art == MusicArt.Vinyl)
                        ForgetVinylArchive(album.Id);
                    PlayingAlbumChanged(album.Id);
                }, () => _database.Music.ArtOrigin(album.Id, art) is { Provider: { } provider } known
                    ? new ResourceOrigin(provider, known.Image ?? "", known.Label ?? "") : null)
            {
                IsAutomatic = () => Stored() is not null && _database.Music.ArtOrigin(album.Id, art) is { Manual: false },
                Automatic = token => CompleteAlbumArt(album.Id, [art], token, restore: true),
                AutomaticAlbum = token => CompleteAlbumArt(album.Id, [MusicArt.Cover, MusicArt.Back, MusicArt.Vinyl], token, restore: false)
            };
        }

        // ---- The left card: what the game wears now ----

        (VBoxContainer Card, Action Refresh, AspectRatioContainer Frame) CurrentCard(ManagerTarget target, Container into)
        {
            var card = new PanelContainer { Name = "ResourceCurrentCard", CustomMinimumSize = new Vector2(ScaledWidth(360), 0),
                SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", Rounded(new Color(1, 1, 1, 0.035f), 16, ManagerCardBorder, 1, Math.Max(18, ScaledWidth(22))));
            // The card scrolls on its own: in a short window it never pushes the versions and their actions off screen.
            var cardScroll = new ScrollContainer { Name = "ResourceCurrentScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
            into.AddChild(cardScroll);
            cardScroll.AddChild(card);
            var body = new VBoxContainer { Name = "ResourceCurrentColumn" };
            body.AddThemeConstantOverride("separation", 10);
            card.AddChild(body);
            body.AddChild(ManagerText(target.OnShelf ? T("En tu estante", "On your shelf") : T("En uso", "In use"), 13, ManagerMuted, bold: true, caps: true));
            var frame = ArtFrame("ResourceCurrent", target.Aspect, ScaledWidth(target.Round || target.Aspect <= 1.2f ? 300 : 320));
            frame.Box.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            body.AddChild(frame.Box);
            var caption = ManagerText("", 21, bold: true, name: "ResourceCurrentCaption");
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            body.AddChild(caption);
            var info = ManagerText("", 14, ManagerMuted, name: "ResourceCurrentInfo");
            info.HorizontalAlignment = HorizontalAlignment.Center;
            body.AddChild(info);

            void Refresh()
            {
                var texture = target.Current();
                frame.Picture.Texture = texture;
                bool has = target.HasCurrent();
                var origin = target.Origin();
                string size = texture is null ? "" : $"{texture.GetWidth()} × {texture.GetHeight()}";
                string provider = origin is null ? "" : ArtworkProviders.Find(origin.Provider)?.Name ?? VinylSources.Find(origin.Provider)?.Name ?? origin.Provider;
                caption.Text = !has ? T("Sin imagen", "No image") : origin is { Label.Length: > 0 } ? origin.Label : T("Imagen propia", "Your own image");
                string where = origin is null ? size : T($"{size} de {provider}", $"{size} from {provider}");
                info.Text = target.Note ?? (has && target.IsAutomatic?.Invoke() == true
                    ? T($"{where}. En uso: elegida por la búsqueda automática.", $"{where}. In use: chosen by the automatic search.")
                    : has
                    ? T($"{where}. En uso: tu elección.", $"{where}. In use: your pick.")
                    : T("Elige una versión a la derecha o usa un archivo tuyo.", "Choose a version on the right or use your own file."));
            }
            Refresh();
            return (body, Refresh, frame.Box);
        }

        /// <summary>The spines of the games beside this one on its shelf, this one in the middle (the reference's «next to its neighbours»).</summary>
        Control? Neighbours(VBoxContainer body)
        {
            var row = _database.Shelves.Rows(profile.Id).FirstOrDefault(item => item.Games.Any(entry => entry.Id == game.Id));
            if (row is null)
                return null;
            int at = row.Games.ToList().FindIndex(entry => entry.Id == game.Id);
            var holder = new VBoxContainer { Name = "ResourceNeighboursBox", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            holder.AddThemeConstantOverride("separation", 10);
            body.AddChild(holder);
            holder.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
            var spines = new HBoxContainer { Name = "ResourceNeighbours", Alignment = BoxContainer.AlignmentMode.Center };
            spines.AddThemeConstantOverride("separation", 4);
            holder.AddChild(spines);
            float aspect = ResourceCatalog.Tabs(_database.PhysicalFormats.Assign(game)).FirstOrDefault(tab => tab.Kind == ResourceKind.Spine)?.Aspect ?? 0.1f;
            for (int index = Math.Max(0, at - 2); index <= Math.Min(row.Games.Count - 1, at + 2); index++)
            {
                var neighbour = row.Games[index];
                var spine = ArtFrame($"ResourceNeighbour{index - at}", aspect, ScaledWidth(index == at ? 230 : 200));
                spine.Box.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
                spine.Picture.Texture = LoadPresentationArt(neighbour.Id, ResourceKind.Spine);
                if (index == at && spine.Box.GetNode<Panel>("Backdrop") is { } backdrop)
                    backdrop.AddThemeStyleboxOverride("panel", Rounded(new Color(1, 1, 1, 0.12f), 4, Colors.White, 2));
                spine.Box.Modulate = index == at ? Colors.White : new Color(1, 1, 1, 0.55f);
                spine.Box.TooltipText = neighbour.Title;
                spines.AddChild(spine.Box);
            }
            var label = ManagerText(T("Junto a sus vecinos", "Next to its neighbours"), 12, ManagerMuted, bold: true, caps: true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            holder.AddChild(label);
            return holder;
        }

        // ---- A resource: its versions from the providers ----

        void ShowResourceTab(ManagerTarget target, Container? into = null)
        {
            into ??= page;
            var columns = new HBoxContainer { Name = "ResourceColumns", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            columns.AddThemeConstantOverride("separation", Math.Max(20, ScaledWidth(28)));
            into.AddChild(columns);
            var (left, refreshCurrent, _) = CurrentCard(target, columns);
            bool music = target.Request.Kind == ResourceKind.Music;
            bool manual = target.Request.Kind == ResourceKind.Manual;

            // A file of your own: one button that opens the launcher's file browser and then the comparison
            // (instrucción del usuario, 2026-12-18; before, a path, «Browse…» and «Use this file»).
            var fromFile = new Button { Name = "ResourceFromFile", Text = T("Desde un archivo…", "From a file…"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = music ? T("Un audio de tu equipo.", "An audio file on your computer.") : T("Una imagen de tu equipo.", "A picture on your computer.") };
            CardStyle(fromFile, 10);
            left.AddChild(fromFile);
            // Album art: the automatic choice of this part (it stops being the user's) and of the whole album.
            Button? autoPart = null, autoAlbum = null;
            if (target.Automatic is not null && target.AutomaticAlbum is not null)
            {
                var autoRow = new HBoxContainer { Name = "ResourceAutoRow" };
                autoRow.AddThemeConstantOverride("separation", 8);
                left.AddChild(autoRow);
                autoPart = new Button { Name = "ResourceAutoPart", Text = T("Elegir automáticamente", "Choose automatically"),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    TooltipText = T("Restablece la selección automática de esta imagen y la busca ahora.", "Restores the automatic choice of this image and searches it now.") };
                autoAlbum = new Button { Name = "ResourceAutoAlbum", Text = T("Completar el álbum", "Complete the album"),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    TooltipText = T("Busca la portada, la contraportada y el vinilo que falten; conserva las que elegiste tú.",
                        "Searches the missing front, back and record; keeps the ones you chose.") };
                CardStyle(autoPart, 10);
                CardStyle(autoAlbum, 10);
                autoRow.AddChild(autoPart);
                autoRow.AddChild(autoAlbum);
            }
            // Removing and the older tools (edit, split, Steam, HTTPS link), quieter, in a row of their own.
            var toolsRow = new HBoxContainer { Name = "ResourceToolsRow" };
            toolsRow.AddThemeConstantOverride("separation", 8);
            left.AddChild(toolsRow);
            var remove = new Button { Name = "ResourceRemove", Text = T("Quitar", "Remove"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var tools = new Button { Name = "ResourceTools", Text = T("Editar, dividir…", "Edit, split…"), Visible = target.Request.Kind is not null,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            foreach (var button in new[] { remove, tools })
            {
                CardStyle(button, 10);
                button.AddThemeStyleboxOverride("normal", Rounded(Colors.Transparent, 10, null, 0, 6));
                button.AddThemeColorOverride("font_color", ManagerMuted);
                button.AddThemeFontSizeOverride("font_size", Math.Max(12, 14 * Math.Max(16, Theme?.DefaultFontSize ?? 16) / 16));
                toolsRow.AddChild(button);
            }

            // The version under the cursor, beside the one in use, without opening the preview (instrucción del usuario,
            // 2026-12-18). It takes the place of the neighbours' spines while a version is selected.
            var focusCompare = new VBoxContainer { Name = "ResourceFocusCompare", Visible = false };
            focusCompare.AddThemeConstantOverride("separation", 8);
            left.AddChild(focusCompare);
            focusCompare.AddChild(new HSeparator());
            focusCompare.AddChild(ManagerText(T("Versión seleccionada", "Selected version"), 13, ManagerMuted, bold: true, caps: true));
            var focusFrame = ArtFrame("ResourceFocusPreview", target.Aspect, ScaledWidth(target.Round || target.Aspect <= 1.2f ? 170 : 240));
            focusFrame.Box.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            focusCompare.AddChild(focusFrame.Box);
            var focusCaption = ManagerText("", 17, bold: true, name: "ResourceFocusCaption");
            focusCaption.HorizontalAlignment = HorizontalAlignment.Center;
            focusCompare.AddChild(focusCaption);
            var focusInfo = ManagerText("", 13, ManagerMuted, name: "ResourceFocusInfo");
            focusInfo.HorizontalAlignment = HorizontalAlignment.Center;
            focusCompare.AddChild(focusInfo);
            var neighbours = target.OnShelf ? Neighbours(left) : null;
            ArtworkCandidate? focusedCandidate = null;
            TextureRect? focusedPicture = null;
            void ShowFocused(ArtworkCandidate candidate, TextureRect picture)
            {
                if (!IsInstanceValid(focusCompare))
                    return;
                focusedCandidate = candidate;
                focusedPicture = picture;
                var texture = IsInstanceValid(picture) ? picture.Texture : null;
                focusFrame.Picture.Texture = texture;
                focusCaption.Text = CandidateLabel(candidate);
                var measured = texture is not null && texture.HasMeta("full") ? texture.GetMeta("full").AsVector2I() : default;
                int width = measured.X > 0 ? measured.X : candidate.Width, height = measured.Y > 0 ? measured.Y : candidate.Height;
                string provider = ArtworkProviders.Find(candidate.Provider)?.Name ?? candidate.Provider;
                focusInfo.Text = width > 0 && height > 0 ? T($"{width} × {height} de {provider}", $"{width} × {height} from {provider}") : provider;
                focusCompare.Visible = true;
                if (neighbours is not null)
                    neighbours.Visible = false;
            }

            // Right: the versions.
            var right = new VBoxContainer { Name = "ResourceSearchColumn", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            right.AddThemeConstantOverride("separation", 10);
            columns.AddChild(right);
            var head = new HBoxContainer();
            right.AddChild(head);
            var section = ManagerText(target.Name, 28, bold: true, name: "ResourceSection");
            section.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            head.AddChild(section);
            var counter = ManagerText("", 14, ManagerMuted, name: "ResourceCounter");
            counter.AutowrapMode = TextServer.AutowrapMode.Off;
            counter.HorizontalAlignment = HorizontalAlignment.Right;
            counter.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            head.AddChild(counter);

            // The search, its filters and the providers' answers (instrucción del usuario, 2026-12-18): the search box,
            // «Search», «Filters (n)» and where to search stay in sight; region, type, year, edition and resolution go in a
            // panel that «Filters» (F, or the view options button) opens; each provider is a chip with its count or state.
            var searchHeader = new VBoxContainer { Name = "ResourceSearchHeader" };
            searchHeader.AddThemeConstantOverride("separation", 8);
            right.AddChild(searchHeader);
            var filters = new HBoxContainer { Name = "ResourceFilters" };
            filters.AddThemeConstantOverride("separation", 8);
            searchHeader.AddChild(filters);
            var filterPanel = new HFlowContainer { Name = "ResourceFilterPanel", Visible = false };
            filterPanel.AddThemeConstantOverride("h_separation", 8);
            filterPanel.AddThemeConstantOverride("v_separation", 8);
            searchHeader.AddChild(filterPanel);
            var providerChips = new HFlowContainer { Name = "ResourceProviderChips" };
            providerChips.AddThemeConstantOverride("h_separation", 6);
            providerChips.AddThemeConstantOverride("v_separation", 6);
            searchHeader.AddChild(providerChips);
            OptionButton Chip(string name, string accessible, Container parent)
            {
                var chip = new OptionButton { Name = name, AccessibilityName = accessible, FitToLongestItem = false };
                chip.AddThemeStyleboxOverride("normal", Rounded(new Color(1, 1, 1, 0.07f), 999, ManagerCardBorder, 1, 6));
                chip.AddThemeStyleboxOverride("hover", Rounded(new Color(1, 1, 1, 0.12f), 999, ManagerCardBorder, 1, 6));
                var focus = Rounded(Colors.Transparent, 999, Colors.White, 2);
                focus.DrawCenter = false;
                chip.AddThemeStyleboxOverride("focus", focus);
                parent.AddChild(chip);
                return chip;
            }
            var query = new LineEdit { Name = "ResourceQuery", Text = target.Query.Title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AccessibilityName = T("Buscar", "Search") };
            filters.AddChild(query);
            // Album art follows the order of the providers for that part (front, back or record).
            var usable = (target.Request.Music is { } albumPart ? _database.Providers.MusicOrder(albumPart)
                : _database.Providers.Enabled().Where(item => item.Supports(target.Request))).ToArray();
            // The back cover tab also offers the fronts (after the backs), to choose by hand.
            bool fronts = target.Request.Music == MusicArt.Back;
            var frontRequest = ArtworkRequest.ForAlbum(MusicArt.Cover);
            if (fronts)
                usable = usable.Concat(_database.Providers.MusicOrder(MusicArt.Cover).Where(item => usable.All(other => other.Id != item.Id))).ToArray();
            bool albumArt = target.Request.Music is not null;
            var search = new Button { Name = "ResourceSearch", Text = T("Buscar", "Search"), Disabled = usable.Length == 0 };
            CardStyle(search, 999);
            filters.AddChild(search);
            var filtersToggle = new Button { Name = "ResourceFiltersToggle", Text = T("Filtros", "Filters"), ToggleMode = true,
                TooltipText = T("Región, tipo, año, edición y resolución.", "Region, type, year, edition and resolution.") };
            CardStyle(filtersToggle, 999, toggle: true);
            filters.AddChild(filtersToggle);
            var provider = Chip("ResourceProvider", T("Buscar en", "Search in"), filters);
            provider.AddItem(T("Buscar en: todos", "Search in: all"));
            foreach (var item in usable)
                provider.AddItem(item.Name);
            var regionFilter = Chip("ResourceRegionFilter", T("Región", "Region"), filterPanel);
            var typeFilter = Chip("ResourceTypeFilter", T("Tipo", "Type"), filterPanel);
            // Album art can also be narrowed by year, edition and resolution.
            var yearFilter = Chip("ResourceYearFilter", T("Año", "Year"), filterPanel);
            var editionFilter = Chip("ResourceEditionFilter", T("Edición", "Edition"), filterPanel);
            var resolutionFilter = Chip("ResourceResolutionFilter", T("Resolución", "Resolution"), filterPanel);
            foreach (var chip in new[] { yearFilter, editionFilter, resolutionFilter })
                chip.Visible = false;
            var clearFilters = new Button { Name = "ResourceClearFilters", Text = T("Quitar filtros", "Clear filters") };
            CardStyle(clearFilters, 999);
            filterPanel.AddChild(clearFilters);
            // Only the versions of one provider, chosen on its chip (no new search).
            string? providerView = null;
            void ToggleFilters()
            {
                if (!IsInstanceValid(filterPanel))
                    return;
                filterPanel.Visible = !filterPanel.Visible;
                filtersToggle.SetPressedNoSignal(filterPanel.Visible);
                if (filterPanel.Visible)
                    filterPanel.GetChildren().OfType<Control>().FirstOrDefault(control => control.Visible)?.GrabFocus();
                else
                    filtersToggle.GrabFocus();
            }
            filtersToggle.Pressed += ToggleFilters;
            var status = ManagerText(usable.Length == 0 && !music
                    ? T("Ningún proveedor activo ofrece este recurso. Puedes usar un archivo tuyo.", "No active provider offers this resource. You can use your own file.")
                    : "",
                13, ManagerMuted, name: "ResourceStatus");
            right.AddChild(status);
            // A game's music is searched on YouTube instead of among images (its panel is added once the tab is built), and
            // an album's record has a search of its own that cuts the record out of photos.
            bool recordSearch = album is not null && target.Request.Music == MusicArt.Vinyl;
            bool versions = !(music && album is null) && !recordSearch;
            searchHeader.Visible = versions;
            var resultsScroll = new ScrollContainer { Name = "ResourceResultsScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, ScaledWidth(120)), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
            right.AddChild(resultsScroll);
            resultsScroll.Visible = !(music && album is null) && !recordSearch;
            int cell = target.Aspect < 0.4f ? ScaledWidth(150) : target.Round || target.Aspect <= 1.2f ? ScaledWidth(250) : ScaledWidth(330);
            // The picture fits the card: as wide as the card for landscape shapes, as tall as allowed for portrait ones.
            int inner = cell - 20;
            int pictureLongest = target.Aspect >= 1 ? inner : Math.Min(ScaledWidth(300), (int)(inner / Math.Max(0.05f, target.Aspect)));
            var results = new GridContainer { Name = "ResourceResults", Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            results.AddThemeConstantOverride("h_separation", 16);
            results.AddThemeConstantOverride("v_separation", 16);
            var resultsMargin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            foreach (string edge in new[] { "left", "top", "right", "bottom" })
                resultsMargin.AddThemeConstantOverride($"margin_{edge}", 6);
            resultsMargin.AddChild(results);
            resultsScroll.AddChild(resultsMargin);
            // As many columns as fit the space beside the current image, the cards widened to fill it (2026-12-18).
            int cardWidth = cell;
            resultsScroll.Resized += () =>
            {
                float room = resultsScroll.Size.X - 32;
                int fit = Math.Max(1, (int)((room + 16) / (cell + 16)));
                int width = Math.Max(cell, (int)((room - 16 * (fit - 1)) / fit));
                if (fit != results.Columns)
                    results.Columns = fit;
                if (width == cardWidth)
                    return;
                cardWidth = width;
                foreach (var card in results.GetChildren().OfType<Control>())
                    card.CustomMinimumSize = new Vector2(cardWidth, card.CustomMinimumSize.Y);
            };

            // The enlarged preview that compares, over the results.
            var preview = new VBoxContainer { Name = "ResourcePreview", Visible = false, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            preview.AddThemeConstantOverride("separation", 12);
            right.AddChild(preview);
            var compare = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            compare.AddThemeConstantOverride("separation", 36);
            preview.AddChild(compare);
            // The two images take the room left by the texts and the actions, which always stay on screen.
            var before = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            before.AddChild(ManagerText(T("Actual", "Current"), 13, ManagerMuted, bold: true, caps: true));
            var beforeFrame = ArtFrame("ResourceCompareCurrent", target.Aspect, ScaledWidth(380));
            before.AddChild(beforeFrame.Box);
            compare.AddChild(before);
            var after = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            after.AddChild(ManagerText(T("Nuevo", "New"), 13, ManagerMuted, bold: true, caps: true));
            var afterFrame = ArtFrame("ResourceCompareNew", target.Aspect, ScaledWidth(380));
            after.AddChild(afterFrame.Box);
            compare.AddChild(after);
            foreach (var frame in new[] { beforeFrame.Box, afterFrame.Box })
            {
                frame.CustomMinimumSize = new Vector2(ScaledWidth(60), ScaledWidth(60));
                frame.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                frame.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            }
            var previewInfo = ManagerText("", 15, name: "ResourcePreviewInfo");
            previewInfo.HorizontalAlignment = HorizontalAlignment.Center;
            previewInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            previewInfo.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            preview.AddChild(previewInfo);
            var previewActions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            previewActions.AddThemeConstantOverride("separation", 10);
            preview.AddChild(previewActions);
            var sourcePage = new Button { Name = "ResourceSourcePage", Text = T("Ver origen", "View source") };
            var backButton = new Button { Name = "ResourcePreviewBack", Text = T("Volver a las versiones", "Back to the versions") };
            // The last action keeps Right: without the former lock at the right of the tabs, Right would climb to a tab.
            var use = new Button { Name = "ResourceUse", Text = T("Usar esta", "Use this one"), FocusNeighborRight = new NodePath(".") };
            foreach (var button in new[] { sourcePage, backButton, use })
            {
                // Nothing to choose above them in the preview: Up stays, instead of slipping sideways to the left column.
                button.FocusNeighborTop = new NodePath(".");
                CardStyle(button, 999);
                previewActions.AddChild(button);
            }

            if (versions)
            {
                toggleFilters = ToggleFilters;
                confirmHint = () => preview.Visible ? T("Usar", "Use")
                    : dialog.GuiGetFocusOwner() is { } owner && owner.GetParent() == results ? T("Ver", "View") : T("Seleccionar", "Select");
            }

            ArtworkCandidate? chosen = null;
            (byte[] Bytes, string Extension, string Name)? pending = null;
            string lastResultImage = "";
            bool lastResultWasLocal = false;
            bool refreshAfterPreview = false;
            ArtworkSearchResult? shown = null;
            string key = $"{target.Name}|{target.Request.Kind}|{target.Request.Music}";
            // Scrolling to the end asks the providers that give pages for their next one.
            IArtworkProvider[] searched = [];
            ArtworkQuery searchedTerms = target.Query;
            var replies = new Dictionary<string, ArtworkSearchResult>(StringComparer.Ordinal);
            var nextPage = new Dictionary<string, int>(StringComparer.Ordinal);
            CancellationTokenSource? moreSearch = null;
            bool searching = false;

            ArtworkSearchResult Combined()
            {
                var ordered = searched.Where(item => replies.ContainsKey(item.Id)).Select(item => replies[item.Id]).ToArray();
                var candidates = ordered.SelectMany(item => item.Candidates).ToArray();
                var parts = candidates.Where(candidate => !candidate.Whole).ToArray();
                var seen = parts.Select(candidate => candidate.Image.AbsoluteUri).ToHashSet(StringComparer.Ordinal);
                return new ArtworkSearchResult(parts.Concat(candidates.Where(candidate => candidate.Whole
                    && seen.Add(candidate.Image.AbsoluteUri))).ToArray(), ordered.SelectMany(item => item.Outcomes).ToArray());
            }

            void RefreshCurrent()
            {
                refreshCurrent();
                beforeFrame.Picture.Texture = target.Current();
                remove.Disabled = !target.HasCurrent() || target.Remove is null;
            }
            RefreshCurrent();

            void ShowPreview(Texture2D? texture, string info, Uri? source)
            {
                afterFrame.Picture.Texture = texture;
                beforeFrame.Picture.Texture = target.Current();
                previewInfo.Text = info;
                sourcePage.Visible = source is not null;
                sourcePage.SetMeta("uri", source?.AbsoluteUri ?? "");
                resultsScroll.Visible = false;
                searchHeader.Visible = false;
                preview.Visible = true;
                use.Disabled = pending is null;
                use.GrabFocus();
                back = () =>
                {
                    HidePreview();
                    return true;
                };
            }

            void HidePreview()
            {
                preview.Visible = false;
                resultsScroll.Visible = true;
                searchHeader.Visible = versions;
                pending = null;
                chosen = null;
                back = null;
                if (refreshAfterPreview)
                {
                    refreshAfterPreview = false;
                    Render(false);
                }
                var lastResult = lastResultWasLocal ? fromFile
                    : results.GetChildren().OfType<Button>().FirstOrDefault(item => item.GetMeta("image").AsString() == lastResultImage);
                if (lastResult is not null && lastResult.IsVisibleInTree())
                    lastResult.GrabFocus();
                else
                    search.GrabFocus();
            }
            backButton.Pressed += HidePreview;
            sourcePage.Pressed += () =>
            {
                if (ArtworkProviders.Https(sourcePage.GetMeta("uri").AsString()) is { } uri)
                    OS.ShellOpen(uri.AbsoluteUri);
            };

            async void RunSearch(bool focusResults)
            {
                activeSearch?.Cancel();
                moreSearch?.Cancel();
                using var request = new CancellationTokenSource();
                activeSearch = request;
                var providers = provider.Selected <= 0 ? usable : [usable[provider.Selected - 1]];
                var terms = target.Query with { Title = query.Text.Trim().Length > 0 ? query.Text.Trim() : target.Query.Title };
                searched = providers;
                searchedTerms = terms;
                replies.Clear();
                nextPage.Clear();
                searching = true;
                var wholeRequest = ArtworkRequest.For(ResourceKind.FullCover);
                var wholeTerms = terms with { Part = "full cover" };
                found.Remove(key);
                try
                {
                    if (_artworkSearchOverride is { } fake)
                    {
                        var result = fake(terms, target.Request);
                        if (fronts)
                            result = WithFronts(result, fake(terms, frontRequest));
                        if (target.WholeShare > 0)
                            result = WithFullCovers(result, fake(wholeTerms, wholeRequest));
                        found[key] = result;
                        Show(result, focusResults);
                        return;
                    }
                    Show(new ArtworkSearchResult([], []), false, providers.Length);
                    var running = providers.Select(SearchProvider).ToList();
                    while (running.Count > 0)
                    {
                        var finished = await Task.WhenAny(running);
                        running.Remove(finished);
                        var (id, reply) = await finished;
                        if (request.IsCancellationRequested || !IsInstanceValid(results) || !results.IsInsideTree())
                            return;
                        replies[id] = reply;
                        if (ArtworkProviders.Find(id) is { Pages: true } && reply.Candidates.Count > 0)
                            nextPage[id] = 1;
                        var result = Combined();
                        if (running.Count == 0)
                            found[key] = result;
                        bool focus = focusResults && results.GetChildCount() == 0 && dialog.GuiGetFocusOwner() is var owner
                            && (owner == search || owner == query || owner is null);
                        Show(result, focus, running.Count, keepOrder: Browsing());
                    }
                }
                finally
                {
                    if (activeSearch == request)
                    {
                        activeSearch = null;
                        searching = false;
                    }
                }
                // Few results that do not fill the space: the next page comes without waiting for a scroll.
                if (!request.IsCancellationRequested)
                    Callable.From(LoadMoreWhenNearEnd).CallDeferred();

                async Task<(string Id, ArtworkSearchResult Result)> SearchProvider(IArtworkProvider item)
                {
                    var own = Search(terms, target.Request);
                    if (fronts)
                    {
                        var front = Search(terms, frontRequest);
                        return (item.Id, WithFronts(await own, await front));
                    }
                    if (target.WholeShare <= 0)
                        return (item.Id, await own);
                    var whole = Search(wholeTerms, wholeRequest);
                    return (item.Id, WithFullCovers(await own, await whole));

                    async Task<ArtworkSearchResult> Search(ArtworkQuery artworkQuery, ArtworkRequest artworkRequest)
                    {
                        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(request.Token);
                        // MusicBrainz, when overloaded, retries for a while: album art waits longer.
                        deadline.CancelAfter(TimeSpan.FromSeconds(albumArt ? 120 : 45));
                        try
                        {
                            return await ArtworkProviders.SearchAsync(DownloadClient, [item], artworkQuery, artworkRequest, _database.Credentials.Get,
                                deadline.Token, _database.LaunchBox);
                        }
                        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
                        {
                            return new ArtworkSearchResult([], [new(item.Id, ProviderOutcomeKind.Offline, 0)]);
                        }
                    }
                }
            }

            // The next page of every provider that has one, added after what is shown.
            async void LoadMore()
            {
                if (searching || moreSearch is not null || nextPage.Count == 0 || _artworkSearchOverride is not null)
                    return;
                using var request = new CancellationTokenSource();
                moreSearch = request;
                string before = status.Text;
                status.Text = T("Cargando más resultados…", "Loading more results…");
                try
                {
                    var pages = nextPage.ToArray();
                    var asks = pages.Select(async pair =>
                    {
                        var item = searched.First(entry => entry.Id == pair.Key);
                        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(request.Token);
                        deadline.CancelAfter(TimeSpan.FromSeconds(45));
                        try
                        {
                            return (item.Id, pair.Value, Reply: await ArtworkProviders.SearchAsync(DownloadClient, [item], searchedTerms with { Page = pair.Value },
                                target.Request, _database.Credentials.Get, deadline.Token, _database.LaunchBox));
                        }
                        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
                        {
                            return (item.Id, pair.Value, Reply: new ArtworkSearchResult([], []));
                        }
                    }).ToArray();
                    var answers = await Task.WhenAll(asks);
                    if (request.IsCancellationRequested || !IsInstanceValid(results) || !results.IsInsideTree())
                        return;
                    bool added = false;
                    foreach (var (id, page, reply) in answers)
                    {
                        var had = replies.TryGetValue(id, out var known) ? known : new ArtworkSearchResult([], []);
                        var seen = had.Candidates.Select(item => item.Image.AbsoluteUri).ToHashSet(StringComparer.Ordinal);
                        var fresh = reply.Candidates.Where(item => seen.Add(item.Image.AbsoluteUri)).ToArray();
                        // A provider that answers nothing new has given all it has.
                        if (fresh.Length == 0)
                        {
                            nextPage.Remove(id);
                            continue;
                        }
                        nextPage[id] = page + 1;
                        added = true;
                        var all = had.Candidates.Concat(fresh).ToArray();
                        replies[id] = new ArtworkSearchResult(all, [new(id, ProviderOutcomeKind.Found, all.Length)]);
                    }
                    status.Text = before;
                    if (added)
                    {
                        var result = Combined();
                        found[key] = result;
                        // The next pages go below what is shown: nothing the user was looking at moves.
                        Show(result, false, keepOrder: true);
                    }
                }
                finally
                {
                    if (moreSearch == request)
                        moreSearch = null;
                    if (IsInstanceValid(status) && status.Text == T("Cargando más resultados…", "Loading more results…"))
                        status.Text = "";
                }
                if (!request.IsCancellationRequested)
                    Callable.From(LoadMoreWhenNearEnd).CallDeferred();
            }

            void LoadMoreWhenNearEnd()
            {
                if (!IsInstanceValid(resultsScroll) || !resultsScroll.IsVisibleInTree() || nextPage.Count == 0)
                    return;
                var bar = resultsScroll.GetVScrollBar();
                // Within about two rows of the end, or nothing to scroll yet.
                if (bar.MaxValue - bar.Page <= 0 || bar.Value + bar.Page >= bar.MaxValue - (cell + 16) * 2)
                    LoadMore();
            }
            resultsScroll.GetVScrollBar().ValueChanged += _ => LoadMoreWhenNearEnd();
            resultsScroll.GetVScrollBar().Changed += LoadMoreWhenNearEnd;

            // The fronts found for the back cover tab, after its own results; the provider's answer for the back is the one shown.
            static ArtworkSearchResult WithFronts(ArtworkSearchResult backs, ArtworkSearchResult covers)
            {
                var seen = backs.Candidates.Select(item => item.Image.AbsoluteUri).ToHashSet(StringComparer.Ordinal);
                var offered = covers.Candidates.Where(item => seen.Add(item.Image.AbsoluteUri)).Select(item => item with { OfferedFront = true });
                var outcomes = backs.Outcomes.Concat(covers.Outcomes.Where(outcome => backs.Outcomes.All(other => other.Provider != outcome.Provider)));
                return new ArtworkSearchResult(backs.Candidates.Concat(offered).ToArray(), outcomes.ToArray());
            }

            // The region and type filters only narrow what was found.
            // keepOrder: the results already shown stay where they are and the new ones are added after them.
            void Show(ArtworkSearchResult result, bool focusResults, int remaining = 0, bool keepOrder = false)
            {
                // Album art: certain results first, by the edition's format (vinyl, CD, other, digital) before the provider.
                if (albumArt)
                    result = result with { Candidates = MusicArtworkPriority.Rank(result.Candidates, usable.Select(item => item.Id).ToArray()) };
                if (keepOrder && shown is { Candidates.Count: > 0 })
                {
                    var known = shown.Candidates.Select(item => item.Image.AbsoluteUri).ToHashSet(StringComparer.Ordinal);
                    var present = result.Candidates.Select(item => item.Image.AbsoluteUri).ToHashSet(StringComparer.Ordinal);
                    result = result with { Candidates = shown.Candidates.Where(item => present.Contains(item.Image.AbsoluteUri))
                        .Concat(result.Candidates.Where(item => !known.Contains(item.Image.AbsoluteUri))).ToArray() };
                }
                bool imagesChanged = shown is null || !shown.Candidates.SequenceEqual(result.Candidates);
                shown = result;
                // The providers' answers are on their chips; the line below only says what the chips cannot.
                PaintProviderChips(result, remaining);
                status.Text = remaining > 0 ? T("Buscando…", "Searching…")
                    : result.Candidates.Count == 0 && result.Outcomes.All(outcome => outcome.Kind == ProviderOutcomeKind.Empty) ? T("No se encontraron imágenes.", "No images found.") : "";
                if (!imagesChanged && !focusResults)
                    return;
                string Region(ArtworkCandidate item) => item.Provider == "launchbox" ? RegionName(item.Region) : albumArt ? CountryName(item.Region) : "";
                var regions = result.Candidates.Select(Region).Where(text => text.Length > 0).Distinct().OrderBy(text => text).ToList();
                string pickedRegion = regionFilter.Selected > 0 ? regionFilter.GetItemText(regionFilter.Selected) : "";
                regionFilter.Clear();
                regionFilter.AddItem(T("Región: todas", "Region: all"));
                foreach (string region in regions)
                    regionFilter.AddItem(region);
                regionFilter.Select(Math.Max(0, regions.IndexOf(pickedRegion) + 1));
                // For album art the type is the edition's format.
                var variants = albumArt
                    ? result.Candidates.Select(item => (int)item.Format).Distinct().OrderBy(item => MusicFormats.Rank((MusicFormat)item)).ToList()
                    : result.Candidates.Select(item => item.Variant).Where(item => item != ArtworkVariant.Unknown).Distinct().OrderBy(item => item).Select(item => (int)item).ToList();
                int? pickedVariant = typeFilter.Selected > 0 ? typeFilter.GetItemMetadata(typeFilter.Selected).AsInt32() : null;
                typeFilter.Clear();
                typeFilter.AddItem(albumArt ? T("Formato: todos", "Format: all") : T("Tipo: todos", "Type: all"));
                typeFilter.SetItemMetadata(0, -1);
                foreach (int variant in variants)
                {
                    typeFilter.AddItem(albumArt ? FormatName((MusicFormat)variant) : VariantName((ArtworkVariant)variant));
                    typeFilter.SetItemMetadata(typeFilter.ItemCount - 1, variant);
                }
                typeFilter.Select(pickedVariant is { } wanted ? Math.Max(0, variants.IndexOf(wanted) + 1) : 0);
                if (albumArt)
                {
                    Fill(yearFilter, T("Año: todos", "Year: all"), result.Candidates.Select(item => item.Year).Where(text => text.Length > 0).Distinct().OrderBy(text => text));
                    Fill(editionFilter, T("Edición: todas", "Edition: all"), result.Candidates.Select(item => item.Edition).Where(text => text.Length > 0).Distinct().OrderBy(text => text));
                    Fill(resolutionFilter, T("Resolución: todas", "Resolution: all"), result.Candidates.Select(ResolutionClass).Distinct().OrderBy(text => text));
                }
                if (preview.Visible)
                    refreshAfterPreview = true;
                else
                    Render(focusResults, append: keepOrder);
            }

            // The user is looking at the results (scrolled, on a card past the first, or comparing one): what arrives must not move them.
            bool Browsing()
            {
                if (results.GetChildCount() == 0)
                    return false;
                if (preview.Visible || resultsScroll.GetVScrollBar().Value > 0)
                    return true;
                return dialog.GuiGetFocusOwner() is { } owner && owner.GetParent() == results && owner.GetIndex() > 0;
            }

            void Fill(OptionButton chip, string all, IEnumerable<string> values)
            {
                var list = values.ToList();
                string picked = chip.Selected > 0 ? chip.GetItemText(chip.Selected) : "";
                chip.Clear();
                chip.AddItem(all);
                foreach (string value in list)
                    chip.AddItem(value);
                chip.Select(Math.Max(0, list.IndexOf(picked) + 1));
                // A filter with nothing to choose is not shown.
                chip.Visible = list.Count > 1 || picked.Length > 0;
            }

            // What the provider says about the size; an unknown size is not guessed.
            string ResolutionClass(ArtworkCandidate item) => Math.Max(item.Width, item.Height) switch
            {
                >= 1000 => T("Alta (1000 px o más)", "High (1000 px or more)"),
                >= 500 => T("Media (500–999 px)", "Medium (500–999 px)"),
                > 0 => T("Baja (menos de 500 px)", "Low (under 500 px)"),
                _ => T("Sin dato de tamaño", "Size not given")
            };

            // append: when the cards shown are the start of the new list, only the rest is added (no card is rebuilt or moves).
            void Render(bool focusResults, bool append = false)
            {
                var focused = dialog.GuiGetFocusOwner();
                string? focusedImage = focused?.GetParent() == results ? focused.GetMeta("image").AsString() : null;
                var existing = results.GetChildren().OfType<Button>().ToArray();
                var list = Filtered();
                bool extend = append && existing.Length > 0 && existing.Length <= list.Length
                    && existing.Select(item => item.GetMeta("image").AsString()).SequenceEqual(list.Take(existing.Length).Select(item => item.Image.AbsoluteUri));
                if (!extend)
                    foreach (var child in results.GetChildren())
                    {
                        results.RemoveChild(child);
                        child.QueueFree();
                    }
                if (shown is null)
                    return;
                bool narrowed = Narrowed();
                int narrowing = NarrowedCount();
                filtersToggle.Text = narrowing == 0 ? T("Filtros", "Filters") : T($"Filtros ({narrowing})", $"Filters ({narrowing})");
                string inUse = target.Origin()?.Image ?? "";
                counter.Text = list.Length == 0 ? "" : T($"{list.Length} {(list.Length == 1 ? "versión" : "versiones")} · la mejor coincidencia primero",
                    $"{list.Length} {(list.Length == 1 ? "version" : "versions")} · best match first");
                int index = extend ? existing.Length : 0;
                Button? first = extend ? existing[0] : null;
                Button? restoreFocus = null;
                foreach (var candidate in list.Skip(index))
                {
                    var card = ResultCard(candidate, index, target.Aspect, cardWidth, pictureLongest,
                        index == 0 && !narrowed && !(albumArt && (MusicArtworkPriority.NeedsReview(candidate) || candidate.OfferedFront)), candidate.Image.AbsoluteUri == inUse);
                    results.AddChild(card.Button);
                    first ??= card.Button;
                    string imageUrl = candidate.Image.AbsoluteUri;
                    card.Button.SetMeta("image", imageUrl);
                    if (imageUrl == focusedImage)
                        restoreFocus = card.Button;
                    var item = candidate;
                    var picture = card.Picture;
                    card.Button.Pressed += async () =>
                    {
                        lastResultImage = imageUrl;
                        lastResultWasLocal = false;
                        chosen = item;
                        pending = null;
                        ShowPreview(picture.Texture, item.Document ? T("Descargando el manual…", "Downloading the manual…")
                            : T("Descargando la imagen completa…", "Downloading the full image…"), item.Page);
                        try
                        {
                            var (bytes, extension) = _artworkFetchOverride is { } fetch ? fetch(item, false)
                                : await ArtworkProviders.DownloadAsync(item.Document ? DocumentClient : DownloadClient, item);
                            if (!IsInstanceValid(preview) || chosen != item)
                                return;
                            using var image = DecodePresentationImage(new PresentationImage(extension, bytes));
                            // A full cover on the front or back tab: its side is cut out (the back on the left, the front on the right).
                            if (item.Whole && image is not null && image.GetWidth() >= 3)
                            {
                                int width = Math.Clamp((int)Math.Round(image.GetWidth() * target.WholeShare), 1, image.GetWidth());
                                var part = image.GetRegion(new Rect2I(target.WholeOnRight ? image.GetWidth() - width : 0, 0, width, image.GetHeight()));
                                part.Convert(Image.Format.Rgba8);
                                bytes = part.SavePngToBuffer();
                                extension = ".png";
                                image.CopyFrom(part);
                                part.Dispose();
                            }
                            pending = (bytes, extension, $"{item.Provider}-{Guid.NewGuid():N}"[..24] + extension);
                            afterFrame.Picture.Texture = image is null ? picture.Texture : ImageTexture.CreateFromImage(image);
                            previewInfo.Text = CandidateInfo(item, image);
                            use.Disabled = false;
                        }
                        catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException
                            or TaskCanceledException or UnauthorizedAccessException or MetadataThrottledException)
                        {
                            if (IsInstanceValid(previewInfo))
                                previewInfo.Text = T("No se pudo descargar la imagen. Prueba con otra o más tarde.", "Could not download the image. Try another or later.");
                        }
                    };
                    card.Button.FocusEntered += () => ShowFocused(candidate, picture);
                    card.Button.MouseEntered += () => ShowFocused(candidate, picture);
                    // While its thumbnail arrives, the card's frame breathes softly (not with reduced motion).
                    Tween? pulse = null;
                    if (picture.GetParent()?.GetNodeOrNull<Control>("Backdrop") is { } backdrop && !_display.ReduceMotion
                        && !thumbnails.ContainsKey(candidate.Thumbnail.AbsoluteUri))
                    {
                        pulse = backdrop.CreateTween().SetLoops();
                        pulse.TweenProperty(backdrop, "modulate:a", 0.35f, 0.7);
                        pulse.TweenProperty(backdrop, "modulate:a", 1f, 0.7);
                    }
                    LoadThumbnail(candidate, picture, card.Quality, pulse);
                    index++;
                }
                // Cards only added after the others: the focus and the scroll stay where the user left them.
                if (!extend)
                    (restoreFocus ?? (focusResults || focusedImage is not null ? first ?? search : null))?.GrabFocus();
            }

            string RegionText(ArtworkCandidate item) => item.Provider == "launchbox" ? RegionName(item.Region) : albumArt ? CountryName(item.Region) : "";
            string Picked(OptionButton chip) => chip.Visible && chip.Selected > 0 ? chip.GetItemText(chip.Selected) : "";
            int? PickedVariant() => typeFilter.Selected > 0 ? typeFilter.GetItemMetadata(typeFilter.Selected).AsInt32() : null;
            int NarrowedCount() => new[] { regionFilter.Selected > 0, PickedVariant() is not null, Picked(yearFilter).Length > 0,
                Picked(editionFilter).Length > 0, Picked(resolutionFilter).Length > 0, providerView is not null }.Count(on => on);
            bool Narrowed() => NarrowedCount() > 0;

            // What the region, type, year, edition and resolution filters leave of the results.
            ArtworkCandidate[] Filtered()
            {
                if (shown is null)
                    return [];
                string region = regionFilter.Selected > 0 ? regionFilter.GetItemText(regionFilter.Selected) : "";
                int? variant = PickedVariant();
                string year = Picked(yearFilter), edition = Picked(editionFilter), resolution = Picked(resolutionFilter);
                return shown.Candidates.Where(item => (region.Length == 0 || RegionText(item) == region)
                    && (variant is null || (albumArt ? (int)item.Format : (int)item.Variant) == variant)
                    && (year.Length == 0 || item.Year == year) && (edition.Length == 0 || item.Edition == edition)
                    && (resolution.Length == 0 || ResolutionClass(item) == resolution)
                    && (providerView is null || item.Provider == providerView)).ToArray();
            }
            clearFilters.Pressed += () =>
            {
                foreach (var chip in new[] { regionFilter, typeFilter, yearFilter, editionFilter, resolutionFilter })
                    if (chip.ItemCount > 0)
                        chip.Select(0);
                providerView = null;
                Render(false);
                if (shown is not null)
                    PaintProviderChips(shown, 0);
                filtersToggle.GrabFocus();
            };

            // One chip per provider asked: its count, «…» while it answers, or its problem (the whole reason in the
            // tooltip). A chip with versions shows only that provider's when pressed, and again all when pressed again.
            void PaintProviderChips(ArtworkSearchResult result, int remaining)
            {
                if (!IsInstanceValid(providerChips))
                    return;
                foreach (var child in providerChips.GetChildren())
                {
                    providerChips.RemoveChild(child);
                    child.QueueFree();
                }
                // The ones asked, in their order, then any other that answered (a key it lacks, for instance).
                var ids = searched.Select(item => item.Id).Concat(result.Outcomes.Select(outcome => outcome.Provider)).Distinct().ToList();
                foreach (string id in ids)
                {
                    var outcome = result.Outcomes.FirstOrDefault(item => item.Provider == id);
                    string name = ArtworkProviders.Find(id)?.Name ?? id;
                    bool found = outcome is { Kind: ProviderOutcomeKind.Found, Count: > 0 };
                    string text = outcome is null ? remaining > 0 ? $"{name} …" : $"{name} —"
                        : found ? $"{name} · {outcome.Count}" : $"{name} · {ProviderOutcomeShort(outcome)}";
                    bool problem = outcome is not null && !found && outcome.Kind != ProviderOutcomeKind.Empty;
                    var chip = new Button
                    {
                        Name = $"ResourceProviderChip{id}", Text = text, ToggleMode = found, ButtonPressed = found && providerView == id,
                        FocusMode = found ? Control.FocusModeEnum.All : Control.FocusModeEnum.None,
                        TooltipText = outcome is null ? T("Aún no ha respondido.", "It has not answered yet.") : ProviderOutcomeText(outcome)
                            + (found ? T(" · Pulsa para ver solo las suyas.", " · Press to show only its own.") : ""),
                        AccessibilityName = outcome is null ? text : ProviderOutcomeText(outcome)
                    };
                    var fill = found ? new Color(0.35f, 0.4f, 0.95f, 0.22f) : problem ? new Color(1, 0.72f, 0.3f, 0.12f) : new Color(1, 1, 1, 0.05f);
                    var line = found ? new Color(0.55f, 0.63f, 1, 0.5f) : problem ? new Color(1, 0.72f, 0.3f, 0.45f) : ManagerCardBorder;
                    chip.AddThemeStyleboxOverride("normal", Rounded(fill, 999, line, 1, 4));
                    chip.AddThemeStyleboxOverride("hover", Rounded(fill.Lightened(0.1f), 999, line, 1, 4));
                    var on = Rounded(ManagerAccent, 999, Colors.White, 1, 4);
                    chip.AddThemeStyleboxOverride("pressed", on);
                    chip.AddThemeStyleboxOverride("hover_pressed", on);
                    var ring = Rounded(Colors.Transparent, 999, Colors.White, 2);
                    ring.DrawCenter = false;
                    chip.AddThemeStyleboxOverride("focus", ring);
                    chip.AddThemeColorOverride("font_color", found ? Colors.White : problem ? new Color(1, 0.85f, 0.6f) : ManagerMuted);
                    chip.AddThemeFontSizeOverride("font_size", Math.Max(11, 13 * Math.Max(16, Theme?.DefaultFontSize ?? 16) / 16));
                    if (found)
                        chip.Pressed += () =>
                        {
                            providerView = providerView == id ? null : id;
                            Render(false);
                            if (shown is not null)
                                PaintProviderChips(shown, 0);
                            if (IsInstanceValid(providerChips) && providerChips.GetNodeOrNull<Button>($"ResourceProviderChip{id}") is { } again)
                                again.GrabFocus();
                        };
                    providerChips.AddChild(chip);
                }
            }
            regionFilter.ItemSelected += _ => Render(false);
            typeFilter.ItemSelected += _ => Render(false);
            yearFilter.ItemSelected += _ => Render(false);
            editionFilter.ItemSelected += _ => Render(false);
            resolutionFilter.ItemSelected += _ => Render(false);

            async void LoadThumbnail(ArtworkCandidate candidate, TextureRect picture, Control quality, Tween? pulse = null)
            {
                // Loaded or not, the pulse stops; a picture that never came says so.
                void Done()
                {
                    pulse?.Kill();
                    if (!IsInstanceValid(picture))
                        return;
                    if (picture.GetParent()?.GetNodeOrNull<Control>("Backdrop") is { } backdrop)
                        backdrop.Modulate = Colors.White;
                    if (picture.Texture is null && picture.GetParent() is Control frame && frame.GetNodeOrNull("ResourceNoPreview") is null)
                    {
                        var missing = ManagerText(T("Sin vista previa", "No preview"), 12, ManagerMuted, name: "ResourceNoPreview");
                        missing.HorizontalAlignment = HorizontalAlignment.Center;
                        missing.VerticalAlignment = VerticalAlignment.Center;
                        missing.MouseFilter = Control.MouseFilterEnum.Ignore;
                        frame.AddChild(missing);
                    }
                    if (focusedPicture == picture && focusedCandidate is { } focused)
                        ShowFocused(focused, picture);
                }
                string cacheKey = candidate.Thumbnail.AbsoluteUri;
                if (thumbnails.TryGetValue(cacheKey, out var cached))
                {
                    picture.Texture = cached;
                    SetQuality(quality, candidate, cached.HasMeta("full") ? cached.GetMeta("full").AsVector2I() : default);
                    Done();
                    return;
                }
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                picture.TreeExiting += deadline.Cancel;
                try
                {
                    var (bytes, extension) = _artworkFetchOverride is { } fetch ? fetch(candidate, true)
                        : await ArtworkProviders.DownloadAsync(DownloadClient, candidate, thumbnail: true, cancellation: deadline.Token);
                    if (!IsInstanceValid(picture) || !picture.IsInsideTree())
                        return;
                    using var image = DecodePresentationImage(new PresentationImage(extension, bytes));
                    if (image is null)
                        return;
                    // The thumbnail of LaunchBox is the image itself: its size tells the quality.
                    var full = candidate.Thumbnail == candidate.Image ? new Vector2I(image.GetWidth(), image.GetHeight()) : default;
                    int longest = Math.Max(image.GetWidth(), image.GetHeight());
                    if (longest > 512)
                        image.Resize(Math.Max(1, image.GetWidth() * 512 / longest), Math.Max(1, image.GetHeight() * 512 / longest), Image.Interpolation.Bilinear);
                    var texture = ImageTexture.CreateFromImage(image);
                    texture.SetMeta("full", full);
                    thumbnails[cacheKey] = texture;
                    picture.Texture = texture;
                    SetQuality(quality, candidate, full);
                }
                catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException
                    or OperationCanceledException or UnauthorizedAccessException or MetadataThrottledException) { }
                finally
                {
                    if (IsInstanceValid(picture))
                        picture.TreeExiting -= deadline.Cancel;
                    Done();
                }
            }

            search.Pressed += () => RunSearch(true);
            query.TextSubmitted += _ => RunSearch(true);
            provider.ItemSelected += _ => RunSearch(false);

            async void RunAutomatic(Func<CancellationToken, Task<string>> run, bool album)
            {
                if (autoPart is null || autoAlbum is null)
                    return;
                activeSearch?.Cancel();
                using var request = new CancellationTokenSource();
                activeSearch = request;
                autoPart.Disabled = autoAlbum.Disabled = true;
                var focus = album ? autoAlbum : autoPart;
                status.Text = T("Buscando automáticamente…", "Searching automatically…");
                try
                {
                    string text = await run(request.Token);
                    changed = true;
                    if (!IsInstanceValid(status))
                        return;
                    status.Text = text;
                    RefreshCurrent();
                    RefreshTabIcon();
                    RefreshAlbumIcons();
                    // The automatic choice shows its badge in the versions.
                    Render(false);
                }
                catch (OperationCanceledException) when (request.IsCancellationRequested)
                {
                    if (IsInstanceValid(status))
                        status.Text = T("Búsqueda automática cancelada.", "Automatic search cancelled.");
                }
                finally
                {
                    if (activeSearch == request)
                        activeSearch = null;
                    if (IsInstanceValid(autoPart))
                    {
                        autoPart.Disabled = autoAlbum.Disabled = false;
                        if (dialog.GuiGetFocusOwner() is null)
                            focus.GrabFocus();
                    }
                }
            }
            if (autoPart is not null && target.Automatic is { } automaticPart)
                autoPart.Pressed += () => RunAutomatic(automaticPart, album: false);
            if (autoAlbum is not null && target.AutomaticAlbum is { } automaticAlbum)
                autoAlbum.Pressed += () => RunAutomatic(automaticAlbum, album: true);

            fromFile.Pressed += () =>
            {
                if (_resourceFileOverride is { } pick)
                {
                    if (pick() is { } picked)
                        UseFile(picked);
                    return;
                }
                string filter = music ? "*.flac,*.wav,*.mp3,*.ogg,*.m4a,*.aac,*.webm,*.opus" : manual ? "*.pdf,*.cbz,*.png,*.jpg,*.jpeg,*.webp" : "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif";
                string start = System.Environment.GetFolderPath(music ? System.Environment.SpecialFolder.MyMusic : System.Environment.SpecialFolder.MyPictures);
                ShowFileBrowser("ResourceFileBrowser", music ? T("Elegir un audio", "Choose an audio file") : T("Elegir una imagen", "Choose a picture"), fromFile,
                    FileBrowserMode.OpenFile, [.. FileBrowsing.FromFilter(filter)], Directory.Exists(start) ? start : null, null,
                    picked => Callable.From(() =>
                    {
                        if (IsInstanceValid(fromFile))
                            UseFile(picked);
                    }).CallDeferred());
            };

            void UseFile(string file)
            {
                if (!Path.IsPathFullyQualified(file) || !File.Exists(file))
                {
                    status.Text = T("Elige un archivo que exista.", "Choose a file that exists.");
                    return;
                }
                if (new FileInfo(file).Length is 0 or > ResourceStore.MaxPresentationImageBytes && !music && !manual)
                {
                    status.Text = T("La imagen debe ocupar menos de 16 MB.", "The image must be under 16 MB.");
                    return;
                }
                if (music || manual && Path.GetExtension(file).ToLowerInvariant() is ".pdf" or ".cbz")
                {
                    // Not an image: nothing to compare, only the confirmation when it replaces one.
                    Apply(() => { using var input = File.OpenRead(file); target.Store(Path.GetFileName(file), input, null, null); });
                    return;
                }
                byte[] bytes = File.ReadAllBytes(file);
                string extension = Path.GetExtension(file).ToLowerInvariant() is ".jpeg" ? ".jpg" : Path.GetExtension(file).ToLowerInvariant();
                using var image = DecodePresentationImage(new PresentationImage(extension, bytes));
                pending = (bytes, extension, Path.GetFileName(file));
                chosen = null;
                lastResultWasLocal = true;
                ShowPreview(image is null ? null : ImageTexture.CreateFromImage(image),
                    T($"Archivo de tu equipo: {Path.GetFileName(file)} · {FormatBytes(bytes.Length)}", $"File on your computer: {Path.GetFileName(file)} · {FormatBytes(bytes.Length)}"), null);
            }

            use.Pressed += () =>
            {
                if (pending is not { } ready)
                    return;
                string? commons = chosen is { Provider: "commons", Page: { } page } ? page.AbsoluteUri : null;
                var origin = chosen is { } item ? new ResourceOrigin(item.Provider, item.Image.AbsoluteUri, CandidateLabel(item)) : null;
                Apply(() => { using var input = new MemoryStream(ready.Bytes); target.Store(ready.Name, input, commons, origin); });
            };

            if (music && album is null)
                BuildThemeMusicPanel(dialog, right, status, game, store => Apply(store));
            if (recordSearch)
            {
                status.Text = "";
                BuildVinylSearchPanel(dialog, right, status, album!, target.Current, candidate => Apply(() =>
                {
                    // The processed record (square, transparent around it) is what the album wears; its description and,
                    // when the provider allows it, the original photo are kept beside it.
                    string label = string.Join(" · ", new[] { candidate.Origin.Edition, ConfidenceName(candidate.Evaluation.Confidence) }.Where(text => text.Length > 0));
                    using (var input = new MemoryStream(candidate.ProcessedPng))
                        target.Store($"vinyl-{candidate.Key}.png", input, null, new ResourceOrigin(candidate.Origin.SourceId, candidate.Origin.Image.Image.AbsoluteUri, label));
                    VinylArchive.Save(_dataDirectory, album!.Id, candidate, manual: true);
                    GD.Print($"Vinyl search: a {candidate.Evaluation.Confidence} record from {candidate.Origin.SourceId} applied to album {album.Id}.");
                }), action => back = action);
            }

            void Apply(Action store)
            {
                void Run()
                {
                    try
                    {
                        store();
                        changed = true;
                        status.Text = T("Recurso guardado.", "Resource saved.");
                        GD.Print($"Resource manager: {target.Name} saved.");
                    }
                    catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException
                        or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
                    {
                        GD.PushWarning($"Resource manager save failed ({error.GetType().Name}).");
                        status.Text = T("No se pudo guardar el recurso. Revisa el archivo y el espacio disponible.",
                            "Could not save the resource. Check the file and the available space.");
                    }
                    if (!IsInstanceValid(preview))
                        return;
                    RefreshCurrent();
                    RefreshTabIcon();
                    if (preview.Visible)
                        HidePreview();
                    Render(false);
                }
                // Replacing asks first, and so does removing the full cover or its parts; filling an empty place does not.
                var displaced = target.Displaced?.Invoke() ?? [];
                bool replaces = target.HasCurrent();
                if (replaces || displaced.Count > 0)
                {
                    string text = replaces ? T($"«{target.Name}» ya tiene un recurso. El nuevo lo sustituirá.", $"\"{target.Name}\" already has a resource. The new one will take its place.") : "";
                    if (displaced.Count > 0)
                        text = (text.Length > 0 ? text + " " : "") + DisplacedText(displaced);
                    ShowConfirm("ResourceReplaceConfirm", replaces ? T("¿Reemplazar el recurso?", "Replace the resource?") : T("¿Aplicar el recurso?", "Apply the resource?"),
                        text, replaces ? T("Reemplazar", "Replace") : T("Aplicar", "Apply"), Run, use.Visible && preview.Visible ? use : fromFile);
                }
                else
                    Run();
            }

            remove.Pressed += () =>
            {
                if (target.Remove is not { } removal)
                    return;
                ShowConfirm("ResourceRemoveConfirm", T("¿Quitar el recurso?", "Remove the resource?"),
                    T("El archivo se conserva si otro recurso usa el mismo contenido.", "The file is kept while another resource uses the same content."),
                    T("Quitar", "Remove"), () =>
                    {
                        removal();
                        changed = true;
                        if (IsInstanceValid(remove))
                        {
                            RefreshCurrent();
                            RefreshTabIcon();
                        }
                    }, remove);
            };

            tools.Pressed += () =>
            {
                dialog.Hide();
                // The full resources page keeps the image editor, the cover split, Steam and the HTTPS link (phase 4).
                ShowResources(profile, game, context.ReturnToSelection(), target.Request.Kind);
            };

            // The versions appear at once: the search starts by itself (once per tab in this visit).
            if (found.TryGetValue(key, out var earlier))
                Show(earlier, false);
            else if (usable.Length > 0 && !music && !recordSearch)
                Callable.From(() =>
                {
                    if (IsInstanceValid(results))
                        RunSearch(false);
                }).CallDeferred();
        }

        // Album art: the three tabs show their current image (the automatic search may change all of them).
        void RefreshAlbumIcons()
        {
            if (album is null)
                return;
            foreach (var button in tabButtons)
            {
                string name = button.Name;
                if (name.StartsWith("ResourceTabAlbum", StringComparison.Ordinal) && Enum.TryParse<MusicArt>(name["ResourceTabAlbum".Length..], out var art)
                    && AlbumTarget(album, art).Current() is { } image)
                    button.Icon = ThumbnailIcon(image, ScaledWidth(40));
            }
            PaintTabStates();
        }

        void RefreshTabIcon()
        {
            if (current < 0 || current >= tabButtons.Count || !tabButtons[current].Name.ToString().StartsWith("ResourceTab", StringComparison.Ordinal))
                return;
            string name = tabButtons[current].Name;
            if (int.TryParse(name["ResourceTab".Length..], out int index) && index < tabs.Count && tabs[index].Kind != ResourceKind.Music
                && LoadPresentationArt(game.Id, tabs[index].Kind, tabs[index].Slot) is { } art)
                tabButtons[current].Icon = ThumbnailIcon(art, ScaledWidth(40));
            PaintTabStates();
            RefreshAlbumIcons();
        }

        // ---- Sets: a whole edition at once ----

        void ShowSetsTab()
        {
            var columns = new HBoxContainer { Name = "ResourceColumns", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            columns.AddThemeConstantOverride("separation", Math.Max(20, ScaledWidth(28)));
            page.AddChild(columns);
            var front = tabs.FirstOrDefault(tab => tab.Kind == ResourceKind.FrontCover);
            if (front is null)
                return;
            var frontTarget = GameTarget(front);
            var (left, refreshLeft, _) = CurrentCard(frontTarget, columns);
            Neighbours(left);
            var right = new VBoxContainer { Name = "ResourceSetsColumn", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            right.AddThemeConstantOverride("separation", 10);
            columns.AddChild(right);
            var head = new HBoxContainer();
            right.AddChild(head);
            var section = ManagerText(T("Conjuntos", "Sets"), 28, bold: true);
            section.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            head.AddChild(section);
            var counter = ManagerText("", 14, ManagerMuted, name: "ResourceSetsCounter");
            counter.AutowrapMode = TextServer.AutowrapMode.Off;
            counter.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            head.AddChild(counter);
            var status = ManagerText(T("Portada, contraportada, lomo y discos de una misma edición, aplicados juntos.",
                "Front, back, spine and discs of one edition, applied together."), 13, ManagerMuted, name: "ResourceSetsStatus");
            right.AddChild(status);
            var scroll = new ScrollContainer { Name = "ResourceSetsScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
            right.AddChild(scroll);
            var grid = new GridContainer { Name = "ResourceSets", Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", 16);
            grid.AddThemeConstantOverride("v_separation", 16);
            var margin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            foreach (string edge in new[] { "left", "top", "right", "bottom" })
                margin.AddThemeConstantOverride($"margin_{edge}", 6);
            margin.AddChild(grid);
            scroll.AddChild(margin);
            int cardWidth = ScaledWidth(500);
            int pieceHeight = ScaledWidth(120);
            scroll.Resized += () => grid.Columns = Math.Max(1, (int)((scroll.Size.X - 20) / (cardWidth + 16)));

            var assignment = _database.PhysicalFormats.Assign(game);
            int discs = PhysicalFormats.DiscCount(details);
            var query = QueryFor("box");
            async void Load()
            {
                IReadOnlyList<ArtworkSet> sets;
                if (_artworkSetsOverride is { } fake)
                    sets = fake(query);
                else if (!_database.LaunchBox.Available)
                {
                    status.Text = T("Los conjuntos vienen de LaunchBox. Descarga su base en Menú universal › Ajustes › Recursos gráficos › Proveedores de imágenes.",
                        "Sets come from LaunchBox. Download its database in Universal menu › Settings › Artwork › Image providers.");
                    return;
                }
                else
                    sets = await Task.Run(() => _database.LaunchBox.Sets(query, discs));
                if (!IsInstanceValid(grid))
                    return;
                counter.Text = sets.Count == 0 ? "" : T($"{sets.Count} {(sets.Count == 1 ? "edición" : "ediciones")} · tu región primero",
                    $"{sets.Count} {(sets.Count == 1 ? "edition" : "editions")} · your region first");
                if (sets.Count == 0)
                    status.Text = T("LaunchBox no tiene ediciones completas de este juego.", "LaunchBox has no complete editions of this game.");
                int index = 0;
                foreach (var set in sets)
                {
                    var button = new Button { Name = $"ResourceSet{index++}", CustomMinimumSize = new Vector2(cardWidth, pieceHeight + ScaledWidth(90)),
                        AccessibilityName = $"{RegionName(set.Region)} · {set.Platform}" };
                    CardStyle(button);
                    var body = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                    body.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.KeepSize, 12);
                    button.AddChild(body);
                    var strip = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                        Alignment = BoxContainer.AlignmentMode.Center };
                    strip.AddThemeConstantOverride("separation", 8);
                    body.AddChild(strip);
                    foreach (var (kind, slot, image) in set.Pieces)
                    {
                        float aspect = ResourceCatalog.Tabs(assignment).FirstOrDefault(tab => tab.Kind == kind && tab.Slot == slot)?.Aspect ?? 0.7f;
                        var piece = ArtFrame($"ResourceSetPiece{kind}{slot}", aspect, aspect >= 1 ? (int)(pieceHeight * aspect) : pieceHeight);
                        piece.Box.MouseFilter = Control.MouseFilterEnum.Ignore;
                        piece.Box.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                        strip.AddChild(piece.Box);
                        LoadSetPiece(image, piece.Picture);
                    }
                    var title = ManagerText($"{RegionName(set.Region)} · {set.Platform}", 16, bold: true);
                    title.MouseFilter = Control.MouseFilterEnum.Ignore;
                    body.AddChild(title);
                    var meta = ManagerText(T($"LaunchBox · {set.Pieces.Count} piezas", $"LaunchBox · {set.Pieces.Count} pieces"), 13, ManagerMuted);
                    meta.MouseFilter = Control.MouseFilterEnum.Ignore;
                    body.AddChild(meta);
                    grid.AddChild(button);
                    var chosen = set;
                    button.Pressed += () => ConfirmSet(chosen, status, refreshLeft, button);
                }
            }
            Load();
        }

        async void LoadSetPiece(ArtworkCandidate candidate, TextureRect picture)
        {
            if (thumbnails.TryGetValue(candidate.Thumbnail.AbsoluteUri, out var cached))
            {
                picture.Texture = cached;
                return;
            }
            try
            {
                var (bytes, extension) = _artworkFetchOverride is { } fetch ? fetch(candidate, true)
                    : await ArtworkProviders.DownloadAsync(DownloadClient, candidate, thumbnail: true);
                using var image = DecodePresentationImage(new PresentationImage(extension, bytes));
                if (image is null || !IsInstanceValid(picture))
                    return;
                int longest = Math.Max(image.GetWidth(), image.GetHeight());
                if (longest > 400)
                    image.Resize(Math.Max(1, image.GetWidth() * 400 / longest), Math.Max(1, image.GetHeight() * 400 / longest), Image.Interpolation.Bilinear);
                picture.Texture = thumbnails[candidate.Thumbnail.AbsoluteUri] = ImageTexture.CreateFromImage(image);
            }
            catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException
                or TaskCanceledException or UnauthorizedAccessException or MetadataThrottledException) { }
        }

        void ConfirmSet(ArtworkSet set, Label status, Action refreshLeft, Button opener)
        {
            bool replaces = set.Pieces.Any(piece => _database.Resources.List(game.Id).Any(item => item.Kind == piece.Kind && item.Slot == piece.Slot));
            bool dropsWhole = set.Pieces.Any(piece => piece.Kind is ResourceKind.FrontCover or ResourceKind.BackCover or ResourceKind.Spine)
                && _database.Resources.List(game.Id).Any(item => item.Kind == ResourceKind.FullCover);
            async void Run()
            {
                status.Text = T("Descargando el conjunto…", "Downloading the set…");
                int saved = 0;
                foreach (var (kind, slot, image) in set.Pieces)
                {
                    try
                    {
                        var (bytes, extension) = _artworkFetchOverride is { } fetch ? fetch(image, false)
                            : await ArtworkProviders.DownloadAsync(DownloadClient, image);
                        using var input = new MemoryStream(bytes);
                        _database.Resources.ImportAt(game.Id, kind, slot, $"launchbox-{kind}-{slot}{extension}".ToLowerInvariant(), input,
                            origin: new ResourceOrigin(image.Provider, image.Image.AbsoluteUri, CandidateLabel(image)));
                        saved++;
                    }
                    catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException or IOException
                        or TaskCanceledException or UnauthorizedAccessException or MetadataThrottledException or Microsoft.Data.Sqlite.SqliteException)
                    {
                        GD.PushWarning($"Resource manager: a set piece failed ({error.GetType().Name}).");
                    }
                }
                if (saved > 0 && dropsWhole)
                    _database.Resources.Remove(game.Id, ResourceKind.FullCover, 0);
                changed |= saved > 0;
                GD.Print($"Resource manager: set applied ({saved}/{set.Pieces.Count}).");
                if (!IsInstanceValid(status))
                    return;
                status.Text = saved == set.Pieces.Count ? T($"Conjunto aplicado: {saved} piezas.", $"Set applied: {saved} pieces.")
                    : T($"Se aplicaron {saved} de {set.Pieces.Count} piezas; las demás no se pudieron descargar.",
                        $"{saved} of {set.Pieces.Count} pieces applied; the others could not be downloaded.");
                refreshLeft();
                // The tab cards show the new images.
                for (int index = 0; index < tabButtons.Count; index++)
                    if (tabButtons[index].Name.ToString() is var name && name.StartsWith("ResourceTab", StringComparison.Ordinal)
                        && int.TryParse(name["ResourceTab".Length..], out int at) && at < tabs.Count && tabs[at].Kind != ResourceKind.Music
                        && LoadPresentationArt(game.Id, tabs[at].Kind, tabs[at].Slot) is { } art)
                        tabButtons[index].Icon = ThumbnailIcon(art, ScaledWidth(40));
                PaintTabStates();
                found.Clear();
            }
            string pieces = string.Join(", ", set.Pieces.Select(piece => tabs.FirstOrDefault(tab => tab.Kind == piece.Kind && tab.Slot == piece.Slot)?.Name(_language)
                ?? piece.Kind.ToString()));
            ShowConfirm("ResourceSetConfirm", T("¿Usar este conjunto?", "Use this set?"),
                (replaces ? T($"Se sustituirán: {pieces}.", $"These will be replaced: {pieces}.") : T($"Se añadirán: {pieces}.", $"These will be added: {pieces}."))
                    + (dropsWhole ? " " + DisplacedText([ResourceKind.FullCover]) : ""),
                T("Usar conjunto", "Use set"), Run, opener, destructive: false);
        }

        void ShowFormatTab()
        {
            var assignment = _database.PhysicalFormats.Assign(game);
            var info = _database.Metadata.GetDetails(game.Id);
            var card = new PanelContainer { Name = "ResourceFormatCard", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", Rounded(new Color(1, 1, 1, 0.035f), 16, ManagerCardBorder, 1, Math.Max(18, ScaledWidth(24))));
            page.AddChild(card);
            var content = new VBoxContainer();
            content.AddThemeConstantOverride("separation", 12);
            card.AddChild(content);
            content.AddChild(ManagerText(T("Formato y estante", "Format and shelf"), 28, bold: true));
            var grid = new GridContainer { Name = "ResourceFormatGrid", Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 16);
            grid.AddThemeConstantOverride("v_separation", 10);
            content.AddChild(grid);
            Label Caption(string text)
            {
                var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
                grid.AddChild(label);
                return label;
            }

            Caption(T("Formato físico", "Physical format"));
            var format = new OptionButton { Name = "ResourceFormat", AccessibilityName = T("Formato físico", "Physical format"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            format.AddItem(T($"Automático: {assignment.Proposed.Name(_language)}", $"Automatic: {assignment.Proposed.Name(_language)}"));
            foreach (var item in PhysicalFormats.All)
                format.AddItem(item.Name(_language));
            format.Select(assignment.Manual ? PhysicalFormats.All.ToList().FindIndex(item => item.Key == assignment.Format.Key) + 1 : 0);
            grid.AddChild(format);

            // Regional variant: the region of the artwork and metadata on the same model (R7, clarification 1).
            Caption(T("Región", "Region"));
            var regions = new (string Value, string Spanish, string English)[]
            {
                ("", "Sin indicar", "Not set"), ("USA", "América (NTSC-U)", "America (NTSC-U)"),
                ("Europe", "Europa (PAL)", "Europe (PAL)"), ("Japan", "Japón (NTSC-J)", "Japan (NTSC-J)")
            }.ToList();
            if (regions.All(item => !item.Value.Equals(info.Region, StringComparison.OrdinalIgnoreCase)))
                regions.Add((info.Region, info.Region, info.Region));
            var region = new OptionButton { Name = "ResourceRegion", AccessibilityName = T("Región", "Region") };
            foreach (var item in regions)
                region.AddItem(T(item.Spanish, item.English));
            region.Select(regions.FindIndex(item => item.Value.Equals(info.Region, StringComparison.OrdinalIgnoreCase)));
            grid.AddChild(region);

            Caption(T("Edición", "Edition"));
            var edition = new LineEdit { Name = "ResourceEdition", Text = info.DistributionFormat, MaxLength = 120,
                PlaceholderText = T("Estándar, SteelBook, Big box, coleccionista…", "Standard, SteelBook, big box, collector's…"),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            grid.AddChild(edition);

            Caption(T("Discos o cartuchos", "Discs or cartridges"));
            var discs = new SpinBox { Name = "ResourceDiscs", MinValue = 1, MaxValue = ResourceStore.MaxDiscs, Step = 1,
                Value = PhysicalFormats.DiscCount(info), AccessibilityName = T("Discos", "Discs") };
            grid.AddChild(discs);

            // A PC game on another console's shelf keeps running as a PC game (R2, R7).
            Caption(T("Estante", "Shelf"));
            var shelves = new List<string?> { null };
            foreach (string platform in _library.ListPlatforms().Concat(DisplayConsoles)
                .Where(platform => PhysicalFormats.Fold(platform) != PhysicalFormats.Fold(game.Platform))
                .DistinctBy(PhysicalFormats.Fold).OrderBy(platform => platform, StringComparer.CurrentCultureIgnoreCase))
                shelves.Add(platform);
            string? shownShelf = _database.Shelves.DisplayPlatform(game.Id);
            if (shownShelf is not null && shelves.All(item => item is null || PhysicalFormats.Fold(item) != PhysicalFormats.Fold(shownShelf)))
                shelves.Add(shownShelf);
            var shelf = new OptionButton { Name = "ResourceShelf", AccessibilityName = T("Estante", "Shelf") };
            foreach (var item in shelves)
                shelf.AddItem(item is null ? T($"El suyo ({game.Platform})", $"Its own ({game.Platform})") : item);
            shelf.Select(Math.Max(0, shelves.FindIndex(item => item is not null && shownShelf is not null && PhysicalFormats.Fold(item) == PhysicalFormats.Fold(shownShelf))));
            grid.AddChild(shelf);

            content.AddChild(ManagerText(T($"Se ejecuta siempre como juego de {game.Platform}; el estante solo cambia dónde se muestra y su caja.",
                $"It always runs as a {game.Platform} game; the shelf only changes where it shows and its case."), 14, ManagerMuted));
            var status = new Label { Name = "ResourceFormatStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            var apply = new Button { Name = "ResourceFormatApply", Text = T("Guardar formato y estante", "Save format and shelf") };
            CardStyle(apply, 999);
            content.AddChild(apply);
            content.AddChild(status);
            apply.Pressed += () =>
            {
                string? formatKey = format.Selected <= 0 ? null : PhysicalFormats.All[format.Selected - 1].Key;
                _database.PhysicalFormats.Choose(game.Id, formatKey, assignment.Format.DimensionSource == DimensionSource.Custom
                    ? new PhysicalDimensions(assignment.Format.Width, assignment.Format.Height, assignment.Format.Depth) : null);
                _database.Metadata.SaveDetails(game.Id, _database.Metadata.GetDetails(game.Id) with
                {
                    Region = regions[Math.Max(0, region.Selected)].Value,
                    DistributionFormat = edition.Text.Trim(),
                    DiscCount = ((int)discs.Value).ToString(System.Globalization.CultureInfo.InvariantCulture)
                });
                _database.Shelves.SetDisplayPlatform(game.Id, shelves[Math.Max(0, shelf.Selected)]);
                details = _database.Metadata.GetDetails(game.Id);
                displayPlatform = _database.Shelves.DisplayPlatform(game.Id);
                shownPlatform = displayPlatform ?? game.Platform;
                crumbs.Text = T($"Cajas y manuales › {shownPlatform} › {game.Title}", $"Box art & manuals › {shownPlatform} › {game.Title}").ToUpper(System.Globalization.CultureInfo.CurrentCulture);
                found.Clear();
                changed = true;
                GD.Print("Resource manager: format and shelf saved.");
                // The tabs follow the format and its number of discs; the format stays selected.
                BuildTabs("ResourceTabFormat");
                if (page.FindChild("ResourceFormatStatus", true, false) is Label saved)
                    saved.Text = T("Guardado.", "Saved.");
            };

            // Own 3D model of the format: a GLB that meets the contract of docs/ARCHITECTURE.md, or the built-in model.
            // Hidden at the user's request (2026-12-12): the code stays and a GLB already in place is still used.
            content.AddChild(new HSeparator { Visible = false });
            string modelFile = Path.Combine(_dataDirectory, "models", assignment.Format.Key + ".glb");
            var modelInfo = new Label { Name = "ResourceModelInfo", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
            content.AddChild(modelInfo);
            void ModelText() => modelInfo.Text = File.Exists(modelFile)
                ? T($"Modelo 3D propio para «{assignment.Format.Name(_language)}»: {Path.GetFileName(modelFile)}. Si no cumple el contrato, se usa el modelo integrado.",
                    $"Own 3D model for \"{assignment.Format.Name(_language)}\": {Path.GetFileName(modelFile)}. If it does not meet the contract, the built-in model is used.")
                : T($"«{assignment.Format.Name(_language)}» usa el modelo integrado. Puedes poner un GLB propio; lo comparten todos los juegos con este formato.",
                    $"\"{assignment.Format.Name(_language)}\" uses the built-in model. You can set your own GLB; every game with this format shares it.");
            ModelText();
            var modelRow = new HBoxContainer { Visible = false };
            content.AddChild(modelRow);
            var modelPath = new LineEdit { Name = "ResourceModelPath", PlaceholderText = "GLB", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            modelRow.AddChild(modelPath);
            var modelBrowse = new Button { Name = "ResourceModelBrowse", Text = T("Explorar…", "Browse…") };
            modelBrowse.Pressed += () => SelectPath(modelPath, GameSource.Rom, folder: false, "*.glb", T("Modelos GLB", "GLB models"));
            modelRow.AddChild(modelBrowse);
            var modelImport = new Button { Name = "ResourceModelImport", Text = T("Usar modelo", "Use model") };
            modelRow.AddChild(modelImport);
            var modelRemove = new Button { Name = "ResourceModelRemove", Text = T("Quitar modelo propio", "Remove own model"), Disabled = !File.Exists(modelFile), Visible = false };
            content.AddChild(modelRemove);
            foreach (var button in new[] { modelBrowse, modelImport, modelRemove })
                CardStyle(button, 10);
            modelImport.Pressed += () =>
            {
                string source = modelPath.Text.Trim();
                if (!Path.IsPathFullyQualified(source) || !File.Exists(source) || !source.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)
                    || new FileInfo(source).Length is 0 or > PhysicalModelLimit)
                {
                    status.Text = T("Elige un archivo GLB de menos de 64 MB.", "Choose a GLB file under 64 MB.");
                    return;
                }
                void Copy()
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(modelFile)!);
                    File.Copy(source, modelFile, overwrite: true);
                    changed = true;
                    modelRemove.Disabled = false;
                    ModelText();
                }
                if (File.Exists(modelFile))
                    ShowConfirm("ResourceReplaceConfirm", T("¿Reemplazar el modelo?", "Replace the model?"),
                        T("Ya hay un modelo propio para este formato.", "There is already an own model for this format."), T("Reemplazar", "Replace"), Copy, modelImport);
                else
                    Copy();
            };
            modelRemove.Pressed += () => ShowConfirm("ResourceRemoveConfirm", T("¿Quitar el modelo propio?", "Remove the own model?"),
                T("Volverá a usarse el modelo integrado.", "The built-in model will be used again."), T("Quitar", "Remove"), () =>
                {
                    File.Delete(modelFile);
                    changed = true;
                    modelRemove.Disabled = true;
                    ModelText();
                }, modelRemove);
            format.GrabFocus();
        }

        if (boxButton is not null)
        {
            boxButton.ItemSelected += index =>
            {
                var chosen = presentations[index];
                _database.PhysicalFormats.Choose(game.Id, PhysicalFormats.PcFormatKey(chosen));
                changed = true;
                found.Clear();
                GD.Print($"Resource manager: PC game shown as {chosen}.");
                // The tabs follow the new format; the front cover stays selected.
                BuildTabs(null);
                int front = tabs.ToList().FindIndex(tab => tab.Kind == ResourceKind.FrontCover);
                int frontButton = tabButtons.FindIndex(button => button.Name == $"ResourceTab{front}");
                if (frontButton >= 0)
                    Select(frontButton);
            };
        }

        if (album is not null)
        {
            BuildTabs(null);
            OpenFullScreenWindow(dialog, tabButtons[Math.Max(0, current)]);
            return;
        }
        var initialTabs = ResourceCatalog.Tabs(_database.PhysicalFormats.Assign(game));
        BuildTabs(null);
        // The tab of the wanted resource (the front cover by default).
        int wanted = ResourceCatalog.Default(initialTabs, select);
        int start = tabButtons.FindIndex(button => button.Name == $"ResourceTab{wanted}");
        Select(Math.Max(0, start));
        OpenFullScreenWindow(dialog, tabButtons[Math.Max(0, current)]);
    }

    /// <summary>A result as a card: the image with its real shape, a badge, «region · type», the provider and the quality.</summary>
    private (Button Button, TextureRect Picture, Control Quality) ResultCard(ArtworkCandidate candidate, int index, float aspect, int cell, int longest,
        bool best, bool inUse)
    {
        var button = new Button { Name = $"ResourceResult{index}", TooltipText = candidate.Title, AccessibilityName = $"{CandidateLabel(candidate)} · {candidate.Title}",
            CustomMinimumSize = new Vector2(cell, 0) };
        CardStyle(button);
        if (inUse)
            button.AddThemeStyleboxOverride("normal", Rounded(new Color(1, 1, 1, 0.06f), 12, new Color(1, 1, 1, 0.85f), 2, 8));
        var body = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        body.AddThemeConstantOverride("separation", 6);
        body.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.KeepSize, 10);
        button.AddChild(body);
        var frame = ArtFrame($"ResourceResultArt{index}", aspect, longest);
        frame.Box.MouseFilter = Control.MouseFilterEnum.Ignore;
        frame.Picture.MouseFilter = Control.MouseFilterEnum.Ignore;
        frame.Box.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        body.AddChild(frame.Box);
        if (inUse || best)
        {
            var badge = inUse ? Pill(T("En uso · tu elección", "In use · your pick"), Colors.White, new Color("101320"), "ResourceBadgeInUse")
                : Pill(T("Mejor coincidencia", "Best match"), ManagerAccent, Colors.White, "ResourceBadgeBest");
            badge.Position = new Vector2(18, 18);
            button.AddChild(badge);
        }
        var label = ManagerText(CandidateLabel(candidate), 15, bold: true);
        label.MouseFilter = Control.MouseFilterEnum.Ignore;
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        body.AddChild(label);
        // Album art: the album and artist as the provider names them, and its edition.
        string album = string.Join(" — ", new[] { candidate.Album, candidate.Artist, candidate.Edition }.Where(part => part.Length > 0));
        if (album.Length > 0)
        {
            var subtitle = ManagerText(album, 13, ManagerMuted, name: "ResourceResultAlbum");
            subtitle.MouseFilter = Control.MouseFilterEnum.Ignore;
            subtitle.AutowrapMode = TextServer.AutowrapMode.Off;
            subtitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            body.AddChild(subtitle);
            button.TooltipText = album;
        }
        var footer = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        body.AddChild(footer);
        var source = ManagerText(ArtworkProviders.Find(candidate.Provider)?.Name ?? candidate.Provider, 13, ManagerMuted);
        source.MouseFilter = Control.MouseFilterEnum.Ignore;
        source.AutowrapMode = TextServer.AutowrapMode.Off;
        source.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        source.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        footer.AddChild(source);
        var quality = new MarginContainer { Name = "ResourceQuality", MouseFilter = Control.MouseFilterEnum.Ignore };
        footer.AddChild(quality);
        SetQuality(quality, candidate, default);
        // The card is as tall as its content.
        button.CustomMinimumSize = new Vector2(cell, frame.Box.CustomMinimumSize.Y + ScaledWidth(album.Length > 0 ? 98 : 76));
        return (button, frame.Picture, quality);
    }

    /// <summary>HD, sharp or low resolution, from the image's size once known.</summary>
    private void SetQuality(Control holder, ArtworkCandidate candidate, Vector2I measured)
    {
        foreach (var child in holder.GetChildren())
            child.QueueFree();
        int width = measured.X > 0 ? measured.X : candidate.Width, height = measured.Y > 0 ? measured.Y : candidate.Height;
        if (width <= 0 || height <= 0)
            return;
        // The real size, quietly; only HD stands out (instrucción del usuario, 2026-12-18: «Baja resolución» on almost
        // every card said nothing).
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        if (Math.Max(width, height) >= 1400)
            row.AddChild(Pill("HD", new Color(0.35f, 0.4f, 0.95f, 0.55f), Colors.White, "ResourceHd"));
        var size = ManagerText($"{width} × {height}", 12, ManagerMuted, name: "ResourceSize");
        size.AutowrapMode = TextServer.AutowrapMode.Off;
        size.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(size);
        holder.AddChild(row);
    }

    private ImageTexture ThumbnailIcon(Texture2D art, int height)
    {
        using var image = art.GetImage();
        if (image is null || image.IsEmpty())
            return (ImageTexture)UniversalIcons.Get("image", height);
        if (image.IsCompressed())
            image.Decompress();
        int width = Math.Clamp((int)Math.Round(height * (float)image.GetWidth() / Math.Max(1, image.GetHeight())), 6, height * 2);
        image.Resize(width, height, Image.Interpolation.Bilinear);
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>The words for the web search: the part being looked for, in English.</summary>
    private static string SearchPart(ResourceTab tab) => tab.Kind switch
    {
        ResourceKind.FrontCover => "front cover",
        ResourceKind.BackCover => "back cover",
        ResourceKind.Spine => "box spine",
        ResourceKind.FullCover => "full cover",
        ResourceKind.Interior => "wallpaper",
        ResourceKind.Disc when tab.English.Contains("Cartridge", StringComparison.OrdinalIgnoreCase) => "cartridge label",
        ResourceKind.Disc when tab.English.Contains("UMD", StringComparison.OrdinalIgnoreCase) => "UMD",
        ResourceKind.Disc => "disc",
        ResourceKind.Manual => "manual",
        ResourceKind.Logo => "logo",
        ResourceKind.Icon => "icon",
        ResourceKind.Card => "banner",
        ResourceKind.Background => "wallpaper",
        ResourceKind.Screenshot => "screenshot",
        _ => ""
    };

    /// <summary>«Norteamérica · escaneo», «mobygames.com · web», «SteamGridDB · Ana»…</summary>
    private string CandidateLabel(ArtworkCandidate candidate)
    {
        // Album art: «Vinilo · 2013 · Alemania», and whether it must be reviewed. A CD says so even if it dresses a sleeve.
        if (candidate.Format != MusicFormat.Unknown || candidate.Album.Length > 0)
            return string.Join(" · ", new[] { FormatName(candidate.Format), candidate.Year, CountryName(candidate.Region),
                candidate.OfferedFront ? T("portada", "front cover") : MusicArtworkPriority.NeedsReview(candidate) ? T("revisar", "review") : "" }.Where(part => part.Length > 0));
        string where = candidate.Provider switch
        {
            "launchbox" => RegionName(candidate.Region),
            "bing" => candidate.Region.StartsWith("www.", StringComparison.Ordinal) ? candidate.Region[4..] : candidate.Region,
            _ => candidate.Title
        };
        string kind = candidate.Variant == ArtworkVariant.Unknown ? "" : VariantName(candidate.Variant).ToLower(System.Globalization.CultureInfo.CurrentCulture);
        // A full cover offered on the front or back says so: only its side is used.
        string whole = candidate.Whole ? T("de carátula completa", "from a full cover") : "";
        return string.Join(" · ", new[] { where.Length > 0 ? where : T("Sin región", "No region"), kind, whole }.Where(part => part.Length > 0));
    }

    private string VariantName(ArtworkVariant variant) => variant switch
    {
        ArtworkVariant.Scan => T("Escaneo", "Scan"),
        ArtworkVariant.Reconstructed => T("Reconstruida", "Clean"),
        ArtworkVariant.FanArt => T("Fan art", "Fan art"),
        ArtworkVariant.Official => T("Oficial", "Official"),
        ArtworkVariant.Web => T("Web", "Web"),
        _ => T("Otra", "Other")
    };

    private string RegionName(string region) => region switch
    {
        "" => "",
        "North America" => T("Norteamérica", "North America"),
        "United States" => T("EE. UU.", "USA"),
        "Europe" => T("Europa", "Europe"),
        "Japan" => T("Japón", "Japan"),
        "World" => T("Mundial", "World"),
        "United Kingdom" => T("Reino Unido", "United Kingdom"),
        "Germany" => T("Alemania", "Germany"),
        "Spain" => T("España", "Spain"),
        "France" => T("Francia", "France"),
        "Italy" => T("Italia", "Italy"),
        "Korea" => T("Corea", "Korea"),
        "Brazil" => T("Brasil", "Brazil"),
        "Canada" => T("Canadá", "Canada"),
        "South America" => T("Sudamérica", "South America"),
        "The Netherlands" => T("Países Bajos", "The Netherlands"),
        "Russia" => T("Rusia", "Russia"),
        "Sweden" => T("Suecia", "Sweden"),
        _ => region
    };

    /// <summary>A picture inside a frame with the real proportions of the surface (portrait cover, thin spine, round disc).</summary>
    private (AspectRatioContainer Box, TextureRect Picture) ArtFrame(string name, float aspect, int longest)
    {
        aspect = Math.Clamp(aspect, 0.05f, 6f);
        var size = aspect >= 1 ? new Vector2(longest, Math.Max(24, longest / aspect)) : new Vector2(Math.Max(24, longest * aspect), longest);
        var box = new AspectRatioContainer { Name = name, Ratio = aspect, StretchMode = AspectRatioContainer.StretchModeEnum.Fit,
            CustomMinimumSize = size };
        var back = new Panel { Name = "Backdrop", MouseFilter = Control.MouseFilterEnum.Ignore };
        back.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.06f),
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6 });
        box.AddChild(back);
        var picture = new TextureRect { Name = "Picture", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddChild(picture);
        return (box, picture);
    }

    private ImageTexture? LoadLocalTexture(string path)
    {
        try
        {
            using var image = Image.LoadFromFile(path);
            return image is null || image.IsEmpty() ? null : ImageTexture.CreateFromImage(image);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>The part's own results, then the full covers not already among them; each provider's answer added up.</summary>
    private static ArtworkSearchResult WithFullCovers(ArtworkSearchResult own, ArtworkSearchResult covers)
    {
        var seen = own.Candidates.Select(item => item.Image.AbsoluteUri).ToHashSet(StringComparer.Ordinal);
        var candidates = own.Candidates.Concat(covers.Candidates.Where(item => seen.Add(item.Image.AbsoluteUri)).Select(item => item with { Whole = true })).ToList();
        var outcomes = own.Outcomes.Concat(covers.Outcomes).GroupBy(outcome => outcome.Provider).Select(group =>
        {
            int count = group.Sum(outcome => outcome.Count);
            var best = group.FirstOrDefault(outcome => outcome.Kind == ProviderOutcomeKind.Found) ?? group.First();
            return best with { Count = count };
        }).ToList();
        return new ArtworkSearchResult(candidates, outcomes);
    }

    /// <summary>What a provider answered, in full: the tooltip of its chip.</summary>
    private string ProviderOutcomeText(ProviderOutcome outcome)
    {
        string name = ArtworkProviders.Find(outcome.Provider)?.Name ?? outcome.Provider;
        return outcome.Kind switch
        {
            ProviderOutcomeKind.Found => $"{name}: {outcome.Count}",
            ProviderOutcomeKind.Empty => T($"{name}: sin resultados", $"{name}: no results"),
            ProviderOutcomeKind.NeedsCredential => T($"{name}: necesita tu clave (Ajustes › Recursos gráficos)", $"{name}: needs your key (Settings › Artwork)"),
            ProviderOutcomeKind.NeedsDownload => T($"{name}: descarga su base en Ajustes › Recursos gráficos", $"{name}: download its database in Settings › Artwork"),
            ProviderOutcomeKind.Rejected when ArtworkProviders.Find(outcome.Provider)?.Access == ProviderAccess.Credential =>
                T($"{name}: clave incorrecta (rechazada)", $"{name}: wrong key (refused)"),
            ProviderOutcomeKind.Rejected => T($"{name}: rechazó la consulta", $"{name}: refused the request"),
            ProviderOutcomeKind.AlbumNotFound => T($"{name}: no conoce el álbum", $"{name}: album not found"),
            ProviderOutcomeKind.NoImages => T($"{name}: tiene el álbum, sin esta imagen", $"{name}: has the album, not this image"),
            ProviderOutcomeKind.LowQuality => T($"{name}: solo imágenes de baja calidad (descartadas)", $"{name}: only low quality images (dropped)"),
            ProviderOutcomeKind.Throttled => T($"{name}: límite de consultas alcanzado{RetryText(outcome)}", $"{name}: request limit reached{RetryText(outcome)}"),
            ProviderOutcomeKind.Unavailable => T($"{name}: servicio no disponible ahora{RetryText(outcome)}", $"{name}: service unavailable now{RetryText(outcome)}"),
            ProviderOutcomeKind.Offline => T($"{name}: sin conexión o sin respuesta", $"{name}: offline or no answer"),
            _ => T($"{name}: respuesta inesperada o error interno", $"{name}: unexpected answer or internal error")
        };
    }

    /// <summary>What a provider answered, in a word or two: the text of its chip after its name.</summary>
    private string ProviderOutcomeShort(ProviderOutcome outcome) => outcome.Kind switch
    {
        ProviderOutcomeKind.Found or ProviderOutcomeKind.Empty => T("sin resultados", "no results"),
        ProviderOutcomeKind.NeedsCredential => T("necesita clave", "needs a key"),
        ProviderOutcomeKind.NeedsDownload => T("sin descargar", "not downloaded"),
        ProviderOutcomeKind.Rejected when ArtworkProviders.Find(outcome.Provider)?.Access == ProviderAccess.Credential => T("clave incorrecta", "wrong key"),
        ProviderOutcomeKind.Rejected => T("rechazada", "refused"),
        ProviderOutcomeKind.AlbumNotFound => T("no conoce el álbum", "album not found"),
        ProviderOutcomeKind.NoImages => T("sin esta imagen", "not this image"),
        ProviderOutcomeKind.LowQuality => T("baja calidad", "low quality"),
        ProviderOutcomeKind.Throttled => T("límite alcanzado", "limit reached"),
        ProviderOutcomeKind.Unavailable => T("no disponible", "unavailable"),
        ProviderOutcomeKind.Offline => T("sin conexión", "offline"),
        _ => T("error", "error")
    };

    /// <summary>A provider's state in this session: unchecked, working, or its last error and when it is tried again.</summary>
    private string ProviderStateText(string provider) => ProviderHealth.Last(provider) switch
    {
        null => T("Estado: sin usar en esta sesión.", "State: not used in this session."),
        { Kind: ProviderOutcomeKind.Found } => T("Estado: operativo.", "State: working."),
        { Until: { } until } status when until > DateTimeOffset.UtcNow => status.Kind switch
        {
            ProviderOutcomeKind.Throttled => T($"Estado: límite de consultas; la búsqueda automática vuelve a probar a las {until.ToLocalTime():HH:mm}.",
                $"State: request limit; the automatic search tries again at {until.ToLocalTime():HH:mm}."),
            ProviderOutcomeKind.Offline => T($"Estado: sin conexión; se vuelve a probar a las {until.ToLocalTime():HH:mm}.", $"State: offline; tried again at {until.ToLocalTime():HH:mm}."),
            _ => T($"Estado: no disponible; se vuelve a probar a las {until.ToLocalTime():HH:mm}.", $"State: unavailable; tried again at {until.ToLocalTime():HH:mm}.")
        },
        { Kind: ProviderOutcomeKind.Rejected } => T("Estado: rechazó la clave o la consulta.", "State: refused the key or the request."),
        { Kind: ProviderOutcomeKind.Failed } => T("Estado: la última respuesta no era válida.", "State: the last answer was not valid."),
        _ => T("Estado: se recuperó; se volverá a usar.", "State: recovered; it will be used again.")
    };

    private string RetryText(ProviderOutcome outcome) => outcome.RetryAt is { } at && at > DateTimeOffset.UtcNow
        ? T($" (se reintentará a las {at.ToLocalTime():HH:mm})", $" (retried at {at.ToLocalTime():HH:mm})") : "";

    private string FormatName(MusicFormat format) => format switch
    {
        MusicFormat.Vinyl => T("Vinilo", "Vinyl"),
        MusicFormat.Cd => T("CD", "CD"),
        MusicFormat.OtherPhysical => T("Otro formato físico", "Other physical format"),
        MusicFormat.Digital => T("Digital", "Digital"),
        _ => T("Formato sin datos", "Format not given")
    };

    /// <summary>A release country as a name: MusicBrainz's codes (DE, JP, XW worldwide, XE Europe) and iTunes' «USA».</summary>
    private string CountryName(string code)
    {
        switch (code)
        {
            case "":
                return "";
            case "XW":
                return T("Mundial", "Worldwide");
            case "XE":
                return T("Europa", "Europe");
            case "USA":
                code = "US";
                break;
        }
        if (code.Length == 2)
        {
            try
            {
                var country = new System.Globalization.RegionInfo(code);
                return _language == LauncherLanguage.Spanish ? country.DisplayName : country.EnglishName;
            }
            catch (ArgumentException) { }
        }
        return RegionName(code) is { Length: > 0 } name ? name : code;
    }

    private string CandidateInfo(ArtworkCandidate candidate, Image? image)
    {
        string size = image is not null ? $"{image.GetWidth()} × {image.GetHeight()}"
            : candidate.Width > 0 ? $"{candidate.Width} × {candidate.Height}" : "";
        string provider = ArtworkProviders.Find(candidate.Provider)?.Name ?? candidate.Provider;
        string album = string.Join(" — ", new[] { candidate.Album, candidate.Artist, candidate.Edition }.Where(part => part.Length > 0));
        string review = MusicArtworkPriority.NeedsReview(candidate) && (candidate.Album.Length > 0 || candidate.Format != MusicFormat.Unknown)
            ? T("Comprueba que sea la parte y el álbum correctos: el proveedor no lo asegura.", "Check that it is the right part and album: the provider does not say so for certain.") : "";
        return string.Join(" · ", new[] { album, CandidateLabel(candidate), provider, size, candidate.License, review }.Where(part => part.Length > 0));
    }

    private static Task? _launchBoxUpdate;
    private static LaunchBoxProgress? _launchBoxProgress;
}
