using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Settings › Artwork › Image providers (instrucción del usuario, 2026-12-18): a full screen with the layout of Settings.
/// Its sections are on the left: the games, with one order for every image and the LaunchBox database, and the albums,
/// split into front, back and record, each with its own order (the record with its search options). The rows are on the
/// right, each with its icon, description and value, and a card with the details of the selected provider (state,
/// check, personal key). Every change is saved at once, as in Settings; Back returns to the option that opened it.
/// </summary>
public partial class ProfilesScreen
{
    private const string ProvidersScreenName = "ProvidersScreen";

    private sealed class ProvidersView
    {
        public required VBoxContainer Sections { get; init; }
        public required VBoxContainer Content { get; init; }
        public required ScrollContainer ContentScroll { get; init; }
        public required PanelContainer Card { get; init; }
        public required VBoxContainer CardBody { get; init; }
        public required Label Title { get; init; }
        public required Label Caption { get; init; }
        public required Label Status { get; init; }
        public required Func<float, int> Px { get; init; }
        public string Section { get; set; } = "";
        /// <summary>The first control of each row on the right: Left goes from it to the sections.</summary>
        public List<Control> Leading { get; } = [];
        public Godot.Timer? Ticker { get; set; }
    }

    private ProvidersView? _providersView;
    private readonly Dictionary<string, string> _providersMemory = [];

    private bool ProvidersShown => _providersView is not null && _interfaceBrowser is { } browser && IsInstanceValid(browser) && browser.Name == ProvidersScreenName;

    /// <summary>The sections on the left; <c>Group</c> starts a titled group of them (the album's three images).</summary>
    private (string Name, string Icon, string Title, string Caption, string? Group)[] ProviderSections() =>
    [
        ("ProvidersGames", "controller", T("Juegos", "Games"),
            T("Se consultan de arriba abajo para todas las imágenes de los juegos. Las claves son opcionales y personales: se guardan cifradas para tu usuario de Windows y nunca van a las copias de seguridad.",
                "They are queried top to bottom for every image of the games. Keys are optional and personal: they are stored encrypted for your Windows user and never go into backups."), null),
        ("ProvidersCover", "image", T("Portada", "Front cover"),
            T("Se consultan de arriba abajo. Antes que el proveedor cuenta el formato de la edición: vinilo, CD, otros formatos físicos y digital. El interruptor de un proveedor vale para todas las imágenes que ofrece, menos el vinilo.",
                "They are queried top to bottom. The edition's format counts before the provider: vinyl, CD, other physical formats and digital. A provider's switch applies to every image it offers except the record."),
            T("Álbumes", "Albums")),
        ("ProvidersBack", "image", T("Contraportada", "Back cover"),
            T("Se consultan de arriba abajo. Antes que el proveedor cuenta el formato de la edición: vinilo, CD, otros formatos físicos y digital. El interruptor de un proveedor vale para todas las imágenes que ofrece, menos el vinilo.",
                "They are queried top to bottom. The edition's format counts before the provider: vinyl, CD, other physical formats and digital. A provider's switch applies to every image it offers except the record."), null),
        ("ProvidersVinyl", "disc", T("Vinilo", "Record"),
            T("Las fotos del disco se buscan en este orden y cada disco se recorta de su foto. Estos interruptores solo valen para el vinilo.",
                "The photos of the record are searched in this order and each record is cut out of its photo. These switches only apply to the record."), null)
    ];

    private static MusicArt? ProviderSectionPart(string section) => section switch
    {
        "ProvidersCover" => MusicArt.Cover,
        "ProvidersBack" => MusicArt.Back,
        "ProvidersVinyl" => MusicArt.Vinyl,
        _ => null
    };

    /// <summary>Opens the providers screen; from Settings, Back returns to its option.</summary>
    private void ShowProviderSettings(string? section = null)
    {
        var browser = BeginPageShell(ProvidersScreenName);
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);

