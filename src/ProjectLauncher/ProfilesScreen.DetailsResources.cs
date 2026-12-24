using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    /// <summary>The order of the resources on the tab: what the box shows first.</summary>
    private static readonly ResourceKind[] ResourceOrder =
    [
        ResourceKind.FrontCover, ResourceKind.BackCover, ResourceKind.Spine, ResourceKind.Disc, ResourceKind.Manual, ResourceKind.Background, ResourceKind.Logo, ResourceKind.Card,
        ResourceKind.Icon, ResourceKind.Screenshot, ResourceKind.Music, ResourceKind.FullCover, ResourceKind.Interior, ResourceKind.Booklet
    ];

    private static string ResourceGlyph(ResourceKind kind) => kind switch
    {
        ResourceKind.Music => "music", ResourceKind.Manual or ResourceKind.Booklet => "document", ResourceKind.Disc => "disc", _ => "image"
    };

    /// <summary>
    /// The tab «Recursos» of the game details (look «Portada» of the canvas approved 2026-12-24): each resource as a
    /// picture, also the ones it lacks, and at the right the one chosen with what can be done to it.
    /// </summary>
    private Func<IEnumerable<IEnumerable<Control?>>> BuildDetailsResources(PrismUi ui, VBoxContainer page, LauncherProfile active, GameEntry game, Action returnTo,
        ResourceKind? select, Action relink)
    {
        void Reopen(ResourceKind? kind) => ShowMetadata(active, game, returnTo, "Resources", kind);
        var stored = _database.Resources.List(game.Id);
        var tiles = new List<(ResourceKind Kind, GameResource? Item, PrismCard Card)>();
        Action<int> choose = _ => { };
        var sides = ui.Row(28);
        page.AddChild(sides);
        var grid = PrismGrid(ui, "GameResourcesList", 4);
        grid.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        sides.AddChild(grid);
        foreach (var kind in ResourceOrder)
        {
            var items = stored.Where(item => item.Kind == kind).OrderBy(item => item.Slot).ToArray();
            // The kinds that are no longer chosen are shown only when they are stored.
            if (items.Length == 0 && !ResourceKinds.Contains(kind))
                continue;
            foreach (var item in items.Length > 0 ? items : new GameResource?[] { null })
            {
                string name = (kind == ResourceKind.Disc ? T("Disco", "Disc") : ResourceName(kind)) + (items.Length > 1 ? $" {Array.IndexOf(items, item) + 1}" : "");
                bool there = item is { Present: true };
                var card = new PrismCard("GameResource" + tiles.Count, ui.Ph(162)) { AccessibilityName = there ? name : name + T(", falta", ", missing"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                card.Pad(ui, 12, 12, 12, 10);
                var column = ui.Column(8);
                card.Content.AddChild(column);
                var picture = new PrismPicture(ui, UniversalIcons.Get(ResourceGlyph(kind), 40), 0, 104, 8, Colors.Transparent) { Fit = true };
                column.AddChild(IconPlace(ui, picture, ResourceGlyph(kind), there));
                if (there && ResourceGlyph(kind) is "image" or "disc")
                    LoadResource(picture, kind, item!.Slot, 300);
                column.AddChild(ui.Label(name, 17, there ? 700 : 400, there ? ui.Text : ui.Faint, 24, cut: true, align: HorizontalAlignment.Center));
                grid.AddChild(card);
                int own = tiles.Count;
                card.Pressed += () => choose(own);
                card.FocusEntered += () => choose(own);
                tiles.Add((kind, item, card));
            }
        }
        page.SetMeta("details_resources", tiles.Count);

        // ---- The one chosen ----
        var card2 = ui.Panel(ui.Card, 16, 2, ui.EdgeLow, 20, 20);
        card2.Name = "GameResourceCard";
        card2.CustomMinimumSize = ui.V(330, 0);
        card2.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        sides.AddChild(card2);
        var detail = ui.Column(12);
        card2.AddChild(detail);
        var previewPlace = ui.Column();
        detail.AddChild(previewPlace);
        var heading = ui.Label("", 23, 700, line: 32, cut: true, name: "GameResourceName");
        var origin = ui.Label("", 17, 400, ui.Soft, 24, wrap: true, name: "GameResourceOrigin");
        origin.MaxLinesVisible = 2;
        var texts = ui.Column(2);
        texts.AddChild(heading);
        texts.AddChild(origin);
        detail.AddChild(texts);
        var status = ui.Label("", 17, 500, ui.Error, 24, wrap: true, name: "GameResourcesStatus");
        status.Visible = false;
        detail.AddChild(status);
        detail.AddChild(ui.Gap(6));
        Button Act(string name, string text, string icon, Action run, PrismButton kind = PrismButton.Plain)
        {
            var button = WideButton(ui, name, text, icon, kind, 50);
            button.Pressed += run;
            detail.AddChild(button);
            return button;
        }
        int chosen = Math.Max(0, tiles.FindIndex(tile => tile.Kind == select));
        GameResource? Selected() => tiles.Count == 0 ? null : tiles[chosen].Item;
        Button edit = null!, split = null!, restore = null!, add = null!, read = null!;
        read = Act("GameResourceRead", T("Leer manual", "Read manual"), "document", () => ShowManual(active.Id, game, read));
        edit = Act("GameResourceEdit", T("Editar imagen", "Edit image"), "edit", () => WithImage(item => item.CanEdit, (item, image) => ShowImageEditor(game, item, image, edit, () => Reopen(item.Kind), status)));
        split = Act("GameResourceSplit", T("Dividir carátula", "Split cover"), "layers", () => WithImage(item => item is { Kind: ResourceKind.FullCover, CanEdit: true },
            (item, image) => ShowCoverSplit(game, image, split, () => Reopen(item.Kind), status,
                stored.Any(resource => resource.Kind is ResourceKind.FrontCover or ResourceKind.BackCover or ResourceKind.Spine))));
        restore = Act("GameResourceRestore", T("Restaurar original", "Restore original"), "back", () => WithImage(item => item.Edited, (item, image) =>
            RestoreOriginal(game, item, image, () => Reopen(item.Kind), Say)));
        var source = Act("GameResourceSource", T("Abrir fuente de Commons", "Open Commons source"), "globe", () =>
        {
            if (Selected()?.CommonsPage is { } link && Uri.TryCreate(link, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0
                && uri.IdnHost == "commons.wikimedia.org" && uri.AbsolutePath.StartsWith("/wiki/File:", StringComparison.Ordinal))
                OS.ShellOpen(uri.AbsoluteUri);
        });
        var remove = Act("GameResourceRemove", T("Quitar", "Remove"), "trash", () =>
        {
            if (Selected() is not { } item)
                return;
            ConfirmDataChange(T("¿Quitar recurso?", "Remove resource?"),
                T("El archivo se conservará si otro recurso usa el mismo contenido.", "The file is kept while another resource uses the same content."),
                T("Quitar", "Remove"), () =>
                {
                    try
                    {
                        _database.Resources.Remove(game.Id, item.Kind, item.Slot);
                        Reopen(item.Kind);
                    }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Resource removal failed ({error.GetType().Name}).");
                        Say(T("No se pudo quitar el recurso.", "Could not remove the resource."));
                    }
                });
        });
        add = Act("GameResourceAdd", T("Añadir otro", "Add another"), "plus", () => ShowResourceImport(active, game, add, () => Reopen(tiles[chosen].Kind), tiles[chosen].Kind), PrismButton.Main);
        if (tiles.Count > 0)
            tiles[chosen].Card.SetMeta("details_first", true);
        int pictured = -1;
        choose = Choose;
        Choose(chosen);
        return () =>
        [
            .. tiles.Select(tile => (Control?)tile.Card).Chunk(4).Select((row, index) => (IEnumerable<Control?>)row),
            .. new[] { read, edit, split, restore, source, remove, add }.Select(button => (IEnumerable<Control?>)new Control?[] { button })
        ];

        void Choose(int index)
        {
            chosen = index;
            for (int at = 0; at < tiles.Count; at++)
                ui.Paint(tiles[at].Card, at == index ? ui.Picked : ui.Card, at == index ? ui.Main : ui.EdgeLow, ui.Text, 14, 2, 0, 0);
            if (pictured == index)
                return;
            pictured = index;
            var (kind, item, _) = tiles[index];
            bool there = item is { Present: true };
            Empty(previewPlace);
            var preview = new PrismPicture(ui, null, 0, 184, 8, Colors.Transparent) { Fit = true, Name = "GameResourcePreview" };
            previewPlace.AddChild(IconPlace(ui, preview, ResourceGlyph(kind), there, 64));
            if (there && ResourceGlyph(kind) is "image" or "disc")
                LoadResource(preview, kind, item!.Slot, 520);
            heading.Text = ResourceName(kind);
            origin.Text = item is null ? T("Todavía no tiene", "Not there yet") : !there ? T("El archivo falta", "The file is missing")
                : $"{item.Name} · {FormatBytes(item.Bytes)}" + (item.Edited ? T(" · Editada", " · Edited") : "");
            origin.TooltipText = item?.Name ?? "";
            status.Visible = false;
            read.Visible = there && kind == ResourceKind.Manual;
            edit.Visible = item is { CanEdit: true };
            split.Visible = item is { Kind: ResourceKind.FullCover, CanEdit: true };
            restore.Visible = item is { Edited: true, CanEdit: true };
            source.Visible = item?.CommonsPage is not null;
            remove.Visible = item is not null;
            add.Text = item is null ? T("Añadir", "Add") : T("Añadir otro", "Add another");
            add.QueueRedraw();
            Side();
        }

        // Right from the last tile of a row goes to the actions, and left from them comes back to the one chosen.
        void Side()
        {
            relink();
            var actions = new[] { read, edit, split, restore, source, remove, add }.Where(button => button.Visible).Cast<Control>().ToList();
            Callable.From(() =>
            {
                if (!IsInstanceValid(add) || !add.IsInsideTree())
                    return;
                for (int at = 0; at < tiles.Count; at++)
                    if (at % 4 == 3 || at == tiles.Count - 1)
                        tiles[at].Card.FocusNeighborRight = tiles[at].Card.GetPathTo(actions[0]);
                LinkFocus(actions, vertical: true);
                foreach (var action in actions)
                {
                    action.FocusNeighborLeft = action.GetPathTo(tiles[chosen].Card);
                    action.FocusNeighborRight = action.GetPathTo(action);
                }
            }).CallDeferred();
        }

        void WithImage(Func<GameResource, bool> allowed, Action<GameResource, ResourceEditSource> run)
        {
            if (Selected() is not { } item || !allowed(item))
                return;
            try
            {
                if (_database.Resources.ReadImageForEdit(game.Id, item.Kind, item.Slot) is { } image)
                    run(item, image);
                else
                    Say(T("La imagen ya no está disponible.", "The image is no longer available."));
            }
            catch (Exception error) { ImageError(error); }
        }

        void ImageError(Exception error)
        {
            GD.PushWarning($"Resource image unavailable ({error.GetType().Name}).");
            Say(T("No se pudo abrir o actualizar la imagen.", "Could not open or update the image."));
        }

        void Say(string text) => (status.Text, status.Visible) = (text, true);

        async void LoadResource(PrismPicture picture, ResourceKind kind, int slot, int pixels)
        {
            var image = await Task.Run(() =>
            {
                try
                {
                    if (_database.Resources.ReadImageForEdit(game.Id, kind, slot) is { } found && slot > 0)
                        return DecodePresentationImage(found.Image);
                    return _database.Resources.ReadPresentationImage(game.Id, kind) is { } shown ? DecodePresentationImage(shown) : null;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
            });
            if (image is null)
                return;
            using (image)
            {
                if (!IsInstanceValid(picture))
                    return;
                int edge = Math.Max(image.GetWidth(), image.GetHeight());
                if (edge > pixels)
                    image.Resize(Math.Max(1, image.GetWidth() * pixels / edge), Math.Max(1, image.GetHeight() * pixels / edge), Image.Interpolation.Lanczos);
                ShowPicture(picture, ImageTexture.CreateFromImage(image));
            }
        }
    }

    /// <summary>A picture with an icon in its middle until there is one to show.</summary>
    private static Control IconPlace(PrismUi ui, PrismPicture picture, string icon, bool there, float size = 40)
    {
        var place = new Control { CustomMinimumSize = picture.CustomMinimumSize, MouseFilter = MouseFilterEnum.Ignore };
        picture.CustomMinimumSize = Vector2.Zero;
        picture.Show(null);
        place.AddChild(picture);
        picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var glyph = ui.Icon(icon, size, there ? ui.Soft : ui.EdgeStrong);
        glyph.Name = "Glyph";
        place.AddChild(glyph);
        glyph.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        return place;
    }

    private static void ShowPicture(PrismPicture picture, Texture2D texture)
    {
        picture.Show(texture);
        if (picture.GetParent()?.GetNodeOrNull<Control>("Glyph") is { } glyph)
            glyph.Visible = false;
    }

    /// <summary>
    /// A resource for the game (look «Portada» of the canvas): its type and where it comes from, a free picture of
    /// Wikimedia Commons, a file of the computer, a link or, for a Steam game, the pictures Steam keeps.
    /// </summary>
    private void ShowResourceImport(LauncherProfile active, GameEntry game, Control? opener, Action added, ResourceKind? first = null, bool file = false)
    {
        var (window, ui, column) = CreatePrismBox("ResourceImport", T("Añadir recurso", "Add resource"), opener, 1100, 0, heading: false);
        RetireActions(window);
        var dialog = window.Dialog;
        var close = BoxHeading(ui, column, T("Añadir recurso", "Add resource"), dialog);
        bool Free(ResourceKind of) => of is not (ResourceKind.Music or ResourceKind.Manual) && active.Settings.Resources.Allows(active.Settings.Interfaces, of);
        var kind = first is { } wanted && ResourceKinds.Contains(wanted) ? wanted : ResourceKind.FrontCover;
        file |= !Free(kind);
        Action refresh = () => { };
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "ResourceImportStatus");
        var (kindGroup, kindFlow) = ChipGroup(ui, T("Tipo", "Type"), "ResourceImportKind");
        column.AddChild(kindGroup);
        var kindChips = new List<Button>();
        foreach (var each in ResourceOrder.Where(ResourceKinds.Contains))
        {
            var chip = ui.Chip("ResourceImportKind" + each, ResourceName(each), each == kind);
            chip.Pressed += () =>
            {
                kind = each;
                foreach (var other in kindChips)
                    ui.MarkChip(other, other == chip);
                refresh();
            };
            kindFlow.AddChild(chip);
            kindChips.Add(chip);
        }
        var (fromGroup, fromFlow) = ChipGroup(ui, T("De dónde", "From where"), "ResourceImportFrom");
        column.AddChild(fromGroup);
        var fromChips = new List<Button>();
        Button From(string name, string text, Action run)
        {
            var chip = ui.Chip(name, text, false);
            chip.Pressed += run;
            fromFlow.AddChild(chip);
            fromChips.Add(chip);
            return chip;
        }
        var internet = From("ResourceFromCommons", T("Buscar en internet", "Search the internet"), () => SetFile(false));
        var local = From("ResourceFromFile", T("Archivo de tu equipo", "File of your computer"), () => SetFile(true));
        From("ResourceFromLink", T("Enlace", "Link"), () => Instead(() => ShowLinkDownload(active, game, added)));
        if (game.SteamAppId is { } appId)
        {
            Button steam = null!, region = null!;
            steam = From("ResourceFromSteam", T("Arte local de Steam", "Local Steam artwork"), () =>
                ShowSteamArtwork(active, game, appId, _database.Resources.List(game.Id), steam, () => Finish(added), status));
            region = From("ResourceRegion", T("Región del arte de este juego", "Artwork region for this game"), () => ShowArtworkRegion(game, region));
        }

        // ---- A picture of Commons ----
        var commonsBox = ui.Column(14, "CommonsArtwork");
        column.AddChild(commonsBox);
        var queryRow = ui.Row(12);
        var query = ui.Input("CommonsQuery", game.Title);
        query.MaxLength = 160;
        queryRow.AddChild(query);
        var search = ui.Button("CommonsFind", T("Buscar", "Search"), "search", height: 56);
        queryRow.AddChild(search);
        commonsBox.AddChild(ui.Field(T("Qué buscar", "What to search for"), queryRow));
        var commonsNote = ui.Label("", 18, 400, ui.Soft, 26, wrap: true, name: "CommonsNote");
        commonsBox.AddChild(commonsNote);
        var results = ui.Column(8, "CommonsResults");
        var resultScroll = ui.Scroll("CommonsScroll");
        var resultRoom = FitScroll(ui, resultScroll, results, 260);
        commonsBox.AddChild(resultRoom);
        var lines = new List<PrismLine>();
        IReadOnlyList<CommonsArtworkCandidate> candidates = [];
        int picked = -1;

        // ---- A file ----
        var fileBox = ui.Column(14, "ResourceFile");
        column.AddChild(fileBox);
        var fileRow = ui.Row(12);
        var location = ui.Input("ResourceImportFile", placeholder: T("Ruta del archivo", "File path"));
        fileRow.AddChild(location);
        var browse = ui.Button("ResourceImportBrowse", T("Explorar…", "Browse…"), "folder", height: 56);
        browse.Pressed += () => SelectPath(location, GameSource.Rom, false);
        fileRow.AddChild(browse);
        fileBox.AddChild(ui.Field(T("Archivo", "File"), fileRow));
        fileBox.AddChild(ui.Label(T("Se copia en los datos de PRISM; el original no se toca. Reemplaza al anterior del mismo tipo, salvo capturas y discos.",
            "It is copied into PRISM's data; the original is not touched. It replaces the previous one of its type, except screenshots and discs."), 18, 400, ui.Soft, 26, wrap: true));

        var foot = ui.Row(14);
        column.AddChild(foot);
        foot.AddChild(status);
        var open = ui.Button("CommonsOpen", T("Ver imagen y licencia", "View image and license"), "globe");
        open.Pressed += () =>
        {
            if (picked >= 0 && picked < candidates.Count)
                OS.ShellOpen(candidates[picked].Page.AbsoluteUri);
        };
        foot.AddChild(open);
        var save = ui.Button("ResourceImportSave", T("Añadir", "Add"), "plus", PrismButton.Main);
        foot.AddChild(save);
        var lifetime = new CancellationTokenSource();
        CancellationToken token = lifetime.Token;
        dialog.PopupHide += () => { lifetime.Cancel(); lifetime.Dispose(); };
        bool busy = false;
        search.Pressed += Search;
        query.TextSubmitted += _ => Search();
        location.TextChanged += _ => Refresh();
        save.Pressed += Save;
        refresh = Refresh;
        Refresh();
        OpenFullScreenWindow(dialog, file ? browse : kindChips.First(chip => chip.Name == "ResourceImportKind" + kind));

        void SetFile(bool on)
        {
            file = on;
            status.Text = "";
            refresh();
        }

        // The window that takes this one's place opens once it has closed.
        void Instead(Action next)
        {
            dialog.PopupHide += () => Callable.From(next).CallDeferred();
            dialog.Hide();
        }

        void Finish(Action next)
        {
            if (IsInstanceValid(dialog))
                dialog.Hide();
            next();
        }

        void Refresh()
        {
            ui.MarkChip(internet, !file);
            ui.MarkChip(local, file);
            commonsBox.Visible = !file;
            fileBox.Visible = file;
            bool free = Free(kind);
            if (!busy && candidates.Count == 0 && (commonsNote.Text.Length == 0 || !free || !commonsNote.HasMeta("said")))
                commonsNote.Text = free ? T("Busca imágenes libres en Wikimedia Commons.", "It searches for free pictures on Wikimedia Commons.")
                    : T($"En internet no se puede buscar: {ResourceName(kind)}. Elige otro origen.", $"This cannot be searched for on the internet: {ResourceName(kind)}. Choose another source.");
            commonsNote.Visible = commonsNote.Text.Length > 0;
            search.Disabled = busy || !free;
            resultRoom.Visible = lines.Count > 0;
            open.Visible = !file && picked >= 0;
            save.Disabled = busy || (file ? location.Text.Trim().Length == 0 : picked < 0 || !free);
            SetFocusRows(null, [[close], kindChips, fromChips, .. file ? new IEnumerable<Control?>[] { [location, browse] } : [[query, search], .. lines.Select(line => new Control?[] { line })], [open, save]]);
        }

        async void Save()
        {
            if (!file)
            {
                try
                {
                    bool queued = _database.Downloads.EnqueueCommons(active.Id, game.Id, kind, candidates[picked], ready: false);
                    status.Text = "";
                    Say(queued ? T("Imagen añadida a Descargas.", "Picture added to Downloads.") : T("La imagen ya estaba en la cola.", "The picture was already queued."));
                    Refresh();
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Commons queue insertion unavailable ({error.GetType().Name}).");
                    status.Text = T("No se pudo añadir la imagen a la cola.", "Could not queue the image.");
                }
                return;
            }
            busy = true;
            save.Disabled = browse.Disabled = true;
            string path = location.Text.Trim();
            var chosen = kind;
            status.Text = T("Guardando…", "Saving…");
            try
            {
                await Task.Run(() => _database.Resources.Import(game.Id, chosen, path));
                Finish(added);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Resource import failed ({error.GetType().Name}).");
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                status.Text = T("No se pudo copiar el recurso. Revisa el tipo de archivo, su ruta y el espacio disponible.",
                    "Could not copy the resource. Check its file type, path and available space.");
                busy = browse.Disabled = false;
                Refresh();
            }
        }

        async void Search()
        {
            if (busy || string.IsNullOrWhiteSpace(query.Text) || !Free(kind))
                return;
            busy = true;
            candidates = [];
            picked = -1;
            Empty(results);
            lines.Clear();
            Say(T("Buscando imágenes CC0…", "Looking for CC0 images…"));
            Refresh();
            try
            {
                candidates = await CommonsProvider.FindAsync(query.Text, token);
                if (token.IsCancellationRequested || !IsInstanceValid(dialog))
                    return;
                foreach (var image in candidates)
                {
                    int own = lines.Count;
                    var line = new PrismLine(ui, "CommonsResult" + own, null, image.Name, $"{CommonsArtwork.License} · {FormatBytes(image.Bytes)}", 70, 19);
                    line.Pressed += () => Pick(own);
                    results.AddChild(line);
                    lines.Add(line);
                }
                Say(candidates.Count == 0 ? T("No se encontraron imágenes CC0 compatibles.", "No compatible CC0 images were found.") : "");
                if (lines.Count > 0)
                    Pick(0);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error)
            {
                if (!token.IsCancellationRequested && IsInstanceValid(commonsNote))
                {
                    GD.PushWarning($"Commons lookup unavailable ({error.GetType().Name}).");
                    Say(error is MetadataThrottledException ? T("Commons ha limitado las consultas. Intenta más tarde.", "Commons has limited requests. Try again later.")
                        : T("No se pudo buscar. Revisa la conexión e inténtalo de nuevo.", "Could not search. Check your connection and try again."));
                }
            }
            finally
            {
                if (!token.IsCancellationRequested && IsInstanceValid(dialog))
                {
                    busy = false;
                    Refresh();
                    (lines.Count > 0 ? (Control)lines[0] : search).GrabFocus();
                }
            }
        }

        void Say(string text)
        {
            commonsNote.Text = text;
            commonsNote.SetMeta("said", true);
        }

        void Pick(int index)
        {
            picked = index;
            for (int at = 0; at < lines.Count; at++)
                lines[at].Mark(at == index);
            Refresh();
        }
    }
}
