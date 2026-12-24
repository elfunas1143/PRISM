using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Settings › Artwork › Image providers (look «Orden» of the canvas approved 2026-12-24): the sections in the violet
/// panel — the games, with one order for every image, and the albums, split into front, back and record, each with its
/// own order — and at the right the providers by turn, each with its switch and its arrows, beside a card with the
/// details of the selected one (its state, a real check, its key or its database). Every change is saved at once.
/// </summary>
public partial class ProfilesScreen
{
    private const string ProvidersScreenName = "ProvidersScreen";

    private sealed class ProvidersView
    {
        public required VBoxContainer Sections { get; init; }
        public required VBoxContainer Content { get; init; }
        public required ScrollContainer ContentScroll { get; init; }
        public required PrismUi Ui { get; init; }
        public required PanelContainer Card { get; init; }
        public required VBoxContainer CardBody { get; init; }
        public required Label Title { get; init; }
        public required Label Caption { get; init; }
        public required Label Status { get; init; }
        public string Section { get; set; } = "";
        /// <summary>The control under the panel's sections that goes back.</summary>
        public required Button Leave { get; init; }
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
            T("Las claves se guardan cifradas en este Windows y nunca van a las copias de seguridad.",
                "Keys are stored encrypted on this Windows and never go into backups."), null),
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
        var (ui, board) = BeginPrism(ProvidersScreenName, null, active: _store.GetActiveProfile(), hintBottom: 26);
        var page = LayPrismPage(ui, board, T("Proveedores de imágenes", "Image providers"), T("Ajustes › Recursos gráficos", "Settings › Artwork"), "Providers");
        var sections = ui.Column(12, "ProvidersSections");
        page.Side.AddChild(sections);
        page.Side.AddChild(PrismUi.Spring(vertical: true));
        var status = ui.Label("", 17, 400, ui.Soft, 24, wrap: true, name: "ProviderStatus");
        page.Side.AddChild(ui.Inset(status, 8, 0, 8, 0));
        var leave = WideButton(ui, "ProvidersLeave", T("Volver", "Back"), "prism-back");
        page.Side.AddChild(leave);

        var head = ui.Heading(" ", T("PRISM pregunta de arriba abajo hasta encontrar la imagen", "PRISM asks from top to bottom until it finds the image"));
        page.Main.AddChild(head);
        var (title, caption) = (head.GetChild<Label>(0), head.GetChild<Label>(1));
        (title.Name, caption.Name) = ("ProvidersSectionTitle", "ProvidersSectionCaption");
        var body = ui.Row(28);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        page.Main.AddChild(body);
        var contentScroll = ui.Scroll("ProvidersContentScroll");
        var room = ScrollRoom(ui, contentScroll);
        SetWide(room);
        body.AddChild(room);
        var content = ui.Column(12, "ProvidersContent");
        var inset = ui.Inset(content, 6, 6, 6, 6);
        SetWide(inset);
        contentScroll.AddChild(inset);
        var card = ui.Panel(ui.Card, 18, 2, ui.Stroke, 26, 26);
        card.Name = "ProvidersCard";
        card.CustomMinimumSize = ui.V(400, 0);
        card.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        body.AddChild(card);
        var cardBody = ui.Column(0, "ProvidersCardBody");
        card.AddChild(cardBody);

        var view = new ProvidersView { Ui = ui, Sections = sections, Content = content, ContentScroll = contentScroll, Card = card, CardBody = cardBody, Title = title, Caption = caption, Status = status, Leave = leave };
        _providersView = view;
        var tabs = new List<PrismCard>();
        foreach (var (name, icon, text, _, groupTitle) in ProviderSections())
        {
            if (groupTitle is not null)
                sections.AddChild(ui.Inset(ui.Label(groupTitle, 18, 400, ui.Soft, 26, name: name + "Group"), 16, 14, 16, 0));
            var tab = PanelTab(ui, name, icon, text);
            sections.AddChild(tab);
            tabs.Add(tab);
            string current = name;
            // As in Settings, selecting a section shows its rows at once.
            tab.FocusEntered += () =>
            {
                if (view.Section != current && _providersView == view)
                    RenderProviderSection(view, current, focus: false);
            };
            tab.Pressed += () => EnterProviderSection(view);
            tab.GuiInput += input =>
            {
                if (input.IsActionPressed("ui_right") && !LauncherInput.IsRepeat(input))
                {
                    tab.AcceptEvent();
                    EnterProviderSection(view);
                }
            };
        }
        LinkFocus([.. tabs, leave], vertical: true, around: true);
        foreach (var item in (Control[])[.. tabs, leave])
            item.FocusNeighborLeft = item.GetPathTo(item);

