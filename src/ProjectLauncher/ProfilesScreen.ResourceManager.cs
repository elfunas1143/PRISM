using Godot;
using ProjectLauncher.Core;
using System.IO;

/// <summary>
/// The resource manager (R7): a large universal window (PS5 style, R2) with one tab per resource the game's physical
/// format has, the current image with its real proportions, a grid of results from the providers in priority order, an
/// enlarged preview that compares the current image with the new one, a confirmation before replacing, local files,
/// the physical format and shelf of the game, its soundtrack artwork and the provider settings.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>A place the manager can fill: a game resource (a disc by its number) or an artwork of a soundtrack album.</summary>
    private sealed record ManagerTarget(string Name, ArtworkRequest Request, float Aspect, bool Round, ArtworkQuery Query,
        Func<Texture2D?> Current, Func<bool> HasCurrent, Action<string, Stream, string?> Store, Action? Remove, string? Note = null);

    /// <summary>The regression replaces the network with these (it never reaches a real provider).</summary>
    private Func<ArtworkQuery, ArtworkRequest, ArtworkSearchResult>? _artworkSearchOverride;
    private Func<ArtworkCandidate, bool, (byte[] Bytes, string Extension)>? _artworkFetchOverride;

    private static readonly string[] DisplayConsoles =
    [
        "PlayStation", "PlayStation 2", "PlayStation 3", "PlayStation 4", "PlayStation 5", "PSP", "PlayStation Vita",
        "Nintendo 64", "GameCube", "Wii", "Wii U", "Nintendo Switch", "Nintendo DS", "Nintendo 3DS",
        "Xbox", "Xbox 360", "Xbox One", "Xbox Series X|S"
    ];

    private void ShowResourceManager(InterfaceContext context, LauncherProfile profile, GameEntry game, Control? opener,
        ResourceKind? select = null)
    {
        var window = CreateUniversalWindow("ResourceManager", T($"Recursos · {game.Title}", $"Resources · {game.Title}"), opener);
        var dialog = window.Dialog;
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        bool changed = false;
        dialog.PopupHide += () =>
        {
            // The change shows at once in the interface underneath (Grid, Shelf or XMB), on the same game.
            if (changed)
                Callable.From(() => context.ReturnToSelection()()).CallDeferred();
        };

        var tabsRow = new HFlowContainer { Name = "ResourceTabs" };
        tabsRow.AddThemeConstantOverride("h_separation", 6);
        tabsRow.AddThemeConstantOverride("v_separation", 6);
        window.Body.AddChild(tabsRow);
        var page = new VBoxContainer { Name = "ResourcePage", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 10);
        window.Body.AddChild(page);
        var group = new ButtonGroup();
        var tabButtons = new List<Button>();
        int current = -1;
        var tabActions = new List<Action>();
        IReadOnlyList<ResourceTab> tabs = [];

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
            var assignment = _database.PhysicalFormats.Assign(game);
            tabs = ResourceCatalog.Tabs(assignment);
            for (int index = 0; index < tabs.Count; index++)
            {
                var tab = tabs[index];
                AddTab($"ResourceTab{index}", tab.Name(_language), () => ShowResourceTab(GameTarget(profile, game, tab)));
            }
            var albums = _database.Music.GameAlbums(game.Id);
            if (albums.Count > 0)
                AddTab("ResourceTabSoundtrack", T("Banda sonora", "Soundtrack"), () => ShowSoundtrackTab(albums));
            AddTab("ResourceTabFormat", T("Formato y estante", "Format and shelf"), ShowFormatTab);
            Select(Math.Clamp(keep, 0, tabButtons.Count - 1));
        }

        void AddTab(string name, string text, Action open)
        {
            var button = new Button { Name = name, Text = text, ToggleMode = true, ButtonGroup = group };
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
            current = index;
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

        // LB / RB (and Page Up / Page Down) change tab, as in the PS5 pickers.
        dialog.WindowInput += input =>
        {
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

        ManagerTarget GameTarget(LauncherProfile owner, GameEntry entry, ResourceTab tab)
        {
            bool HasOwn() => _database.Resources.List(entry.Id).Any(item => item.Kind == tab.Kind && item.Slot == tab.Slot);
            string? note = tab.Kind == ResourceKind.Disc && tab.Slot > 0 && !HasOwn()
                ? T("Sin etiqueta propia: usa la del disco 1.", "No label of its own: it uses disc 1's.") : null;
            return new ManagerTarget(tab.Name(_language), ArtworkRequest.For(tab.Kind), tab.Aspect, tab.Round,
                new ArtworkQuery(entry.Title, entry.Platform, entry.SteamAppId),
                () => tab.Kind == ResourceKind.Music ? null : LoadPresentationArt(entry.Id, tab.Kind, tab.Slot),
                HasOwn,
                (name, input, source) =>
                {
                    if (tab.Kind == ResourceKind.Screenshot)
                    {
                        // Screenshots add up; the others replace.
                        string file = Path.Combine(_dataDirectory, "cache", "artwork", Guid.NewGuid().ToString("N") + Path.GetExtension(name));
                        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                        using (var output = File.Create(file))
                            input.CopyTo(output);
                        try { _database.Resources.Import(entry.Id, tab.Kind, file); }
                        finally { File.Delete(file); }
                    }
                    else
                        _database.Resources.ImportAt(entry.Id, tab.Kind, tab.Slot, name, input, source);
                },
                () => _database.Resources.Remove(entry.Id, tab.Kind, tab.Slot), note);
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
            string? Stored() => (_database.Music.Album(album.Id) ?? album) is var now ? art == MusicArt.Cover ? now.Cover : now.Back : null;
            return new ManagerTarget(album.Title, ArtworkRequest.ForAlbum(art), 1, false, new ArtworkQuery(album.Title, Artist: album.Artist),
                () => Stored() is { } media && _database.GridMedia.PathOf(media) is { } path ? LoadLocalTexture(path) : null,
                () => Stored() is not null,
                (name, input, _) =>
                {
                    string file = Path.Combine(_dataDirectory, "cache", "artwork", Guid.NewGuid().ToString("N") + Path.GetExtension(name));
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    using (var output = File.Create(file))
                        input.CopyTo(output);
                    try { _database.Music.SetArt(album.Id, art, file); }
                    finally { File.Delete(file); }
                },
                () => _database.Music.SetArt(album.Id, art, null));
        }

        void ShowResourceTab(ManagerTarget target, Container? into = null)
        {
            into ??= page;
            var columns = new HBoxContainer { Name = "ResourceColumns", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            columns.AddThemeConstantOverride("separation", 18);
            into.AddChild(columns);

            // Left: what the game has now.
            var left = new VBoxContainer { Name = "ResourceCurrentColumn", CustomMinimumSize = new Vector2(ScaledWidth(300), 0) };
            columns.AddChild(left);
            left.AddChild(new Label { Text = T("Actual", "Current"), ThemeTypeVariation = "UniversalHeader" });
            var currentFrame = ArtFrame("ResourceCurrent", target.Aspect, ScaledWidth(target.Round || target.Aspect <= 1.2f ? 230 : 280));
            left.AddChild(currentFrame.Box);
            var currentInfo = new Label { Name = "ResourceCurrentInfo", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            left.AddChild(currentInfo);
            var path = new LineEdit { Name = "ResourceLocalPath", PlaceholderText = T("Archivo local", "Local file"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            left.AddChild(path);
            var localRow = new HBoxContainer();
            left.AddChild(localRow);
            var browse = new Button { Name = "ResourceBrowse", Text = T("Explorar…", "Browse…") };
            bool music = target.Request.Kind == ResourceKind.Music;
            bool manual = target.Request.Kind == ResourceKind.Manual;
            browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false,
                music ? "*.flac,*.wav,*.mp3,*.ogg,*.m4a,*.aac" : manual ? "*.pdf,*.cbz,*.png,*.jpg,*.jpeg,*.webp" : "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif",
                music ? T("Audio", "Audio") : T("Imágenes", "Images"));
            localRow.AddChild(browse);
            var useLocal = new Button { Name = "ResourceUseLocal", Text = T("Usar este archivo", "Use this file") };
            localRow.AddChild(useLocal);
            var remove = new Button { Name = "ResourceRemove", Text = T("Quitar", "Remove") };
            left.AddChild(remove);
            var tools = new Button { Name = "ResourceTools", Text = T("Editar, dividir y más…", "Edit, split and more…"), Visible = target.Request.Kind is not null };
            left.AddChild(tools);

            // Right: search, results and the preview that compares.
            var right = new VBoxContainer { Name = "ResourceSearchColumn", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            columns.AddChild(right);
            var searchRow = new HBoxContainer();
            right.AddChild(searchRow);
            var provider = new OptionButton { Name = "ResourceProvider", AccessibilityName = T("Proveedor", "Provider") };
            var usable = _database.Providers.Enabled().Where(item => item.Supports(target.Request)).ToArray();
            provider.AddItem(T("Todos, por prioridad", "All, by priority"));
            foreach (var item in usable)
                provider.AddItem(item.Name);
            searchRow.AddChild(provider);
            var query = new LineEdit { Name = "ResourceQuery", Text = target.Query.Title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AccessibilityName = T("Buscar", "Search") };
            searchRow.AddChild(query);
            searchRow.AddChild(TextEntry.KeyboardButton(query, () => _language == LauncherLanguage.Spanish));
            var search = new Button { Name = "ResourceSearch", Text = T("Buscar", "Search"), Disabled = usable.Length == 0 };
            searchRow.AddChild(search);
            var providersButton = new Button { Name = "ResourceProvidersButton", Text = T("Proveedores…", "Providers…") };
            searchRow.AddChild(providersButton);
            var status = new Label { Name = "ResourceStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = usable.Length == 0 && !music
                    ? T("Ningún proveedor activo ofrece este recurso. Puedes usar un archivo local.", "No active provider offers this resource. You can use a local file.")
                    : music ? T("La música se añade desde un archivo local.", "Music is added from a local file.") : "" };
            right.AddChild(status);
            var resultsScroll = new ScrollContainer { Name = "ResourceResultsScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, ScaledWidth(300)), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
            right.AddChild(resultsScroll);
            int cell = target.Round || target.Aspect <= 1.2f ? ScaledWidth(170) : ScaledWidth(230);
            var results = new GridContainer { Name = "ResourceResults", Columns = Math.Max(2, ScaledWidth(700) / (cell + 18)),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            results.AddThemeConstantOverride("h_separation", 10);
            results.AddThemeConstantOverride("v_separation", 10);
            resultsScroll.AddChild(results);
            // As many columns as fit the space left by the current image.
            resultsScroll.Resized += () =>
            {
                int fit = Math.Max(1, (int)((resultsScroll.Size.X - 16) / (cell + 18)));
                if (fit != results.Columns)
                    results.Columns = fit;
            };

            var preview = new VBoxContainer { Name = "ResourcePreview", Visible = false, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            right.AddChild(preview);
            var compare = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            compare.AddThemeConstantOverride("separation", 24);
            preview.AddChild(compare);
            var before = new VBoxContainer();
            before.AddChild(new Label { Text = T("Actual", "Current"), HorizontalAlignment = HorizontalAlignment.Center });
            var beforeFrame = ArtFrame("ResourceCompareCurrent", target.Aspect, ScaledWidth(300));
            before.AddChild(beforeFrame.Box);
            compare.AddChild(before);
            var after = new VBoxContainer();
            after.AddChild(new Label { Text = T("Nuevo", "New"), HorizontalAlignment = HorizontalAlignment.Center });
            var afterFrame = ArtFrame("ResourceCompareNew", target.Aspect, ScaledWidth(300));
            after.AddChild(afterFrame.Box);
            compare.AddChild(after);
            var details = new Label { Name = "ResourcePreviewInfo", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            preview.AddChild(details);
            var previewActions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
            preview.AddChild(previewActions);
            var sourcePage = new Button { Name = "ResourceSourcePage", Text = T("Ver origen", "View source") };
            var back = new Button { Name = "ResourcePreviewBack", Text = T("Volver a los resultados", "Back to results") };
            var use = new Button { Name = "ResourceUse", Text = T("Usar", "Use") };
            previewActions.AddChild(sourcePage);
            previewActions.AddChild(back);
            previewActions.AddChild(use);

            ArtworkCandidate? chosen = null;
            (byte[] Bytes, string Extension, string Name)? pending = null;
            Button? lastResult = null;
            int searchGeneration = 0;

            void RefreshCurrent()
            {
                var texture = target.Current();
                currentFrame.Picture.Texture = texture;
                beforeFrame.Picture.Texture = texture;
                bool has = target.HasCurrent();
                remove.Disabled = !has || target.Remove is null;
                currentInfo.Text = has ? (target.Note ?? (texture is null && music ? T("Tiene música.", "Has music.") : ""))
                    : target.Note ?? T("Sin recurso.", "No resource.");
            }
            RefreshCurrent();

            void ShowPreview(Texture2D? texture, string info, Uri? source)
            {
                afterFrame.Picture.Texture = texture;
                beforeFrame.Picture.Texture = target.Current();
                details.Text = info;
                sourcePage.Visible = source is not null;
                sourcePage.SetMeta("uri", source?.AbsoluteUri ?? "");
                resultsScroll.Visible = false;
                preview.Visible = true;
                use.Disabled = pending is null;
                use.GrabFocus();
            }

            void HidePreview()
            {
                preview.Visible = false;
                resultsScroll.Visible = true;
                pending = null;
                chosen = null;
                if (lastResult is not null && IsInstanceValid(lastResult))
                    lastResult.GrabFocus();
                else
                    search.GrabFocus();
            }
            back.Pressed += HidePreview;
            sourcePage.Pressed += () =>
            {
                if (ArtworkProviders.Https(sourcePage.GetMeta("uri").AsString()) is { } uri)
                    OS.ShellOpen(uri.AbsoluteUri);
            };

            async void RunSearch()
            {
                int generation = ++searchGeneration;
                foreach (var child in results.GetChildren())
                    child.QueueFree();
                var providers = provider.Selected <= 0 ? usable : [usable[provider.Selected - 1]];
                var terms = target.Query with { Title = query.Text.Trim().Length > 0 ? query.Text.Trim() : target.Query.Title };
                status.Text = T("Buscando…", "Searching…");
                search.Disabled = true;
                ArtworkSearchResult found;
                try
                {
                    found = _artworkSearchOverride is { } fake ? fake(terms, target.Request)
                        : await ArtworkProviders.SearchAsync(DownloadClient, providers, terms, target.Request, _database.Credentials.Get);
                }
                catch (Exception error) when (error is HttpRequestException or TaskCanceledException or IOException)
                {
                    found = new ArtworkSearchResult([], []);
                }
                if (!IsInstanceValid(results) || generation != searchGeneration)
                    return;
                search.Disabled = false;
                status.Text = Summary(found);
                int index = 0;
                Button? first = null;
                foreach (var candidate in found.Candidates)
                {
                    var frame = ArtFrame($"ResourceResultArt{index}", target.Aspect, cell);
                    var button = new Button { Name = $"ResourceResult{index++}", CustomMinimumSize = frame.Box.CustomMinimumSize + new Vector2(8, 8),
                        TooltipText = candidate.Title, AccessibilityName = candidate.Title };
                    frame.Box.MouseFilter = Control.MouseFilterEnum.Ignore;
                    frame.Picture.MouseFilter = Control.MouseFilterEnum.Ignore;
                    frame.Box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.KeepSize, 4);
                    button.AddChild(frame.Box);
                    results.AddChild(button);
                    first ??= button;
                    var item = candidate;
                    button.Pressed += async () =>
                    {
                        lastResult = button;
                        chosen = item;
                        pending = null;
                        ShowPreview(frame.Picture.Texture, T("Descargando la imagen completa…", "Downloading the full image…"), item.Page);
                        try
                        {
                            var (bytes, extension) = _artworkFetchOverride is { } fetch ? fetch(item, false)
                                : await ArtworkProviders.DownloadAsync(DownloadClient, item);
                            if (!IsInstanceValid(preview) || chosen != item)
                                return;
                            using var image = DecodePresentationImage(new PresentationImage(extension, bytes));
                            pending = (bytes, extension, $"{item.Provider}-{Guid.NewGuid():N}"[..24] + extension);
                            afterFrame.Picture.Texture = image is null ? frame.Picture.Texture : ImageTexture.CreateFromImage(image);
                            details.Text = CandidateInfo(item, image);
                            use.Disabled = false;
                        }
                        catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException
                            or TaskCanceledException or UnauthorizedAccessException or MetadataThrottledException)
                        {
                            if (IsInstanceValid(details))
                                details.Text = T("No se pudo descargar la imagen. Prueba con otra o más tarde.", "Could not download the image. Try another or later.");
                        }
                    };
                    LoadThumbnail(candidate, frame.Picture, generation);
                }
                if (first is not null)
                    first.GrabFocus();
            }

            async void LoadThumbnail(ArtworkCandidate candidate, TextureRect picture, int generation)
            {
                try
                {
                    var (bytes, extension) = _artworkFetchOverride is { } fetch ? fetch(candidate, true)
                        : await ArtworkProviders.DownloadAsync(DownloadClient, candidate, thumbnail: true);
                    if (!IsInstanceValid(picture) || generation != searchGeneration)
                        return;
                    using var image = DecodePresentationImage(new PresentationImage(extension, bytes));
                    if (image is not null)
                    {
                        int longest = Math.Max(image.GetWidth(), image.GetHeight());
                        if (longest > 512)
                            image.Resize(Math.Max(1, image.GetWidth() * 512 / longest), Math.Max(1, image.GetHeight() * 512 / longest), Image.Interpolation.Bilinear);
                        picture.Texture = ImageTexture.CreateFromImage(image);
                    }
                }
                catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException
                    or TaskCanceledException or UnauthorizedAccessException or MetadataThrottledException) { }
            }

            search.Pressed += RunSearch;
            query.TextSubmitted += _ => RunSearch();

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
                    Apply(() => { using var input = File.OpenRead(file); target.Store(Path.GetFileName(file), input, null); });
                    return;
                }
                byte[] bytes = File.ReadAllBytes(file);
                string extension = Path.GetExtension(file).ToLowerInvariant() is ".jpeg" ? ".jpg" : Path.GetExtension(file).ToLowerInvariant();
                using var image = DecodePresentationImage(new PresentationImage(extension, bytes));
                pending = (bytes, extension, Path.GetFileName(file));
                chosen = null;
                lastResult = useLocal;
                ShowPreview(image is null ? null : ImageTexture.CreateFromImage(image),
                    T($"Archivo local: {Path.GetFileName(file)} · {FormatBytes(bytes.Length)}", $"Local file: {Path.GetFileName(file)} · {FormatBytes(bytes.Length)}"), null);
            };

            use.Pressed += () =>
            {
                if (pending is not { } ready)
                    return;
                string? commons = chosen is { Provider: "commons", Page: { } page } ? page.AbsoluteUri : null;
                Apply(() => { using var input = new MemoryStream(ready.Bytes); target.Store(ready.Name, input, commons); });
            };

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
                    if (preview.Visible)
                        HidePreview();
                }
                // Replacing asks first; filling an empty place does not.
                if (target.HasCurrent())
                    ShowConfirm("ResourceReplaceConfirm", T("¿Reemplazar el recurso?", "Replace the resource?"),
                        T($"«{target.Name}» ya tiene un recurso. El nuevo lo sustituirá.", $"\"{target.Name}\" already has a resource. The new one will take its place."),
                        T("Reemplazar", "Replace"), Run, use.Visible && preview.Visible ? use : useLocal);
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
                        if (IsInstanceValid(currentInfo))
                            RefreshCurrent();
                    }, remove);
            };

            tools.Pressed += () =>
            {
                dialog.Hide();
                // The full resources page keeps the image editor, the cover split, Steam and the HTTPS link (phase 4).
                ShowResources(profile, game, context.ReturnToSelection(), target.Request.Kind);
            };

            providersButton.Pressed += () => ShowProviderSettings(providersButton, () =>
            {
                if (IsInstanceValid(page))
                    Select(current);
            });

            (usable.Length > 0 ? search : (Control)browse).GrabFocus();
            if (usable.Length > 0 && _artworkSearchOverride is null && !music)
                status.Text = T("Pulsa Buscar para consultar los proveedores en orden de prioridad.", "Press Search to query the providers in priority order.");
        }

        void ShowFormatTab()
        {
            var assignment = _database.PhysicalFormats.Assign(game);
            var info = _database.Metadata.GetDetails(game.Id);
            var grid = new GridContainer { Name = "ResourceFormatGrid", Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 16);
            grid.AddThemeConstantOverride("v_separation", 10);
            page.AddChild(grid);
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
                PlaceholderText = T("Estándar, SteelBook, Long box, Big box, coleccionista…", "Standard, SteelBook, long box, big box, collector's…"),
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
            string? shown = _database.Shelves.DisplayPlatform(game.Id);
            if (shown is not null && shelves.All(item => item is null || PhysicalFormats.Fold(item) != PhysicalFormats.Fold(shown)))
                shelves.Add(shown);
            var shelf = new OptionButton { Name = "ResourceShelf", AccessibilityName = T("Estante", "Shelf") };
            foreach (var item in shelves)
                shelf.AddItem(item is null ? T($"El suyo ({game.Platform})", $"Its own ({game.Platform})") : item);
            shelf.Select(Math.Max(0, shelves.FindIndex(item => item is not null && shown is not null && PhysicalFormats.Fold(item) == PhysicalFormats.Fold(shown))));
            grid.AddChild(shelf);

            page.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T($"Se ejecuta siempre como juego de {game.Platform}; el estante solo cambia dónde se muestra y su caja.",
                    $"It always runs as a {game.Platform} game; the shelf only changes where it shows and its case.")
            });
            var status = new Label { Name = "ResourceFormatStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            var apply = new Button { Name = "ResourceFormatApply", Text = T("Guardar formato y estante", "Save format and shelf") };
            page.AddChild(apply);
            page.AddChild(status);
            apply.Pressed += () =>
            {
                string? key = format.Selected <= 0 ? null : PhysicalFormats.All[format.Selected - 1].Key;
                _database.PhysicalFormats.Choose(game.Id, key, assignment.Format.DimensionSource == DimensionSource.Custom
                    ? new PhysicalDimensions(assignment.Format.Width, assignment.Format.Height, assignment.Format.Depth) : null);
                _database.Metadata.SaveDetails(game.Id, _database.Metadata.GetDetails(game.Id) with
                {
                    Region = regions[Math.Max(0, region.Selected)].Value,
                    DistributionFormat = edition.Text.Trim(),
                    DiscCount = ((int)discs.Value).ToString(System.Globalization.CultureInfo.InvariantCulture)
                });
                _database.Shelves.SetDisplayPlatform(game.Id, shelves[Math.Max(0, shelf.Selected)]);
                changed = true;
                GD.Print("Resource manager: format and shelf saved.");
                // The tabs follow the format and its number of discs.
                BuildTabs(current);
                if (page.FindChild("ResourceFormatStatus", true, false) is Label saved)
                    saved.Text = T("Guardado.", "Saved.");
            };

            // Own 3D model of the format: a GLB that meets the contract of docs/PHASE_5.md, or the built-in model.
            page.AddChild(new HSeparator());
            string modelFile = Path.Combine(_dataDirectory, "models", assignment.Format.Key + ".glb");
            var modelInfo = new Label { Name = "ResourceModelInfo", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            page.AddChild(modelInfo);
            void ModelText() => modelInfo.Text = File.Exists(modelFile)
                ? T($"Modelo 3D propio para «{assignment.Format.Name(_language)}»: {Path.GetFileName(modelFile)}. Si no cumple el contrato, se usa el modelo integrado.",
                    $"Own 3D model for \"{assignment.Format.Name(_language)}\": {Path.GetFileName(modelFile)}. If it does not meet the contract, the built-in model is used.")
                : T($"«{assignment.Format.Name(_language)}» usa el modelo integrado. Puedes poner un GLB propio; lo comparten todos los juegos con este formato.",
                    $"\"{assignment.Format.Name(_language)}\" uses the built-in model. You can set your own GLB; every game with this format shares it.");
            ModelText();
            var modelRow = new HBoxContainer();
            page.AddChild(modelRow);
            var modelPath = new LineEdit { Name = "ResourceModelPath", PlaceholderText = "GLB", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            modelRow.AddChild(modelPath);
            var modelBrowse = new Button { Name = "ResourceModelBrowse", Text = T("Explorar…", "Browse…") };
            modelBrowse.Pressed += () => SelectPath(modelPath, GameSource.Rom, folder: false, "*.glb", T("Modelos GLB", "GLB models"));
            modelRow.AddChild(modelBrowse);
            var modelImport = new Button { Name = "ResourceModelImport", Text = T("Usar modelo", "Use model") };
            modelRow.AddChild(modelImport);
            var modelRemove = new Button { Name = "ResourceModelRemove", Text = T("Quitar modelo propio", "Remove own model"), Disabled = !File.Exists(modelFile) };
            page.AddChild(modelRemove);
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

        BuildTabs(ResourceCatalog.Default(ResourceCatalog.Tabs(_database.PhysicalFormats.Assign(game)), select));
        OpenPreferencesDialog(dialog, new Vector2I(ScaledWidth(1400), 900), tabButtons[Math.Max(0, current)]);
    }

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

    private string Summary(ArtworkSearchResult found)
    {
        var parts = found.Outcomes.Select(outcome =>
        {
            string name = ArtworkProviders.Find(outcome.Provider)?.Name ?? outcome.Provider;
            return outcome.Kind switch
            {
                ProviderOutcomeKind.Found => $"{name}: {outcome.Count}",
                ProviderOutcomeKind.Empty => T($"{name}: sin resultados", $"{name}: no results"),
                ProviderOutcomeKind.NeedsCredential => T($"{name}: necesita tu clave (Proveedores…)", $"{name}: needs your key (Providers…)"),
                ProviderOutcomeKind.Rejected => T($"{name}: rechazó la clave", $"{name}: refused the key"),
                ProviderOutcomeKind.Throttled => T($"{name}: espera un momento", $"{name}: wait a moment"),
                _ => T($"{name}: sin conexión o no disponible", $"{name}: offline or unavailable")
            };
        });
        string text = string.Join(" · ", parts);
        return found.Candidates.Count == 0 ? T("No se encontraron imágenes. ", "No images found. ") + text : text;
    }

    private string CandidateInfo(ArtworkCandidate candidate, Image? image)
    {
        string size = image is not null ? $"{image.GetWidth()} × {image.GetHeight()}"
            : candidate.Width > 0 ? $"{candidate.Width} × {candidate.Height}" : "";
        string provider = ArtworkProviders.Find(candidate.Provider)?.Name ?? candidate.Provider;
        return string.Join(" · ", new[] { candidate.Title, provider, size, candidate.License }.Where(part => part.Length > 0));
    }

    /// <summary>
    /// The providers (R7-04.3, 04.4): order, switch, and the optional key of those that need one, encrypted for the
    /// Windows user. The launcher never asks for a key: the fields are there for whoever wants to use those services.
    /// </summary>
    private void ShowProviderSettings(Control opener, Action saved)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ResourceProviders", T("Proveedores de recursos", "Resource providers"), opener);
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
        OpenPreferencesDialog(dialog, new Vector2I(ScaledWidth(760), 760), checks.Values.First());
    }
}