        var root = new Control { Name = "ProvidersRoot", SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        browser.AddChild(root);
        var layout = new HBoxContainer { Name = "ProvidersLayout" };
        layout.AddThemeConstantOverride("separation", 0);
        root.AddChild(layout);
        layout.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // ---- Sections, as the categories of Settings ----
        var side = new PanelContainer { Name = "ProvidersSidebar", CustomMinimumSize = new Vector2(Px(390), 0) };
        side.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = _display.HighContrast ? Colors.Black : new Color(1, 1, 1, 0.035f), BorderColor = new Color(1, 1, 1, _display.HighContrast ? 1 : 0.08f),
            BorderWidthRight = _display.HighContrast ? 2 : 1, ContentMarginLeft = Px(22), ContentMarginRight = Px(22), ContentMarginTop = Px(34), ContentMarginBottom = Px(22)
        });
        layout.AddChild(side);
        var sideColumn = new VBoxContainer();
        sideColumn.AddThemeConstantOverride("separation", Px(6));
        side.AddChild(sideColumn);
        var heading = new Label { Name = "ProvidersHeading", Text = T("Proveedores de imágenes", "Image providers"), ThemeTypeVariation = "UniversalHeader",
            AutowrapMode = TextServer.AutowrapMode.WordSmart };
        heading.AddThemeFontSizeOverride("font_size", Px(30));
        sideColumn.AddChild(heading);
        sideColumn.AddChild(new Label { Text = T("Ajustes › Recursos gráficos", "Settings › Artwork"), ThemeTypeVariation = "UniversalCaption" });
        sideColumn.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(12)) });
        var sections = new VBoxContainer { Name = "ProvidersSections", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        sections.AddThemeConstantOverride("separation", Px(2));
        sideColumn.AddChild(sections);
        var status = new Label { Name = "ProviderStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        sideColumn.AddChild(status);

        // ---- The section's rows, and the card with the selection's details ----
        var main = new MarginContainer { Name = "ProvidersMain", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 56), ("right", 56), ("top", 40), ("bottom", 64) })
            main.AddThemeConstantOverride($"margin_{edge}", Px(value));
        layout.AddChild(main);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(6));
        main.AddChild(column);
        var title = new Label { Name = "ProvidersSectionTitle", ThemeTypeVariation = "UniversalHeader" };
        title.AddThemeFontSizeOverride("font_size", Px(30));
        column.AddChild(title);
        var caption = new Label { Name = "ProvidersSectionCaption", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(caption);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(14)) });
        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", Px(28));
        column.AddChild(body);
        var contentScroll = new ScrollContainer { Name = "ProvidersContentScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.55f, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        body.AddChild(contentScroll);
        var content = new VBoxContainer { Name = "ProvidersContent", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", Px(2));
        contentScroll.AddChild(content);
        var card = new PanelContainer { Name = "ProvidersCard", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        card.AddThemeStyleboxOverride("panel", PageBox(new Color(1, 1, 1, _display.HighContrast ? 0 : 0.045f), 20, Px(22),
            _display.HighContrast ? Colors.Yellow : new Color(1, 1, 1, 0.08f)));
        body.AddChild(card);
        var cardBody = new VBoxContainer { Name = "ProvidersCardBody" };
        cardBody.AddThemeConstantOverride("separation", Px(10));
        card.AddChild(cardBody);

        var indicator = new SelectionIndicator { Name = "ProvidersSelection", ThemeTypeVariation = "SelectionIndicator", ReduceMotion = _display.ReduceMotion, Scope = layout };
        root.AddChild(indicator);
        root.MoveChild(indicator, 0);

        var view = new ProvidersView
        {
            Sections = sections, Content = content, ContentScroll = contentScroll, Card = card, CardBody = cardBody, Title = title, Caption = caption,
            Status = status, Px = Px
        };
        _providersView = view;
        var group = new ButtonGroup { AllowUnpress = false };
        var rows = new List<UniversalRow>();
        foreach (var (name, icon, text, _, groupTitle) in ProviderSections())
        {
            if (groupTitle is not null)
            {
                var groupLabel = new Label { Name = name + "Group", Text = groupTitle, ThemeTypeVariation = "UniversalCaption" };
                var groupMargin = new MarginContainer();
                groupMargin.AddThemeConstantOverride("margin_top", Px(14));
                groupMargin.AddThemeConstantOverride("margin_left", Px(8));
                groupMargin.AddChild(groupLabel);
                sections.AddChild(groupMargin);
            }
            var row = new UniversalRow(name, icon, text) { ToggleMode = true, ButtonGroup = group, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            sections.AddChild(row);
            rows.Add(row);
            string current = name;
            // As in Settings, selecting a section shows its rows at once.
            row.FocusEntered += () =>
            {
                if (view.Section != current && _providersView == view)
                    RenderProviderSection(view, current, focus: false);
            };
            row.Pressed += () => EnterProviderSection(view);
            row.GuiInput += input =>
            {
                if (input.IsActionPressed("ui_right") && !LauncherInput.IsRepeat(input))
                {
                    row.AcceptEvent();
                    EnterProviderSection(view);
                }
            };
        }
        for (int index = 0; index < rows.Count; index++)
        {
            rows[index].FocusNeighborTop = rows[index].GetPathTo(rows[(index + rows.Count - 1) % rows.Count]);
            rows[index].FocusNeighborBottom = rows[index].GetPathTo(rows[(index + 1) % rows.Count]);
            rows[index].FocusNeighborLeft = rows[index].GetPathTo(rows[index]);
        }

        var active = _store.GetActiveProfile();
        _back = () =>
        {
            var focused = GetViewport().GuiGetFocusOwner();
            if (focused is not null && !sections.IsAncestorOf(focused) && sections.GetNodeOrNull<UniversalRow>(view.Section) is { } selected)
            {
                selected.GrabFocus();
                return;
            }
            _providersView = null;
            if (active is not null)
                ReturnToLauncher(active);
        };

        string first = section is not null && rows.Any(row => row.Name == section) ? section : rows[0].Name;
        RenderProviderSection(view, first, focus: false);
        sections.GetNode<UniversalRow>(first).GrabFocus();
        GD.Print("Providers: screen opened.");
        RefreshInputHints();
    }

    private void EnterProviderSection(ProvidersView view)
    {
        var leading = view.Leading.Where(IsInstanceValid).ToList();
        if (leading.Count == 0)
            return;
        var remembered = _providersMemory.TryGetValue(view.Section, out var name) ? leading.FirstOrDefault(control => control.Name == name) : null;
        (remembered ?? leading[0]).GrabFocus();
    }

    private void RenderProviderSection(ProvidersView view, string section, bool focus, string? select = null)
    {
        var entry = ProviderSections().First(item => item.Name == section);
        view.Section = section;
        foreach (var row in view.Sections.GetChildren().OfType<UniversalRow>())
            row.SetPressedNoSignal(row.Name == section);
        view.Title.Text = entry.Title;
        view.Caption.Text = entry.Caption;
        foreach (Node child in view.Content.GetChildren())
        {
            view.Content.RemoveChild(child);
            child.QueueFree();
        }
        ClearProviderCard(view);
        view.Card.Visible = false;
        view.Leading.Clear();
        view.Ticker?.QueueFree();
        view.Ticker = null;
        switch (ProviderSectionPart(section))
        {
            case null: BuildProvidersGames(view); break;
            case MusicArt.Vinyl: BuildProvidersVinyl(view); break;
            case { } part: BuildProvidersAlbumPart(view, part); break;
        }
        // Left from any row goes back to its section; the selection is remembered per section.
        var back = view.Sections.GetNodeOrNull<UniversalRow>(section);
        foreach (var control in view.Leading)
        {
            if (back is not null)
                control.FocusNeighborLeft = control.GetPathTo(back);
            string name = control.Name;
            control.FocusEntered += () => _providersMemory[section] = name;
        }
        if (back is not null && view.Leading.Count > 0)
            back.FocusNeighborRight = back.GetPathTo(view.Leading[0]);
        // Up from the first row and down from the last stay in the list instead of jumping to the sections.
        if (view.Leading.Count > 0)
        {
            view.Leading[0].FocusNeighborTop = view.Leading[0].GetPathTo(view.Leading[0]);
            view.Leading[^1].FocusNeighborBottom = view.Leading[^1].GetPathTo(view.Leading[^1]);
        }
        view.ContentScroll.ScrollVertical = 0;
        if (focus)
            (view.Leading.FirstOrDefault(control => control.Name == select) ?? view.Leading.FirstOrDefault())?.GrabFocus();
    }

    private static void ClearProviderCard(ProvidersView view)
    {
        foreach (Node child in view.CardBody.GetChildren())
        {
            view.CardBody.RemoveChild(child);
            child.QueueFree();
        }
    }

    // ---- Building blocks ----

    /// <summary>A row with the look of Settings; its first control is reached from the sections with Right.</summary>
    private UniversalRow ProviderRow(ProvidersView view, Container parent, string name, string icon, string title, string? description, string? value = null,
        bool submenu = false)
    {
        var row = new UniversalRow(name, icon, title, description, submenu ? RowTrail.Submenu : RowTrail.None)
        {
            Value = value, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        parent.AddChild(row);
        view.Leading.Add(row);
        return row;
    }

    /// <summary>A small square button with an icon (move up or down), in the row it moves.</summary>
    private Button ProviderIconButton(ProvidersView view, Container parent, string name, string icon, string accessible, bool disabled, Action pressed)
    {
        var button = new Button
        {
            Name = name, Icon = UniversalIcons.Get(icon, view.Px(20)), Disabled = disabled, AccessibilityName = accessible, TooltipText = accessible,
            CustomMinimumSize = new Vector2(view.Px(44), view.Px(44)), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, IconAlignment = HorizontalAlignment.Center
        };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    private Button ProviderPill(ProvidersView view, Container parent, string name, string icon, string text, Action pressed)
    {
        var button = new Button
        {
            Name = name, Text = text, Icon = UniversalIcons.Has(icon) ? UniversalIcons.Get(icon, view.Px(20)) : null,
            CustomMinimumSize = new Vector2(0, view.Px(42)), ExpandIcon = false
        };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    /// <summary>A small title between groups of rows.</summary>
    private static void ProviderGroup(ProvidersView view, Container parent, string text)
    {
        var label = new Label { Text = text, ThemeTypeVariation = "UniversalHeader" };
        label.AddThemeFontSizeOverride("font_size", view.Px(20));
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_top", view.Px(16));
        margin.AddThemeConstantOverride("margin_bottom", view.Px(4));
        margin.AddChild(label);
        parent.AddChild(margin);
    }

    private static Label ProviderNote(Container parent, string name, string text)
    {
        var label = new Label { Name = name, Text = text, ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(120, 0) };
        parent.AddChild(label);
        return label;
    }

    /// <summary>An item of a list that can be reordered: the row and its up and down buttons, in one line.</summary>
    private HBoxContainer ProviderLine(Container parent, string name)
    {
        var line = new HBoxContainer { Name = name };
        line.AddThemeConstantOverride("separation", 6);
        parent.AddChild(line);
        return line;
    }

    private static string ProviderIcon(IArtworkProvider provider) => provider.Access switch
    {
        ProviderAccess.LocalBase => "storage",
        ProviderAccess.Credential => "lock",
        _ => "cloud"
    };

    // ---- Games: one order for every image, switches, and the LaunchBox database ----

    private static readonly ResourceKind[] GameKinds = [.. Enum.GetValues<ResourceKind>().Where(kind => kind != ResourceKind.Music)];

    private static bool ForGames(IArtworkProvider provider) => GameKinds.Any(kind => provider.Supports(ArtworkRequest.For(kind)));

    /// <summary>The value of a provider's row: off, on, or on but without the key it needs.</summary>
    private string ProviderValue(IArtworkProvider provider, bool enabled) => !enabled ? OnOff(false)
        : provider.Access == ProviderAccess.Credential && !_database.Credentials.Has(provider.Id) ? T("Sin clave", "No key") : OnOff(true);

    private string ProviderAccessText(IArtworkProvider provider) => provider.Access switch
    {
        ProviderAccess.LocalBase => T("Base descargada en tu equipo", "Database downloaded to your computer"),
        ProviderAccess.Credential => T("Con tu clave personal", "With your personal key"),
        _ => T("Sin cuenta", "No account")
    };

    /// <summary>Turns a provider on or off everywhere (the record has switches of its own).</summary>
    private void SwitchProvider(string id)
    {
        var order = _database.Providers.Order().Select(item => (item.Provider.Id, Enabled: item.Provider.Id == id ? !item.Enabled : item.Enabled)).ToArray();
        _database.Providers.Save(order);
        GD.Print($"Providers: switch of {id} saved.");
    }

    private void BuildProvidersGames(ProvidersView view)
    {
        // The general order holds every provider; the games' ones move among their own places in it.
        var all = _database.Providers.Order().Select(item => (item.Provider, item.Enabled)).ToList();
        var places = Enumerable.Range(0, all.Count).Where(index => ForGames(all[index].Provider)).ToList();
        void Again(string focus) => RenderProviderSection(view, view.Section, focus: true, select: focus);
        void Move(int from, int to, string id, string button)
        {
            (all[places[from]], all[places[to]]) = (all[places[to]], all[places[from]]);
            _database.Providers.Save([.. all.Select(item => (item.Provider.Id, item.Enabled))]);
            GD.Print("Providers: games order saved.");
            Again($"ProviderEnabled{id}");
            FocusIn(view.Content, $"Provider{id}/{button}{id}");
        }
        for (int index = 0; index < places.Count; index++)
        {
            int at = index;
            var (provider, enabled) = all[places[index]];
            var line = ProviderLine(view.Content, $"Provider{provider.Id}");
            string description = ProviderAccessText(provider) + (AlbumParts.Any(art => provider.Supports(ArtworkRequest.ForAlbum(art)))
                ? T(" · también busca arte de álbumes", " · also searches album art") : "");
            var row = ProviderRow(view, line, $"ProviderEnabled{provider.Id}", ProviderIcon(provider), $"{index + 1}. {provider.Name}", description,
                ProviderValue(provider, enabled));
            row.Pressed += () =>
            {
                SwitchProvider(provider.Id);
                Again($"ProviderEnabled{provider.Id}");
            };
            row.FocusEntered += () => ShowProviderCard(view, provider, row, GameCheck(provider));
            ProviderIconButton(view, line, $"ProviderUp{provider.Id}", "up", T("Subir", "Move up"), index == 0, () => Move(at, at - 1, provider.Id, "ProviderUp"));
            ProviderIconButton(view, line, $"ProviderDown{provider.Id}", "down", T("Bajar", "Move down"), index == places.Count - 1,
                () => Move(at, at + 1, provider.Id, "ProviderDown"));
        }
        if (places.Count > 0)
            ShowProviderCard(view, all[places[0]].Provider, null, GameCheck(all[places[0]].Provider));
        ProviderGroup(view, view.Content, "LaunchBox Games Database");
        BuildProvidersLaunchBox(view);
    }

    /// <summary>The request a provider's check makes for the games: the first image it offers.</summary>
    private static ArtworkRequest GameCheck(IArtworkProvider provider) =>
        ArtworkRequest.For(new[] { ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Logo, ResourceKind.Icon, ResourceKind.Background, ResourceKind.Manual }
            .FirstOrDefault(kind => provider.Supports(ArtworkRequest.For(kind)), ResourceKind.FrontCover));

    private static void FocusIn(Node parent, string path)
    {
        if (parent.GetNodeOrNull<Button>(path) is { Disabled: false } button)
            button.GrabFocus();
    }

    /// <summary>The card of a provider: what it offers, its state in this session, a real check and its personal key.</summary>
    private void ShowProviderCard(ProvidersView view, IArtworkProvider provider, UniversalRow? row, ArtworkRequest check)
    {
        if (view.CardBody.GetNodeOrNull($"ProviderCard{provider.Id}") is not null)
            return;
        ClearProviderCard(view);
        view.Card.Visible = true;
        var holder = new VBoxContainer { Name = $"ProviderCard{provider.Id}" };
        holder.AddThemeConstantOverride("separation", view.Px(10));
        view.CardBody.AddChild(holder);
        var name = new Label { Text = provider.Name, ThemeTypeVariation = "UniversalHeader", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        name.AddThemeFontSizeOverride("font_size", view.Px(24));
        holder.AddChild(name);
        var evaluation = ArtworkProviders.Evaluated.First(item => item.Id == provider.Id);
        ProviderNote(holder, $"ProviderInfo{provider.Id}", T(evaluation.Spanish, evaluation.English));
        var controls = new List<Control>();
        var parts = AlbumParts.Where(art => provider.Supports(ArtworkRequest.ForAlbum(art))).Select(PartName).ToArray();
        LineEdit? keyField = null;
        if (provider.Access != ProviderAccess.LocalBase)
        {
            var state = ProviderNote(holder, $"ProviderState{provider.Id}",
                (parts.Length > 0 ? T($"Arte musical: {string.Join(", ", parts)}. ", $"Album art: {string.Join(", ", parts)}. ") : "") + ProviderStateText(provider.Id));
            {
                Button? test = null;
                test = ProviderPill(view, holder, $"ProviderTest{provider.Id}", "refresh", T("Comprobar la conexión", "Check the connection"), async () =>
                {
                    test!.Disabled = true;
                    state.Text = T("Comprobando…", "Checking…");
                    string typed = keyField?.Text.Trim() ?? "";
                    // The check asks for an image of the section it was opened from: an album or a game.
                    var query = check.Music is not null ? new ArtworkQuery("Abbey Road", Artist: "The Beatles") : new ArtworkQuery("Portal 2", "Windows", 620);
                    var result = await ArtworkProviders.SearchAsync(DownloadClient, [provider], query, check,
                        id => typed.Length > 0 ? typed : _database.Credentials.Get(id));
                    if (!IsInstanceValid(state))
                        return;
                    test.Disabled = false;
                    var outcome = result.Outcomes.FirstOrDefault();
                    state.Text = outcome is null ? "" : outcome.Kind is ProviderOutcomeKind.Found or ProviderOutcomeKind.AlbumNotFound or ProviderOutcomeKind.NoImages or ProviderOutcomeKind.LowQuality
                        ? T($"Conexión correcta ({outcome.Count} imágenes de prueba).", $"Connection works ({outcome.Count} test images).")
                        : Summary(result);
                });
                test.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
                controls.Add(test);
            }
        }
        if (provider.Access == ProviderAccess.Credential)
        {
            bool has = _database.Credentials.Has(provider.Id);
            var keyCaption = new Label { Text = T("Tu clave", "Your key"), ThemeTypeVariation = "UniversalCaption" };
            holder.AddChild(keyCaption);
            var keyRow = new HBoxContainer();
            keyRow.AddThemeConstantOverride("separation", view.Px(8));
            holder.AddChild(keyRow);
            keyField = new LineEdit
            {
                Name = $"ProviderKey{provider.Id}", Secret = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, view.Px(42)),
                AccessibilityName = T($"Clave de {provider.Name}", $"{provider.Name} key"), MaxLength = 512,
                PlaceholderText = has ? T("Clave guardada (escribe otra para cambiarla)", "Key saved (type another to change it)")
                    : T("Sin clave: el proveedor no se consulta", "No key: the provider is not queried")
            };
            keyRow.AddChild(keyField);
            var keyboard = TextEntry.KeyboardButton(keyField, () => _language == LauncherLanguage.Spanish);
            keyboard.CustomMinimumSize = new Vector2(0, view.Px(42));
            keyRow.AddChild(keyboard);
            controls.Add(keyField);
            controls.Add(keyboard);
            var keyActions = new HFlowContainer();
            keyActions.AddThemeConstantOverride("h_separation", view.Px(8));
            holder.AddChild(keyActions);
            var field = keyField;
            void SaveKey()
            {
                string text = field.Text.Trim();
                if (text.Length == 0)
                    return;
                try
                {
                    _database.Credentials.Set(provider.Id, text);
                    view.Status.Text = T($"Clave de {provider.Name} guardada.", $"{provider.Name} key saved.");
                    GD.Print($"Providers: key of {provider.Id} saved.");
                    RenderProviderSection(view, view.Section, focus: true, select: $"ProviderEnabled{provider.Id}");
                }
                catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException
                    or System.Security.Cryptography.CryptographicException or PlatformNotSupportedException)
                {
                    GD.PushWarning($"Provider key not saved ({error.GetType().Name}).");
                    view.Status.Text = T("No se pudo guardar la clave (sin saltos de línea, hasta 512 caracteres).",
                        "Could not save the key (no line breaks, up to 512 characters).");
                }
            }
            field.TextSubmitted += _ => SaveKey();
            var save = ProviderPill(view, keyActions, $"ProviderKeySave{provider.Id}", "check", T("Guardar la clave", "Save the key"), SaveKey);
            controls.Add(save);
            if (has)
            {
                Button? clear = null;
                clear = ProviderPill(view, keyActions, $"ProviderClear{provider.Id}", "trash", T("Borrar la clave", "Delete the key"), () =>
                    ShowConfirm("ProviderClearConfirm", T($"¿Borrar la clave de {provider.Name}?", $"Delete the {provider.Name} key?"),
                        T("El proveedor dejará de consultarse hasta que escribas otra.", "The provider will not be queried until you type another."),
                        T("Borrar", "Delete"), () =>
                        {
                            _database.Credentials.Set(provider.Id, null);
                            view.Status.Text = T($"Clave de {provider.Name} borrada.", $"{provider.Name} key deleted.");
                            GD.Print($"Providers: key of {provider.Id} deleted.");
                            if (ProvidersShown && _providersView == view)
                                RenderProviderSection(view, view.Section, focus: true, select: $"ProviderEnabled{provider.Id}");
                        }, clear));
                controls.Add(clear);
            }
        }
        // Right from the provider's line goes to its card; Left from the first control of each line of the card returns to it.
        if (row is not null && controls.Count > 0 && row.GetParent() is HBoxContainer line
            && line.GetChildren().OfType<Button>().Where(button => button != row).ToArray() is [var up, .., var down])
        {
            row.FocusNeighborRight = row.GetPathTo(up);
            down.FocusNeighborRight = down.GetPathTo(controls[0]);
            foreach (var control in controls.Where(control => control.GetParent().GetChild(0) == control || control.GetParent() == holder))
                control.FocusNeighborLeft = control.GetPathTo(row);
        }
    }

    // ---- LaunchBox ----

    private void BuildProvidersLaunchBox(ProvidersView view)
    {
        var row = ProviderRow(view, view.Content, "ProviderLaunchBoxUpdate", "download", "", "");
        var info = ProviderNote(view.Content, "ProviderLaunchBoxInfo", "");
        void Refresh()
        {
            if (!IsInstanceValid(row))
                return;
            var summary = _database.LaunchBox.Summary();
            bool running = _launchBoxUpdate is { IsCompleted: false };
            row.Title = summary is null ? T("Descargar la base", "Download the database") : T("Actualizar la base", "Update the database");
            row.Description = summary is null ? T("Unos 110 MB de descarga y 300 MB en la caché", "About 110 MB to download and 300 MB in the cache")
                : T($"Actualizada el {summary.Built.LocalDateTime:d}", $"Updated on {summary.Built.LocalDateTime:d}");
            row.Value = running ? T("Descargando", "Downloading") : summary is null ? T("Sin descargar", "Not downloaded") : T($"{summary.Games:N0} juegos", $"{summary.Games:N0} games");
            string state = summary is null
                ? T("Sus portadas, contraportadas, lomos, discos y conjuntos se buscan en tu equipo una vez descargada.",
                    "Its fronts, backs, spines, discs and sets are searched on your computer once downloaded.")
                : T($"{summary.Games:N0} juegos y {summary.Images:N0} imágenes.", $"{summary.Games:N0} games and {summary.Images:N0} images.");
            if (running && _launchBoxProgress is { } progress)
                state = progress.Step == LaunchBoxStep.Downloading
                    ? T($"Descargando… {FormatBytes(progress.Done)} de {FormatBytes(progress.Total)}", $"Downloading… {FormatBytes(progress.Done)} of {FormatBytes(progress.Total)}")
                    : T($"Preparando la búsqueda… {(progress.Total > 0 ? 100 * progress.Done / progress.Total : 0)} %",
                        $"Preparing the search… {(progress.Total > 0 ? 100 * progress.Done / progress.Total : 0)} %");
            else if (_launchBoxUpdate is { IsFaulted: true })
                state += T(" La última descarga falló; vuelve a intentarlo.", " The last download failed; try again.");
            info.Text = state;
        }
        Refresh();
        view.Ticker = new Godot.Timer { WaitTime = 0.5, Autostart = true };
        view.Ticker.Timeout += Refresh;
        view.Content.AddChild(view.Ticker);
        row.Pressed += () =>
        {
            if (_launchBoxUpdate is { IsCompleted: false })
                return;
            var progress = new Progress<LaunchBoxProgress>(value => _launchBoxProgress = value);
            var index = _database.LaunchBox;
            var client = DownloadClient;
            _launchBoxUpdate = Task.Run(() => index.UpdateAsync(client, progress));
            GD.Print("Providers: LaunchBox database update started.");
            Refresh();
        };
    }

    // ---- Albums: front and back, each with its own order ----

    private void BuildProvidersAlbumPart(ProvidersView view, MusicArt part)
    {
        var ids = _database.Providers.MusicOrder(part, enabledOnly: false).Select(item => item.Id).ToList();
        var enabled = _database.Providers.Order().ToDictionary(item => item.Provider.Id, item => item.Enabled);
        var list = new VBoxContainer { Name = "ProviderMusicList" };
        list.AddThemeConstantOverride("separation", view.Px(2));
        view.Content.AddChild(list);
        void Move(int from, int to, string id, string button)
        {
            (ids[from], ids[to]) = (ids[to], ids[from]);
            _database.Providers.SaveMusicOrder(part, ids);
            GD.Print($"Providers: album art order of {part} saved.");
            RenderProviderSection(view, view.Section, focus: true, select: $"ProviderEnabled{id}");
            FocusIn(view.Content, $"ProviderMusicList/Provider{id}/{button}{id}");
        }
        for (int index = 0; index < ids.Count; index++)
        {
            int at = index;
            string id = ids[index];
            if (ArtworkProviders.Find(id) is not { } provider)
                continue;
            var line = ProviderLine(list, $"Provider{id}");
            var row = ProviderRow(view, line, $"ProviderEnabled{id}", ProviderIcon(provider), $"{index + 1}. {provider.Name}", ProviderAccessText(provider),
                ProviderValue(provider, enabled.GetValueOrDefault(id, true)));
            row.Pressed += () =>
            {
                SwitchProvider(id);
                RenderProviderSection(view, view.Section, focus: true, select: $"ProviderEnabled{id}");
            };
            row.FocusEntered += () => ShowProviderCard(view, provider, row, ArtworkRequest.ForAlbum(part));
            ProviderIconButton(view, line, $"ProviderUp{id}", "up", T("Subir", "Move up"), index == 0, () => Move(at, at - 1, id, "ProviderUp"));
            ProviderIconButton(view, line, $"ProviderDown{id}", "down", T("Bajar", "Move down"), index == ids.Count - 1, () => Move(at, at + 1, id, "ProviderDown"));
        }
        if (ids.Count > 0 && ArtworkProviders.Find(ids[0]) is { } first)
            ShowProviderCard(view, first, null, ArtworkRequest.ForAlbum(part));
        var reset = ProviderRow(view, view.Content, "ProviderMusicReset", "refresh", T("Restablecer el orden predeterminado", "Restore the default order"),
            string.Join(", ", MusicArtworkPriority.Default(part).Select(id => ArtworkProviders.Find(id)?.Name).OfType<string>()));
        reset.Pressed += () =>
        {
            _database.Providers.SaveMusicOrder(part, []);
            GD.Print($"Providers: album art order of {part} restored.");
            RenderProviderSection(view, view.Section, focus: true, select: "ProviderMusicReset");
        };
        BuildLibraryCompletion(view);
    }

    /// <summary>The automatic search over the whole music library: only empty parts, or parts it set itself.</summary>
    private void BuildLibraryCompletion(ProvidersView view)
    {
        ProviderGroup(view, view.Content, T("Biblioteca", "Library"));
        var library = ProviderRow(view, view.Content, "ProviderMusicLibrary", "refresh", T("Completar la biblioteca", "Complete the library"),
            T("Pone la portada, la contraportada y el vinilo que falten; nunca cambia lo que elegiste tú", "Adds the missing front, back and record; never changes what you chose"));
        var info = ProviderNote(view.Content, "ProviderMusicLibraryInfo", "");
        library.Pressed += async () =>
        {
            if (_libraryArtRun is { IsCancellationRequested: false })
                return;
            using var run = new CancellationTokenSource();
            _libraryArtRun = run;
            var albums = _database.Music.Albums().Where(item => AlbumParts.Any(art => _database.Music.AutomaticMay(item.Id, art))).ToArray();
            int done = 0;
            try
            {
                foreach (var item in albums)
                {
                    if (IsInstanceValid(info))
                        info.Text = T($"Buscando {done + 1} de {albums.Length}: {item.Title}…", $"Searching {done + 1} of {albums.Length}: {item.Title}…");
                    if (!ProvidersShown)
                        run.Cancel();
                    await CompleteAlbumArt(item.Id, AlbumParts, run.Token, restore: false);
                    done++;
                }
                if (IsInstanceValid(info))
                    info.Text = T($"Listo: {done} álbumes revisados.", $"Done: {done} albums checked.");
            }
            catch (OperationCanceledException) { }
            finally
            {
                _libraryArtRun = null;
            }
        };
    }

    private CancellationTokenSource? _libraryArtRun;

    // ---- Albums: the record, with its own order, switches and search options ----

    private void BuildProvidersVinyl(ProvidersView view)
    {
        var settings = _database.VinylSearch.Settings();
        void Save(VinylSearchSettings changed, string focus)
        {
            _database.VinylSearch.Save(changed);
            GD.Print("Providers: record search settings saved.");
            RenderProviderSection(view, view.Section, focus: true, select: focus);
        }

        // The providers, in order: Confirm switches one on or off; the arrows or a drag move it.
        var order = settings.Ordered().ToList();
        var list = new VBoxContainer { Name = "VinylSourceList" };
        list.AddThemeConstantOverride("separation", view.Px(2));
        view.Content.AddChild(list);
        void Reorder(int from, int to, string id, string? button)
        {
            var moving = order[from];
            order.RemoveAt(from);
            order.Insert(to, moving);
            _database.VinylSearch.Save(settings with { Sources = [.. order] });
            GD.Print("Providers: record order saved.");
            RenderProviderSection(view, view.Section, focus: true, select: $"VinylSourceEnabled{id}");
            if (button is not null)
                FocusIn(view.Content, $"VinylSourceList/VinylSource{id}/{button}{id}");
        }
        for (int index = 0; index < order.Count; index++)
        {
            int at = index;
            var item = order[index];
            var source = VinylSources.Find(item.Id)!;
            var provider = ArtworkProviders.Find(item.Id);
            var line = new VinylSourceRow { Name = $"VinylSource{item.Id}", SourceId = item.Id, Title = source.Name, MouseFilter = Control.MouseFilterEnum.Pass,
                TooltipText = T("Arrastra para cambiar el orden", "Drag to change the order") };
            line.AddThemeConstantOverride("separation", 6);
            line.Moved = (dragged, onto) =>
            {
                int from = order.FindIndex(entry => entry.Id == dragged), to = order.FindIndex(entry => entry.Id == onto);
                if (from >= 0 && to >= 0)
                    Callable.From(() => Reorder(from, to, dragged, null)).CallDeferred();
            };
            list.AddChild(line);
            string state = VinylSourceStates.TryGetValue(item.Id, out var last) ? last == "ok" ? T("Respondió en la última búsqueda", "Answered in the last search") : VinylErrorText(item.Id, last) : "";
            string note = source.Group switch
            {
                VinylSourceGroup.Unofficial => T("No oficial: lee la página de resultados de Bing", "Unofficial: reads Bing's results page"),
                VinylSourceGroup.Discogs when !_database.Credentials.Has("discogs") => T("Necesita el token personal de Discogs", "Needs the Discogs personal token"),
                _ => provider is null ? "" : ProviderAccessText(provider)
            };
            string description = string.Join(" · ", new[] { note, state }.Where(text => text.Length > 0));
            var row = ProviderRow(view, line, $"VinylSourceEnabled{item.Id}", source.Group == VinylSourceGroup.Unofficial ? "warning" : "disc",
                $"{index + 1}. {source.Name}", description.Length > 0 ? description : null, OnOff(item.Enabled));
            row.TooltipText = description;
            row.Pressed += () =>
            {
                order[at] = order[at] with { Enabled = !order[at].Enabled };
                Save(settings with { Sources = [.. order] }, $"VinylSourceEnabled{item.Id}");
            };
            if (provider is not null)
                row.FocusEntered += () => ShowProviderCard(view, provider, row, ArtworkRequest.ForAlbum(MusicArt.Vinyl));
            ProviderIconButton(view, line, $"VinylSourceUp{item.Id}", "up", T("Subir", "Move up"), index == 0, () => Reorder(at, at - 1, item.Id, "VinylSourceUp"));
            ProviderIconButton(view, line, $"VinylSourceDown{item.Id}", "down", T("Bajar", "Move down"), index == order.Count - 1,
                () => Reorder(at, at + 1, item.Id, "VinylSourceDown"));
        }
        if (order.Count > 0 && ArtworkProviders.Find(order[0].Id) is { } first)
            ShowProviderCard(view, first, null, ArtworkRequest.ForAlbum(MusicArt.Vinyl));
        var reset = ProviderRow(view, view.Content, "VinylSourcesReset", "refresh", T("Restablecer el orden predeterminado", "Restore the default order"),
            T("Discogs, MusicBrainz y Bing desactivado", "Discogs, MusicBrainz and Bing off"));
        reset.Pressed += () => Save(settings with { Sources = VinylSearchSettings.Defaults() }, "VinylSourcesReset");

        // The options of the record search.
        ProviderGroup(view, view.Content, T("Búsqueda del vinilo", "Record search"));
        string LevelName(VinylSearchLevel level) => level switch
        {
            VinylSearchLevel.Deep => T("Profunda", "Deep"),
            VinylSearchLevel.Extended => T("Ampliada", "Extended"),
            _ => T("Rápida", "Quick")
        };
        var level = ProviderRow(view, view.Content, "VinylLevel", "search", T("Nivel predeterminado", "Default level"),
            T("La búsqueda con la que empieza la pestaña «Arte del vinilo»", "The search the «Vinyl art» tab starts with"), LevelName(settings.Level));
        level.Pressed += () => Save(settings with { Level = (VinylSearchLevel)(((int)settings.Level + 1) % 3) }, "VinylLevel");
        var escalate = ProviderRow(view, view.Content, "VinylEscalate", "layers", T("Ampliar sola", "Widen by itself"),
            T("Si la búsqueda rápida encuentra poco, pasa a la ampliada", "If the quick search finds little, it goes on to the extended one"),
            OnOff(settings.Escalate));
        escalate.Pressed += () => Save(settings with { Escalate = !settings.Escalate }, "VinylEscalate");
        var uncertain = ProviderRow(view, view.Content, "VinylUncertainDefault", "eye", T("Mostrar inciertos", "Show uncertain"),
            T("Discos cuyo formato no se pudo confirmar (podrían ser un CD o una etiqueta)", "Records whose format could not be confirmed (they could be a CD or a label)"),
            OnOff(settings.ShowUncertain));
        uncertain.Pressed += () => Save(settings with { ShowUncertain = !settings.ShowUncertain }, "VinylUncertainDefault");
        BuildLibraryCompletion(view);
    }
}