        var active = _store.GetActiveProfile();
        void Leave()
        {
            _providersView = null;
            if (active is not null)
                ReturnToLauncher(active);
        }
        leave.Pressed += Leave;
        _back = () =>
        {
            var focused = GetViewport().GuiGetFocusOwner();
            if (focused is not null && !page.Side.IsAncestorOf(focused) && tabs.FirstOrDefault(tab => tab.Name == view.Section) is { } selected)
                selected.GrabFocus();
            else
                Leave();
        };

        string first = section is not null && tabs.Any(tab => tab.Name == section) ? section : tabs[0].Name;
        RenderProviderSection(view, first, focus: false);
        tabs.First(tab => tab.Name == first).GrabFocus();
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
        foreach (var tab in view.Sections.GetChildren().OfType<PrismCard>())
            MarkPanelTab(view.Ui, tab, tab.Name == section);
        view.Title.Text = entry.Title;
        foreach (Node child in view.Content.GetChildren())
        {
            view.Content.RemoveChild(child);
            child.QueueFree();
        }
        ClearProviderCard(view);
        view.Card.Visible = false;
        view.Leading.Clear();
        view.Ticker = null;
        switch (ProviderSectionPart(section))
        {
            case null: BuildProvidersGames(view); break;
            case MusicArt.Vinyl: BuildProvidersVinyl(view); break;
            case { } part: BuildProvidersAlbumPart(view, part); break;
        }
        view.Content.AddChild(view.Ui.Label(entry.Caption, 17, 400, view.Ui.Dim, 26, wrap: true));
        // Left from any row goes back to its section; the selection is remembered per section.
        var back = view.Sections.GetNodeOrNull<PrismCard>(section);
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
            view.Leave.FocusNeighborRight = view.Leave.GetPathTo(view.Leading[0]);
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

    /// <summary>A row of the page; its first control is reached from the sections with Right.</summary>
    private static ProviderLine ProviderRow(ProvidersView view, Container parent, string name, string? icon, string title, string? description, string? value = null, bool? on = null, int turn = 0)
    {
        var row = new ProviderLine(view.Ui, name, icon, turn, title, description ?? "", value, on);
        parent.AddChild(row);
        view.Leading.Add(row);
        return row;
    }

    /// <summary>A small square button with an icon (move up or down), in the row it moves.</summary>
    private static Button ProviderIconButton(ProvidersView view, ProviderLine row, string name, string icon, string accessible, bool disabled, Action pressed)
    {
        var button = view.Ui.Button(name, "", icon, height: 44, iconSize: 22, radius: 12);
        view.Ui.Paint(button, view.Ui.PanelMid, null, view.Ui.Main, 12, 0, 0, 0);
        button.AccessibilityName = button.TooltipText = accessible;
        button.Disabled = disabled;
        if (disabled)
            button.Modulate = new Color(1, 1, 1, 0.35f);
        button.Pressed += pressed;
        row.Line.AddChild(button);
        return button;
    }

