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

        // Tabs as cards with the current image and, for a PC game, its box or booklet switch at the right.
        var tabsBar = new HBoxContainer { Name = "ResourceTabsBar" };
        tabsBar.AddThemeConstantOverride("separation", 12);
        window.Body.AddChild(tabsBar);
        var tabsScroll = new ScrollContainer
        {
            Name = "ResourceTabsScroll", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true, CustomMinimumSize = new Vector2(0, ScaledWidth(66))
        };
        tabsBar.AddChild(tabsScroll);
        var tabsRow = new HBoxContainer { Name = "ResourceTabs" };
        tabsRow.AddThemeConstantOverride("separation", 10);
        tabsScroll.AddChild(tabsRow);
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
        var group = new ButtonGroup();
        var tabButtons = new List<Button>();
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

        void BuildTabs(int keep)
        {
            // Out of the tree first, so the new tabs keep their names.
            foreach (var child in tabsRow.GetChildren())
            {
                tabsRow.RemoveChild(child);
                child.QueueFree();
            }
            tabButtons.Clear();
            tabActions.Clear();
            if (album is not null)
            {
                foreach (var (art, name) in new[] { (MusicArt.Cover, T("Portada", "Front cover")), (MusicArt.Back, T("Contraportada", "Back cover")),
                    (MusicArt.Vinyl, T("Arte del vinilo", "Vinyl art")) })
                {
                    var target = AlbumTarget(album, art);
                    AddTab($"ResourceTabAlbum{art}", name, target.Current(), () => ShowResourceTab(AlbumTarget(album, art)), null);
                }
                Select(Math.Clamp(keep, 0, tabButtons.Count - 1));
                return;
            }
            var assignment = _database.PhysicalFormats.Assign(game);
            tabs = ResourceCatalog.Tabs(assignment);
            // The box and its media first, as on the shelf; then the rest.
            bool Boxed(ResourceTab tab) => tab.Kind is ResourceKind.FrontCover or ResourceKind.BackCover or ResourceKind.Spine or ResourceKind.FullCover
                or ResourceKind.Interior or ResourceKind.Disc or ResourceKind.Manual;
            var order = Enumerable.Range(0, tabs.Count).OrderBy(index => Boxed(tabs[index]) ? 0 : 1).ToArray();
            if (tabs.Any(tab => tab.Kind == ResourceKind.FrontCover) && assignment.Format.Key != PhysicalFormats.CodeCardKey)
                AddTab("ResourceTabSets", T("Conjuntos", "Sets"), UniversalIcons.Get("sets", 30), () => ShowSetsTab(), null);
            foreach (int index in order)
            {
                var tab = tabs[index];
                var art = tab.Kind == ResourceKind.Music ? null : LoadPresentationArt(game.Id, tab.Kind, tab.Slot);
                AddTab($"ResourceTab{index}", tab.Name(_language), art, () => ShowResourceTab(GameTarget(tab)), tab.Kind);
            }
            var albums = _database.Music.GameAlbums(game.Id);
            if (albums.Count > 0)
                AddTab("ResourceTabSoundtrack", T("Banda sonora", "Soundtrack"), UniversalIcons.Get("music", 30), () => ShowSoundtrackTab(albums), null);
            AddTab("ResourceTabFormat", T("Formato y estante", "Format and shelf"), UniversalIcons.Get("shelf", 30), ShowFormatTab, null);
            Select(Math.Clamp(keep, 0, tabButtons.Count - 1));
        }

        void AddTab(string name, string text, Texture2D? art, Action open, ResourceKind? kind)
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
        }

        void Select(int index)
        {
            if (index < 0 || index >= tabButtons.Count)
                return;
            activeSearch?.Cancel();
            current = index;
            back = null;
            // Without signals the button group does not release the others, so each tab is set here.
            for (int other = 0; other < tabButtons.Count; other++)
                tabButtons[other].SetPressedNoSignal(other == index);
            foreach (var child in page.GetChildren())
            {
                page.RemoveChild(child);
                child.QueueFree();
            }
            tabActions[index]();
        }

        // LB / RB (and Page Up / Page Down) change tab, as in the PS5 pickers; F goes to the filters.
        dialog.WindowInput += input =>
        {
            if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F } && dialog.GuiGetFocusOwner() is not LineEdit
                && page.FindChild("ResourceRegionFilter", true, false) is Control filters && filters.IsVisibleInTree())
            {
                dialog.SetInputAsHandled();
                filters.GrabFocus();
                return;
            }
            int step = input switch
            {
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } => -1,
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } => 1,
                InputEventKey { Pressed: true, Echo: false, Keycode: Key.Pageup } => -1,
                InputEventKey { Pressed: true, Echo: false, Keycode: Key.Pagedown } => 1,
                _ => 0
            };
            if (step == 0 || tabButtons.Count == 0)
                return;
            dialog.SetInputAsHandled();
            Select((current + step + tabButtons.Count) % tabButtons.Count);
            tabButtons[current].GrabFocus();
        };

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

        ManagerTarget AlbumTarget(MusicAlbum album, MusicArt art)
        {
            string? Stored()
            {
                var now = _database.Music.Album(album.Id) ?? album;
                return art switch { MusicArt.Back => now.Back, MusicArt.Vinyl => now.Vinyl, _ => now.Cover };
            }
            // The web search is told which part it looks for; the music providers know it from the request.
            string part = art switch { MusicArt.Back => "back cover", MusicArt.Vinyl => "vinyl record disc", _ => "album cover" };
            return new ManagerTarget(album.Title, ArtworkRequest.ForAlbum(art), 1, art == MusicArt.Vinyl,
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
        void Neighbours(VBoxContainer body)
        {
            var row = _database.Shelves.Rows(profile.Id).FirstOrDefault(item => item.Games.Any(entry => entry.Id == game.Id));
            if (row is null)
                return;
            int at = row.Games.ToList().FindIndex(entry => entry.Id == game.Id);
            body.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
            var spines = new HBoxContainer { Name = "ResourceNeighbours", Alignment = BoxContainer.AlignmentMode.Center };
            spines.AddThemeConstantOverride("separation", 4);
            body.AddChild(spines);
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
            body.AddChild(label);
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

            // Your own file, removing, and the older tools (edit, split, Steam, HTTPS link).
            var path = new LineEdit { Name = "ResourceLocalPath", PlaceholderText = T("Archivo de tu equipo", "File on your computer"),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            left.AddChild(path);
            var localRow = new HBoxContainer();
            localRow.AddThemeConstantOverride("separation", 8);
            left.AddChild(localRow);
            var browse = new Button { Name = "ResourceBrowse", Text = T("Explorar…", "Browse…"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false,
                music ? "*.flac,*.wav,*.mp3,*.ogg,*.m4a,*.aac,*.webm,*.opus" : manual ? "*.pdf,*.cbz,*.png,*.jpg,*.jpeg,*.webp" : "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif",
                music ? T("Audio", "Audio") : T("Imágenes", "Images"));
            var useLocal = new Button { Name = "ResourceUseLocal", Text = T("Usar este archivo", "Use this file"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            localRow.AddChild(browse);
            localRow.AddChild(useLocal);
            var toolsRow = new HBoxContainer();
            toolsRow.AddThemeConstantOverride("separation", 8);
            left.AddChild(toolsRow);
            var remove = new Button { Name = "ResourceRemove", Text = T("Quitar", "Remove"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var tools = new Button { Name = "ResourceTools", Text = T("Editar, dividir…", "Edit, split…"), Visible = target.Request.Kind is not null,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            toolsRow.AddChild(remove);
            toolsRow.AddChild(tools);
            foreach (var button in new[] { browse, useLocal, remove, tools })
                CardStyle(button, 10);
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
            if (target.OnShelf)
                Neighbours(left);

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

            var filters = new HBoxContainer { Name = "ResourceFilters" };
            filters.AddThemeConstantOverride("separation", 8);
            right.AddChild(filters);
            OptionButton Chip(string name, string accessible)
            {
                var chip = new OptionButton { Name = name, AccessibilityName = accessible, FitToLongestItem = false };
                chip.AddThemeStyleboxOverride("normal", Rounded(new Color(1, 1, 1, 0.07f), 999, ManagerCardBorder, 1, 6));
                chip.AddThemeStyleboxOverride("hover", Rounded(new Color(1, 1, 1, 0.12f), 999, ManagerCardBorder, 1, 6));
                var focus = Rounded(Colors.Transparent, 999, Colors.White, 2);
                focus.DrawCenter = false;
                chip.AddThemeStyleboxOverride("focus", focus);
                filters.AddChild(chip);
                return chip;
            }
            var regionFilter = Chip("ResourceRegionFilter", T("Región", "Region"));
            var typeFilter = Chip("ResourceTypeFilter", T("Tipo", "Type"));
            var provider = Chip("ResourceProvider", T("Proveedor", "Provider"));
            // Album art follows the order of the providers for that part (front, back or record).
            var usable = (target.Request.Music is { } albumPart ? _database.Providers.MusicOrder(albumPart)
                : _database.Providers.Enabled().Where(item => item.Supports(target.Request))).ToArray();
            // The back cover tab also offers the fronts (after the backs), to choose by hand.
            bool fronts = target.Request.Music == MusicArt.Back;
            var frontRequest = ArtworkRequest.ForAlbum(MusicArt.Cover);
            if (fronts)
                usable = usable.Concat(_database.Providers.MusicOrder(MusicArt.Cover).Where(item => usable.All(other => other.Id != item.Id))).ToArray();
            bool albumArt = target.Request.Music is not null;
            // Album art can also be narrowed by year, edition and resolution.
            var yearFilter = Chip("ResourceYearFilter", T("Año", "Year"));
            var editionFilter = Chip("ResourceEditionFilter", T("Edición", "Edition"));
            var resolutionFilter = Chip("ResourceResolutionFilter", T("Resolución", "Resolution"));
            foreach (var chip in new[] { yearFilter, editionFilter, resolutionFilter })
                chip.Visible = false;
            filters.MoveChild(provider, filters.GetChildCount() - 1);
            provider.AddItem(T("Proveedor: todos", "Provider: all"));
            foreach (var item in usable)
                provider.AddItem(item.Name);
            var query = new LineEdit { Name = "ResourceQuery", Text = target.Query.Title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AccessibilityName = T("Buscar", "Search") };
            filters.AddChild(query);
            filters.AddChild(TextEntry.KeyboardButton(query, () => _language == LauncherLanguage.Spanish));
            var search = new Button { Name = "ResourceSearch", Text = T("Buscar", "Search"), Disabled = usable.Length == 0 };
            CardStyle(search, 999);
            filters.AddChild(search);
            var status = ManagerText(usable.Length == 0 && !music
                    ? T("Ningún proveedor activo ofrece este recurso. Puedes usar un archivo tuyo.", "No active provider offers this resource. You can use your own file.")
                    : "",
                13, ManagerMuted, name: "ResourceStatus");
            right.AddChild(status);
            // A game's music is searched on YouTube instead of among images (its panel is added once the tab is built), and
            // an album's record has a search of its own that cuts the record out of photos.
            bool recordSearch = album is not null && target.Request.Music == MusicArt.Vinyl;
            if (music && album is null || recordSearch)
                filters.Visible = false;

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
            // As many columns as fit the space beside the current image.
            resultsScroll.Resized += () =>
            {
                int fit = Math.Max(1, (int)((resultsScroll.Size.X - 20) / (cell + 16)));
                if (fit != results.Columns)
                    results.Columns = fit;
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
                filters.Visible = false;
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
                filters.Visible = !recordSearch;
                pending = null;
                chosen = null;
                back = null;
                if (refreshAfterPreview)
                {
                    refreshAfterPreview = false;
                    Render(false);
                }
                var lastResult = lastResultWasLocal ? useLocal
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
                        Show(result, focus, running.Count);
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
                        Show(result, false);
                    }
                }
                finally
                {
                    if (moreSearch == request)
                        moreSearch = null;
                    if (IsInstanceValid(status) && status.Text == T("Cargando más resultados…", "Loading more results…"))
                        status.Text = shown is null ? "" : Summary(shown);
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
            void Show(ArtworkSearchResult result, bool focusResults, int remaining = 0)
            {
                // Album art: certain results first, by the edition's format (vinyl, CD, other, digital) before the provider.
                if (albumArt)
                    result = result with { Candidates = MusicArtworkPriority.Rank(result.Candidates, usable.Select(item => item.Id).ToArray()) };
                bool imagesChanged = shown is null || !shown.Candidates.SequenceEqual(result.Candidates);
                shown = result;
                status.Text = Summary(result, remaining);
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
                    Render(focusResults);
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

            void Render(bool focusResults)
            {
                var focused = dialog.GuiGetFocusOwner();
                string? focusedImage = focused?.GetParent() == results ? focused.GetMeta("image").AsString() : null;
                foreach (var child in results.GetChildren())
                {
                    results.RemoveChild(child);
                    child.QueueFree();
                }
                if (shown is null)
                    return;
                string region = regionFilter.Selected > 0 ? regionFilter.GetItemText(regionFilter.Selected) : "";
                int? variant = typeFilter.Selected > 0 ? typeFilter.GetItemMetadata(typeFilter.Selected).AsInt32() : null;
                string year = yearFilter.Visible && yearFilter.Selected > 0 ? yearFilter.GetItemText(yearFilter.Selected) : "";
                string edition = editionFilter.Visible && editionFilter.Selected > 0 ? editionFilter.GetItemText(editionFilter.Selected) : "";
                string resolution = resolutionFilter.Visible && resolutionFilter.Selected > 0 ? resolutionFilter.GetItemText(resolutionFilter.Selected) : "";
                var list = shown.Candidates.Where(item => (region.Length == 0 || (item.Provider == "launchbox" ? RegionName(item.Region) : albumArt ? CountryName(item.Region) : "") == region)
                    && (variant is null || (albumArt ? (int)item.Format : (int)item.Variant) == variant)
                    && (year.Length == 0 || item.Year == year) && (edition.Length == 0 || item.Edition == edition)
                    && (resolution.Length == 0 || ResolutionClass(item) == resolution)).ToArray();
                bool narrowed = region.Length > 0 || variant is not null || year.Length > 0 || edition.Length > 0 || resolution.Length > 0;
                string inUse = target.Origin()?.Image ?? "";
                counter.Text = list.Length == 0 ? "" : T($"{list.Length} {(list.Length == 1 ? "versión" : "versiones")} · la mejor coincidencia primero",
                    $"{list.Length} {(list.Length == 1 ? "version" : "versions")} · best match first");
                int index = 0;
                Button? first = null;
                Button? restoreFocus = null;
                foreach (var candidate in list)
                {
                    var card = ResultCard(candidate, index, target.Aspect, cell, pictureLongest,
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
                    LoadThumbnail(candidate, picture, card.Quality);
                    index++;
                }
                (restoreFocus ?? (focusResults || focusedImage is not null ? first ?? search : null))?.GrabFocus();
            }
            regionFilter.ItemSelected += _ => Render(false);
            typeFilter.ItemSelected += _ => Render(false);
            yearFilter.ItemSelected += _ => Render(false);
            editionFilter.ItemSelected += _ => Render(false);
            resolutionFilter.ItemSelected += _ => Render(false);

            async void LoadThumbnail(ArtworkCandidate candidate, TextureRect picture, Control quality)
            {
                string cacheKey = candidate.Thumbnail.AbsoluteUri;
                if (thumbnails.TryGetValue(cacheKey, out var cached))
                {
                    picture.Texture = cached;
                    SetQuality(quality, candidate, cached.HasMeta("full") ? cached.GetMeta("full").AsVector2I() : default);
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

            useLocal.Pressed += () =>
            {
                string file = path.Text.Trim();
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
            };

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
                        text, replaces ? T("Reemplazar", "Replace") : T("Aplicar", "Apply"), Run, use.Visible && preview.Visible ? use : useLocal);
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
        }

        void RefreshTabIcon()
        {
            if (current < 0 || current >= tabButtons.Count || !tabButtons[current].Name.ToString().StartsWith("ResourceTab", StringComparison.Ordinal))
                return;
            string name = tabButtons[current].Name;
            if (int.TryParse(name["ResourceTab".Length..], out int index) && index < tabs.Count && tabs[index].Kind != ResourceKind.Music
                && LoadPresentationArt(game.Id, tabs[index].Kind, tabs[index].Slot) is { } art)
                tabButtons[current].Icon = ThumbnailIcon(art, ScaledWidth(40));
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
                BuildTabs(tabButtons.Count);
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
                BuildTabs(0);
                int front = tabs.ToList().FindIndex(tab => tab.Kind == ResourceKind.FrontCover);
                int frontButton = tabButtons.FindIndex(button => button.Name == $"ResourceTab{front}");
                if (frontButton >= 0)
                    Select(frontButton);
            };
        }

        if (album is not null)
        {
            BuildTabs(0);
            OpenFullScreenWindow(dialog, tabButtons[Math.Max(0, current)]);
            return;
        }
        var initialTabs = ResourceCatalog.Tabs(_database.PhysicalFormats.Assign(game));
        BuildTabs(0);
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
        int longest = Math.Max(width, height);
        var (text, color) = longest >= 1400 ? ("HD", new Color(0.35f, 0.4f, 0.95f, 0.55f))
            : longest >= 700 ? (T("Nítida", "Sharp"), new Color(1, 1, 1, 0.14f))
            : (T("Baja resolución", "Low-res"), new Color(1, 1, 1, 0.08f));
        var pill = Pill(text, color, Colors.White);
        pill.TooltipText = $"{width} × {height}";
        holder.AddChild(pill);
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

    private string Summary(ArtworkSearchResult found, int remaining = 0)
    {
        var parts = found.Outcomes.Select(outcome =>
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
        });
        string text = string.Join(" · ", parts);
        if (remaining > 0)
            return string.Join(" · ", new[] { T("Buscando…", "Searching…"), text }.Where(part => part.Length > 0));
        return found.Candidates.Count == 0 && found.Outcomes.All(outcome => outcome.Kind == ProviderOutcomeKind.Empty)
            ? T("No se encontraron imágenes. ", "No images found. ") + text : text;
    }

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

    /// <summary>
    /// The image providers (R7-04.3, 04.4), in the universal menu (Settings › Artwork): the local copy of LaunchBox,
    /// the order and switch of each provider, and the optional key of those that need one, encrypted for the Windows
    /// user. The launcher never asks for a key: the fields are there for whoever wants to use those services.
    /// </summary>
    private void ShowProviderSettings(Control opener, Action saved)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ResourceProviders", T("Proveedores de imágenes", "Image providers"), opener);

        // LaunchBox: its database lives on the computer; download or update it here.
        body.AddChild(new Label { Text = "LaunchBox Games Database", ThemeTypeVariation = "UniversalHeader" });
        var launchBoxInfo = new Label { Name = "ProviderLaunchBoxInfo", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(launchBoxInfo);
        var launchBoxButton = new Button { Name = "ProviderLaunchBoxUpdate" };
        body.AddChild(launchBoxButton);
        void LaunchBoxText()
        {
            if (!IsInstanceValid(launchBoxInfo))
                return;
            var summary = _database.LaunchBox.Summary();
            bool running = _launchBoxUpdate is { IsCompleted: false };
            launchBoxButton.Disabled = running;
            launchBoxButton.Text = summary is null ? T("Descargar la base (unos 110 MB)", "Download the database (about 110 MB)")
                : T("Actualizar la base", "Update the database");
            string state = summary is null
                ? T("Sin descargar. Sus portadas, contraportadas, lomos, discos y conjuntos se buscan en tu equipo una vez descargada; ocupa unos 300 MB en la caché.",
                    "Not downloaded. Its fronts, backs, spines, discs and sets are searched on your computer once downloaded; it takes about 300 MB in the cache.")
                : T($"{summary.Games:N0} juegos y {summary.Images:N0} imágenes · actualizada el {summary.Built.LocalDateTime:d}.",
                    $"{summary.Games:N0} games and {summary.Images:N0} images · updated on {summary.Built.LocalDateTime:d}.");
            if (running && _launchBoxProgress is { } progress)
                state = progress.Step == LaunchBoxStep.Downloading
                    ? T($"Descargando… {FormatBytes(progress.Done)} de {FormatBytes(progress.Total)}", $"Downloading… {FormatBytes(progress.Done)} of {FormatBytes(progress.Total)}")
                    : T($"Preparando la búsqueda… {(progress.Total > 0 ? 100 * progress.Done / progress.Total : 0)} %",
                        $"Preparing the search… {(progress.Total > 0 ? 100 * progress.Done / progress.Total : 0)} %");
            else if (_launchBoxUpdate is { IsFaulted: true })
                state += T(" La última descarga falló; vuelve a intentarlo.", " The last download failed; try again.");
            launchBoxInfo.Text = state;
        }
        LaunchBoxText();
        var ticker = new Godot.Timer { WaitTime = 0.5, Autostart = true };
        ticker.Timeout += LaunchBoxText;
        body.AddChild(ticker);
        launchBoxButton.Pressed += () =>
        {
            if (_launchBoxUpdate is { IsCompleted: false })
                return;
            var progress = new Progress<LaunchBoxProgress>(value => _launchBoxProgress = value);
            var index = _database.LaunchBox;
            var client = DownloadClient;
            _launchBoxUpdate = Task.Run(() => index.UpdateAsync(client, progress));
            GD.Print("Providers: LaunchBox database update started.");
            LaunchBoxText();
        };
        body.AddChild(new HSeparator());

        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Se consultan de arriba abajo. Las claves son opcionales y personales; se guardan cifradas para tu usuario de Windows y nunca salen en las copias de seguridad.",
                "They are queried top to bottom. Keys are optional and personal; they are stored encrypted for your Windows user and never go into backups.")
        });
        var order = _database.Providers.Order().Select(item => (item.Provider, Enabled: item.Enabled)).ToList();
        var list = new VBoxContainer { Name = "ProviderList" };
        body.AddChild(list);
        var keys = new Dictionary<string, (LineEdit Field, CheckBox Clear)>();
        var checks = new Dictionary<string, CheckBox>();

        void Render()
        {
            foreach (var child in list.GetChildren())
            {
                list.RemoveChild(child);
                child.QueueFree();
            }
            for (int index = 0; index < order.Count; index++)
            {
                var (provider, enabled) = order[index];
                int at = index;
                var row = new HBoxContainer { Name = $"Provider{provider.Id}" };
                list.AddChild(row);
                var check = checks[provider.Id] = new CheckBox { Name = $"ProviderEnabled{provider.Id}", Text = provider.Name, ButtonPressed = enabled,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                check.Toggled += on => order[at] = (provider, on);
                row.AddChild(check);
                var up = new Button { Name = $"ProviderUp{provider.Id}", Text = "▲", Disabled = index == 0, AccessibilityName = T("Subir", "Move up") };
                up.Pressed += () => { (order[at - 1], order[at]) = (order[at], order[at - 1]); Render(); };
                row.AddChild(up);
                var down = new Button { Name = $"ProviderDown{provider.Id}", Text = "▼", Disabled = index == order.Count - 1, AccessibilityName = T("Bajar", "Move down") };
                down.Pressed += () => { (order[at + 1], order[at]) = (order[at], order[at + 1]); Render(); };
                row.AddChild(down);
                var evaluation = ArtworkProviders.Evaluated.First(item => item.Id == provider.Id);
                list.AddChild(new Label { Text = T(evaluation.Spanish, evaluation.English), AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    Modulate = new Color(1, 1, 1, 0.75f) });
                // Album art: which parts it offers, its state in this session and a real check of the connection.
                var parts = AlbumParts.Where(art => provider.Supports(ArtworkRequest.ForAlbum(art))).Select(PartName).ToArray();
                if (provider.Access != ProviderAccess.LocalBase)
                {
                    var stateRow = new HBoxContainer { Name = $"ProviderStateRow{provider.Id}" };
                    list.AddChild(stateRow);
                    var state = new Label { Name = $"ProviderState{provider.Id}", AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Modulate = new Color(1, 1, 1, 0.75f),
                        Text = (parts.Length > 0 ? T($"Arte musical: {string.Join(", ", parts)}. ", $"Album art: {string.Join(", ", parts)}. ") : "")
                            + ProviderStateText(provider.Id) };
                    stateRow.AddChild(state);
                    if (parts.Length > 0)
                    {
                        var test = new Button { Name = $"ProviderTest{provider.Id}", Text = T("Comprobar", "Check") };
                        test.Pressed += async () =>
                        {
                            test.Disabled = true;
                            state.Text = T("Comprobando…", "Checking…");
                            string typed = keys.TryGetValue(provider.Id, out var key) ? key.Field.Text.Trim() : "";
                            // The check asks for a part the provider offers (Brave only searches records).
                            var checkPart = AlbumParts.First(art => provider.Supports(ArtworkRequest.ForAlbum(art)));
                            var result = await ArtworkProviders.SearchAsync(DownloadClient, [provider], new ArtworkQuery("Abbey Road", Artist: "The Beatles"),
                                ArtworkRequest.ForAlbum(checkPart), id => typed.Length > 0 ? typed : _database.Credentials.Get(id));
                            if (!IsInstanceValid(state))
                                return;
                            test.Disabled = false;
                            var outcome = result.Outcomes.FirstOrDefault();
                            state.Text = outcome is null ? "" : outcome.Kind is ProviderOutcomeKind.Found or ProviderOutcomeKind.AlbumNotFound or ProviderOutcomeKind.NoImages or ProviderOutcomeKind.LowQuality
                                ? T($"Conexión correcta ({outcome.Count} imágenes de prueba).", $"Connection works ({outcome.Count} test images).")
                                : Summary(result);
                        };
                        stateRow.AddChild(test);
                    }
                }
                if (provider.Access == ProviderAccess.Credential)
                {
                    bool has = _database.Credentials.Has(provider.Id);
                    var previous = keys.GetValueOrDefault(provider.Id);
                    var field = new LineEdit { Name = $"ProviderKey{provider.Id}", Secret = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                        Text = previous.Field?.Text ?? "", AccessibilityName = T($"Clave de {provider.Name}", $"{provider.Name} key"),
                        PlaceholderText = has ? T("Clave guardada (escribe otra para cambiarla)", "Key saved (type another to change it)")
                            : T("Sin clave: el proveedor queda desactivado", "No key: the provider stays off") };
                    var clear = new CheckBox { Name = $"ProviderClear{provider.Id}", Text = T("Borrar la clave", "Delete the key"), Disabled = !has,
                        ButtonPressed = previous.Clear?.ButtonPressed ?? false };
                    var keyRow = new HBoxContainer();
                    keyRow.AddChild(field);
                    keyRow.AddChild(clear);
                    list.AddChild(keyRow);
                    keys[provider.Id] = (field, clear);
                }
            }
        }
        Render();

        // Album art: the order of the providers for each part; the format of the edition still comes first.
        body.AddChild(new HSeparator());
        body.AddChild(new Label { Text = T("Orden del arte musical", "Album art order"), ThemeTypeVariation = "UniversalHeader" });
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(1, 1, 1, 0.75f),
            Text = T("Cada imagen tiene su propio orden. Antes que el proveedor cuenta el formato de la edición: vinilo, CD, otros formatos físicos y digital. Solo aparecen los proveedores activos que ofrecen esa imagen.",
                "Each image has its own order. The edition's format counts before the provider: vinyl, CD, other physical formats and digital. Only the active providers that offer that image are listed.")
        });
        var musicOrders = AlbumParts.ToDictionary(art => art, art => _database.Providers.MusicOrder(art, enabledOnly: false).Select(item => item.Id).ToList());
        var musicPart = new OptionButton { Name = "ProviderMusicPart" };
        // The record has a search of its own, below.
        foreach (var art in AlbumParts.Where(art => art != MusicArt.Vinyl))
            musicPart.AddItem(PartName(art), (int)art);
        body.AddChild(musicPart);
        var musicList = new VBoxContainer { Name = "ProviderMusicList" };
        body.AddChild(musicList);
        void RenderMusic()
        {
            foreach (var child in musicList.GetChildren())
            {
                musicList.RemoveChild(child);
                child.QueueFree();
            }
            var ids = musicOrders[(MusicArt)musicPart.GetSelectedId()];
            for (int index = 0; index < ids.Count; index++)
            {
                int at = index;
                string id = ids[index];
                var row = new HBoxContainer { Name = $"ProviderMusic{id}" };
                musicList.AddChild(row);
                row.AddChild(new Label { Text = $"{index + 1}. {ArtworkProviders.Find(id)?.Name ?? id}", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                var up = new Button { Name = $"ProviderMusicUp{id}", Text = "▲", Disabled = index == 0, AccessibilityName = T("Subir", "Move up") };
                up.Pressed += () => { (ids[at - 1], ids[at]) = (ids[at], ids[at - 1]); RenderMusic(); musicList.GetNodeOrNull<Button>($"ProviderMusic{id}/ProviderMusicUp{id}")?.GrabFocus(); };
                row.AddChild(up);
                var down = new Button { Name = $"ProviderMusicDown{id}", Text = "▼", Disabled = index == ids.Count - 1, AccessibilityName = T("Bajar", "Move down") };
                down.Pressed += () => { (ids[at + 1], ids[at]) = (ids[at], ids[at + 1]); RenderMusic(); musicList.GetNodeOrNull<Button>($"ProviderMusic{id}/ProviderMusicDown{id}")?.GrabFocus(); };
                row.AddChild(down);
            }
        }
        musicPart.ItemSelected += _ => RenderMusic();
        RenderMusic();
        var vinylSettings = BuildVinylSearchSettings(body);

        // The automatic search over the whole music library: only empty parts, or parts it set itself.
        var libraryRow = new HBoxContainer { Name = "ProviderMusicLibraryRow" };
        body.AddChild(libraryRow);
        var libraryInfo = new Label { Name = "ProviderMusicLibraryInfo", AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Text = T("Completa la portada, la contraportada y el vinilo que falten en todos los álbumes; nunca cambia las imágenes que elegiste tú.",
                "Completes the missing front, back and record of every album; never changes the images you chose.") };
        libraryRow.AddChild(libraryInfo);
        var libraryButton = new Button { Name = "ProviderMusicLibrary", Text = T("Completar la biblioteca", "Complete the library") };
        libraryRow.AddChild(libraryButton);
        var libraryCancel = new CancellationTokenSource();
        dialog.PopupHide += libraryCancel.Cancel;
        libraryButton.Pressed += async () =>
        {
            libraryButton.Disabled = true;
            var albums = _database.Music.Albums().Where(item => AlbumParts.Any(art => _database.Music.AutomaticMay(item.Id, art))).ToArray();
            int done = 0;
            try
            {
                foreach (var item in albums)
                {
                    libraryInfo.Text = T($"Buscando {done + 1} de {albums.Length}: {item.Title}…", $"Searching {done + 1} of {albums.Length}: {item.Title}…");
                    await CompleteAlbumArt(item.Id, AlbumParts, libraryCancel.Token, restore: false);
                    done++;
                }
                if (IsInstanceValid(libraryInfo))
                    libraryInfo.Text = T($"Listo: {done} álbumes revisados.", $"Done: {done} albums checked.");
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (IsInstanceValid(libraryButton))
                    libraryButton.Disabled = false;
            }
        };

        body.AddChild(new HSeparator());
        body.AddChild(new Label { Text = T("No integrados", "Not integrated"), ThemeTypeVariation = "UniversalHeader" });
        foreach (var evaluation in ArtworkProviders.Evaluated.Where(item => item.Decision is ProviderDecision.Blocked or ProviderDecision.Discarded))
            body.AddChild(new Label
            {
                Name = $"ProviderBlocked{evaluation.Id}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = $"{evaluation.Name} · {(evaluation.Decision == ProviderDecision.Blocked ? T("bloqueado", "blocked") : T("descartado", "discarded"))}: {T(evaluation.Spanish, evaluation.English)}"
            });
        var status = new Label { Name = "ProviderStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        apply.Text = T("Guardar", "Save");
        apply.Pressed += () =>
        {
            try
            {
                _database.Providers.Save([.. order.Select(item => (item.Provider.Id, item.Enabled))]);
                foreach (var (art, ids) in musicOrders)
                    _database.Providers.SaveMusicOrder(art, ids);
                _database.VinylSearch.Save(vinylSettings());
                foreach (var (id, (field, clear)) in keys)
                {
                    if (clear.ButtonPressed)
                        _database.Credentials.Set(id, null);
                    else if (field.Text.Trim().Length > 0)
                        _database.Credentials.Set(id, field.Text);
                }
            }
            catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException
                or System.Security.Cryptography.CryptographicException or PlatformNotSupportedException)
            {
                GD.PushWarning($"Provider settings not saved ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar. Revisa la clave (sin saltos de línea, hasta 512 caracteres).",
                    "Could not save. Check the key (no line breaks, up to 512 characters).");
                return;
            }
            dialog.Hide();
            saved();
        };
        OpenPreferencesDialog(dialog, new Vector2I(ScaledWidth(760), 820), launchBoxButton);
    }
}
