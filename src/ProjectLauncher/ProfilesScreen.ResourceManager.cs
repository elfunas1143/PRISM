using Godot;
using ProjectLauncher.Core;
using System.IO;

/// <summary>
/// The resource manager (R7; look «Taller» of the canvas, 2026-12-24): a full screen. On the violet panel at the left,
/// the interface whose parts are shown and every part of the game in its group, with its current image and whether it
/// has one; at the right, what the game wears now (where it came from and its neighbours' spines), the search and every
/// version the providers found, the best match first. Choosing a version compares it in a window before replacing;
/// the filters are another window. «Conjuntos» applies a whole edition (front, back, spine and discs of one region) at
/// once. The provider settings live in the universal menu.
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

    // ---- The violet look (canvas of 2026-12-23), for this screen and the two searches it holds (records and music) ----
    private static readonly Color ManagerCard = new("1D1930");
    private static readonly Color ManagerCardBorder = new("3B3060");
    private static readonly Color ManagerMuted = new("C9BBEE");
    private static readonly Color ManagerAccent = new("CDBBFA");
    private static readonly Color ManagerInk = new("13111E");
    /// <summary>The measures of the manager on show; its searches (records, music) use them too.</summary>
    private PrismUi _managerUi = null!;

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

    private string PcPresentationName(PcPresentation presentation) => presentation switch
    {
        PcPresentation.BigBox => T("Big Box de PC", "PC big box"),
        PcPresentation.Booklet => T("Folleto digital", "Digital booklet"),
        _ => T("Caja de DVD", "DVD case")
    };

    /// <summary>A button of the manager's searches, in the violet look; the ones that stay pressed are lavender then.</summary>
    private void CardStyle(Button button, int radius = 12, bool toggle = false)
    {
        var ui = _managerUi;
        void Look()
        {
            bool on = toggle && button.ButtonPressed;
            ui.Dress(button, on ? PrismButton.Main : PrismButton.Plain, 18, Math.Min(radius, 14), 18, 18);
        }
        button.MouseDefaultCursorShape = CursorShape.PointingHand;
        if (button.Text.Length > 0)
            button.CustomMinimumSize = new Vector2(button.CustomMinimumSize.X, Math.Max(button.CustomMinimumSize.Y, ui.Ph(50)));
        Look();
        if (toggle)
            button.Toggled += _ => Look();
    }

    private Label ManagerText(string text, int size, Color? color = null, bool bold = false, bool caps = false, string? name = null)
    {
        var ui = _managerUi;
        float shown = size >= 18 ? size : 17;
        return ui.Label(text, shown, bold ? 700 : 400, color is null ? ui.Text : ui.Contrast ? ui.Text : color, MathF.Round(shown * 1.4f), wrap: true, name: name);
    }

    private PanelContainer Pill(string text, Color background, Color foreground, string? name = null)
    {
        var ui = _managerUi;
        var pill = ui.Panel(background, 9, 0, null, 10, 1);
        pill.MouseFilter = MouseFilterEnum.Ignore;
        if (name is not null)
            pill.Name = name;
        pill.AddChild(ui.Label(text, 15, 700, foreground, 24));
        return pill;
    }

    /// <summary>The images of a record (2026-12-12): the same manager, with the four pictures of an album as its tabs.</summary>
    private void ShowAlbumResources(InterfaceContext context, MusicAlbum album, Control? opener) =>
        ShowResourceManager(context, context.Profile, new GameEntry(0, GameSource.Rom, "", album.Title, "", ""), opener, album: album);

    private void ShowResourceManager(InterfaceContext context, LauncherProfile profile, GameEntry game, Control? opener,
        ResourceKind? select = null, MusicAlbum? album = null)
    {
        var (window, ui, board) = CreatePrismWindow("ResourceManager", album is null ? T($"Recursos · {game.Title}", $"Resources · {game.Title}")
            : T($"Imágenes · {album.Title}", $"Images · {album.Title}"), opener);
        _managerUi = ui;
        RetireActions(window);
        var dialog = window.Dialog;
        // All but the windows over it: while one is open, nothing under it can take the focus.
        var under = new Control { Name = "ResourceBoard", MouseFilter = MouseFilterEnum.Ignore };
        board.AddChild(under);
        under.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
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
        float sideWidth = 380 * (1 + (ui.TextScale - 1) * 0.55f);

        // ---- The violet panel: the interface, the parts in their groups and Back ----
        var side = ui.Panel(ui.PanelMid);
        side.Name = "ResourceSide";
        ui.Pin(under, side, 0, 0, null, 0);
        side.OffsetRight = ui.Px(sideWidth);
        ui.At(under, new PrismFacets(ui, sideWidth, 214).Face(ui.PanelTop, 0, 0, sideWidth, 0, sideWidth, 104, sideWidth / 2, 214, 0, 104), 0, 0, sideWidth, 214);
        var sideColumn = ui.Column(8, "ResourceSideColumn");
        var sideInset = ui.Inset(sideColumn, 18, 28, 18, 28);
        under.AddChild(sideInset);
        sideInset.SetAnchorsAndOffsetsPreset(LayoutPreset.LeftWide);
        sideInset.OffsetRight = ui.Px(sideWidth);
        var names = ui.Column();
        names.AddChild(ui.Label(T("Recursos", "Resources"), 30, 700, line: 40));
        var gameLabel = ui.Label("", 18, 400, ui.Soft, 26, cut: true, name: "ResourceTitle");
        names.AddChild(gameLabel);
        void ShowTitle()
        {
            gameLabel.Text = album is not null ? album.Title : $"{game.Title} · {shownPlatform}";
            gameLabel.TooltipText = gameLabel.Text;
        }
        ShowTitle();
        sideColumn.AddChild(ui.Inset(names, 14, 0, 14, 12));
        // Only the parts one interface uses; the one in use says so (instrucción del usuario, 2026-12-18).
        LauncherInterface[] interfaceChoices = [LauncherInterface.All, LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb, LauncherInterface.Panel];
        var interfaceFilter = new PrismStepper(ui, "ResourceInterfaceFilter", T("Partes de la interfaz", "Parts of the interface"))
        {
            Visible = album is null, TooltipText = T("Muestra solo las partes que usa una interfaz en su pantalla.", "Shows only the parts an interface uses on its screen.")
        };
        ui.Style(interfaceFilter, 19, 500);
        ui.Paint(interfaceFilter, ui.Card, ui.EdgeStrong, ui.Text, 14, 2, 46, 46);
        foreach (var choice in interfaceChoices)
        {
            string name = choice == LauncherInterface.All ? T("Todas las interfaces", "All interfaces") : InterfaceName(choice);
            interfaceFilter.AddItem(choice == context.Type ? T($"{name} (en uso)", $"{name} (in use)") : name);
        }
        interfaceFilter.Select(Math.Max(0, Array.IndexOf(interfaceChoices, _resourceInterfaceFilter)));
        sideColumn.AddChild(interfaceFilter);
        var tabsScroll = ui.Scroll("ResourceTabsScroll");
        tabsScroll.FollowFocus = true;
        sideColumn.AddChild(ScrollRoom(ui, tabsScroll));
        var tabsColumn = ui.Column(3, "ResourceTabs");
        var tabsInset = ui.Inset(tabsColumn, 6, 4, 6, 4);
        SetWide(tabsInset);
        tabsScroll.AddChild(tabsInset);
        var close = ui.Back_("ResourceBack", T("Volver", "Back"));
        close.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        close.Pressed += dialog.Hide;
        sideColumn.AddChild(close);

        // ---- The part on show ----
        var main = ui.Column(18, "ResourceMain");
        under.AddChild(main);
        main.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        (main.OffsetLeft, main.OffsetTop, main.OffsetRight, main.OffsetBottom) = (ui.Px(sideWidth + 40), ui.Px(36), -ui.Px(56), -ui.Px(28));
        var headRow = ui.Row(20, "ResourceHead");
        main.AddChild(headRow);
        var section = ui.Label("", 40, 700, line: 52, name: "ResourceSection");
        headRow.AddChild(section);
        var status = NewStatus();
        // What the search or the change says, at the end of the title's line.
        Label NewStatus()
        {
            var label = ui.Label("", 18, 500, ui.Soft, 25, wrap: true, align: HorizontalAlignment.Right, name: "ResourceStatus");
            label.MaxLinesVisible = 2;
            SetWide(label);
            label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            return label;
        }
        headRow.AddChild(status);

        // The windows over the page (compare, filters): one at a time.
        var overlays = new List<Control>();
        (Control Overlay, VBoxContainer Column, Button Close) Overlay(string name, string title, float width, float height, string closeName, Action closing)
        {
            var overlay = new Control { Name = name, Visible = false, MouseFilter = MouseFilterEnum.Stop };
            board.AddChild(overlay);
            overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var shade = new ColorRect { Color = _display.HighContrast ? new Color(0, 0, 0, 0.88f) : new Color(9 / 255f, 7 / 255f, 18 / 255f, 0.72f), MouseFilter = MouseFilterEnum.Ignore };
            overlay.AddChild(shade);
            shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
            overlay.AddChild(center);
            center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var box = ui.Panel(ui.Window, 26, 2, ui.Stroke, 34, 30);
            box.CustomMinimumSize = ui.V(width, height);
            center.AddChild(box);
            var column = ui.Column(24);
            box.AddChild(column);
            var row = ui.Row(20);
            column.AddChild(row);
            row.AddChild(ui.Label(title, 34, 700, line: 46));
            row.AddChild(PrismUi.Spring());
            var button = ui.Button(closeName, T("Cerrar", "Close"), "prism-close", height: 54);
            button.Pressed += closing;
            row.AddChild(button);
            overlays.Add(overlay);
            return (overlay, column, button);
        }
        void ShowOverlay(Control overlay, bool on)
        {
            overlay.Visible = on;
            under.FocusBehaviorRecursive = overlays.Any(item => IsInstanceValid(item) && item.Visible) ? Control.FocusBehaviorRecursiveEnum.Disabled : Control.FocusBehaviorRecursiveEnum.Inherited;
        }

        // Each PC game chooses its own presentation, whatever the default of Settings › Artwork: the DVD case, the PC
        // big box or the digital booklet (instrucción del usuario, 2026-12-18; before, a big box or booklet switch).
        PrismStepper? boxButton = null;
        PcPresentation[] presentations = [PcPresentation.Dvd, PcPresentation.BigBox, PcPresentation.Booklet];
        if (album is null && PhysicalFormats.IsPc(game))
        {
            boxButton = new PrismStepper(ui, "ResourcePcBox", T("Presentación del juego de PC", "PC game presentation"), 54)
            {
                CustomMinimumSize = new Vector2(ui.Px(320), ui.Ph(54)), SizeFlagsHorizontal = SizeFlags.ShrinkEnd, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                TooltipText = T("Caja de DVD, Big Box de PC o folleto digital. Solo para este juego, sea cual sea el ajuste general.",
                    "DVD case, PC big box or digital booklet. Only for this game, whatever the general setting.")
            };
            foreach (var presentation in presentations)
                boxButton.AddItem(PcPresentationName(presentation));
            // A format from the game's metadata or the format tab (a jewel case) is none of the three until one is chosen.
            string currentKey = _database.PhysicalFormats.Assign(game).Format.Key;
            boxButton.Select(Array.FindIndex(presentations, presentation => PhysicalFormats.PcFormatKey(presentation) == currentKey));
            headRow.AddChild(boxButton);
        }

        var page = ui.Column(18, "ResourcePage");
        page.SizeFlagsVertical = SizeFlags.ExpandFill;
        main.AddChild(page);
        var hintRow = PrismHintRow(ui, "ResourceHints");
        hintRow.CustomMinimumSize = new Vector2(0, ui.Ph(30));
        main.AddChild(hintRow);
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
            foreach (var child in tabsColumn.GetChildren())
            {
                tabsColumn.RemoveChild(child);
                child.QueueFree();
            }
            tabButtons.Clear();
            tabActions.Clear();
            tabGroups.Clear();
            tabStates.Clear();
            if (album is not null)
            {
                GroupHeading("Album", T("Imágenes del álbum", "Images of the album"));
                foreach (var (art, name) in new[] { (MusicArt.Cover, T("Portada", "Front cover")), (MusicArt.Back, T("Contraportada", "Back cover")),
                    (MusicArt.Vinyl, T("Arte del vinilo", "Vinyl art")) })
                {
                    var target = AlbumTarget(album, art, name);
                    AddTab($"ResourceTabAlbum{art}", name, target.Current() is { } picture ? picture : "music", () => ShowResourceTab(AlbumTarget(album, art, name)), null, ResourceGroup.More,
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
                LauncherInterface.Grid => _database.Collections.GetGridPreferences(profile.Id).Appearance is { ShowCases: true, Distribution: not GridDistribution.Full },
                LauncherInterface.Xmb => _database.Xmb.Effective(profile.Id, game.Id) == XmbRepresentation.Physical,
                _ => false
            };
            // Sets fill the box: they belong to whichever interface draws it.
            if (tabs.Any(tab => tab.Kind == ResourceKind.FrontCover) && assignment.Format.Key != PhysicalFormats.CodeCardKey
                && (shown is LauncherInterface.All or LauncherInterface.Shelf || cases))
                AddTab("ResourceTabSets", T("Conjuntos", "Sets"), "sets", () => ShowSetsTab(), null, ResourceGroup.Box, null);
            foreach (var part in Enum.GetValues<ResourceGroup>())
                for (int index = 0; index < tabs.Count; index++)
                {
                    var tab = tabs[index];
                    if (ResourceCatalog.Group(tab.Kind) != part || !ResourceCatalog.ShownIn(shown, tab.Kind, cases))
                        continue;
                    var art = tab.Kind == ResourceKind.Music ? null : LoadPresentationArt(game.Id, tab.Kind, tab.Slot);
                    AddTab($"ResourceTab{index}", tab.Name(_language), art is null ? ResourceGlyph(tab.Kind) : art, () => ShowResourceTab(GameTarget(tab)), tab.Kind, part, () => GameState(tab));
                }
            var albums = _database.Music.GameAlbums(game.Id);
            if (albums.Count > 0)
                AddTab("ResourceTabSoundtrack", T("Banda sonora", "Soundtrack"), "disc", () => ShowSoundtrackTab(albums), null, ResourceGroup.More, null);
            AddTab("ResourceTabFormat", T("Formato y estante", "Format and shelf"), "shelf", ShowFormatTab, null, ResourceGroup.More, null);
            SelectNamed(keep);
        }

        // A game's tab: an image of its own (or, for a later disc, the first disc's label) or nothing yet.
        ManagerTabState GameState(ResourceTab tab)
        {
            storedNow ??= _database.Resources.List(game.Id);
            // A song that plays from YouTube is the game's music as much as a file.
            if (tab.Kind == ResourceKind.Music && _database.Themes.Get(game.Id) is not null)
                return ManagerTabState.Present;
            bool Has(int slot) => storedNow.Any(item => item.Kind == tab.Kind && item.Slot == slot && item.Present);
            return Has(tab.Slot) || tab.Kind == ResourceKind.Disc && tab.Slot > 0 && Has(0) ? ManagerTabState.Present : ManagerTabState.Missing;
        }

        void GroupHeading(string key, string text)
        {
            var heading = ui.Label(text, 15, 700, ui.Faint, 24, name: "ResourceGroup" + key);
            tabsColumn.AddChild(ui.Inset(heading, 14, tabsColumn.GetChildCount() > 0 ? 5 : 0, 0, 0));
        }

        // The picture of a tab, or a glyph by its name while the game does not have one.
        void AddTab(string name, string text, Variant art, Action open, ResourceKind? kind, ResourceGroup part, Func<ManagerTabState>? state)
        {
            if (album is null && (tabGroups.Count == 0 || tabGroups[^1] != part))
                GroupHeading(part.ToString(), GroupName(part));
            var button = ui.SideTab(name, text, null, false, 47, 19, 10, 34, 12);
            button.AddThemeConstantOverride("h_separation", ui.Pi(14));
            button.ToggleMode = true;
            button.ButtonGroup = group;
            button.AccessibilityName = text;
            if (art.VariantType == Variant.Type.String)
                button.Icon = TabGlyph(art.AsString());
            else
            {
                button.Icon = TabPicture((Texture2D)art.AsGodotObject());
                button.SetMeta("picture", true);
            }
            int index = tabButtons.Count;
            button.Pressed += () => Select(index);
            tabsColumn.AddChild(button);
            tabButtons.Add(button);
            tabActions.Add(open);
            tabGroups.Add(part);
            tabStates.Add(state);
        }

        // Every icon takes the same place, so the names line up.
        ImageTexture TabPicture(Texture2D art) => FramedIcon(art, ui.Pi(40), ui.Pi(38), ui.Pi(38));
        ImageTexture TabGlyph(string icon) => FramedIcon(UniversalIcons.Get(icon, ui.Pi(24)), ui.Pi(40), ui.Pi(38), ui.Pi(24));

        void MarkTab(Button button, bool on)
        {
            ui.MarkTab(button, on);
            if (button.HasMeta("picture"))
                foreach (string state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_focus_color", "icon_hover_pressed_color" })
                    button.AddThemeColorOverride(state, Colors.White);
        }

        // Whether each tab has its image: an amber hexagon while it is missing, a violet one when it is there, a lighter
        // one for the automatic search's choice. Said in the tooltip and to screen readers too.
        void PaintTabStates()
        {
            storedNow = null;
            for (int index = 0; index < tabButtons.Count; index++)
            {
                var button = tabButtons[index];
                var state = tabStates[index]?.Invoke() ?? ManagerTabState.None;
                button.GetNodeOrNull<Control>("ResourceTabState")?.Free();
                if (state == ManagerTabState.None)
                    continue;
                var dot = new PrismHex(ui, 15, 17)
                {
                    Name = "ResourceTabState",
                    Fill = state == ManagerTabState.Missing ? new Color("FFB65C") : index == current ? new Color("5B43A6") : state == ManagerTabState.Automatic ? ui.Main : ui.Stroke
                };
                button.AddChild(dot);
                dot.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight);
                (dot.OffsetLeft, dot.OffsetRight, dot.OffsetTop, dot.OffsetBottom) = (-ui.Px(29), -ui.Px(14), -ui.Px(8.5f), ui.Px(8.5f));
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
            // Without signals the button group does not release the others, so each tab is set here.
            for (int other = 0; other < tabButtons.Count; other++)
            {
                tabButtons[other].SetPressedNoSignal(other == index);
                MarkTab(tabButtons[other], other == index);
            }
            PaintTabStates();
            foreach (var overlay in overlays)
            {
                overlay.GetParent()?.RemoveChild(overlay);
                overlay.QueueFree();
            }
            overlays.Clear();
            under.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Inherited;
            foreach (var child in page.GetChildren())
            {
                page.RemoveChild(child);
                child.QueueFree();
            }
            ClearStatus();
            section.Text = tabButtons[index].Text;
            LinkTabs();
            tabActions[index]();
        }

        // A search still on its way keeps writing to the line it had: each part has its own.
        void ClearStatus()
        {
            headRow.RemoveChild(status);
            status.QueueFree();
            status = NewStatus();
            headRow.AddChild(status);
            headRow.MoveChild(status, 1);
        }

        // Up and down go along the panel; right goes to the part on show.
        void LinkTabs() => Callable.From(() =>
        {
            if (!IsInstanceValid(close) || !close.IsInsideTree() || tabButtons.Count == 0)
                return;
            LinkFocus(album is null ? [interfaceFilter, .. tabButtons, close] : [.. tabButtons, close], vertical: true);
            var first = page.FindChildren("*", "Control", true, false).OfType<Control>()
                .FirstOrDefault(control => control.FocusMode == FocusModeEnum.All && control.IsVisibleInTree() && control is not BaseButton { Disabled: true });
            foreach (var button in tabButtons.Append(close))
            {
                button.FocusNeighborLeft = new NodePath(".");
                button.FocusNeighborRight = first is null ? new NodePath(".") : button.GetPathTo(first);
            }
        }).CallDeferred();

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
            // With a window over the page, only the key of the filters, that closes them.
            bool covered = overlays.Any(item => IsInstanceValid(item) && item.Visible);
            bool filtersKey = input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F, CtrlPressed: false, AltPressed: false } && !typing
                || input is InputEventJoypadButton { Pressed: true } pressed && pressed.ButtonIndex == LauncherInput.Button(ShortcutAction.ViewOptions);
            if (filtersKey && toggleFilters is { } toggle)
            {
                dialog.SetInputAsHandled();
                toggle();
                return;
            }
            if (covered)
                return;
            if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight } trigger)
            {
                if (SpentTrigger(trigger))
                    return;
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
        PrismWindowHints(dialog, hintRow, (confirm, goBack) =>
        {
            var hints = new List<ControlHint> { new(confirm, confirmHint?.Invoke() ?? T("Confirmar", "Confirm"), null), new(goBack, T("Volver", "Back"), null) };
            if (tabButtons.Count > 1)
                hints.Add(new(PairKeys("Q", "E"), T("Cambiar de parte", "Change part"), () => Step(1)));
            if (toggleFilters is { } filters)
                hints.Add(new(_lastInput == InputKind.Controller ? HintKey(ShortcutAction.ViewOptions) : "F", T("Filtros", "Filters"), filters));
            return hints;
        });

        ArtworkQuery QueryFor(string part) => new(game.Title, shownPlatform, game.SteamAppId, Part: part,
            OtherPlatform: displayPlatform is null ? "" : game.Platform, Region: details.Region);

        ManagerTarget GameTarget(ResourceTab tab)
        {
            bool HasFile() => _database.Resources.List(game.Id).Any(item => item.Kind == tab.Kind && item.Slot == tab.Slot);
            bool HasOwn() => HasFile() || tab.Kind == ResourceKind.Music && _database.Themes.Get(game.Id) is not null;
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
                () =>
                {
                    if (HasFile())
                        _database.Resources.Remove(game.Id, tab.Kind, tab.Slot);
                    if (tab.Kind == ResourceKind.Music)
                        _database.Themes.Clear(game.Id);
                },
                () => tab.Kind == ResourceKind.Music && _database.Themes.Get(game.Id) is { } theme ? new ResourceOrigin("YouTube", "", theme.Title)
                    : _database.Resources.Origin(game.Id, tab.Kind, tab.Slot), note,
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
            var sub = ChipFlow(ui, "ResourceAlbumArt");
            page.AddChild(sub);
            var inner = ui.Column(18);
            inner.SizeFlagsVertical = SizeFlags.ExpandFill;
            page.AddChild(inner);
            int count = 0;
            foreach (var album in albums)
            {
                foreach (var (art, spanish, english) in new[] { (MusicArt.Cover, "portada", "front"), (MusicArt.Back, "contraportada", "back") })
                {
                    var button = ui.Chip($"ResourceAlbum{count++}", T($"{album.Title} · {spanish}", $"{album.Title} · {english}"), false);
                    sub.AddChild(button);
                    button.Pressed += () =>
                    {
                        foreach (var chip in sub.GetChildren().OfType<Button>())
                            ui.MarkChip(chip, chip == button);
                        Empty(inner);
                        foreach (var overlay in overlays)
                        {
                            overlay.GetParent()?.RemoveChild(overlay);
                            overlay.QueueFree();
                        }
                        overlays.Clear();
                        ClearStatus();
                        ShowResourceTab(AlbumTarget(album, art), inner);
                    };
                }
            }
            if (sub.GetChildCount() > 0 && sub.GetChild(0) is Button first)
            {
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

        // ---- What the game wears now ----

        (HBoxContainer Actions, HBoxContainer End, Action Refresh) CurrentCard(ManagerTarget target, Container into)
        {
            var card = ui.Panel(ui.Card, 18, 2, ui.EdgeLow, 20, 16);
            card.Name = "ResourceCurrentCard";
            card.CustomMinimumSize = new Vector2(0, ui.Ph(176));
            into.AddChild(card);
            var row = ui.Row(22, "ResourceCurrentRow");
            card.AddChild(row);
            var frame = ArtFrame("ResourceCurrent", target.Aspect, FitLongest(target.Aspect, ui.Px(150), ui.Px(140)));
            var glyph = ui.Icon(target.Request.Kind is { } sort ? ResourceGlyph(sort) : "music", 48, ui.EdgeStrong);
            glyph.MouseFilter = MouseFilterEnum.Ignore;
            frame.Box.AddChild(glyph);
            row.AddChild(Centered(frame.Box, 150, 140));
            var column = ui.Column(12);
            SetWide(column);
            column.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(column);
            var texts = ui.Column();
            column.AddChild(texts);
            texts.AddChild(ui.Label(T("En uso", "In use"), 17, 700, ui.Soft, 24));
            var caption = ui.Label("", 22, 700, line: 30, cut: true, name: "ResourceCurrentCaption");
            texts.AddChild(caption);
            var info = ui.Label("", 17, 400, ui.Dim, 24, cut: true, name: "ResourceCurrentInfo");
            texts.AddChild(info);
            var actions = ui.Row(10, "ResourceActions");
            column.AddChild(actions);

            void Refresh()
            {
                var texture = target.Current();
                frame.Picture.Texture = texture;
                glyph.Visible = texture is null;
                bool has = target.HasCurrent();
                var origin = target.Origin();
                string size = texture is null ? "" : $"{texture.GetWidth()} × {texture.GetHeight()}";
                string provider = origin is null ? "" : ProviderShort(origin.Provider) ?? VinylSources.Find(origin.Provider)?.Name ?? origin.Provider;
                caption.Text = !has ? target.Request.Kind == ResourceKind.Music ? T("Sin música", "No music") : T("Sin imagen", "No image")
                    : origin is { Label.Length: > 0 } ? origin.Label : target.Request.Kind == ResourceKind.Music ? T("Audio propio", "Your own audio") : T("Imagen propia", "Your own image");
                info.Text = target.Note ?? (!has ? T("Elige una versión o usa un archivo tuyo.", "Choose a version or use your own file.")
                    : string.Join(" · ", new[] { size, provider, target.IsAutomatic?.Invoke() == true ? T("Elegida por la búsqueda automática", "Chosen by the automatic search")
                        : T("Elegida por ti", "Chosen by you") }.Where(part => part.Length > 0)));
                info.TooltipText = info.Text;
            }
            Refresh();
            return (actions, row, Refresh);
        }

        CenterContainer Centered(Control child, float width, float height)
        {
            var place = new CenterContainer { CustomMinimumSize = ui.V(width, height), MouseFilter = MouseFilterEnum.Ignore };
            place.AddChild(child);
            return place;
        }

        /// <summary>The spines of the games beside this one on its shelf, this one in the middle («junto a sus vecinos»).</summary>
        HBoxContainer? Neighbours(float height)
        {
            var row = _database.Shelves.Rows(profile.Id).FirstOrDefault(item => item.Games.Any(entry => entry.Id == game.Id));
            if (row is null)
                return null;
            int at = row.Games.ToList().FindIndex(entry => entry.Id == game.Id);
            var spines = ui.Row(0, "ResourceNeighbours");
            spines.Alignment = BoxContainer.AlignmentMode.Center;
            float aspect = ResourceCatalog.Tabs(_database.PhysicalFormats.Assign(game)).FirstOrDefault(tab => tab.Kind == ResourceKind.Spine)?.Aspect ?? 0.074f;
            for (int index = Math.Max(0, at - 2); index <= Math.Min(row.Games.Count - 1, at + 2); index++)
            {
                var neighbour = row.Games[index];
                var spine = ArtFrame($"ResourceNeighbour{index - at}", aspect, ui.Pi(height));
                spine.Picture.Texture = LoadPresentationArt(neighbour.Id, ResourceKind.Spine);
                spine.Box.TooltipText = neighbour.Title;
                if (index == at)
                {
                    var ring = new Panel { MouseFilter = MouseFilterEnum.Ignore };
                    var line = ui.Box(Colors.Transparent, 2, height > 200 ? 3 : 2, ui.Main);
                    line.DrawCenter = false;
                    ring.AddThemeStyleboxOverride("panel", line);
                    spine.Box.AddChild(ring);
                }
                else
                    spine.Box.Modulate = new Color(1, 1, 1, 0.45f);
                spines.AddChild(spine.Box);
            }
            return spines;
        }

        // ---- A resource: its versions from the providers ----

        void ShowResourceTab(ManagerTarget target, Container? into = null)
        {
            into ??= page;
            section.Text = target.Name;
            // The part keeps its own line: a later part has another.
            var note = status;
            var (actions, end, refreshCurrent) = CurrentCard(target, into);
            bool music = target.Request.Kind == ResourceKind.Music;
            bool manual = target.Request.Kind == ResourceKind.Manual;
            Button Act(string name, string text, string icon, string? tip = null)
            {
                var button = ui.Button(name, text, icon, height: 48, size: 18, iconSize: 22, padLeft: 18, padRight: 20);
                button.TooltipText = tip ?? "";
                actions.AddChild(button);
                return button;
            }

            // Album art: the automatic choice of this part (it stops being the user's) and of the whole album.
            Button? autoPart = null, autoAlbum = null;
            if (target.Automatic is not null && target.AutomaticAlbum is not null)
            {
                autoPart = Act("ResourceAutoPart", T("Elegir automáticamente", "Choose automatically"), "wizard",
                    T("Restablece la selección automática de esta imagen y la busca ahora.", "Restores the automatic choice of this image and searches it now."));
                autoAlbum = Act("ResourceAutoAlbum", T("Completar el álbum", "Complete the album"), "layers",
                    T("Busca la portada, la contraportada y el vinilo que falten; conserva las que elegiste tú.",
                        "Searches the missing front, back and record; keeps the ones you chose."));
            }
            // A file of your own: one button that opens the launcher's file browser and then the comparison
            // (instrucción del usuario, 2026-12-18; before, a path, «Browse…» and «Use this file»).
            var fromFile = Act("ResourceFromFile", T("Desde un archivo", "From a file"), "folder",
                music ? T("Un audio de tu equipo.", "An audio file on your computer.") : T("Una imagen de tu equipo.", "A picture on your computer."));
            // The images of a game keep their other actions in «Más»; the others only have Remove.
            var tools = Act("ResourceTools", T("Más", "More"), "options");
            tools.Visible = target.Request.Kind is not null && !music;
            var remove = Act("ResourceRemove", T("Quitar", "Remove"), "trash");

            // The version under the cursor, beside the one in use, without opening the comparison (instrucción del usuario,
            // 2026-12-18). It takes the place of the neighbours' spines while a version is selected.
            var focusCompare = ui.Row(16, "ResourceFocusCompare");
            focusCompare.Visible = false;
            end.AddChild(focusCompare);
            var focusTexts = ui.Column();
            focusTexts.CustomMinimumSize = ui.V(210, 0);
            focusTexts.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            focusCompare.AddChild(focusTexts);
            focusTexts.AddChild(ui.Label(T("Seleccionada", "Selected"), 17, 700, ui.Soft, 24, align: HorizontalAlignment.Right));
            var focusCaption = ui.Label("", 18, 700, line: 25, cut: true, align: HorizontalAlignment.Right, name: "ResourceFocusCaption");
            focusTexts.AddChild(focusCaption);
            var focusInfo = ui.Label("", 16, 400, ui.Dim, 23, cut: true, align: HorizontalAlignment.Right, name: "ResourceFocusInfo");
            focusTexts.AddChild(focusInfo);
            var focusFrame = ArtFrame("ResourceFocusPreview", target.Aspect, FitLongest(target.Aspect, ui.Px(140), ui.Px(140)));
            focusCompare.AddChild(Centered(focusFrame.Box, 0, 140));
            Control? neighbours = null;
            if (target.OnShelf && Neighbours(109) is { } spines)
            {
                var holder = ui.Column(8, "ResourceNeighboursBox");
                holder.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                holder.AddChild(spines);
                holder.AddChild(ui.Label(T("Junto a sus vecinos", "Next to its neighbours"), 14, 400, ui.Faint, 18, align: HorizontalAlignment.Center));
                end.AddChild(holder);
                neighbours = holder;
            }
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
                string provider = ProviderShort(candidate.Provider) ?? candidate.Provider;
                focusInfo.Text = width > 0 && height > 0 ? $"{width} × {height} · {provider}" : provider;
                focusCompare.Visible = true;
                if (neighbours is not null)
                    neighbours.Visible = false;
            }

            // The versions.
            var right = ui.Column(18, "ResourceSearchColumn");
            right.SizeFlagsVertical = SizeFlags.ExpandFill;
            into.AddChild(right);

            // The search, its filters and the providers' answers (instrucción del usuario, 2026-12-18): the search box,
            // «Search» and «Filters (n)» stay in sight; region, type, year, edition and resolution go in a window that
            // «Filters» (F, or the view options button) opens; each provider is a chip with its count or state.
            var searchHeader = ui.Column(18, "ResourceSearchHeader");
            right.AddChild(searchHeader);
            var filters = ui.Row(12, "ResourceFilters");
            searchHeader.AddChild(filters);
            var providerChips = ChipFlow(ui, "ResourceProviderChips");
            searchHeader.AddChild(providerChips);
            Action toggleOpen = () => { }, hideCompare = () => { };
            Control? comparing = null;
            var (filterPanel, filterColumn, _) = Overlay("ResourceFilterPanel", T("Filtros", "Filters"), 1000, 790, "ResourceFiltersClose", () => toggleOpen());
            var filterScroll = ui.Scroll("ResourceFilterScroll");
            var filterGroups = ui.Column(22, "ResourceFilterGroups");
            var filterInset = ui.Inset(filterGroups, 6, 4, 14, 6);
            SetWide(filterInset);
            filterScroll.AddChild(filterInset);
            filterColumn.AddChild(ScrollRoom(ui, filterScroll));
            PrismChoice Chip(string name, string caption)
            {
                var chip = new PrismChoice(ui, name, caption);
                filterGroups.AddChild(chip);
                return chip;
            }
            var query = ui.Input("ResourceQuery", target.Query.Title, height: 54);
            query.AccessibilityName = T("Qué buscar", "What to search for");
            SetWide(query);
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
            var search = ui.Button("ResourceSearch", T("Buscar", "Search"), "search", height: 54);
            search.Disabled = usable.Length == 0;
            filters.AddChild(search);
            var filtersToggle = ui.Button("ResourceFiltersToggle", T("Filtros", "Filters"), "options", height: 54);
            filtersToggle.TooltipText = T("Región, tipo, año, edición y resolución.", "Region, type, year, edition and resolution.");
            filters.AddChild(filtersToggle);
            // The three are as tall as the row: a field that hangs lower would be taken for the row below.
            query.SizeFlagsVertical = search.SizeFlagsVertical = filtersToggle.SizeFlagsVertical = SizeFlags.Fill;
            var regionFilter = Chip("ResourceRegionFilter", T("Región", "Region"));
            // For album art the type is the edition's format, and it can also be narrowed by year, edition and resolution.
            var typeFilter = Chip("ResourceTypeFilter", albumArt ? T("Formato", "Format") : T("Tipo", "Type"));
            var yearFilter = Chip("ResourceYearFilter", T("Año", "Year"));
            var editionFilter = Chip("ResourceEditionFilter", T("Edición", "Edition"));
            var resolutionFilter = Chip("ResourceResolutionFilter", T("Resolución", "Resolution"));
            foreach (var chip in new[] { yearFilter, editionFilter, resolutionFilter })
                chip.Visible = false;
            var filterFoot = ui.Row(12);
            filterColumn.AddChild(filterFoot);
            var clearFilters = ui.Button("ResourceClearFilters", T("Quitar filtros", "Clear filters"), "prism-close", height: 58);
            filterFoot.AddChild(clearFilters);
            filterFoot.AddChild(PrismUi.Spring());
            var filterDone = ui.Button("ResourceFiltersDone", T("Ver versiones", "See versions"), "check", PrismButton.Main, 58);
            filterDone.Pressed += () => toggleOpen();
            filterFoot.AddChild(filterDone);
            // Only the versions of one provider, chosen on its chip (no new search).
            string? providerView = null;
            void ToggleFilters()
            {
                if (!IsInstanceValid(filterPanel) || comparing?.Visible == true)
                    return;
                bool open = !filterPanel.Visible;
                ShowOverlay(filterPanel, open);
                if (open)
                {
                    back = () =>
                    {
                        ToggleFilters();
                        return true;
                    };
                    (filterGroups.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(control => control.IsVisibleInTree()) ?? filterDone).GrabFocus();
                }
                else
                {
                    back = null;
                    filtersToggle.GrabFocus();
                }
            }
            toggleOpen = ToggleFilters;
            filtersToggle.Pressed += ToggleFilters;
            note.Text = usable.Length == 0 && !music
                ? T("Ningún proveedor activo ofrece este recurso. Puedes usar un archivo tuyo.", "No active provider offers this resource. You can use your own file.") : "";
            // A game's music is searched on YouTube instead of among images (its panel is added once the tab is built), and
            // an album's record has a search of its own that cuts the record out of photos.
            bool recordSearch = album is not null && target.Request.Music == MusicArt.Vinyl;
            bool versions = !(music && album is null) && !recordSearch;
            searchHeader.Visible = versions;
            var resultsScroll = ui.Scroll("ResourceResultsScroll");
            resultsScroll.FollowFocus = true;
            var resultsRoom = ScrollRoom(ui, resultsScroll);
            right.AddChild(resultsRoom);
            resultsRoom.Visible = resultsScroll.Visible = versions;
            const float gap = 14;
            float cell = target.Aspect < 1.2f || target.Round ? 225 : 285;
            var results = PrismGrid(ui, "ResourceResults", 5, gap);
            var resultsMargin = ui.Inset(results, 6, 4, 6, 6);
            SetWide(resultsMargin);
            resultsScroll.AddChild(resultsMargin);
            // As many columns as fit, the cards widened to fill the row.
            float cardWidth = ui.Px(cell);
            resultsScroll.Resized += () =>
            {
                float room = resultsScroll.Size.X - ui.Px(28);
                int fit = Math.Max(1, (int)((room + ui.Px(gap)) / ui.Px(cell + gap)));
                float width = MathF.Floor((room - ui.Px(gap) * (fit - 1)) / fit);
                if (fit != results.Columns)
                    results.Columns = fit;
                if (width < 1 || Mathf.IsEqualApprox(width, cardWidth))
                    return;
                cardWidth = width;
                foreach (var card in results.GetChildren().OfType<Control>())
                    card.CustomMinimumSize = new Vector2(cardWidth, card.CustomMinimumSize.Y);
            };

            // The window that compares, over the results.
            var (preview, previewColumn, backButton) = Overlay("ResourcePreview", T("Comparar", "Compare"), 1160, 850, "ResourcePreviewBack", () => hideCompare());
            comparing = preview;
            var compare = ui.Row(20);
            compare.SizeFlagsVertical = SizeFlags.ExpandFill;
            previewColumn.AddChild(compare);
            (TextureRect Picture, Label Caption, Label Info) Side(string name, string caption, string captionName, string infoName)
            {
                var column = ui.Column(12);
                SetWide(column);
                column.SizeFlagsVertical = SizeFlags.ExpandFill;
                compare.AddChild(column);
                column.AddChild(ui.Label(caption, 17, 700, ui.Soft, 24, align: HorizontalAlignment.Center));
                var frame = ArtFrame(name, target.Aspect, 60);
                frame.Box.CustomMinimumSize = ui.V(60, 60);
                frame.Box.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                frame.Box.SizeFlagsVertical = SizeFlags.ExpandFill;
                column.AddChild(frame.Box);
                var texts = ui.Column();
                texts.CustomMinimumSize = ui.V(0, 80);
                column.AddChild(texts);
                var title = ui.Label("", 22, 700, line: 30, cut: true, align: HorizontalAlignment.Center, name: captionName);
                var info = ui.Label("", 17, 400, ui.Dim, 24, wrap: true, align: HorizontalAlignment.Center, name: infoName);
                info.MaxLinesVisible = 2;
                texts.AddChild(title);
                texts.AddChild(info);
                return (frame.Picture, title, info);
            }
            var before = Side("ResourceCompareCurrent", T("En uso", "In use"), "ResourceCompareCaption", "ResourceCompareInfo");
            compare.AddChild(ui.Badged("prism-arrow", 64, ui.Badge, ui.Main));
            var after = Side("ResourceCompareNew", T("Nueva", "New"), "ResourceCompareNewCaption", "ResourcePreviewInfo");
            var previewInfo = after.Info;
            var previewActions = ui.Row(12);
            previewColumn.AddChild(previewActions);
            var sourcePage = ui.Button("ResourceSourcePage", T("Ver origen", "View source"), "globe", height: 58);
            previewActions.AddChild(sourcePage);
            previewActions.AddChild(PrismUi.Spring());
            var use = ui.Button("ResourceUse", T("Usar esta", "Use this one"), "check", PrismButton.Main, 58, padLeft: 40, padRight: 40);
            previewActions.AddChild(use);
            backButton.FocusNeighborTop = backButton.FocusNeighborLeft = backButton.FocusNeighborRight = new NodePath(".");
            backButton.FocusNeighborBottom = backButton.GetPathTo(use);
            use.FocusNeighborRight = use.FocusNeighborBottom = sourcePage.FocusNeighborLeft = sourcePage.FocusNeighborBottom = new NodePath(".");
            use.FocusNeighborTop = use.GetPathTo(backButton);
            sourcePage.FocusNeighborTop = sourcePage.GetPathTo(backButton);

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
                before.Picture.Texture = target.Current();
                remove.Visible = !tools.Visible && target.HasCurrent() && target.Remove is not null;
            }
            RefreshCurrent();

            void ShowPreview(Texture2D? texture, string title, string info, Uri? source)
            {
                after.Picture.Texture = texture;
                after.Caption.Text = title;
                before.Picture.Texture = target.Current();
                before.Caption.Text = into.FindChild("ResourceCurrentCaption", true, false) is Label worn ? worn.Text : "";
                before.Info.Text = target.HasCurrent() && into.FindChild("ResourceCurrentInfo", true, false) is Label about ? about.Text : "";
                previewInfo.Text = info;
                sourcePage.Visible = source is not null;
                sourcePage.SetMeta("uri", source?.AbsoluteUri ?? "");
                ShowOverlay(preview, true);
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
                ShowOverlay(preview, false);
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
            sourcePage.Pressed += () =>
            {
                if (ArtworkProviders.Https(sourcePage.GetMeta("uri").AsString()) is { } uri)
                    OS.ShellOpen(uri.AbsoluteUri);
            };

            hideCompare = HidePreview;

            async void RunSearch(bool focusResults)
            {
                activeSearch?.Cancel();
                moreSearch?.Cancel();
                using var request = new CancellationTokenSource();
                activeSearch = request;
                var providers = usable;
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
                string before = note.Text;
                note.Text = T("Cargando más resultados…", "Loading more results…");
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
                    note.Text = before;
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
                    if (IsInstanceValid(note) && note.Text == T("Cargando más resultados…", "Loading more results…"))
                        note.Text = "";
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
                if (bar.MaxValue - bar.Page <= 0 || bar.Value + bar.Page >= bar.MaxValue - ui.Px(480))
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
                note.Text = remaining > 0 ? T("Buscando…", "Searching…")
                    : result.Candidates.Count == 0 && result.Outcomes.All(outcome => outcome.Kind == ProviderOutcomeKind.Empty) ? T("No se encontraron imágenes.", "No images found.") : "";
                if (!imagesChanged && !focusResults)
                    return;
                string Region(ArtworkCandidate item) => item.Provider == "launchbox" ? RegionName(item.Region) : albumArt ? CountryName(item.Region) : "";
                var regions = result.Candidates.Select(Region).Where(text => text.Length > 0).Distinct().OrderBy(text => text).ToList();
                string pickedRegion = regionFilter.Selected > 0 ? regionFilter.GetItemText(regionFilter.Selected) : "";
                regionFilter.Clear();
                regionFilter.AddItem(T("Todas", "All"));
                foreach (string region in regions)
                    regionFilter.AddItem(region);
                regionFilter.Select(Math.Max(0, regions.IndexOf(pickedRegion) + 1));
                // For album art the type is the edition's format.
                var variants = albumArt
                    ? result.Candidates.Select(item => (int)item.Format).Distinct().OrderBy(item => MusicFormats.Rank((MusicFormat)item)).ToList()
                    : result.Candidates.Select(item => item.Variant).Where(item => item != ArtworkVariant.Unknown).Distinct().OrderBy(item => item).Select(item => (int)item).ToList();
                int? pickedVariant = typeFilter.Selected > 0 ? typeFilter.GetItemMetadata(typeFilter.Selected).AsInt32() : null;
                typeFilter.Clear();
                typeFilter.AddItem(T("Todos", "All"));
                typeFilter.SetItemMetadata(0, -1);
                foreach (int variant in variants)
                {
                    typeFilter.AddItem(albumArt ? FormatName((MusicFormat)variant) : VariantName((ArtworkVariant)variant));
                    typeFilter.SetItemMetadata(typeFilter.ItemCount - 1, variant);
                }
                typeFilter.Select(pickedVariant is { } wanted ? Math.Max(0, variants.IndexOf(wanted) + 1) : 0);
                if (albumArt)
                {
                    Fill(yearFilter, T("Todos", "All"), result.Candidates.Select(item => item.Year).Where(text => text.Length > 0).Distinct().OrderBy(text => text));
                    Fill(editionFilter, T("Todas", "All"), result.Candidates.Select(item => item.Edition).Where(text => text.Length > 0).Distinct().OrderBy(text => text));
                    Fill(resolutionFilter, T("Todas", "All"), result.Candidates.Select(ResolutionClass).Distinct().OrderBy(text => text));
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

            void Fill(PrismChoice chip, string all, IEnumerable<string> values)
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
                >= 1000 => T("Alta, desde 1000 px", "High, from 1000 px"),
                >= 500 => T("Media, de 500 a 999 px", "Medium, 500 to 999 px"),
                > 0 => T("Baja, menos de 500 px", "Low, under 500 px"),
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
                int index = extend ? existing.Length : 0;
                Button? first = extend ? existing[0] : null;
                Button? restoreFocus = null;
                foreach (var candidate in list.Skip(index))
                {
                    var card = ResultCard(candidate, index, target.Aspect, cardWidth,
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
                        ShowPreview(picture.Texture, CandidateLabel(item), item.Document ? T("Descargando el manual…", "Downloading the manual…")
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
                            after.Picture.Texture = image is null ? picture.Texture : ImageTexture.CreateFromImage(image);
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
                LinkPage();
            }

            // The page by its lines: the actions, the search, the providers and the versions. Up from the first line stays in
            // the page (instrucción del usuario, 2026-12-24); left goes to the part in the panel.
            void LinkPage() => Callable.From(() =>
            {
                if (!IsInstanceValid(results) || !results.IsInsideTree())
                    return;
                LinkLines(current >= 0 && current < tabButtons.Count ? tabButtons[current] : null, actions.GetChildren().OfType<Control>(), filters.GetChildren().OfType<Control>(),
                    providerChips.GetChildren().OfType<Control>(), results.GetChildren().OfType<Control>());
            }).CallDeferred();
            providerChips.SortChildren += LinkPage;
            results.SortChildren += LinkPage;

            string RegionText(ArtworkCandidate item) => item.Provider == "launchbox" ? RegionName(item.Region) : albumArt ? CountryName(item.Region) : "";
            string Picked(PrismChoice chip) => chip.Visible && chip.Selected > 0 ? chip.GetItemText(chip.Selected) : "";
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
                filterDone.GrabFocus();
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
                if (result.Candidates.Count > 0)
                {
                    var all = ui.Chip("ResourceProviderAll", T($"Todos · {result.Candidates.Count}", $"All · {result.Candidates.Count}"), providerView is null);
                    all.Pressed += () => Narrow(null, "ResourceProviderAll");
                    providerChips.AddChild(all);
                }
                // The ones asked, in their order, then any other that answered (a key it lacks, for instance).
                var ids = searched.Select(item => item.Id).Concat(result.Outcomes.Select(outcome => outcome.Provider)).Distinct().ToList();
                foreach (string id in ids)
                {
                    var outcome = result.Outcomes.FirstOrDefault(item => item.Provider == id);
                    string name = ProviderShort(id) ?? id;
                    bool found = outcome is { Kind: ProviderOutcomeKind.Found, Count: > 0 };
                    string text = outcome is null ? remaining > 0 ? $"{name} …" : $"{name} —"
                        : found ? $"{name} · {outcome.Count}" : $"{name} · {ProviderOutcomeShort(outcome)}";
                    bool problem = outcome is not null && !found && outcome.Kind != ProviderOutcomeKind.Empty;
                    var chip = ui.Chip($"ResourceProviderChip{id}", text, found && providerView == id);
                    chip.FocusMode = found ? FocusModeEnum.All : FocusModeEnum.None;
                    chip.TooltipText = outcome is null ? T("Aún no ha respondido.", "It has not answered yet.") : ProviderOutcomeText(outcome)
                        + (found ? T(" · Pulsa para ver solo las suyas.", " · Press to show only its own.") : "");
                    chip.AccessibilityName = outcome is null ? text : ProviderOutcomeText(outcome);
                    if (problem)
                        ui.Paint(chip, ui.Card, ui.Edge, ui.AmberInk, 12, 2, 16, 16);
                    else if (!found)
                        ui.Paint(chip, ui.Card, ui.EdgeLow, ui.Fainter, 12, 2, 16, 16);
                    if (found)
                        chip.Pressed += () => Narrow(providerView == id ? null : id, $"ResourceProviderChip{id}");
                    providerChips.AddChild(chip);
                }
            }
            void Narrow(string? to, string chip)
            {
                providerView = to;
                Render(false);
                if (shown is not null)
                    PaintProviderChips(shown, 0);
                if (IsInstanceValid(providerChips))
                    providerChips.GetNodeOrNull<Button>(chip)?.GrabFocus();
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

            async void RunAutomatic(Func<CancellationToken, Task<string>> run, bool album)
            {
                if (autoPart is null || autoAlbum is null)
                    return;
                activeSearch?.Cancel();
                using var request = new CancellationTokenSource();
                activeSearch = request;
                autoPart.Disabled = autoAlbum.Disabled = true;
                var focus = album ? autoAlbum : autoPart;
                note.Text = T("Buscando automáticamente…", "Searching automatically…");
                try
                {
                    string text = await run(request.Token);
                    changed = true;
                    if (!IsInstanceValid(note))
                        return;
                    note.Text = text;
                    RefreshCurrent();
                    RefreshTabIcon();
                    RefreshAlbumIcons();
                    // The automatic choice shows its badge in the versions.
                    Render(false);
                }
                catch (OperationCanceledException) when (request.IsCancellationRequested)
                {
                    if (IsInstanceValid(note))
                        note.Text = T("Búsqueda automática cancelada.", "Automatic search cancelled.");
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

            // The first of its row: left goes back to the panel, as from the versions.
            if (!versions)
                fromFile.FocusEntered += () => fromFile.FocusNeighborLeft = current >= 0 && current < tabButtons.Count ? fromFile.GetPathTo(tabButtons[current]) : new NodePath(".");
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
                    note.Text = T("Elige un archivo que exista.", "Choose a file that exists.");
                    return;
                }
                if (new FileInfo(file).Length is 0 or > ResourceStore.MaxPresentationImageBytes && !music && !manual)
                {
                    note.Text = T("La imagen debe ocupar menos de 16 MB.", "The image must be under 16 MB.");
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
                ShowPreview(image is null ? null : ImageTexture.CreateFromImage(image), Path.GetFileName(file),
                    (image is null ? "" : $"{image.GetWidth()} × {image.GetHeight()} · ") + FormatBytes(bytes.Length) + T(" · De tu equipo", " · From your computer"), null);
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
                BuildThemeMusicPanel(dialog, right, note, game, store => Apply(() =>
                {
                    store();
                    ShowToast("ResourceMusicToast", null, T("Canción aplicada correctamente", "Song applied"), T($"Sonará al situarte sobre «{game.Title}».",
                        $"It will play when you are on \"{game.Title}\"."), "check");
                }), () =>
                {
                    changed = true;
                    RefreshCurrent();
                    RefreshTabIcon();
                });
            if (music && album is null && right.GetNodeOrNull<Control>("ThemeMusicPanel") is { } musicPanel)
            {
                // The panel by its lines too, as its buttons come and go.
                void LinkMusic(Control _)
                {
                    if (IsInstanceValid(musicPanel) && musicPanel.IsInsideTree())
                        LinkLines(current >= 0 && current < tabButtons.Count ? tabButtons[current] : null, actions.GetChildren().OfType<Control>(),
                            musicPanel.FindChildren("*", "Control", true, false).OfType<Control>());
                }
                Viewport.GuiFocusChangedEventHandler link = LinkMusic;
                dialog.GuiFocusChanged += link;
                musicPanel.TreeExiting += () => dialog.GuiFocusChanged -= link;
            }
            if (recordSearch)
            {
                note.Text = "";
                BuildVinylSearchPanel(dialog, right, note, album!, target.Current, candidate => Apply(() =>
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
                        note.Text = T("Recurso guardado.", "Resource saved.");
                        GD.Print($"Resource manager: {target.Name} saved.");
                    }
                    catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException
                        or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
                    {
                        GD.PushWarning($"Resource manager save failed ({error.GetType().Name}).");
                        note.Text = T("No se pudo guardar el recurso. Revisa el archivo y el espacio disponible.",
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
                            Render(false);
                            fromFile.GrabFocus();
                        }
                    }, tools.Visible ? tools : remove);
            };

            // Editing, splitting a full cover, the other sources and removing (before, a page of their own).
            tools.Pressed += () =>
            {
                if (target.Request.Kind is not { } kind)
                    return;
                var stored = _database.Resources.List(game.Id);
                var own = current >= 0 && int.TryParse(tabButtons[current].Name.ToString()["ResourceTab".Length..], out int at) && at < tabs.Count ? tabs[at] : null;
                var item = stored.FirstOrDefault(resource => resource.Kind == (own?.Kind ?? kind) && resource.Slot == (own?.Slot ?? 0));
                var full = stored.FirstOrDefault(resource => resource is { Kind: ResourceKind.FullCover, CanEdit: true });
                void Again()
                {
                    changed = true;
                    found.Clear();
                    BuildTabs(current >= 0 && current < tabButtons.Count ? tabButtons[current].Name : null);
                    tabButtons[Math.Max(0, current)].GrabFocus();
                }
                void With(GameResource resource, Action<ResourceEditSource> run)
                {
                    try
                    {
                        if (_database.Resources.ReadImageForEdit(game.Id, resource.Kind, resource.Slot) is { } image)
                            run(image);
                        else
                            note.Text = T("La imagen ya no está disponible.", "The image is no longer available.");
                    }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Resource image unavailable ({error.GetType().Name}).");
                        note.Text = T("No se pudo abrir la imagen.", "Could not open the image.");
                    }
                }
                var items = new List<(string, string, string, Action<Control>, bool)>();
                if (item is { CanEdit: true })
                    items.Add(("ResourceToolEdit", "edit", T("Editar imagen", "Edit image"), _ => With(item, image => ShowImageEditor(game, item, image, tools, Again, note)), false));
                if (full is not null)
                    items.Add(("ResourceToolSplit", "layers", T("Dividir carátula completa", "Split full cover"), _ => With(full, image => ShowCoverSplit(game, image, tools, Again, note,
                        stored.Any(resource => resource.Kind is ResourceKind.FrontCover or ResourceKind.BackCover or ResourceKind.Spine))), false));
                items.Add(("ResourceToolLink", "download", T("Añadir desde un enlace", "Add from a link"), _ => ShowLinkDownload(profile, game, Again), false));
                items.Add(("ResourceToolOther", "plus", T("Otros orígenes", "Other sources"), _ => ShowResourceImport(profile, game, tools, Again, kind), false));
                if (target.HasCurrent() && target.Remove is not null)
                    items.Add(("ResourceToolRemove", "trash", T("Quitar", "Remove"), _ => remove.EmitSignal(BaseButton.SignalName.Pressed), true));
                OpenPrismMenu("ResourceToolsMenu", T("Más", "More"), tools, items);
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
                    SetTabPicture(button, image);
            }
            PaintTabStates();
        }

        void SetTabPicture(Button button, Texture2D image)
        {
            button.Icon = TabPicture(image);
            button.SetMeta("picture", true);
            MarkTab(button, button.ButtonPressed);
        }

        void RefreshTabIcon()
        {
            if (current < 0 || current >= tabButtons.Count || !tabButtons[current].Name.ToString().StartsWith("ResourceTab", StringComparison.Ordinal))
                return;
            string name = tabButtons[current].Name;
            if (int.TryParse(name["ResourceTab".Length..], out int index) && index < tabs.Count && tabs[index].Kind != ResourceKind.Music
                && LoadPresentationArt(game.Id, tabs[index].Kind, tabs[index].Slot) is { } art)
                SetTabPicture(tabButtons[current], art);
            PaintTabStates();
            RefreshAlbumIcons();
        }

        // ---- Sets: a whole edition at once ----

        void ShowSetsTab()
        {
            var body = ui.Column(20, "ResourceSetsColumn");
            body.SizeFlagsVertical = SizeFlags.ExpandFill;
            page.AddChild(body);
            var about = ui.Label(T("Portada, contraportada, lomo y disco de una misma edición, aplicados a la vez.",
                "Front, back, spine and disc of one edition, applied at once."), 19, 400, ui.Dim, 28, wrap: true, name: "ResourceSetsStatus");
            body.AddChild(about);
            var scroll = ui.Scroll("ResourceSetsScroll");
            scroll.FollowFocus = true;
            var grid = PrismGrid(ui, "ResourceSets", 2, 18);
            var gridInset = ui.Inset(grid, 6, 4, 14, 6);
            SetWide(gridInset);
            scroll.AddChild(gridInset);
            body.AddChild(ScrollRoom(ui, scroll));
            var foot = ui.Row(20, "ResourceSetFoot");
            foot.Visible = false;
            body.AddChild(foot);
            var useSet = ui.Button("ResourceSetUse", T("Usar conjunto", "Use set"), "check", PrismButton.Main, 58);
            foot.AddChild(useSet);
            var replaces = ui.Label("", 18, 400, ui.Dim, 26, wrap: true, name: "ResourceSetText");
            SetWide(replaces);
            replaces.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            foot.AddChild(replaces);
            ArtworkSet? picked = null;
            var cards = new List<PrismCard>();
            var note = status;
            useSet.Pressed += () =>
            {
                if (picked is not null)
                    ConfirmSet(picked, note, useSet);
            };
            void Pick(int index, ArtworkSet set)
            {
                picked = set;
                for (int at = 0; at < cards.Count; at++)
                    ui.Paint(cards[at], at == index ? ui.Picked : ui.Card, at == index ? ui.Main : ui.EdgeLow, ui.Text, 18, 2, 0, 0);
                replaces.Text = SetPieces(set);
            }

            // Up from the button goes to the editions, wherever they have ended up, and never to the list of parts.
            void LinkSets() => Callable.From(() =>
            {
                if (IsInstanceValid(grid) && grid.IsInsideTree())
                    LinkLines(current >= 0 && current < tabButtons.Count ? tabButtons[current] : null, cards, [useSet]);
            }).CallDeferred();
            grid.SortChildren += LinkSets;
            foot.SortChildren += LinkSets;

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
                    about.Text = T("Los conjuntos vienen de LaunchBox. Descarga su base en Menú universal › Ajustes › Recursos gráficos › Proveedores de imágenes.",
                        "Sets come from LaunchBox. Download its database in Universal menu › Settings › Artwork › Image providers.");
                    return;
                }
                else
                    sets = await Task.Run(() => _database.LaunchBox.Sets(query, discs));
                if (!IsInstanceValid(grid) || !grid.IsInsideTree())
                    return;
                about.Text = sets.Count == 0 ? T("LaunchBox no tiene ediciones completas de este juego.", "LaunchBox has no complete editions of this game.") : about.Text;
                int index = 0;
                foreach (var set in sets)
                {
                    int number = index++;
                    var button = new PrismCard($"ResourceSet{number}") { AccessibilityName = $"{RegionName(set.Region)} · {set.Platform}" };
                    button.Pad(ui, 18, 16, 18, 16);
                    SetWide(button);
                    var column = ui.Column(14);
                    button.Content.AddChild(column);
                    var strip = ui.Row(14);
                    strip.Alignment = BoxContainer.AlignmentMode.Center;
                    strip.CustomMinimumSize = ui.V(0, 210);
                    column.AddChild(strip);
                    // The pieces share the width of the card, whatever the shape of the box.
                    var shapes = set.Pieces.Select(piece => ResourceCatalog.Tabs(assignment).FirstOrDefault(tab => tab.Kind == piece.Kind && tab.Slot == piece.Slot)?.Aspect ?? 0.7f).ToArray();
                    float tall = Math.Min(200, (500 - 14 * (shapes.Length - 1)) / Math.Max(0.1f, shapes.Sum(aspect => aspect >= 0.99f && aspect <= 1.01f ? 0.75f : aspect)));
                    for (int at = 0; at < set.Pieces.Count; at++)
                    {
                        var (kind, slot, image) = set.Pieces[at];
                        bool round = shapes[at] is >= 0.99f and <= 1.01f;
                        var piece = ArtFrame($"ResourceSetPiece{kind}{slot}", shapes[at], ui.Px(round ? tall * 0.75f : shapes[at] > 1 ? tall * shapes[at] : tall));
                        piece.Box.MouseFilter = MouseFilterEnum.Ignore;
                        piece.Box.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                        strip.AddChild(piece.Box);
                        LoadSetPiece(image, piece.Picture);
                    }
                    var texts = ui.Column();
                    texts.AddChild(ui.Label(RegionName(set.Region) is { Length: > 0 } region ? region : T("Sin región", "No region"), 21, 700, line: 29, cut: true));
                    texts.AddChild(ui.Label(T($"LaunchBox · {set.Pieces.Count} piezas", $"LaunchBox · {set.Pieces.Count} pieces"), 17, 400, ui.Dim, 24, cut: true));
                    column.AddChild(texts);
                    grid.AddChild(button);
                    cards.Add(button);
                    var chosen = set;
                    button.Pressed += () =>
                    {
                        Pick(number, chosen);
                        useSet.GrabFocus();
                    };
                }
                if (sets.Count == 1)
                    grid.AddChild(PrismUi.Spring());
                if (sets.Count > 0)
                {
                    Pick(0, sets[0]);
                    foot.Visible = true;
                }
                LinkTabs();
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

        string SetPieces(ArtworkSet set)
        {
            var stored = _database.Resources.List(game.Id);
            string pieces = string.Join(", ", set.Pieces.Select(piece => tabs.FirstOrDefault(tab => tab.Kind == piece.Kind && tab.Slot == piece.Slot)?.Name(_language) ?? piece.Kind.ToString()));
            return set.Pieces.Any(piece => stored.Any(item => item.Kind == piece.Kind && item.Slot == piece.Slot))
                ? T($"Se sustituirán: {pieces}.", $"These will be replaced: {pieces}.") : T($"Se añadirán: {pieces}.", $"These will be added: {pieces}.");
        }

        void ConfirmSet(ArtworkSet set, Label status, Button opener)
        {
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
                // The tab cards show the new images.
                for (int index = 0; index < tabButtons.Count; index++)
                    if (tabButtons[index].Name.ToString() is var name && name.StartsWith("ResourceTab", StringComparison.Ordinal)
                        && int.TryParse(name["ResourceTab".Length..], out int at) && at < tabs.Count && tabs[at].Kind != ResourceKind.Music
                        && LoadPresentationArt(game.Id, tabs[at].Kind, tabs[at].Slot) is { } art)
                        SetTabPicture(tabButtons[index], art);
                PaintTabStates();
                found.Clear();
            }
            ShowConfirm("ResourceSetConfirm", T("¿Usar este conjunto?", "Use this set?"),
                SetPieces(set)
                    + (dropsWhole ? " " + DisplacedText([ResourceKind.FullCover]) : ""),
                T("Usar conjunto", "Use set"), Run, opener, destructive: false);
        }

        void ShowFormatTab()
        {
            var assignment = _database.PhysicalFormats.Assign(game);
            var info = _database.Metadata.GetDetails(game.Id);
            var columns = ui.Row(36, "ResourceFormatCard");
            columns.SizeFlagsVertical = SizeFlags.ExpandFill;
            page.AddChild(columns);
            var formatScroll = ui.Scroll("ResourceFormatScroll");
            formatScroll.FollowFocus = true;
            columns.AddChild(ScrollRoom(ui, formatScroll));
            var content = ui.Column(26, "ResourceFormatColumn");
            var contentInset = ui.Inset(content, 6, 4, 14, 6);
            SetWide(contentInset);
            formatScroll.AddChild(contentInset);

            var format = new PrismChoice(ui, "ResourceFormat", T("Formato físico", "Physical format"), 7);
            format.AddItem(T($"Automático: {assignment.Proposed.Name(_language)}", $"Automatic: {assignment.Proposed.Name(_language)}"));
            foreach (var item in PhysicalFormats.All)
                format.AddItem(item.Name(_language));
            format.Select(assignment.Manual ? PhysicalFormats.All.ToList().FindIndex(item => item.Key == assignment.Format.Key) + 1 : 0);
            content.AddChild(format);

            // Regional variant: the region of the artwork and metadata on the same model (R7, clarification 1).
            var regions = new (string Value, string Spanish, string English)[]
            {
                ("", "Sin indicar", "Not set"), ("USA", "América (NTSC-U)", "America (NTSC-U)"),
                ("Europe", "Europa (PAL)", "Europe (PAL)"), ("Japan", "Japón (NTSC-J)", "Japan (NTSC-J)")
            }.ToList();
            if (regions.All(item => !item.Value.Equals(info.Region, StringComparison.OrdinalIgnoreCase)))
                regions.Add((info.Region, info.Region, info.Region));
            var region = new PrismChoice(ui, "ResourceRegion", T("Región", "Region"));
            foreach (var item in regions)
                region.AddItem(T(item.Spanish, item.English));
            region.Select(regions.FindIndex(item => item.Value.Equals(info.Region, StringComparison.OrdinalIgnoreCase)));
            content.AddChild(region);

            var edition = ui.Input("ResourceEdition", info.DistributionFormat, T("Estándar, SteelBook, coleccionista", "Standard, SteelBook, collector's"));
            edition.MaxLength = 120;
            content.AddChild(ui.Field(T("Edición", "Edition"), edition));

            var lastRow = ui.Row(40);
            content.AddChild(lastRow);
            int discs = Math.Clamp(PhysicalFormats.DiscCount(info), 1, ResourceStore.MaxDiscs);
            var discRow = ui.Row(6, "ResourceDiscs");
            var fewer = ui.Button("ResourceDiscsLess", "", "prism-minus", height: 52);
            var more = ui.Button("ResourceDiscsMore", "", "prism-plus", height: 52);
            fewer.AccessibilityName = T("Un disco menos", "One disc less");
            more.AccessibilityName = T("Un disco más", "One disc more");
            var discText = ui.Label("", 26, 700, line: 36, align: HorizontalAlignment.Center, name: "ResourceDiscsValue");
            discText.CustomMinimumSize = ui.V(60, 0);
            discText.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            void Discs(int by)
            {
                discs = Math.Clamp(discs + by, 1, ResourceStore.MaxDiscs);
                discText.Text = discs.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            Discs(0);
            fewer.Pressed += () => Discs(-1);
            more.Pressed += () => Discs(1);
            foreach (var control in new Control[] { fewer, discText, more })
                discRow.AddChild(control);
            var discField = ui.Field(T("Discos", "Discs"), discRow, 10);
            discField.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            lastRow.AddChild(discField);

            // A PC game on another console's shelf keeps running as a PC game (R2, R7).
            var shelves = new List<string?> { null };
            foreach (string platform in _library.ListPlatforms().Concat(DisplayConsoles)
                .Where(platform => PhysicalFormats.Fold(platform) != PhysicalFormats.Fold(game.Platform))
                .DistinctBy(PhysicalFormats.Fold).OrderBy(platform => platform, StringComparer.CurrentCultureIgnoreCase))
                shelves.Add(platform);
            string? shownShelf = _database.Shelves.DisplayPlatform(game.Id);
            if (shownShelf is not null && shelves.All(item => item is null || PhysicalFormats.Fold(item) != PhysicalFormats.Fold(shownShelf)))
                shelves.Add(shownShelf);
            var shelf = new PrismChoice(ui, "ResourceShelf", T("Estante", "Shelf"), 4);
            SetWide(shelf);
            foreach (var item in shelves)
                shelf.AddItem(item is null ? T($"El suyo ({game.Platform})", $"Its own ({game.Platform})") : item);
            shelf.Select(Math.Max(0, shelves.FindIndex(item => item is not null && shownShelf is not null && PhysicalFormats.Fold(item) == PhysicalFormats.Fold(shownShelf))));
            lastRow.AddChild(shelf);

            content.AddChild(ui.Label(T($"El estante solo cambia dónde se muestra. El juego se sigue abriendo como {game.Platform}.",
                $"The shelf only changes where it shows. The game still opens as {game.Platform}."), 18, 400, ui.Dim, 26, wrap: true));
            var note = status;
            var apply = ui.Button("ResourceFormatApply", T("Guardar", "Save"), "check", PrismButton.Main, 58);
            apply.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            content.AddChild(apply);
            if (Neighbours(410) is { } spines)
            {
                var shelfCard = ui.Panel(ui.Card, 18, 2, ui.EdgeLow, 22, 22);
                shelfCard.Name = "ResourceShelfPreview";
                shelfCard.CustomMinimumSize = ui.V(330, 0);
                shelfCard.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                columns.AddChild(shelfCard);
                var shelfColumn = ui.Column(18);
                shelfCard.AddChild(shelfColumn);
                shelfColumn.AddChild(ui.Label(T("Así queda en el estante", "How it looks on the shelf"), 17, 700, ui.Soft, 24, align: HorizontalAlignment.Center));
                shelfColumn.AddChild(spines);
            }
            apply.Pressed += () =>
            {
                string? formatKey = format.Selected <= 0 ? null : PhysicalFormats.All[format.Selected - 1].Key;
                _database.PhysicalFormats.Choose(game.Id, formatKey, assignment.Format.DimensionSource == DimensionSource.Custom
                    ? new PhysicalDimensions(assignment.Format.Width, assignment.Format.Height, assignment.Format.Depth) : null);
                _database.Metadata.SaveDetails(game.Id, _database.Metadata.GetDetails(game.Id) with
                {
                    Region = regions[Math.Max(0, region.Selected)].Value,
                    DistributionFormat = edition.Text.Trim(),
                    DiscCount = discs.ToString(System.Globalization.CultureInfo.InvariantCulture)
                });
                _database.Shelves.SetDisplayPlatform(game.Id, shelves[Math.Max(0, shelf.Selected)]);
                details = _database.Metadata.GetDetails(game.Id);
                displayPlatform = _database.Shelves.DisplayPlatform(game.Id);
                shownPlatform = displayPlatform ?? game.Platform;
                ShowTitle();
                found.Clear();
                changed = true;
                GD.Print("Resource manager: format and shelf saved.");
                // The tabs follow the format and its number of discs; the format stays selected.
                BuildTabs("ResourceTabFormat");
                status.Text = T("Guardado.", "Saved.");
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
                    note.Text = T("Elige un archivo GLB de menos de 64 MB.", "Choose a GLB file under 64 MB.");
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

    /// <summary>A result as a card: the image with its real shape, a badge, «region · type», the provider and the size.</summary>
    private (Button Button, TextureRect Picture, Control Quality) ResultCard(ArtworkCandidate candidate, int index, float aspect, float cell, bool best, bool inUse)
    {
        var ui = _managerUi;
        var button = new PrismCard($"ResourceResult{index}") { TooltipText = candidate.Title, AccessibilityName = $"{CandidateLabel(candidate)} · {candidate.Title}" };
        button.CustomMinimumSize = new Vector2(cell, 0);
        button.Pad(ui, 12, 10, 12, 10);
        ui.Paint(button, inUse ? ui.Picked : ui.Card, inUse ? ui.Main : ui.EdgeLow, ui.Text, 16, 2, 0, 0);
        var body = ui.Column(10);
        button.Content.AddChild(body);
        var frame = ArtFrame($"ResourceResultArt{index}", aspect, FitLongest(aspect, cell - ui.Px(28), ui.Px(150)));
        frame.Box.MouseFilter = MouseFilterEnum.Ignore;
        var place = new CenterContainer { CustomMinimumSize = ui.V(0, 150), MouseFilter = MouseFilterEnum.Ignore };
        place.AddChild(frame.Box);
        body.AddChild(place);
        if (inUse || best)
        {
            var badge = inUse ? Pill(T("En uso", "In use"), ui.Main, ui.Ink, "ResourceBadgeInUse") : Pill(T("Mejor", "Best"), ui.Main, ui.Ink, "ResourceBadgeBest");
            badge.Position = ui.V(10, 8);
            button.AddChild(badge);
        }
        var texts = ui.Column();
        body.AddChild(texts);
        // A manual: its whole name in two lines and the language it is in (instrucción del usuario, 2026-12-24).
        var heading = ui.Label(candidate.Document ? candidate.Title : CandidateLabel(candidate), 17, 700, line: 24, wrap: candidate.Document, cut: !candidate.Document);
        texts.AddChild(heading);
        if (candidate.Document)
        {
            heading.MaxLinesVisible = 2;
            heading.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            heading.CustomMinimumSize = ui.V(0, 48);
            texts.AddChild(ui.Label(candidate.Languages.Count == 0 ? T("Idioma sin indicar", "Language not stated")
                : string.Join(", ", candidate.Languages.Take(4).Select(LanguageWord)) + (candidate.Languages.Count > 4 ? "…" : ""), 16, 700, ui.Soft, 23, cut: true, name: "ResourceResultLanguage"));
        }
        // Album art: the album and artist as the provider names them, and its edition.
        string album = string.Join(" — ", new[] { candidate.Album, candidate.Artist, candidate.Edition }.Where(part => part.Length > 0));
        if (album.Length > 0)
        {
            texts.AddChild(ui.Label(album, 15, 400, ui.Dim, 21, cut: true, name: "ResourceResultAlbum"));
            button.TooltipText = album;
        }
        var footer = ui.Row(6);
        texts.AddChild(footer);
        var source = ui.Label(ProviderShort(candidate.Provider) ?? candidate.Provider, 15, 400, ui.Dim, 21, cut: true);
        SetWide(source);
        footer.AddChild(source);
        var quality = new MarginContainer { Name = "ResourceQuality", MouseFilter = MouseFilterEnum.Ignore };
        footer.AddChild(quality);
        SetQuality(quality, candidate, default);
        return (button, frame.Picture, quality);
    }

    private string LanguageWord(string code) => code switch
    {
        "es" => T("Español", "Spanish"), "en" => T("Inglés", "English"), "fr" => T("Francés", "French"), "de" => T("Alemán", "German"), "it" => T("Italiano", "Italian"),
        "pt" => T("Portugués", "Portuguese"), "ja" => T("Japonés", "Japanese"), "nl" => T("Neerlandés", "Dutch"), "ru" => T("Ruso", "Russian"), "pl" => T("Polaco", "Polish"),
        "sv" => T("Sueco", "Swedish"), "ko" => T("Coreano", "Korean"), "zh" => T("Chino", "Chinese"), _ => code.ToUpperInvariant()
    };

    /// <summary>The real size of a version, once known (instrucción del usuario, 2026-12-18: «Baja resolución» on almost every card said nothing).</summary>
    private void SetQuality(Control holder, ArtworkCandidate candidate, Vector2I measured)
    {
        Empty(holder);
        int width = measured.X > 0 ? measured.X : candidate.Width, height = measured.Y > 0 ? measured.Y : candidate.Height;
        if (width > 0 && height > 0)
            holder.AddChild(_managerUi.Label($"{width} × {height}", 15, 400, _managerUi.Dim, 21, name: "ResourceSize"));
    }

    /// <summary>The longest side of a picture of this shape that fits a place.</summary>
    private static float FitLongest(float aspect, float width, float height)
    {
        aspect = Math.Clamp(aspect, 0.05f, 6f);
        return aspect >= 1 ? Math.Min(width, height * aspect) : Math.Min(height, width / aspect);
    }

    /// <summary>A picture (or a glyph) in the middle of a transparent square, so that the icons of a list take the same place.</summary>
    private static ImageTexture FramedIcon(Texture2D art, int width, int height, int longest)
    {
        var canvas = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        using var image = art.GetImage();
        if (image is null || image.IsEmpty())
            return ImageTexture.CreateFromImage(canvas);
        if (image.IsCompressed())
            image.Decompress();
        image.Convert(Image.Format.Rgba8);
        float scale = Math.Min((float)Math.Min(longest, width) / image.GetWidth(), (float)Math.Min(longest, height) / image.GetHeight());
        image.Resize(Math.Max(2, (int)(image.GetWidth() * scale)), Math.Max(2, (int)(image.GetHeight() * scale)), Image.Interpolation.Lanczos);
        canvas.BlitRect(image, new Rect2I(Vector2I.Zero, image.GetSize()), (new Vector2I(width, height) - image.GetSize()) / 2);
        return ImageTexture.CreateFromImage(canvas);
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
    private (AspectRatioContainer Box, TextureRect Picture) ArtFrame(string name, float aspect, float longest)
    {
        aspect = Math.Clamp(aspect, 0.05f, 6f);
        var size = aspect >= 1 ? new Vector2(longest, Math.Max(6, longest / aspect)) : new Vector2(Math.Max(6, longest * aspect), longest);
        var box = new AspectRatioContainer { Name = name, Ratio = aspect, StretchMode = AspectRatioContainer.StretchModeEnum.Fit,
            CustomMinimumSize = size };
        var back = new Panel { Name = "Backdrop", MouseFilter = Control.MouseFilterEnum.Ignore };
        back.AddThemeStyleboxOverride("panel", Rounded(new Color("2B2150"), 5));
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

    /// <summary>The name of a provider where there is little room: «LaunchBox».</summary>
    private static string? ProviderShort(string id) => ArtworkProviders.Find(id)?.Name.Replace(" Games Database", "");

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
        string provider = ProviderShort(candidate.Provider) ?? candidate.Provider;
        string album = string.Join(" — ", new[] { candidate.Album, candidate.Artist, candidate.Edition }.Where(part => part.Length > 0));
        string review = MusicArtworkPriority.NeedsReview(candidate) && (candidate.Album.Length > 0 || candidate.Format != MusicFormat.Unknown)
            ? T("Comprueba que sea la parte y el álbum correctos: el proveedor no lo asegura.", "Check that it is the right part and album: the provider does not say so for certain.") : "";
        return string.Join(" · ", new[] { album, size, provider, candidate.License, review }.Where(part => part.Length > 0));
    }

    private static Task? _launchBoxUpdate;
    private static LaunchBoxProgress? _launchBoxProgress;
}