    private static Button ProviderPill(ProvidersView view, Container parent, string name, string icon, string text, Action pressed, PrismButton kind = PrismButton.Plain)
    {
        var button = WideButton(view.Ui, name, text, icon, kind, kind == PrismButton.Main ? 58 : 54);
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    /// <summary>A small title between groups of rows.</summary>
    private static void ProviderGroup(ProvidersView view, Container parent, string text) => parent.AddChild(view.Ui.Inset(view.Ui.Heading(text), 0, 10, 0, 0));

    private static Label ProviderNote(ProvidersView view, Container parent, string name, string text)
    {
        var label = view.Ui.Label(text, 18, 400, view.Ui.Dim, 26, wrap: true, name: name);
        label.Visible = text.Length > 0;
        parent.AddChild(label);
        return label;
    }

    /// <summary>The place of a provider in its list, with its row inside.</summary>
    private static HBoxContainer ProviderPlace(Container parent, string name)
    {
        var line = new HBoxContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(line);
        return line;
    }

    /// <summary>What a provider offers, in the words of its card (how it is asked is in ArtworkProviders.Evaluated).</summary>
    private string ProviderAbout(string id) => id switch
    {
        "launchbox" => T("Portadas, contraportadas, lomos y discos. Se busca en tu equipo, sin conexión, una vez descargada.", "Fronts, backs, spines and discs. It is searched on your computer, offline, once downloaded."),
        "steamgriddb" => T("Portadas, fondos, logotipos e iconos hechos por la comunidad. Necesita una clave gratuita, que está en Preferencias › API de su web.", "Covers, backgrounds, logos and icons made by the community. It needs a free key, found in Preferences › API on its site."),
        "commons" => T("Imágenes de uso libre, con el enlace a su página de origen.", "Free-to-use images, with the link to their source page."),
        "bing" => T("Busca en la web por el título, la plataforma y la parte. Lee la página pública de Bing, sin servicio oficial: si Bing la bloquea, deja de preguntar.", "Searches the web by title, platform and part. It reads Bing's public page, with no official service: if Bing blocks it, it stops asking."),
        "archive" => T("Manuales escaneados de juegos de consola, PC y Xbox. El elegido se descarga entero, hasta 200 MB.", "Scanned manuals of console, PC and Xbox games. The chosen one is downloaded whole, up to 200 MB."),
        "musicbrainz" => T("Portadas, contraportadas y vinilos de cada edición del álbum, con su formato.", "Fronts, backs and records of each edition of the album, with its format."),
        "discogs" => T("Portadas de cada edición y fotos del disco. Necesita un token personal, que está en Ajustes › Desarrolladores de su web.", "Fronts of each edition and photos of the record. It needs a personal token, found in Settings › Developers on its site."),
        "itunes" => T("Portadas de las ediciones digitales de Apple.", "Fronts of Apple's digital editions."),
        _ => ArtworkProviders.Evaluated.First(item => item.Id == id) is var evaluation ? T(evaluation.Spanish, evaluation.English) : ""
    };

    private static string ProviderIcon(IArtworkProvider provider) => provider.Access switch
    {
        ProviderAccess.LocalBase => "storage",
        ProviderAccess.Credential => "lock",
        _ => "cloud"
    };

    // ---- Games: one order for every image, switches, and the LaunchBox database ----

    private static readonly ResourceKind[] GameKinds = [.. Enum.GetValues<ResourceKind>().Where(kind => kind != ResourceKind.Music)];

    private static bool ForGames(IArtworkProvider provider) => GameKinds.Any(kind => provider.Supports(ArtworkRequest.For(kind)));

    /// <summary>What a provider's row warns of: the key it needs and does not have.</summary>
    private string? ProviderValue(IArtworkProvider provider) =>
        provider.Access == ProviderAccess.Credential && !_database.Credentials.Has(provider.Id) ? T("Falta la clave", "Key missing") : null;

    private string ProviderAccessText(IArtworkProvider provider) => provider.Access switch
    {
        ProviderAccess.LocalBase => T("Base en tu equipo", "Database on your computer"),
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
            var line = ProviderPlace(view.Content, $"Provider{provider.Id}");
            string description = ProviderAccessText(provider) + (AlbumParts.Any(art => provider.Supports(ArtworkRequest.ForAlbum(art)))
                ? T(", también álbumes", ", albums too") : "");
            var row = ProviderRow(view, line, $"ProviderEnabled{provider.Id}", null, provider.Name, description, ProviderValue(provider), enabled, index + 1);
            row.Pressed += () =>
            {
                SwitchProvider(provider.Id);
                Again($"ProviderEnabled{provider.Id}");
            };
            row.FocusEntered += () => ShowProviderCard(view, provider, row, GameCheck(provider));
            ProviderIconButton(view, row, $"ProviderUp{provider.Id}", "up", T("Subir", "Move up"), index == 0, () => Move(at, at - 1, provider.Id, "ProviderUp"));
            ProviderIconButton(view, row, $"ProviderDown{provider.Id}", "down", T("Bajar", "Move down"), index == places.Count - 1,
                () => Move(at, at + 1, provider.Id, "ProviderDown"));
        }
        if (places.Count > 0)
            ShowProviderCard(view, all[places[0]].Provider, null, GameCheck(all[places[0]].Provider));
    }

