using System.Collections.Concurrent;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The record search in the album's «Vinyl art» tab and in Settings (docs/VINYL_SEARCH.md): photos from Discogs,
/// MusicBrainz and the Cover Art Archive, the shops and the web, each record cut out of its photo, rated and shown as
/// soon as it is ready. The user compares the original and the cut-out record and confirms before anything is applied;
/// the automatic completion applies only a high-confidence record from the catalogues and never replaces a choice of
/// the user's.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The regression replaces the whole search with this (it never reaches a real provider).</summary>
    private Func<VinylAlbum, VinylSearchLevel, CancellationToken, Task<IReadOnlyList<VinylCandidate>>>? _vinylSearchOverride;

    private static System.Net.Http.HttpClient? _vinylWebClient;
    /// <summary>Addresses found on the web are only reached through this client (public HTTPS hosts, checked after DNS).</summary>
    private static System.Net.Http.HttpClient VinylWebClient => _vinylWebClient ??= PublicWeb.CreateClient();

    /// <summary>The last state of each record source in this session, for Settings.</summary>
    private static readonly ConcurrentDictionary<string, string> VinylSourceStates = new(StringComparer.Ordinal);

    private VinylSearchServices VinylServices() =>
        new(DownloadClient, VinylWebClient, _database.Credentials.Get, DecodeVinylImage, new StoredVinylUsage(_database.VinylSearch));

    private static VinylAlbum VinylAlbumOf(MusicAlbum album) =>
        new(album.Title, album.Artist, album.Year, album.GameTitle, album.Section == MusicSection.Soundtracks);

    /// <summary>Any photo the search downloads, as pixels (from a background thread); null when it cannot be read safely.</summary>
    private static RgbaImage? DecodeVinylImage(byte[] bytes, string extension)
    {
        if (MusicImageSize.Parse(bytes) is not { } size || size.Width <= 0 || size.Height <= 0 || size.Width > RgbaImage.MaxSide
            || size.Height > RgbaImage.MaxSide || (long)size.Width * size.Height > RgbaImage.MaxPixels)
            return null;
        using var image = DecodePresentationImage(new PresentationImage(extension, bytes));
        if (image is null)
        {
            try { return PngCodec.Decode(bytes); }
            catch (InvalidDataException) { return null; }
        }
        if (image.IsCompressed())
            image.Decompress();
        image.Convert(Image.Format.Rgba8);
        return new RgbaImage(image.GetWidth(), image.GetHeight(), image.GetData());
    }

    private static ImageTexture? PngTexture(byte[] png)
    {
        using var image = new Image();
        return image.LoadPngFromBuffer(png) == Error.Ok && !image.IsEmpty() ? ImageTexture.CreateFromImage(image) : null;
    }

    private string ConfidenceName(DiscConfidence confidence) => confidence switch
    {
        DiscConfidence.High => T("Alta confianza", "High confidence"),
        DiscConfidence.Medium => T("Confianza media", "Medium confidence"),
        DiscConfidence.Low => T("Confianza baja", "Low confidence"),
        DiscConfidence.Incomplete => T("Incompleto", "Incomplete"),
        DiscConfidence.UncertainFormat => T("Formato incierto", "Uncertain format"),
        _ => T("No válido", "Not valid")
    };

    private static Color ConfidenceColour(DiscConfidence confidence) => confidence switch
    {
        DiscConfidence.High => new Color(0.2f, 0.62f, 0.38f, 0.9f),
        DiscConfidence.Medium => new Color(0.35f, 0.4f, 0.95f, 0.75f),
        DiscConfidence.Low => new Color(1, 1, 1, 0.16f),
        DiscConfidence.Incomplete => new Color(0.85f, 0.55f, 0.15f, 0.7f),
        DiscConfidence.UncertainFormat => new Color(0.75f, 0.35f, 0.3f, 0.7f),
        _ => new Color(0.6f, 0.15f, 0.15f, 0.8f)
    };

    private string VinylSourceName(string id) => VinylSources.Find(id)?.Name ?? ArtworkProviders.Find(id)?.Name ?? id;

    /// <summary>What a source's error means, in words.</summary>
    private string VinylErrorText(string source, string error) => VinylSourceName(source) + ": " + error switch
    {
        "needs-credential" => source == "discogs" ? T("necesita un token personal (Ajustes › Proveedores)", "needs a personal token (Settings › Providers)")
            : T("necesita una clave de Brave Search (Ajustes › Proveedores)", "needs a Brave Search key (Settings › Providers)"),
        "monthly-limit" => T("límite mensual de consultas alcanzado", "monthly request limit reached"),
        "quota" => T("cuota del servicio agotada", "the service's quota is spent"),
        _ when error.StartsWith("rejected", StringComparison.Ordinal) => T("la clave no es válida o el plan no incluye imágenes", "the key is not valid or the plan has no image search"),
        _ when error.StartsWith("HTTP", StringComparison.Ordinal) => T($"no disponible ({error})", $"unavailable ({error})"),
        "Throttled" => T("pide esperar; se podrá reintentar", "asks to wait; it can be retried"),
        "Offline" => T("sin conexión", "offline"),
        _ => T("no disponible ahora", "unavailable now")
    };

    // ---- The «Vinyl art» tab ----

    /// <summary>
    /// The right side of the record tab: the search at three depths, the records found (processed texture, provider,
    /// source, edition, resolution, confidence and state), filters, and the comparison of the original and the
    /// processed record before using it.
    /// </summary>
    private void BuildVinylSearchPanel(Popup dialog, VBoxContainer into, Label status, MusicAlbum album, Func<Texture2D?> current,
        Action<VinylCandidate> use, Action<Func<bool>?> setBack)
    {
        var settings = _database.VinylSearch.Settings();
        var panel = new VBoxContainer { Name = "VinylSearchPanel", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        panel.AddThemeConstantOverride("separation", 10);
        into.AddChild(panel);

        var searchRow = new HBoxContainer { Name = "VinylSearchRow" };
        searchRow.AddThemeConstantOverride("separation", 8);
        panel.AddChild(searchRow);
        var query = new LineEdit { Name = "VinylQuery", Text = album.Title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AccessibilityName = T("Álbum que se busca", "Album searched") };
        searchRow.AddChild(query);
        searchRow.AddChild(TextEntry.KeyboardButton(query, () => _language == LauncherLanguage.Spanish));
        var quick = new Button { Name = "VinylSearch", Text = T("Buscar", "Search"),
            TooltipText = T("Búsqueda rápida: las ediciones más relevantes; se amplía sola si encuentra poco.", "Quick search: the most relevant editions; it widens by itself if it finds little.") };
        var extended = new Button { Name = "VinylExtended", Text = T("Búsqueda ampliada", "Extended search"),
            TooltipText = T("Más ediciones, metadatos de la edición, tiendas especializadas y consultas alternativas.", "More editions, edition metadata, specialised shops and alternative queries.") };
        var deep = new Button { Name = "VinylDeep", Text = T("Búsqueda profunda", "Deep search"),
            TooltipText = T("Hasta veinte ediciones de Discogs, otros idiomas y todas las fuentes activas. Usa más consultas.", "Up to twenty Discogs editions, other languages and every active source. Uses more requests.") };
        var cancel = new Button { Name = "VinylCancel", Text = T("Cancelar", "Cancel"), Disabled = true };
        foreach (var button in new[] { quick, extended, deep, cancel })
        {
            CardStyle(button, 999);
            searchRow.AddChild(button);
        }

        var filters = new HBoxContainer { Name = "VinylFilters" };
        filters.AddThemeConstantOverride("separation", 8);
        panel.AddChild(filters);
        OptionButton Chip(string name, string accessible)
        {
            var chip = new OptionButton { Name = name, AccessibilityName = accessible, FitToLongestItem = false,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(ScaledWidth(190), 0) };
            chip.AddThemeStyleboxOverride("normal", Rounded(new Color(1, 1, 1, 0.07f), 999, ManagerCardBorder, 1, 6));
            chip.AddThemeStyleboxOverride("hover", Rounded(new Color(1, 1, 1, 0.12f), 999, ManagerCardBorder, 1, 6));
            filters.AddChild(chip);
            return chip;
        }
        var sourceFilter = Chip("VinylSourceFilter", T("Proveedor", "Provider"));
        var editionFilter = Chip("VinylEditionFilter", T("Edición", "Edition"));
        var qualityFilter = Chip("VinylQualityFilter", T("Calidad", "Quality"));
        DiscConfidence[] qualities = [DiscConfidence.High, DiscConfidence.Medium, DiscConfidence.Low, DiscConfidence.Incomplete, DiscConfidence.UncertainFormat];
        qualityFilter.AddItem(T("Calidad: todas", "Quality: all"));
        foreach (var quality in qualities)
            qualityFilter.AddItem(ConfidenceName(quality));
        var uncertain = new CheckBox { Name = "VinylShowUncertain", Text = T("Mostrar inciertos", "Show uncertain"), ButtonPressed = settings.ShowUncertain,
            TooltipText = T("Muestra también los discos cuyo formato no se pudo confirmar (podría ser un CD o una etiqueta).", "Also shows the records whose format could not be confirmed (it could be a CD or a label).") };
        filters.AddChild(uncertain);

        var progress = ManagerText("", 13, ManagerMuted, name: "VinylProgress");
        progress.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        panel.AddChild(progress);

        int cell = ScaledWidth(230);
        var resultsScroll = new ScrollContainer { Name = "VinylResultsScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, ScaledWidth(120)), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        panel.AddChild(resultsScroll);
        var results = new GridContainer { Name = "VinylResults", Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        results.AddThemeConstantOverride("h_separation", 14);
        results.AddThemeConstantOverride("v_separation", 14);
        var resultsMargin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (string edge in new[] { "left", "top", "right", "bottom" })
            resultsMargin.AddThemeConstantOverride($"margin_{edge}", 6);
        resultsMargin.AddChild(results);
        resultsScroll.AddChild(resultsMargin);
        resultsScroll.Resized += () =>
        {
            int fit = Math.Max(1, (int)((resultsScroll.Size.X - 20) / (cell + 14)));
            if (fit != results.Columns)
                results.Columns = fit;
        };

        // The preview: the record in use, the processed one and the original photo.
        var preview = new VBoxContainer { Name = "VinylPreview", Visible = false, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        preview.AddThemeConstantOverride("separation", 10);
        panel.AddChild(preview);
        var views = new HBoxContainer { Name = "VinylViews", Alignment = BoxContainer.AlignmentMode.Center };
        views.AddThemeConstantOverride("separation", 8);
        preview.AddChild(views);
        var viewProcessed = new Button { Name = "VinylViewProcessed", Text = T("Procesada", "Processed"), ToggleMode = true };
        var viewOriginal = new Button { Name = "VinylViewOriginal", Text = T("Original", "Original"), ToggleMode = true };
        var viewCompare = new Button { Name = "VinylViewCompare", Text = T("Comparar", "Compare"), ToggleMode = true };
        var viewGroup = new ButtonGroup();
        foreach (var button in new[] { viewProcessed, viewOriginal, viewCompare })
        {
            button.ButtonGroup = viewGroup;
            CardStyle(button, 999, toggle: true);
            views.AddChild(button);
        }
        var compare = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        compare.AddThemeConstantOverride("separation", 28);
        preview.AddChild(compare);
        (VBoxContainer Column, TextureRect Picture, Label Caption) Frame(string name, string caption)
        {
            var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            var label = ManagerText(caption, 13, ManagerMuted, bold: true, caps: true);
            column.AddChild(label);
            var frame = ArtFrame(name, 1, ScaledWidth(340));
            frame.Box.CustomMinimumSize = new Vector2(ScaledWidth(60), ScaledWidth(60));
            frame.Box.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            frame.Box.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            column.AddChild(frame.Box);
            compare.AddChild(column);
            return (column, frame.Picture, label);
        }
        var inUse = Frame("VinylCompareCurrent", T("Actual", "Current"));
        var original = Frame("VinylCompareOriginal", T("Foto original", "Original photo"));
        var processed = Frame("VinylCompareProcessed", T("Disco procesado", "Processed record"));
        var previewInfo = ManagerText("", 14, name: "VinylPreviewInfo");
        previewInfo.HorizontalAlignment = HorizontalAlignment.Center;
        previewInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        preview.AddChild(previewInfo);
        var actions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        actions.AddThemeConstantOverride("separation", 10);
        preview.AddChild(actions);
        var sourcePage = new Button { Name = "VinylSourcePage", Text = T("Abrir la página de origen", "Open the source page") };
        var retry = new Button { Name = "VinylRetry", Text = T("Reintentar el procesamiento", "Retry the processing") };
        var backButton = new Button { Name = "VinylPreviewBack", Text = T("Volver a los resultados", "Back to the results") };
        var useButton = new Button { Name = "VinylUse", Text = T("Usar este disco", "Use this record"), FocusNeighborRight = new NodePath(".") };
        foreach (var button in new[] { sourcePage, retry, backButton, useButton })
        {
            button.FocusNeighborTop = new NodePath(".");
            CardStyle(button, 999);
            actions.AddChild(button);
        }

        // ---- State ----
        var all = new List<VinylCandidate>();
        var incoming = new ConcurrentQueue<VinylCandidate>();
        var textures = new Dictionary<string, Texture2D?>(StringComparer.Ordinal);
        VinylArtworkSearch? search = null;
        string searchedFor = "";
        CancellationTokenSource? running = null;
        VinylCandidate? chosen = null;
        string progressText = "";
        bool dirty = false;
        panel.TreeExiting += () => running?.Cancel();
        dialog.PopupHide += () => running?.Cancel();

        Texture2D? Processed(VinylCandidate candidate)
        {
            if (!textures.TryGetValue(candidate.Key, out var texture))
                textures[candidate.Key] = texture = PngTexture(candidate.ProcessedPng);
            return texture;
        }

        bool Shown(VinylCandidate candidate) => candidate.Valid && (uncertain.ButtonPressed || candidate.Evaluation.Confidence != DiscConfidence.UncertainFormat);

        string ShortEdition(VinylCandidate candidate) => candidate.Origin.Edition.Length > 0 ? candidate.Origin.Edition
            : candidate.Origin.Web ? candidate.Origin.Image.Region : "";

        void FillFilters()
        {
            var visible = all.Where(Shown).ToArray();
            void Fill(OptionButton chip, string allText, IEnumerable<(string Value, string Text)> values)
            {
                string picked = chip.Selected > 0 ? chip.GetItemMetadata(chip.Selected).AsString() : "";
                var list = values.DistinctBy(item => item.Value).OrderBy(item => item.Text, StringComparer.CurrentCultureIgnoreCase).ToList();
                chip.Clear();
                chip.AddItem(allText);
                chip.SetItemMetadata(0, "");
                foreach (var (value, text) in list)
                {
                    chip.AddItem(text);
                    chip.SetItemMetadata(chip.ItemCount - 1, value);
                }
                chip.Select(Math.Max(0, list.FindIndex(item => item.Value == picked) + 1));
            }
            Fill(sourceFilter, T("Proveedor: todos", "Provider: all"), visible.Select(item => (item.Origin.SourceId, item.Origin.SourceName)));
            Fill(editionFilter, T("Edición: todas", "Edition: all"), visible.Where(item => item.Origin.Edition.Length > 0).Select(item => (item.Origin.Edition, item.Origin.Edition)));
            editionFilter.Visible = editionFilter.ItemCount > 2 || editionFilter.Selected > 0;
        }

        void Render(bool focusFirst)
        {
            var focused = dialog.GuiGetFocusOwner();
            string? focusedKey = focused?.GetParent() == results ? focused.GetMeta("key").AsString() : null;
            foreach (var child in results.GetChildren())
            {
                results.RemoveChild(child);
                child.QueueFree();
            }
            string source = sourceFilter.Selected > 0 ? sourceFilter.GetItemMetadata(sourceFilter.Selected).AsString() : "";
            string edition = editionFilter.Visible && editionFilter.Selected > 0 ? editionFilter.GetItemMetadata(editionFilter.Selected).AsString() : "";
            DiscConfidence? quality = qualityFilter.Selected > 0 ? qualities[qualityFilter.Selected - 1] : null;
            var list = all.Where(Shown).Where(item => (source.Length == 0 || item.Origin.SourceId == source) && (edition.Length == 0 || item.Origin.Edition == edition)
                    && (quality is null || item.Evaluation.Confidence == quality))
                .OrderBy(item => item.Evaluation.Confidence).ThenByDescending(item => item.Evaluation.Score).ThenByDescending(item => item.Resolution).ToArray();
            int hidden = all.Count(item => !item.Valid);
            int unsure = all.Count(item => item.Valid && !Shown(item));
            Button? first = null, restore = null;
            int index = 0;
            foreach (var candidate in list)
            {
                var card = VinylCard(candidate, index++, cell, Processed(candidate));
                card.SetMeta("key", candidate.Key);
                results.AddChild(card);
                first ??= card;
                if (candidate.Key == focusedKey)
                    restore = card;
                var item = candidate;
                card.Pressed += () => Open(item);
            }
            string counts = all.Count == 0 ? "" : T($"{list.Length} {(list.Length == 1 ? "disco" : "discos")}", $"{list.Length} {(list.Length == 1 ? "record" : "records")}")
                + (unsure > 0 ? T($" · {unsure} de formato incierto ocultos", $" · {unsure} of uncertain format hidden") : "")
                + (hidden > 0 ? T($" · {hidden} descartados (CD, DVD, etiquetas u otros objetos)", $" · {hidden} discarded (CDs, DVDs, labels or other objects)") : "");
            progress.Text = string.Join(" · ", new[] { progressText, counts }.Where(text => text.Length > 0));
            (restore ?? (focusFirst ? first : null))?.GrabFocus();
        }

        void Show(string mode)
        {
            inUse.Column.Visible = mode == "processed";
            original.Column.Visible = mode is "original" or "compare";
            processed.Column.Visible = mode is "processed" or "compare";
            viewProcessed.SetPressedNoSignal(mode == "processed");
            viewOriginal.SetPressedNoSignal(mode == "original");
            viewCompare.SetPressedNoSignal(mode == "compare");
        }
        viewProcessed.Pressed += () => Show("processed");
        viewOriginal.Pressed += () => Show("original");
        viewCompare.Pressed += () => Show("compare");

        void Open(VinylCandidate candidate)
        {
            chosen = candidate;
            inUse.Picture.Texture = current();
            processed.Picture.Texture = Processed(candidate);
            using (var image = DecodePresentationImage(new PresentationImage(candidate.OriginalExtension, candidate.OriginalBytes)))
                original.Picture.Texture = image is null ? null : ImageTexture.CreateFromImage(image);
            previewInfo.Text = VinylInfo(candidate);
            sourcePage.Visible = candidate.Origin.Image.Page is not null;
            useButton.Disabled = false;
            Show("processed");
            resultsScroll.Visible = filters.Visible = false;
            preview.Visible = true;
            useButton.GrabFocus();
            setBack(() =>
            {
                Close();
                return true;
            });
        }

        void Close()
        {
            preview.Visible = false;
            resultsScroll.Visible = filters.Visible = true;
            string? key = chosen?.Key;
            chosen = null;
            setBack(null);
            var card = results.GetChildren().OfType<Button>().FirstOrDefault(item => item.GetMeta("key").AsString() == key);
            (card ?? quick).GrabFocus();
        }
        backButton.Pressed += Close;
        sourcePage.Pressed += () =>
        {
            if (chosen?.Origin.Image.Page is { } page && ArtworkProviders.Https(page.AbsoluteUri) is { } safe)
                OS.ShellOpen(safe.AbsoluteUri);
        };
        useButton.Pressed += () =>
        {
            if (chosen is { } candidate)
                use(candidate);
        };
        retry.Pressed += async () =>
        {
            if (chosen is not { } candidate)
                return;
            retry.Disabled = true;
            previewInfo.Text = T("Procesando de nuevo la foto…", "Processing the photo again…");
            try
            {
                var again = await Task.Run(() => VinylArtworkSearch.Reprocess(candidate, DecodeVinylImage, CancellationToken.None));
                if (!IsInstanceValid(preview))
                    return;
                all.RemoveAll(item => item.OriginalHash == candidate.OriginalHash);
                foreach (var item in again)
                {
                    textures.Remove(item.Key);
                    all.Add(item);
                }
                FillFilters();
                Render(false);
                var same = again.FirstOrDefault(item => item.Key == candidate.Key) ?? again.FirstOrDefault();
                if (same is not null && same.Valid)
                    Open(same);
                else
                {
                    Close();
                    status.Text = T("Al procesarla de nuevo, la foto no muestra un vinilo utilizable.", "Processed again, the photo shows no usable vinyl record.");
                }
            }
            catch (InvalidDataException)
            {
                if (IsInstanceValid(previewInfo))
                    previewInfo.Text = T("No se pudo leer la foto original.", "The original photo could not be read.");
            }
            finally
            {
                if (IsInstanceValid(retry))
                    retry.Disabled = false;
            }
        };

        // Records arrive from the background: they are added a few times a second, never one by one.
        var ticker = new Godot.Timer { WaitTime = 0.35, Autostart = true };
        panel.AddChild(ticker);
        ticker.Timeout += () =>
        {
            bool added = false;
            while (incoming.TryDequeue(out var candidate))
            {
                if (all.Any(item => item.Key == candidate.Key))
                    continue;
                all.Add(candidate);
                added = true;
            }
            if (added || dirty)
            {
                dirty = false;
                FillFilters();
                if (!preview.Visible)
                    Render(results.GetChildCount() == 0 && dialog.GuiGetFocusOwner() is var owner && (owner == quick || owner is null));
            }
            else if (running is not null && progress.Text != progressText && progressText.Length > 0)
                progress.Text = progressText;
        };

        async void Run(VinylSearchLevel level)
        {
            running?.Cancel();
            using var request = new CancellationTokenSource();
            running = request;
            cancel.Disabled = false;
            quick.Disabled = extended.Disabled = deep.Disabled = true;
            string title = query.Text.Trim().Length > 0 ? query.Text.Trim() : album.Title;
            var wanted = VinylAlbumOf(album) with { Title = title };
            // Another title is another search; the same one goes deeper without looking at the same photos again.
            if (title != searchedFor)
            {
                search = null;
                searchedFor = title;
                all.Clear();
                textures.Clear();
                incoming.Clear();
                dirty = true;
            }
            progressText = level switch
            {
                VinylSearchLevel.Deep => T("Búsqueda profunda…", "Deep search…"),
                VinylSearchLevel.Extended => T("Búsqueda ampliada…", "Extended search…"),
                _ => T("Buscando fotos del disco…", "Searching photos of the record…")
            };
            progress.Text = progressText;
            GD.Print($"Vinyl search: {level} search for album {album.Id} started.");
            try
            {
                if (_vinylSearchOverride is { } fake)
                {
                    foreach (var candidate in await fake(wanted, level, request.Token))
                        incoming.Enqueue(candidate);
                    progressText = T("Búsqueda terminada.", "Search finished.");
                    return;
                }
                search ??= new VinylArtworkSearch(VinylServices(), settings)
                {
                    Found = incoming.Enqueue,
                    Progress = step => progressText = T($"{step.Spanish} {step.Images} imágenes, {step.Found} discos, {step.Requests} solicitudes.",
                        $"{step.English} {step.Images} images, {step.Found} records, {step.Requests} requests."),
                    Diagnostics = line => GD.Print(line)
                };
                var active = search;
                var report = await Task.Run(() => active.RunAsync(wanted, level, request.Token));
                foreach (var source in VinylSources.All.Select(item => item.Id).Append("coverartarchive"))
                    if (report.Errors.TryGetValue(source, out var error))
                        VinylSourceStates[source] = error;
                    else if (report.Requests.ContainsKey(source))
                        VinylSourceStates[source] = "ok";
                GD.Print($"Vinyl search: {report.Level} for album {album.Id}: {report.Images} images, {report.Discs} records, {report.Usable} usable, "
                    + $"{report.Rejected} rejected, {report.TotalRequests} requests, {report.Searching.TotalSeconds:0.0} s.");
                if (!IsInstanceValid(progress))
                    return;
                string errors = string.Join("; ", report.Errors.Select(pair => VinylErrorText(pair.Key, pair.Value)));
                progressText = report.Cancelled ? T("Búsqueda cancelada.", "Search cancelled.")
                    : T($"Terminado en {report.Searching.TotalSeconds:0} s: {report.Images} imágenes revisadas, {report.Usable} discos aprovechables, {report.TotalRequests} solicitudes.",
                        $"Finished in {report.Searching.TotalSeconds:0} s: {report.Images} images checked, {report.Usable} usable records, {report.TotalRequests} requests.")
                    + (report.Level != level ? T(" Se amplió la búsqueda porque había pocos resultados.", " The search was widened because there were few results.") : "")
                    + (errors.Length > 0 ? " " + errors + "." : "");
            }
            catch (OperationCanceledException)
            {
                progressText = T("Búsqueda cancelada.", "Search cancelled.");
            }
            finally
            {
                if (running == request)
                    running = null;
                dirty = true;
                if (IsInstanceValid(cancel))
                {
                    cancel.Disabled = true;
                    quick.Disabled = extended.Disabled = deep.Disabled = false;
                }
            }
        }
        quick.Pressed += () => Run(settings.Level);
        extended.Pressed += () => Run(VinylSearchLevel.Extended);
        deep.Pressed += () => Run(VinylSearchLevel.Deep);
        query.TextSubmitted += _ => Run(settings.Level);
        cancel.Pressed += () =>
        {
            running?.Cancel();
            progressText = T("Cancelando…", "Cancelling…");
            progress.Text = progressText;
        };
        foreach (var chip in new[] { sourceFilter, editionFilter, qualityFilter })
            chip.ItemSelected += _ => Render(false);
        uncertain.Toggled += _ =>
        {
            FillFilters();
            Render(false);
        };
        FillFilters();
        // The search starts by itself when the tab opens, like the other images.
        Callable.From(() =>
        {
            if (IsInstanceValid(panel))
                Run(settings.Level);
        }).CallDeferred();
    }

    /// <summary>A record found: the processed texture, its confidence, the provider and source, its edition, resolution and state.</summary>
    private Button VinylCard(VinylCandidate candidate, int index, int cell, Texture2D? texture)
    {
        string source = candidate.Origin.SourceName;
        string provider = candidate.Origin.Web && candidate.Origin.SourceId != "bing" ? $"Brave Search · {source}" : source;
        var button = new Button { Name = $"VinylResult{index}", CustomMinimumSize = new Vector2(cell, 0),
            AccessibilityName = $"{ConfidenceName(candidate.Evaluation.Confidence)} · {provider} · {candidate.Resolution} px" };
        CardStyle(button);
        var body = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        body.AddThemeConstantOverride("separation", 5);
        body.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.KeepSize, 10);
        button.AddChild(body);
        var frame = ArtFrame($"VinylResultArt{index}", 1, cell - 20);
        frame.Box.MouseFilter = Control.MouseFilterEnum.Ignore;
        frame.Picture.Texture = texture;
        body.AddChild(frame.Box);
        var badge = Pill(ConfidenceName(candidate.Evaluation.Confidence), ConfidenceColour(candidate.Evaluation.Confidence), Colors.White, "VinylConfidence");
        badge.Position = new Vector2(16, 16);
        button.AddChild(badge);
        Label Line(string text, int size, Color? colour = null, bool bold = false)
        {
            var label = ManagerText(text, size, colour, bold: bold);
            label.MouseFilter = Control.MouseFilterEnum.Ignore;
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            body.AddChild(label);
            return label;
        }
        Line(provider, 14, bold: true);
        string edition = candidate.Origin.Edition.Length > 0 ? candidate.Origin.Edition : candidate.Origin.Image.Title;
        if (edition.Length > 0)
            Line(edition, 12, ManagerMuted);
        string discs = candidate.DiscCount > 1 ? T($" · disco {candidate.Disc.Index + 1} de {candidate.DiscCount} en la foto", $" · record {candidate.Disc.Index + 1} of {candidate.DiscCount} in the photo") : "";
        Line($"{candidate.Resolution} × {candidate.Resolution}{discs}", 12, ManagerMuted);
        Line(VinylState(candidate), 12, ManagerMuted);
        button.TooltipText = VinylInfo(candidate);
        button.CustomMinimumSize = new Vector2(cell, frame.Box.CustomMinimumSize.Y + ScaledWidth(edition.Length > 0 ? 108 : 88));
        return button;
    }

    /// <summary>The processing that was done, in short.</summary>
    private string VinylState(VinylCandidate candidate)
    {
        var disc = candidate.Disc;
        var notes = new List<string>();
        notes.Add(disc.Kind == DiscKind.PictureDisc ? T("Picture disc", "Picture disc") : T("Recortado", "Cut out"));
        if (disc.Ellipse.Ratio < 0.97f)
            notes.Add(T("perspectiva corregida", "perspective corrected"));
        if (disc.Overlapped || disc.Incomplete)
            notes.Add(T("parcialmente oculto", "partly hidden"));
        if (disc.Translucent)
            notes.Add(T("translúcido: fondo visible", "translucent: background shows"));
        return string.Join(" · ", notes);
    }

    /// <summary>Everything about a record: why it is rated so, what was done to it and where it came from.</summary>
    private string VinylInfo(VinylCandidate candidate)
    {
        var reasons = candidate.Evaluation.Reasons.Take(6).Select(reason => T(reason.Spanish, reason.English));
        var steps = candidate.Extracted.Transformations.Select(step => T(step.Spanish, step.English));
        string where = string.Join(" · ", new[] { candidate.Origin.SourceName, candidate.Origin.Edition,
            T($"foto de {candidate.OriginalWidth} × {candidate.OriginalHeight}", $"{candidate.OriginalWidth} × {candidate.OriginalHeight} photo"),
            T($"textura de {candidate.Resolution} px", $"{candidate.Resolution} px texture"), candidate.Origin.Image.License }.Where(text => text.Length > 0));
        return $"{ConfidenceName(candidate.Evaluation.Confidence)}: {string.Join("; ", reasons)}.\n{string.Join("; ", steps)}.\n{where}";
    }

    // ---- The automatic completion ----

    /// <summary>
    /// The record of an album, chosen alone: the catalogues only (Discogs, MusicBrainz and the Cover Art Archive; no
    /// paid web search runs without the user), and only a high-confidence record is applied. Returns what happened.
    /// </summary>
    private async Task<(string Line, bool Changed)> CompleteVinylArt(MusicAlbum album, MusicArtOrigin? before, CancellationToken cancellation)
    {
        string part = PartName(MusicArt.Vinyl);
        IReadOnlyList<VinylCandidate> found;
        if (_vinylSearchOverride is { } fake)
            found = await fake(VinylAlbumOf(album), VinylSearchLevel.Quick, cancellation);
        else
        {
            var settings = _database.VinylSearch.Settings();
            var catalogues = settings with
            {
                Escalate = false,
                Sources = settings.Ordered().Select(item => item with
                {
                    Enabled = item.Enabled && VinylSources.Find(item.Id)?.Group is VinylSourceGroup.Discogs or VinylSourceGroup.MusicBrainz
                }).ToArray()
            };
            var search = new VinylArtworkSearch(VinylServices(), catalogues) { Diagnostics = line => GD.Print(line) };
            var report = await Task.Run(() => search.RunAsync(VinylAlbumOf(album), VinylSearchLevel.Quick, cancellation), cancellation);
            cancellation.ThrowIfCancellationRequested();
            found = search.Candidates;
            GD.Print($"Album art: automatic record search for album {album.Id}: {report.Images} images, {report.Usable} usable, {report.TotalRequests} requests.");
        }
        if (VinylArtworkSearch.Automatic(found) is not { } best)
        {
            int review = found.Count(item => item.Valid && item.Evaluation.Confidence != DiscConfidence.UncertainFormat);
            return (review > 0
                ? T($"{part}: {review} {(review == 1 ? "disco" : "discos")} para revisar a mano en «Arte del vinilo»; sin confianza alta no se aplica ninguno solo.",
                    $"{part}: {review} {(review == 1 ? "record" : "records")} to review by hand in «Vinyl art»; without high confidence none is applied by itself.")
                : T($"{part}: ninguna foto de sus ediciones muestra un vinilo reconocible. El disco conserva su diseño predeterminado.",
                    $"{part}: no photo of its editions shows a recognisable vinyl record. The record keeps its default design."), false);
        }
        string label = string.Join(" · ", new[] { best.Origin.Edition, ConfidenceName(best.Evaluation.Confidence) }.Where(text => text.Length > 0));
        string source = best.Origin.SourceName;
        if (before?.Image == best.Origin.Image.Image.AbsoluteUri && _database.Music.Album(album.Id)?.Vinyl is not null)
            return (T($"{part}: sin cambios ({label}).", $"{part}: unchanged ({label})."), false);
        // The user may have chosen the record while the search ran.
        if (!_database.Music.AutomaticMay(album.Id, MusicArt.Vinyl))
            return (T($"{part}: se conserva tu elección.", $"{part}: your choice is kept."), false);
        string file = Path.Combine(_dataDirectory, "cache", "artwork", Guid.NewGuid().ToString("N") + ".png");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllBytesAsync(file, best.ProcessedPng, cancellation);
        try { _database.Music.SetArt(album.Id, MusicArt.Vinyl, file, new MusicArtOrigin(false, best.Origin.SourceId, best.Origin.Image.Image.AbsoluteUri, label)); }
        finally { File.Delete(file); }
        try { VinylArchive.Save(_dataDirectory, album.Id, best, manual: false); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Album art: the record's description was not kept ({error.GetType().Name}).");
        }
        return (T($"{part}: disco recortado de {source} ({label}).", $"{part}: record cut out of {source} ({label})."), true);
    }

    // ---- Settings ----

    /// <summary>
    /// The record search in Settings › Image providers: the depth, the sources with their switch and order (drag and
    /// drop or ▲ ▼), the Brave budget and this month's use, the user's own shops and each source's last state.
    /// Returns what to save.
    /// </summary>
    private Func<VinylSearchSettings> BuildVinylSearchSettings(VBoxContainer body)
    {
        var settings = _database.VinylSearch.Settings();
        body.AddChild(new HSeparator());
        body.AddChild(new Label { Text = T("Búsqueda de vinilos", "Record search"), ThemeTypeVariation = "UniversalHeader" });
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(1, 1, 1, 0.75f),
            Text = T("Las fotos del disco se buscan en este orden y cada disco se recorta de la foto. Las tiendas y la búsqueda general usan la clave de Brave Search (en la lista de arriba); sin ella, Discogs y MusicBrainz siguen funcionando. Arrastra una fuente para cambiar su lugar.",
                "The photos of the record are searched in this order and each record is cut out of its photo. The shops and the general search use the Brave Search key (in the list above); without it, Discogs and MusicBrainz keep working. Drag a source to change its place.")
        });
        var levelRow = new HBoxContainer();
        body.AddChild(levelRow);
        levelRow.AddChild(new Label { Text = T("Nivel predeterminado", "Default level"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var level = new OptionButton { Name = "VinylLevel" };
        level.AddItem(T("Rápida", "Quick"), (int)VinylSearchLevel.Quick);
        level.AddItem(T("Ampliada", "Extended"), (int)VinylSearchLevel.Extended);
        level.AddItem(T("Profunda", "Deep"), (int)VinylSearchLevel.Deep);
        level.Select((int)settings.Level);
        levelRow.AddChild(level);
        var escalate = new CheckBox { Name = "VinylEscalate", ButtonPressed = settings.Escalate,
            Text = T("Si la búsqueda rápida encuentra poco, ampliarla sola (dentro del límite)", "If the quick search finds little, widen it by itself (within the limit)") };
        body.AddChild(escalate);
        var uncertain = new CheckBox { Name = "VinylUncertainDefault", ButtonPressed = settings.ShowUncertain,
            Text = T("Mostrar de entrada los discos de formato incierto", "Show the records of uncertain format from the start") };
        body.AddChild(uncertain);

        var order = settings.Ordered().ToList();
        var list = new VBoxContainer { Name = "VinylSourceList" };
        body.AddChild(list);
        bool braveKey = _database.Credentials.Has("brave");
        void Render(string? focus = null)
        {
            foreach (var child in list.GetChildren())
            {
                list.RemoveChild(child);
                child.QueueFree();
            }
            for (int index = 0; index < order.Count; index++)
            {
                int at = index;
                var item = order[index];
                var source = VinylSources.Find(item.Id)!;
                var row = new VinylSourceRow { Name = $"VinylSource{item.Id}", SourceId = item.Id, Title = source.Name, MouseFilter = Control.MouseFilterEnum.Stop,
                    TooltipText = T("Arrastra para cambiar el orden", "Drag to change the order") };
                row.Moved = (dragged, onto) =>
                {
                    int from = order.FindIndex(entry => entry.Id == dragged), to = order.FindIndex(entry => entry.Id == onto);
                    if (from < 0 || to < 0)
                        return;
                    var moving = order[from];
                    order.RemoveAt(from);
                    order.Insert(to, moving);
                    Callable.From(() => Render()).CallDeferred();
                };
                list.AddChild(row);
                row.AddChild(new Label { Text = "≡", MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.5f) });
                string where = source.Domains.Count > 0 ? " · " + string.Join(", ", source.Domains) : "";
                var check = new CheckBox { Name = $"VinylSourceEnabled{item.Id}", Text = $"{index + 1}. {source.Name}{where}", ButtonPressed = item.Enabled,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
                check.Toggled += on => order[at] = order[at] with { Enabled = on };
                row.AddChild(check);
                var up = new Button { Name = $"VinylSourceUp{item.Id}", Text = "▲", Disabled = index == 0, AccessibilityName = T("Subir", "Move up"), MouseFilter = Control.MouseFilterEnum.Pass };
                up.Pressed += () => { (order[at - 1], order[at]) = (order[at], order[at - 1]); Render($"VinylSource{item.Id}/VinylSourceUp{item.Id}"); };
                row.AddChild(up);
                var down = new Button { Name = $"VinylSourceDown{item.Id}", Text = "▼", Disabled = index == order.Count - 1, AccessibilityName = T("Bajar", "Move down"), MouseFilter = Control.MouseFilterEnum.Pass };
                down.Pressed += () => { (order[at + 1], order[at]) = (order[at], order[at + 1]); Render($"VinylSource{item.Id}/VinylSourceDown{item.Id}"); };
                row.AddChild(down);
                string state = VinylSourceStates.TryGetValue(item.Id, out var last) ? last == "ok" ? T("Respondió en la última búsqueda.", "Answered in the last search.") : VinylErrorText(item.Id, last) + "." : "";
                string note = source.Group switch
                {
                    VinylSourceGroup.Unofficial => T("Lee la página pública de resultados de Bing, que sus condiciones no permiten; la API oficial se retiró en agosto de 2025. Desactivada por defecto.",
                        "Reads Bing's public results page, which its terms do not allow; the official API was retired in August 2025. Off by default."),
                    VinylSourceGroup.Discogs => _database.Credentials.Has("discogs") ? "" : T("Necesita el token personal de Discogs.", "Needs the Discogs personal token."),
                    _ when source.UsesBrave && !braveKey => T("Necesita la clave de Brave Search.", "Needs the Brave Search key."),
                    VinylSourceGroup.OfficialStores => T("Tiendas del artista y del sello (enlaces de MusicBrainz) y tus dominios; desde la búsqueda ampliada.",
                        "The artist's and label's shops (MusicBrainz links) and your domains; from the extended search on."),
                    _ when !source.ReadsPages => T("Solo resultados de búsqueda: el sitio no admite lectores automáticos.", "Search results only: the site does not admit automated readers."),
                    _ => ""
                };
                string text = string.Join(" ", new[] { note, state }.Where(value => value.Length > 0));
                if (text.Length > 0)
                    list.AddChild(new Label { Name = $"VinylSourceState{item.Id}", Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(1, 1, 1, 0.7f) });
            }
            if (focus is not null)
                list.GetNodeOrNull<Control>(focus)?.GrabFocus();
        }
        Render();
        var reset = new Button { Name = "VinylSourcesReset", Text = T("Restablecer el orden predeterminado", "Restore the default order") };
        reset.Pressed += () =>
        {
            order = VinylSearchSettings.Defaults().ToList();
            Render("../VinylSourcesReset");
        };
        body.AddChild(reset);

        // Brave's budget: requests per album at each level and per month for every search together.
        body.AddChild(new Label { Text = T("Límites de Brave Search", "Brave Search limits"), ThemeTypeVariation = "UniversalHeader" });
        SpinBox Limit(string name, string text, int value, int max)
        {
            var row = new HBoxContainer();
            body.AddChild(row);
            row.AddChild(new Label { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            var spin = new SpinBox { Name = name, MinValue = 0, MaxValue = max, Step = 1, Value = value, CustomMinimumSize = new Vector2(ScaledWidth(130), 0) };
            row.AddChild(spin);
            return spin;
        }
        var braveQuick = Limit("VinylBraveQuick", T("Consultas por álbum en la búsqueda rápida", "Requests per album in the quick search"), settings.BraveQuick, 200);
        var braveExtended = Limit("VinylBraveExtended", T("… en la ampliada", "… in the extended one"), settings.BraveExtended, 400);
        var braveDeep = Limit("VinylBraveDeep", T("… en la profunda", "… in the deep one"), settings.BraveDeep, 1000);
        var braveMonthly = Limit("VinylBraveMonthly", T("Consultas al mes en total", "Requests a month in total"), settings.BraveMonthly, 1_000_000);
        int used = _database.VinylSearch.Used("brave");
        body.AddChild(new Label
        {
            Name = "VinylBraveUsage", AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(1, 1, 1, 0.75f),
            Text = T($"Este mes: {used} consultas a Brave. Al llegar al límite no se envía ninguna más hasta el mes siguiente. Revisa en tu panel de Brave lo que incluye tu plan.",
                $"This month: {used} Brave requests. Once the limit is reached none is sent until next month. Check in your Brave dashboard what your plan includes.")
        });
        body.AddChild(new Label { Text = T("Tus tiendas (dominios separados por comas)", "Your shops (domains separated by commas)") });
        var domains = new LineEdit { Name = "VinylDomains", Text = string.Join(", ", settings.CustomDomains), PlaceholderText = "shop.example.com, label.example.org",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AccessibilityName = T("Tus tiendas", "Your shops") };
        body.AddChild(domains);

        return () => settings with
        {
            Level = (VinylSearchLevel)level.GetSelectedId(),
            Escalate = escalate.ButtonPressed,
            ShowUncertain = uncertain.ButtonPressed,
            Sources = order.ToArray(),
            BraveQuick = (int)braveQuick.Value,
            BraveExtended = (int)braveExtended.Value,
            BraveDeep = (int)braveDeep.Value,
            BraveMonthly = (int)braveMonthly.Value,
            CustomDomains = domains.Text.Split([',', ';', ' ', '\n'], StringSplitOptions.RemoveEmptyEntries)
        };
    }
}