    /// <summary>The request a provider's check makes for the games: the first image it offers.</summary>
    private static ArtworkRequest GameCheck(IArtworkProvider provider) =>
        ArtworkRequest.For(new[] { ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Logo, ResourceKind.Icon, ResourceKind.Background, ResourceKind.Manual }
            .FirstOrDefault(kind => provider.Supports(ArtworkRequest.For(kind)), ResourceKind.FrontCover));

    private static void FocusIn(Node parent, string path)
    {
        if (parent.FindChild(path.Split('/')[^1], recursive: true, owned: false) is Button { Disabled: false } button)
            button.GrabFocus();
    }

    /// <summary>The card of a provider: what it offers, its state in this session, a real check and its personal key.</summary>
    private void ShowProviderCard(ProvidersView view, IArtworkProvider provider, ProviderLine? row, ArtworkRequest check)
    {
        if (view.CardBody.GetNodeOrNull($"ProviderCard{provider.Id}") is not null)
            return;
        ClearProviderCard(view);
        view.Card.Visible = true;
        var ui = view.Ui;
        var holder = ui.Column(18, $"ProviderCard{provider.Id}");
        view.CardBody.AddChild(holder);
        var head = ui.Row(16);
        holder.AddChild(head);
        head.AddChild(ui.Badged(ProviderIcon(provider), 60));
        var name = ui.Label(provider.Name, 23, 700, line: 31, wrap: true);
        SetWide(name);
        head.AddChild(name);
        ProviderNote(view, holder, $"ProviderInfo{provider.Id}", ProviderAbout(provider.Id));
        var controls = new List<Control>();
        var parts = AlbumParts.Where(art => provider.Supports(ArtworkRequest.ForAlbum(art))).Select(PartName).ToArray();
        LineEdit? keyField = null;
        if (provider.Access == ProviderAccess.LocalBase)
            controls.Add(BuildProvidersLaunchBox(view, holder));
        else
        {
            var state = ProviderNote(view, holder, $"ProviderState{provider.Id}",
                (parts.Length > 0 ? T($"Arte musical: {string.Join(", ", parts)}. ", $"Album art: {string.Join(", ", parts)}. ") : "")
                + (ProviderHealth.Last(provider.Id) is null ? "" : ProviderStateText(provider.Id)));
            {
                Button? test = null;
                test = ProviderPill(view, holder, $"ProviderTest{provider.Id}", "refresh", T("Comprobar conexión", "Check connection"), async () =>
                {
                    test!.Disabled = true;
                    state.Visible = true;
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
                        : ProviderOutcomeText(outcome);
                });
                controls.Add(test);
            }
        }
        if (provider.Access == ProviderAccess.Credential)
        {
            bool has = _database.Credentials.Has(provider.Id);
            keyField = ui.Input($"ProviderKey{provider.Id}", placeholder: has ? T("Clave guardada", "Key saved") : T("Pega aquí tu clave", "Paste your key here"), height: 54);
            (keyField.Secret, keyField.MaxLength) = (true, 512);
            keyField.AccessibilityName = T($"Clave de {provider.Name}", $"{provider.Name} key");
            keyField.TooltipText = has ? T("Escribe otra para cambiarla", "Type another to change it") : T("Sin clave: el proveedor no se consulta", "No key: the provider is not queried");
            holder.AddChild(ui.Field(T("Tu clave", "Your key"), keyField));
            controls.Add(keyField);
            var keyActions = ui.Column(18);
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
            var save = ProviderPill(view, keyActions, $"ProviderKeySave{provider.Id}", "check", T("Guardar la clave", "Save the key"), SaveKey, PrismButton.Main);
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
                        }, clear), PrismButton.Danger);
                controls.Add(clear);
            }
            // The check goes after the key, as it uses the one typed.
            if (controls[0].GetParent() == holder)
            {
                var check_ = controls[0];
                holder.MoveChild(check_, -1);
                controls.RemoveAt(0);
                controls.Add(check_);
            }
        }
        // Right from the provider's row goes through its arrows to its card; left comes back.
        LinkFocus(controls, vertical: true);
        if (row is null || controls.Count == 0)
            return;
        Control[] chain = [row, .. row.Line.GetChildren().OfType<Button>().Where(button => !button.Disabled), controls[0]];
        for (int index = 0; index < chain.Length - 1; index++)
        {
            chain[index].FocusNeighborRight = chain[index].GetPathTo(chain[index + 1]);
            chain[index + 1].FocusNeighborLeft = chain[index + 1].GetPathTo(chain[index]);
        }
        foreach (var control in controls)
        {
            control.FocusNeighborLeft = control.GetPathTo(row);
            control.FocusNeighborRight = control.GetPathTo(control);
        }
    }

    // ---- LaunchBox ----

    /// <summary>The LaunchBox database inside its card: whether it is here, and the button that downloads or updates it.</summary>
    private Button BuildProvidersLaunchBox(ProvidersView view, Container parent)
    {
        var info = new PrismLine(view.Ui, "ProviderLaunchBoxInfo", "download", " ", " ", 80);
        info.TitleLabel.AutowrapMode = info.AboutLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        info.Hold();
        parent.AddChild(info);
        Button row = null!;
        row = ProviderPill(view, parent, "ProviderLaunchBoxUpdate", "download", "", Start, PrismButton.Main);
        void Refresh()
        {
            if (!IsInstanceValid(row))
                return;
            var summary = _database.LaunchBox.Summary();
            bool running = _launchBoxUpdate is { IsCompleted: false };
            row.Text = running ? T("Descargando…", "Downloading…") : summary is null ? T("Descargar la base", "Download the database") : T("Actualizar la base", "Update the database");
            string title = summary is null ? T("Base sin descargar", "Database not downloaded") : T($"{summary.Games:N0} juegos", $"{summary.Games:N0} games");
            string state = summary is null ? T("110 MB; ocupa 300 MB", "110 MB; takes 300 MB")
                : T($"{summary.Images:N0} imágenes, del {summary.Built.LocalDateTime:d}", $"{summary.Images:N0} images, from {summary.Built.LocalDateTime:d}");
            if (running && _launchBoxProgress is { } progress)
                state = progress.Step == LaunchBoxStep.Downloading
                    ? T($"Descargando… {FormatBytes(progress.Done)} de {FormatBytes(progress.Total)}", $"Downloading… {FormatBytes(progress.Done)} of {FormatBytes(progress.Total)}")
                    : T($"Preparando la búsqueda… {(progress.Total > 0 ? 100 * progress.Done / progress.Total : 0)} %",
                        $"Preparing the search… {(progress.Total > 0 ? 100 * progress.Done / progress.Total : 0)} %");
            else if (_launchBoxUpdate is { IsFaulted: true })
                state = T("La última descarga falló; vuelve a intentarlo.", "The last download failed; try again.");
            info.TitleLabel.Text = title;
            info.About = state;
            info.AccessibilityName = $"{title}, {state}";
        }
        Refresh();
        view.Ticker = new Godot.Timer { WaitTime = 0.5, Autostart = true };
        view.Ticker.Timeout += Refresh;
        parent.AddChild(view.Ticker);
        return row;

        void Start()
        {
            if (_launchBoxUpdate is { IsCompleted: false })
                return;
            var progress = new Progress<LaunchBoxProgress>(value => _launchBoxProgress = value);
            var index = _database.LaunchBox;
            var client = DownloadClient;
            _launchBoxUpdate = Task.Run(() => index.UpdateAsync(client, progress));
            GD.Print("Providers: LaunchBox database update started.");
            Refresh();
        }
    }

    // ---- Albums: front and back, each with its own order ----

    private void BuildProvidersAlbumPart(ProvidersView view, MusicArt part)
    {
        var ids = _database.Providers.MusicOrder(part, enabledOnly: false).Select(item => item.Id).ToList();
        var enabled = _database.Providers.Order().ToDictionary(item => item.Provider.Id, item => item.Enabled);
        var list = view.Ui.Column(12, "ProviderMusicList");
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
            var line = ProviderPlace(list, $"Provider{id}");
            var row = ProviderRow(view, line, $"ProviderEnabled{id}", null, provider.Name, ProviderAccessText(provider), ProviderValue(provider),
                enabled.GetValueOrDefault(id, true), index + 1);
            row.Pressed += () =>
            {
                SwitchProvider(id);
                RenderProviderSection(view, view.Section, focus: true, select: $"ProviderEnabled{id}");
            };
            row.FocusEntered += () => ShowProviderCard(view, provider, row, ArtworkRequest.ForAlbum(part));
            ProviderIconButton(view, row, $"ProviderUp{id}", "up", T("Subir", "Move up"), index == 0, () => Move(at, at - 1, id, "ProviderUp"));
            ProviderIconButton(view, row, $"ProviderDown{id}", "down", T("Bajar", "Move down"), index == ids.Count - 1, () => Move(at, at + 1, id, "ProviderDown"));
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
        var info = ProviderNote(view, view.Content, "ProviderMusicLibraryInfo", "");
        library.Pressed += async () =>
        {
            info.Visible = true;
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
        var list = view.Ui.Column(12, "VinylSourceList");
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
                _ => provider is null ? "" : ProviderAccessText(provider)
            };
            string description = string.Join(" · ", new[] { note, state }.Where(text => text.Length > 0));
            var row = ProviderRow(view, line, $"VinylSourceEnabled{item.Id}", null, source.Name, description,
                provider is null ? null : ProviderValue(provider), item.Enabled, index + 1);
            row.MouseFilter = MouseFilterEnum.Pass;
            row.TooltipText = description;
            row.Pressed += () =>
            {
                order[at] = order[at] with { Enabled = !order[at].Enabled };
                Save(settings with { Sources = [.. order] }, $"VinylSourceEnabled{item.Id}");
            };
            if (provider is not null)
                row.FocusEntered += () => ShowProviderCard(view, provider, row, ArtworkRequest.ForAlbum(MusicArt.Vinyl));
            ProviderIconButton(view, row, $"VinylSourceUp{item.Id}", "up", T("Subir", "Move up"), index == 0, () => Reorder(at, at - 1, item.Id, "VinylSourceUp"));
            ProviderIconButton(view, row, $"VinylSourceDown{item.Id}", "down", T("Bajar", "Move down"), index == order.Count - 1,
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
            on: settings.Escalate);
        escalate.Pressed += () => Save(settings with { Escalate = !settings.Escalate }, "VinylEscalate");
        var uncertain = ProviderRow(view, view.Content, "VinylUncertainDefault", "eye", T("Mostrar inciertos", "Show uncertain"),
            T("Discos cuyo formato no se pudo confirmar (podrían ser un CD o una etiqueta)", "Records whose format could not be confirmed (they could be a CD or a label)"),
            on: settings.ShowUncertain);
        uncertain.Pressed += () => Save(settings with { ShowUncertain = !settings.ShowUncertain }, "VinylUncertainDefault");
        BuildLibraryCompletion(view);
    }
}

/// <summary>A row of the providers: its turn or its icon, what it is, what it warns of or its value, and its switch.</summary>
public sealed partial class ProviderLine : PrismLine
{
    /// <summary>Whether its switch is on; null when it has none.</summary>
    public bool? On { get; }
    public string Value { get; }

    public ProviderLine(PrismUi ui, string name, string? icon, int turn, string title, string about, string? value, bool? on)
        : base(ui, name, icon ?? "", title, about, 86)
    {
        (On, Value) = (on, value ?? "");
        if (turn > 0 && Hex is { } hex)
        {
            (hex.Icon, hex.Letter, hex.LetterSize, hex.LetterWeight) = (null, turn.ToString(), 20, 700);
            hex.QueueRedraw();
        }
        // The one selected lights up, its turn too.
        FocusEntered += () => Light(true);
        FocusExited += () => Light(false);
        if (Value.Length > 0)
            Line.AddChild(ui.Label(Value, on is null ? 18 : 17, on is null ? 700 : 400, on is null ? ui.Text : ui.AmberInk));
        if (on is { } state)
            Line.AddChild(new PrismSwitch(ui, state) { SizeFlagsVertical = SizeFlags.ShrinkCenter });

        void Light(bool lit)
        {
            Mark(lit);
            if (turn > 0 && Hex is { } mark)
            {
                (mark.Fill, mark.IconColor) = lit ? (ui.Main, ui.Ink) : (ui.Badge, ui.Text);
                mark.QueueRedraw();
            }
        }
    }
}
