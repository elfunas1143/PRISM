using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Grid (R3), inspired by iiSU and Cocoon: a light, soft console home screen over the whole window. Distribution A
/// presents the selected game above the grid (its artwork fading into the background, its logo, name and details);
/// distribution B is the grid alone with the selected name in a small pill. Games, folders, widgets and shortcuts share
/// one modular grid of rounded icons with a luminous selection outline.
/// </summary>
public partial class ProfilesScreen
{
    private bool _gridEditing;
    private GridSurface? _gridSurface;

    /// <summary>Opens the Grid with <paramref name="selected"/> (or a folder) selected.</summary>
    /// <remarks>
    /// With <paramref name="folder"/> the Grid shows that folder full screen; Back returns to the main Grid. A page,
    /// when given without a selection, selects the first item of that page.
    /// </remarks>
    private void ShowGrid(LauncherProfile active, int page = -1, long selected = 0, long folder = 0, long selectedFolder = 0, int slot = -1)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "GridBrowser", LauncherInterface.Grid);
        var firstFocus = BuildGrid(browser, active, preview: false, page, selected, folder: folder, selectedFolder: selectedFolder, slot: slot);
        var exit = _back;
        var surface = _gridSurface;
        _back = () =>
        {
            if (surface is not null && IsInstanceValid(surface) && (surface.CancelHold() || surface.CollapseFolder()))
                return;
            if (_gridEditing)
            {
                _gridEditing = false;
                long current = surface?.SelectedSlot is int slot ? surface.GameAt(slot) ?? 0 : 0;
                long currentFolder = surface?.SelectedSlot is int at ? surface.FolderAt(at) ?? 0 : 0;
                _gridSounds?.Play(GridSounds.Cue.Back);
                ShowGrid(active, -1, current, selectedFolder: currentFolder);
                return;
            }
            if (folder != 0)
            {
                _gridSounds?.Play(GridSounds.Cue.Back);
                ShowGrid(active, -1, 0, selectedFolder: folder);
                return;
            }
            exit?.Invoke();
        };
        Control? focus = firstFocus ?? WindowLayer.FirstFocusable(browser);
        focus?.GrabFocus();
        ScheduleInterfaceTutorial(active, LauncherInterface.Grid, browser, focus ?? browser, "GridTutorial", InterfaceTutorialText(LauncherInterface.Grid));
    }

    private Control? BuildGrid(VBoxContainer browser, LauncherProfile? profile, bool preview, int page = -1, long selected = 0,
        Control? above = null, long folder = 0, long selectedFolder = 0, int slot = -1)
    {
        var (art, sounds) = GridServices();
        art.CancelPending();
        var preferences = preview || profile is null
            ? new GridPreferences(GameFilter.All)
            : _database.Collections.GetGridPreferences(profile.Id);
        var design = preview ? new InterfaceDesign() : _design;
        if(!preview && Designing)
        {
            preferences=preferences with {Collection=GameFilter.All};
            folder=0;
        }
        var appearance = preferences.Appearance;
        if(design.Count>0)
        {
            preferences=preferences with { Navigation=(GridNavigation)design.Number("grid.mode",(int)preferences.Navigation,0,2),
                TileSize=GridTileSizes.Ordered[design.Number("grid.size",Array.IndexOf(GridTileSizes.Ordered,preferences.TileSize),0,4)] };
            appearance=appearance with {
                Distribution=design.On("hero.full",appearance.Distribution==GridDistribution.Full)?GridDistribution.Full:GridDistribution.Presentation,
                PresentationHeight=design.Number("hero.height",appearance.PresentationHeight,25,65),
                Background=(GridBackgroundKind)design.Number("bg.kind",(int)appearance.Background,0,3),
                Color=Tint("bg.first",appearance.Color).ToHtml(false),Color2=Tint("bg.last",appearance.Color2).ToHtml(false),
                Dots=design.On("bg.dots",appearance.Dots),Indicators=design.On("grid.indicators",appearance.Indicators)};
        }
        bool reduce = profile?.Settings.Display.ReduceMotion ?? _display.ReduceMotion;
        bool highContrast = profile?.Settings.Display.HighContrast ?? false;
        sounds.Enabled = !preview && appearance.Sounds && _controls.Sounds;
        IReadOnlyList<GridFolder> folders = preview || profile is null ? [] : _database.GridLayouts.Folders(profile.Id);
        if(!preview)
            folders=folders.Concat(design.ListOf("folders").Distinct().Where(id=>long.TryParse(id,out var n)&&n<0)
                .Select(id=>new GridFolder(long.Parse(id),design.Text("label.f"+id),null,GridFolderOpen.Inline)))
                .Select(f=>f with {Open=(GridFolderOpen)design.Number("tile.f"+f.Id+".open",(int)f.Open,0,2)}).ToArray();
        var openFolder = folders.FirstOrDefault(item => item.Id == folder);
        IReadOnlyList<GameEntry> matching = preview || profile is null
            ? _library.ListPage().Entries
            : openFolder is not null ? DesignFolderGames(profile.Id, openFolder)
            : _database.Collections.List(profile.Id, preferences.Collection);
        bool filtered = !preferences.Collection.IsEmpty && openFolder is null;
        bool samples = preview && matching.Count == 0;
        IReadOnlyList<GameEntry> games = samples
            ? [new(-1, GameSource.Windows, "", T("Carrera nocturna", "Night race"), "Windows", ""),
                new(-2, GameSource.Rom, "", T("Órbita lejana", "Distant orbit"), T("Consola", "Console"), ""),
                new(-3, GameSource.Windows, "", T("Bosque de niebla", "Forest of mist"), "Windows", "")]
            : matching;
        // The free layout belongs to the whole library; a collection or a folder is shown in its own order.
        bool freeLayout = !preview && profile is not null && !filtered && openFolder is null;
        if (!freeLayout)
            _gridEditing = false;
        bool editing = freeLayout && _gridEditing && !_cleanPreview && !_comparing;
        IReadOnlyList<GridItem?> arrangement = freeLayout ? _database.GridLayouts.Arrange(profile!.Id, games) : games.Select(GridItem.Of).ToArray();
        if(freeLayout && design.Count>0)
        {
            var destinations=folders.Where(f=>!f.Automatic).Select(f=>"f"+f.Id).ToHashSet();
            var source=arrangement.Select(item=>item?.Game is {} g && destinations.Contains(design.Text("folder.g"+g.Id))?null:item)
                .Concat(folders.Where(f=>f.Id<0).Select(GridItem.Of)).Concat(ExtraWidgets().Select(GridItem.Of)).ToArray();
            arrangement=DesignGrid.Arrange(design,source);
        }
        if(!preview)_designCells=arrangement;
        var manualFolders = folders.Where(item => item.Id>0 && !item.Automatic).ToArray();
        var icons = preview || profile is null ? new Dictionary<long, GridGameIcon>() : _database.GridLayouts.GameIcons(profile.Id);
        bool hasItems = arrangement.Any(item => item is not null);
        bool presentationShown = appearance.Distribution == GridDistribution.Presentation;
        var font = GridFont();

        // ---- Composition: background, presentation, grid and pills, all drawn over the whole window ----
        var root = new Control { Name = "GridRoot", SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        browser.AddChild(root);
        var backdrop = new GridBackdrop { Appearance = appearance, ReduceMotion = reduce };
        root.AddChild(backdrop);
        bool dark = backdrop.Dark || highContrast;
        if (highContrast)
            backdrop.Appearance = appearance with { Background = GridBackgroundKind.Solid, Color = "000000", Color2 = "000000", Dots = false };
        var ink = dark ? Colors.White : new Color("26304a");
        var inkSoft = dark ? new Color(1, 1, 1, 0.72f) : new Color("5d6782");
        if (appearance.Background == GridBackgroundKind.Image && appearance.BackgroundImage is { } custom && !design.ContainsKey("bg.image"))
            art.Request("media:" + custom, () => LoadGridMediaImage(custom, 2560), texture =>
            {
                if (IsInstanceValid(backdrop))
                    backdrop.Show(texture);
            });

        var hero = new GridHero { Name = "GridPresentation", Visible = presentationShown && hasItems, ReduceMotion = reduce,
            Fade = new Color(appearance.Color).Lerp(new Color(appearance.Color2), appearance.PresentationHeight / 100f), Dark = dark };
        if (highContrast)
            hero.Fade = Colors.Black;
        root.AddChild(hero);
        var details = new VBoxContainer { Name = "GridPresentationDetails", MouseFilter = MouseFilterEnum.Ignore };
        hero.AddChild(details);
        var logo = new TextureRect
        {
            Name = "GridPresentationLogo", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Visible = false, MouseFilter = MouseFilterEnum.Ignore
        };
        var logoSlot=new Control {MouseFilter=MouseFilterEnum.Ignore};
        details.AddChild(logoSlot);
        logoSlot.AddChild(logo);
        logo.VisibilityChanged+=()=>logoSlot.Visible=logo.Visible;
        logoSlot.Visible=false;
        var title = new Label { Name = "GridSelectionTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
        title.AddThemeFontOverride("font", font);
        title.AddThemeColorOverride("font_color", ink);
        details.AddChild(title);
        var chips = new HFlowContainer { Name = "GridPresentationChips", MouseFilter = MouseFilterEnum.Ignore };
        details.AddChild(chips);
        var caption = new Label { Name = "GridSelectionCaption", Visible = false, MouseFilter = MouseFilterEnum.Ignore };

        // Distribution B: the selected name in a small pill at the top; the grid takes the rest.
        var namePill = Pill("GridNamePill", dark);
        var nameLabel = new Label { Name = "GridNameText", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center };
        nameLabel.AddThemeFontOverride("font", font);
        nameLabel.AddThemeColorOverride("font_color", ink);
        namePill.AddChild(nameLabel);
        namePill.Visible = !presentationShown && hasItems;
        root.AddChild(namePill);
        if (!presentationShown)
        {
            title.Name = "GridPresentationTitle";
            nameLabel.Name = "GridSelectionTitle";
            title = nameLabel;
        }

        var surface = new GridSurface
        {
            Name = "GridTiles", Visible = hasItems || editing, ReduceMotion = reduce, Indicators = appearance.Indicators, TileFont = font,
            AccessibilityName = T("Cuadrícula de juegos", "Game grid"),
            Sounds = preview ? null : sounds, DotColor = ink
        };
        root.AddChild(surface);
        if (!preview)
            _gridSurface = surface;

        // Corner pills: the clock, and what is shown when it is not the whole library.
        var clockPill = Pill("GridClockPill", dark);
        var clock = new Label { Name = "GridClock", MouseFilter = MouseFilterEnum.Ignore };
        clock.AddThemeFontOverride("font", font);
        clock.AddThemeColorOverride("font_color", ink);
        clockPill.AddChild(clock);
        clockPill.Visible = !preview;
        root.AddChild(clockPill);
        var scopePill = Pill("GridScopePill", dark);
        var scope = new Label
        {
            // No overrun trimming: it would let the pill shrink to nothing. Long names are shortened instead.
            Name = "GridCollection", MouseFilter = MouseFilterEnum.Ignore,
            Text = Shorten(openFolder is not null ? T("Carpeta: ", "Folder: ") + openFolder.Name : T("Colección: ", "Collection: ") + CollectionSummary(preferences.Collection), 64)
        };
        scope.AddThemeFontOverride("font", GridFont(600));
        scope.AddThemeColorOverride("font_color", ink);
        scopePill.AddChild(scope);
        scopePill.Visible = !preview && (filtered || openFolder is not null);
        root.AddChild(scopePill);
        var editPill = Pill("GridEditPill", dark: false, accent: true);
        var editHint = new Label
        {
            Name = "GridEditHint", MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center,
            Text = T("Modo de edición · Confirmar toma y suelta (sobre otro, se intercambian) · Opciones: huecos, carpetas, widgets y tamaños · Atrás termina",
                "Edit mode · Confirm picks up and drops (on another, they swap) · Options: gaps, folders, widgets and sizes · Back finishes")
        };
        editHint.AddThemeColorOverride("font_color", Colors.White);
        editPill.AddChild(editHint);
        editPill.Visible = editing && !Designing;
        root.AddChild(editPill);
        var empty = new Label
        {
            Name = "GridEmpty", Visible = !hasItems && !editing, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center,
            Text = openFolder is not null ? T("La carpeta no tiene juegos. Atrás vuelve a la cuadrícula.", "The folder has no games. Back returns to the grid.")
                : filtered ? T("Ningún juego coincide con la colección. Cámbiala desde el menú universal → Opciones de Cuadrícula → Colección.",
                "No game matches the collection. Change it from the universal menu → Grid options → Collection.")
                : T("Importa juegos desde el menú universal → Biblioteca.", "Import games from the universal menu → Library.")
        };
        empty.AddThemeFontOverride("font", font);
        empty.AddThemeColorOverride("font_color", ink);
        root.AddChild(empty);
        var statusPill = Pill("GridStatusPill", dark);
        statusPill.Visible = false;
        root.AddChild(statusPill);
        var launchStatus = AddLaunchStatus(statusPill);
        launchStatus.AddThemeColorOverride("font_color", ink);
        launchStatus.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;

        // ---- Layout: proportions of the window, so every resolution and aspect looks alike ----
        void Arrange()
        {
            var size = root.Size;
            if (size.X < 10 || size.Y < 10)
                return;
            float unit = Mathf.Clamp(GetViewportRect().Size.Y / 1080f, 0.55f, 2.4f);
            if (preview)
                unit = Mathf.Clamp(size.Y / 1080f, 0.3f, 1);
            int text = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
            float textScale = Mathf.Max(1, text / 18f);
            // Room for the control hints at the foot; tiny windows (the headless test window is 64 pixels) keep most of it for the grid.
            float hints = preview ? 8 : Mathf.Min(Mathf.Max(52, 58 * unit * Mathf.Min(textScale, 1.4f)), size.Y * 0.12f);
            float margin = Mathf.Max(24, size.X * 0.035f);
            backdrop.Size = size;
            surface.IconScale = unit;
            float top;
            if (presentationShown && hasItems)
            {
                float height = Mathf.Round(size.Y * appearance.PresentationHeight / 100f);
                hero.Position = Vector2.Zero;
                hero.Size = new Vector2(size.X, height + 40 * unit);
                // Logo, name and details on the left, aligned with the grid's first column.
                float width = Mathf.Min(size.X * 0.46f, 980 * unit);
                logo.CustomMinimumSize = new Vector2(width * 0.82f, Mathf.Clamp(height * 0.42f, 40, 320 * unit));
                title.AddThemeFontSizeOverride("font_size", (int)Mathf.Clamp(Mathf.Max(text * 1.6f, 44 * unit), 18, 120));
                details.Position = new Vector2(margin, Mathf.Max(70 * unit, height * 0.16f));
                details.Size = new Vector2(width, height - details.Position.Y - 12 * unit);
                if(design.ContainsKey("hero.details.x"))details.Position=details.Position with { X=size.X*design.Scale("hero.details.x") };
                if(design.ContainsKey("hero.details.y"))details.Position=details.Position with { Y=height*design.Scale("hero.details.y") };
                details.Scale=Vector2.One*design.Scale("hero.details.size");
                details.Modulate=Colors.White with { A=design.On("hero.details.hide")?0:1 };
                logoSlot.CustomMinimumSize=logo.CustomMinimumSize;
                logo.Size=logo.CustomMinimumSize;
                logo.Position=new Vector2(size.X*design.Scale("hero.logo.x",0),height*design.Scale("hero.logo.y",0));
                logo.Scale=Vector2.One*design.Scale("hero.logo.size");
                logo.SelfModulate=Colors.White with {A=design.On("hero.logo.hide")?0:1};
                details.AddThemeConstantOverride("separation", (int)(10 * unit));
                foreach (var chip in chips.GetChildren().OfType<Control>())
                    chip.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.9f, 20 * unit));
                top = height - 8 * unit;
            }
            else
            {
                nameLabel.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 1.15f, 30 * unit));
                namePill.Size = Vector2.Zero;
                float pillWidth = Mathf.Min(size.X * 0.5f, Mathf.Max(namePill.GetCombinedMinimumSize().X, 420 * unit));
                namePill.CustomMinimumSize = new Vector2(pillWidth, 0);
                namePill.Size = namePill.GetCombinedMinimumSize();
                namePill.Position = new Vector2((size.X - namePill.Size.X) / 2, 22 * unit);
                top = namePill.Visible ? namePill.Position.Y + namePill.Size.Y + 6 * unit : 20 * unit;
            }
            top = Mathf.Min(top, size.Y * 0.7f);
            surface.Position = new Vector2(0, top);
            surface.Size = new Vector2(size.X, Mathf.Max(size.Y - top - hints, size.Y * 0.2f));
            clock.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text, 24 * unit));
            clockPill.Size = clockPill.GetCombinedMinimumSize();
            clockPill.Position = new Vector2(size.X - clockPill.Size.X - margin * 0.6f, 22 * unit);
            scope.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.9f, 20 * unit));
            scopePill.Size = Vector2.Zero;
            scopePill.Size = scopePill.GetCombinedMinimumSize();
            scopePill.Position = new Vector2(margin * 0.6f, 22 * unit);
            editHint.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.9f, 20 * unit));
            editPill.CustomMinimumSize = new Vector2(Mathf.Min(size.X * 0.62f, 1200 * unit), 0);
            editPill.Size = Vector2.Zero;
            editPill.Size = editPill.GetCombinedMinimumSize();
            editPill.Position = new Vector2((size.X - editPill.Size.X) / 2, 22 * unit);
            empty.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 1.2f, 28 * unit));
            empty.Position = new Vector2(size.X * 0.2f, size.Y * 0.4f);
            empty.Size = new Vector2(size.X * 0.6f, size.Y * 0.2f);
            launchStatus.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.9f, 20 * unit));
            statusPill.CustomMinimumSize = Vector2.Zero;
            statusPill.Size = Vector2.Zero;
            statusPill.Size = statusPill.GetCombinedMinimumSize();
            statusPill.Position = new Vector2(margin * 0.6f, size.Y - hints - statusPill.Size.Y - 4 * unit);
        }
        root.Resized += Arrange;
        launchStatus.Draw += () =>
        {
            bool shown = launchStatus.Text.Length > 0;
            if (statusPill.Visible != shown)
                Callable.From(() =>
                {
                    statusPill.Visible = shown;
                    Arrange();
                }).CallDeferred();
        };

        // ---- Cells ----
        var byId = games.ToDictionary(game => game.Id);
        var byFolder = folders.ToDictionary(item => item.Id);
        var byWidget = arrangement.Where(item => item?.Widget is not null).Select(item => item!.Widget!).ToDictionary(widget => widget.Id);
        var folderGames = new Dictionary<long, IReadOnlyList<GameEntry>>();
        IReadOnlyList<GameEntry> GamesOf(GridFolder item)
        {
            if (!folderGames.TryGetValue(item.Id, out var list))
                folderGames[item.Id] = list = profile is null ? [] : DesignFolderGames(profile.Id, item);
            return list;
        }
        var widgetMedia = new Dictionary<long, (Texture2D[] Frames, float[] Delays)?>();
        surface.Binder = (tile, cell) =>
        {
            switch (cell.Kind)
            {
                case GridTileKind.Folder when byFolder.TryGetValue(cell.Id, out var cellFolder):
                    BindFolderTile(tile, cellFolder, profile!, GamesOf(cellFolder));
                    break;
                case GridTileKind.Widget when byWidget.TryGetValue(cell.Id, out var widget):
                    if(widget.Id<0 && design.Text("app.w"+widget.Id)=="" && design.Text("kind.w"+widget.Id) is not ("0" or "3" or "6"))
                        DesignWidget(tile,widget,profile!,games);
                    else BindWidgetTile(tile, widget, profile!, widgetMedia);
                    break;
                default:
                    if (byId.TryGetValue(cell.Id, out var game))
                        BindGameTile(tile, game, profile, appearance, icons, samples);
                    break;
            }
            tile.Marked=Designing && _marked.Contains(tile.DesignId);
            string prefix="tile."+tile.DesignId+".";
            if(design.ContainsKey(prefix+"fill")){tile.Fill=tile.Fill2=Tint(prefix+"fill","254765");}
            if(design.ContainsKey(prefix+"end")){tile.Gradient=true;tile.Fill2=Tint(prefix+"end","1d2537");}
            if(design.On(prefix+"plain")){tile.Picture=tile.LogoBackdrop=null;}
            if(DesignImage(design.Text(prefix+"cover")) is {} image){tile.Picture=image;tile.Logo=null;}
        };
        surface.Design=design;
        if(Designing)surface.MovePreview=MoveCells;
        surface.PageChanged+=ShowPage;
        void ShowPage(int index)
        {
            if(highContrast)return;
            string prefix="page."+index+".";
            if(design.ContainsKey(prefix+"name")){scopePill.Visible=true;scope.Text=design.Text(prefix+"name");}
            else if(!filtered && openFolder==null)scopePill.Visible=false;
            if(design.ContainsKey("bg.image") || design.Keys.Any(k=>k.EndsWith(".image",StringComparison.Ordinal)))
            {
                var image=DesignImage(design.Text(prefix+"image",appearance.Background==GridBackgroundKind.Image?design.Text("bg.image"):""));
                backdrop.Appearance=image==null?appearance:appearance with {Background=GridBackgroundKind.Image};
                backdrop.Show(image);
            }
        }
        if(design.Count>0)ShowPage(0);
        surface.Configure(arrangement.Select(item => item is null ? null
                : item.Folder is { } cellFolder ? new GridSurface.Tile(cellFolder.Id, cellFolder.Name, Folder: true)
                : item.Widget is { } widget ? new GridSurface.Tile(widget.Id, WidgetText(profile!, widget), Widget: true,
                    Image: widget.Kind == GridWidgetKind.Image, Width: widget.Width, Height: widget.Height)
                : new GridSurface.Tile(item.Game!.Id, item.Game.Title)).Select((tile,index)=>{
                    if(tile==null || design.Count==0)return tile;
                    string prefix="tile."+DesignGrid.Key(arrangement[index])+".";
                    return tile with { Width=design.Number(prefix+"w",tile.Width,1,4), Height=design.Number(prefix+"h",tile.Height,1,4) };
                }).ToArray(),
            preferences.Navigation, preferences.TileSize, editing);
        var clockTimer = new Godot.Timer { Name = "GridClockTimer", WaitTime = design.ContainsKey("widgets") ? 5 : 15, Autostart = true };
        void Tick()
        {
            clock.Text = DateTime.Now.ToString("t", PlayCulture()) + "  ·  " + DateTime.Now.ToString("ddd d MMM", PlayCulture());
            if (byWidget.Values.Any(widget => widget.Kind == GridWidgetKind.Clock || widget.Id<0))
                surface.RefreshWidgets();
        }
        clockTimer.Timeout += () =>
        {
            Tick();
            Arrange();
        };
        browser.AddChild(clockTimer);
        Tick();

        // ---- The selected item: presentation, name and background ----
        var debounce = new Godot.Timer { Name = "GridPresentationDelay", WaitTime = 0.09, OneShot = true };
        browser.AddChild(debounce);
        GameEntry? pending = null;
        GridFolder? pendingFolder = null;
        int lastSlot = -1;
        void ShowSelection(int slot)
        {
            lastSlot = slot;
            pending = null;
            pendingFolder = null;
            chips.GetChildren().ToList().ForEach(child =>
            {
                chips.RemoveChild(child);
                child.QueueFree();
            });
            if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game))
            {
                title.Text = game.Title;
                caption.Text = samples ? T("Juego de ejemplo", "Sample game") : game.Edition.Length == 0 ? game.Platform : $"{game.Platform} · {game.Edition}";
                pending = game;
            }
            else if (surface.FolderAt(slot) is { } folderId && byFolder.TryGetValue(folderId, out var cellFolder))
            {
                title.Text = cellFolder.Name;
                caption.Text = FolderCaption(profile!, cellFolder);
                pendingFolder = cellFolder;
            }
            else if (surface.WidgetAt(slot) is { } widgetId && byWidget.TryGetValue(widgetId, out var widget))
            {
                title.Text = widget.Kind is GridWidgetKind.App or GridWidgetKind.Music ? surface.TileNode(slot)?.Title ?? WidgetName(widget.Kind) : WidgetName(widget.Kind);
                caption.Text = WidgetCaption(widget);
            }
            else
            {
                title.Text = T("Hueco libre", "Empty cell");
                caption.Text = surface.Holding is null ? "" : T("Confirma para mover aquí", "Confirm to move it here");
            }
            // Screen readers name the selected cell.
            surface.AccessibilityName = caption.Text.Length > 0 ? $"{title.Text}, {caption.Text}" : title.Text;
            if (!presentationShown)
                Callable.From(Arrange).CallDeferred();
            if (caption.Text.Length > 0 && presentationShown)
                AddChip(caption.Text);
            // Artwork and statistics wait until the selection rests, so holding a direction stays smooth.
            debounce.Start(reduce ? 0.02 : 0.09);
        }

        void AddChip(string text, string? icon = null)
        {
            var chip = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
            var box = new StyleBoxFlat { BgColor = dark ? new Color(1, 1, 1, 0.14f) : new Color(1, 1, 1, 0.82f), ShadowColor = new Color(0, 0, 0, 0.06f), ShadowSize = 4 };
            box.SetCornerRadiusAll(40);
            box.ContentMarginLeft = box.ContentMarginRight = 16;
            box.ContentMarginTop = box.ContentMarginBottom = 4;
            chip.AddThemeStyleboxOverride("normal", box);
            chip.AddThemeColorOverride("font_color", ink);
            chip.AddThemeFontOverride("font", GridFont(600));
            chips.AddChild(chip);
            chips.AddThemeConstantOverride("h_separation", 10);
            chips.AddThemeConstantOverride("v_separation", 8);
            Callable.From(Arrange).CallDeferred();
        }

        debounce.Timeout += () =>
        {
            if (pending is { } game)
            {
                if (!samples && profile is not null)
                {
                    var stats = _database.Sessions.Get(profile.Id, game.Id);
                    if (stats.Observed > TimeSpan.Zero)
                        AddChip(T("Jugado: ", "Played: ") + FormatPlayTime(stats.Observed));
                    if (stats.LastLaunched is { } last)
                        AddChip(T("Última vez: ", "Last played: ") + last.ToLocalTime().ToString("d MMM yyyy", PlayCulture()));
                    var metadata = _database.Metadata.GetDetails(game.Id);
                    string facts = string.Join(" · ", new[] { metadata.ReleaseYear, metadata.Genre.Split(',', ';')[0].Trim() }.Where(value => value.Length > 0));
                    if (facts.Length > 0 && presentationShown)
                        AddChip(facts);
                    if (game.Availability == GameAvailability.NotInstalled)
                        AddChip(T("No instalado", "Not installed"));
                }
                if (samples)
                    return;
                RequestGameArt(profile, game.Id, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card], 1920, (texture, _) =>
                {
                    if (!IsInstanceValid(hero) || pending?.Id != game.Id)
                        return;
                    hero.Show(texture);
                    if (appearance.Background == GridBackgroundKind.Game)
                        backdrop.Show(texture);
                });
                RequestGameArt(profile, game.Id, [ResourceKind.Logo], 1024, (texture, _) =>
                {
                    if (!IsInstanceValid(logo) || pending?.Id != game.Id)
                        return;
                    logo.Texture = texture;
                    logo.Visible = texture is not null && presentationShown;
                    Arrange();
                });
            }
            else
            {
                hero.Show(null);
                logo.Texture = null;
                logo.Visible = false;
                if (appearance.Background == GridBackgroundKind.Game)
                    backdrop.Show(null);
                if (pendingFolder is { } shownFolder && GamesOf(shownFolder).FirstOrDefault() is { } firstGame)
                    RequestGameArt(profile, firstGame.Id, [ResourceKind.Background, ResourceKind.Screenshot], 1920, (texture, _) =>
                    {
                        if (IsInstanceValid(hero) && pendingFolder?.Id == shownFolder.Id)
                            hero.Show(texture);
                    });
            }
        };
        surface.Focused += ShowSelection;

        // ---- Folders opened inside the grid ----
        GridFolder? expanded = null;
        IReadOnlyList<GameEntry> expandedGames = [];
        surface.BandBinder = (tile, cell) =>
        {
            if (expandedGames.FirstOrDefault(game => game.Id == cell.Id) is { } game)
                BindGameTile(tile, game, profile, appearance, icons);
        };
        surface.BandFocused += index =>
        {
            if (index < expandedGames.Count)
            {
                var game = expandedGames[index];
                title.Text = game.Title;
                pending = game;
                pendingFolder = null;
                chips.GetChildren().ToList().ForEach(child =>
                {
                    chips.RemoveChild(child);
                    child.QueueFree();
                });
                if (presentationShown)
                    AddChip(game.Platform);
                debounce.Start(reduce ? 0.02 : 0.09);
            }
        };
        surface.BandActivated += index =>
        {
            if (index < expandedGames.Count)
                LaunchFromGrid(expandedGames[index]);
        };
        surface.BandClosed += () =>
        {
            expanded = null;
            expandedGames = [];
        };

        void OpenFolder(GridFolder item, Control opener)
        {
            string prefix="tile.f"+item.Id+".";
            var open = (GridFolderOpen)design.Number(prefix+"open",(int)item.Open,0,2);
            if (open == GridFolderOpen.Inline)
            {
                expanded = item;
                expandedGames = GamesOf(item);
                foreach (var game in expandedGames)
                    byId.TryAdd(game.Id, game);
                if(!reduce && design.ContainsKey(prefix+"animation") && design.Text(prefix+"animation")=="0")
                {
                    surface.Modulate=Colors.White with {A=0.35f};
                    surface.CreateTween().TweenProperty(surface,"modulate:a",1f,0.18);
                }
                surface.ExpandFolder(surface.SlotOf(tile => tile.Folder && tile.Id == item.Id),
                    expandedGames.Select(game => new GridSurface.Tile(game.Id, game.Title)).ToArray());
                return;
            }
            sounds.Play(GridSounds.Cue.Open);
            OpenGridFolder(profile!, item, opener);
        }

        // ---- Launching, with the game's logo for a moment ----
        void LaunchFromGrid(GameEntry game)
        {
            if (Designing || samples || profile is null)
                return;
            sounds.Play(GridSounds.Cue.Launch);
            var opener = GetViewport().GuiGetFocusOwner() ?? surface;
            bool installing = game.Availability == GameAvailability.NotInstalled;
            var curtain = installing ? null : LaunchCurtain(root, game, profile, appearance, reduce, dark);
            // The curtain never delays the launch: the game starts on the next frame.
            Callable.From(() =>
            {
                if (!IsInstanceValid(surface))
                    return;
                PlayGame(profile, game, opener, launchStatus, () => { });
                curtain?.Invoke(_gameRunning);
            }).CallDeferred();
        }

        // ---- Initial selection ----
        int initialSlot = slot;
        if (initialSlot < 0 && selectedFolder != 0)
            initialSlot = surface.SlotOf(tile => tile.Folder && tile.Id == selectedFolder);
        else if (initialSlot < 0 && selected != 0)
            initialSlot = surface.SlotOf(tile => tile.Kind == GridTileKind.Game && tile.Id == selected);
        if (initialSlot < 0)
            initialSlot = surface.SlotOf(_ => true);
        Control? initialTile = null;
        if (hasItems || editing)
        {
            initialTile = surface;
            Callable.From(() =>
            {
                if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                    return;
                if (page > 0 && selected == 0 && selectedFolder == 0)
                    surface.SelectPage(page);
                else if (initialSlot >= 0)
                    surface.Select(initialSlot);
                if (surface.SelectedSlot is int slot)
                    ShowSelection(slot);
                if (Designing && !_colourOpen && _tools is { } && !_onCanvas && !_comparing && !_cleanPreview && _section is "tiles" or "pages" or "widgets")
                    DrawTools();
            }).CallDeferred();
            if (initialSlot >= 0)
            {
                lastSlot = initialSlot;
                if (initialSlot < arrangement.Count && arrangement[initialSlot]?.Game is { } start)
                {
                    title.Text = start.Title;
                    pending = start;
                }
            }
        }
        else
        {
            title.Text = openFolder is not null ? openFolder.Name : filtered ? T("Colección vacía", "Empty collection") : T("Biblioteca vacía", "Library is empty");
            // R16: the empty state in the Grid's own pills, saying where games come from.
            if (openFolder is null)
                AddChip(filtered ? T("Ningún juego en esta vista", "No games in this view")
                    : T("Añade juegos en Menú › Biblioteca de juegos", "Add games in Menu › Game library"));
        }
        Callable.From(Arrange).CallDeferred();

        if (!preview)
        {
            _inspect = Inspect;
            Func<Control, InterfaceActionSet> gridActions = opener => GridActions(opener);
            void GridVideos(Control opener)
            {
                if (!byId.TryGetValue(SelectedGame(), out var watched))
                    return;
                var mode = appearance.Trailer;
                if (mode == GridTrailerMode.Presentation && !(presentationShown && hero.Visible))
                    mode = GridTrailerMode.Window;
                ShowVideoPicker(profile!, watched, opener, video => PlayVideo(profile!, video,
                        mode switch
                        {
                            GridTrailerMode.FullScreen => VideoSurface.FullScreen,
                            GridTrailerMode.Presentation => VideoSurface.Embedded,
                            _ => VideoSurface.Window
                        }, opener,
                        region: mode == GridTrailerMode.Presentation ? () => hero.GetGlobalRect() : null),
                    () => ShowGameVideos(profile!, watched, () => ShowGrid(profile!, -1, watched.Id)));
            }
            // On a light background the control hints turn dark, so they stay readable over the Grid.
            // Over a picture they keep the light text with a shadow, which reads over light and dark images alike.
            if (appearance.Background is GridBackgroundKind.Image or GridBackgroundKind.Game && !highContrast)
                _style = _style with { HintShadow = true, HintBackground = new Color(0, 0, 0, 0.45f) };
            else if (!dark)
                _style = _style with { Text = new Color("#2b3448"), TextDim = new Color("#5b667c"), HintKey = new Color("#2b3448"),
                    HintBackground = new Color(1, 1, 1, 0.75f), HintShadow = false };
            RegisterInterface(new InterfaceContext(profile!, LauncherInterface.Grid, surface,
                () => byId.TryGetValue(SelectedGame(), out var chosen) ? chosen : null,
                () => byId.ContainsKey(SelectedGame()),
                OpenDetails,
                () =>
                {
                    long game = SelectedGame();
                    long selectedFolderId = surface.SelectedSlot is int at ? surface.FolderAt(at) ?? 0 : 0;
                    return () => ShowGrid(profile!, -1, game, folder: openFolder?.Id ?? 0, selectedFolder: game == 0 ? selectedFolderId : 0);
                })
            {
                Play = () =>
                {
                    if (byId.TryGetValue(SelectedGame(), out var game))
                        LaunchFromGrid(game);
                },
                Videos = GridVideos,
                InterfaceActions = gridActions
            });
            // While the layout is edited, the options shortcut goes straight to the editing tools.
            if (editing)
                _viewOptions = _interfaceOptions;
            surface.Activated += slot =>
            {
                if(Designing)return;
                if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game))
                    LaunchFromGrid(game);
                else if (surface.FolderAt(slot) is { } folderId && byFolder.TryGetValue(folderId, out var cellFolder))
                    OpenFolder(cellFolder, surface);
                else if (surface.WidgetAt(slot) is { } widgetId && byWidget.TryGetValue(widgetId, out var widget))
                    ActivateWidget(widget);
            };
            surface.MoveRequested += (fromSlot, toCell) =>
            {
                long moved = surface.GameAt(fromSlot) ?? 0;
                long movedFolder = surface.FolderAt(fromSlot) ?? 0;
                long movedWidget = surface.WidgetAt(fromSlot) ?? 0;
                var (tx, ty) = surface.Plan.CellOf(toCell);
                int target = surface.Plan.ItemAt(tx, ty);
                if(Designing)
                {
                    MoveDesignCell(fromSlot,toCell,target<0?-1:surface.Plan.Slots[target],surface.LongDrop);
                    return;
                }
                // A game dropped on a manual folder goes inside it.
                if (moved != 0 && target >= 0 && surface.FolderAt(surface.Plan.Slots[target]) is { } into && byFolder.TryGetValue(into, out var intoFolder)
                    && !intoFolder.Automatic)
                {
                    _database.GridLayouts.AddToFolder(profile!.Id, intoFolder.Id, moved);
                    sounds.Play(GridSounds.Cue.Confirm);
                    ShowGrid(profile!, -1, 0, selectedFolder: intoFolder.Id);
                    return;
                }
                if (surface.PlacementAfterMove(fromSlot, toCell) is not { } placement)
                {
                    sounds.Play(GridSounds.Cue.Edge);
                    ShowGrid(profile!, -1, moved, selectedFolder: movedFolder);
                    return;
                }
                _database.GridLayouts.SavePlaced(profile!.Id, arrangement, placement);
                if (movedWidget != 0)
                    ShowGrid(profile!, slot: placement.First(cell => cell.Slot == fromSlot).Cell);
                else
                    ShowGrid(profile!, -1, moved, selectedFolder: movedFolder);
            };
        }
        return initialTile;

        long SelectedGame()
        {
            if (surface.FolderExpanded && surface.FocusedBand is int band && band < expandedGames.Count)
                return expandedGames[band].Id;
            return (surface.SelectedSlot ?? (lastSlot >= 0 ? lastSlot : null)) is int slot ? surface.GameAt(slot) ?? 0 : 0;
        }

        void ActivateWidget(GridWidget widget)
        {
            if(widget.Id<0)
            {
                if(surface.SelectedSlot is int selectedSlot && surface.TileNode(selectedSlot)?.LinkedGame is {} linked){LaunchFromGrid(linked);return;}
                if(design.Text("kind.w"+widget.Id)=="13")
                {
                    var path=design.Text("directory.w"+widget.Id);
                    if(Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\") && Directory.Exists(path))OS.ShellOpen(path);
                    return;
                }
                if(design.Text("kind.w"+widget.Id)=="7")
                {
                    if(_music.Active)_music.Toggle();else ShowMusicQuickMenu(profile!);
                    surface.RefreshWidgets();
                    return;
                }
            }
            switch (widget.Kind)
            {
                case GridWidgetKind.PlayTime:
                    sounds.Play(GridSounds.Cue.Open);
                    ShowStatistics(profile!);
                    break;
                case GridWidgetKind.LastGame when _database.Sessions.History(profile!.Id, limit: 1).FirstOrDefault() is { } last
                    && _database.Library.ListAll(profile.Id).FirstOrDefault(game => game.Id == last.GameId) is { } lastGame:
                    LaunchFromGrid(lastGame);
                    break;
                case GridWidgetKind.App when widget.TargetId("app") is long appId && _database.Apps.Get(appId) is { } app:
                    sounds.Play(GridSounds.Cue.Launch);
                    launchStatus.Text = LaunchExternalApp(app) ?? T($"Se abrió {app.Name}.", $"{app.Name} opened.");
                    break;
                case GridWidgetKind.Music:
                    var tracks = widget.TargetId("album") is long album ? _database.Music.Tracks(album).Select(track => track.Id).ToArray()
                        : widget.TargetId("playlist") is long list ? _database.Music.PlaylistTracks(list).Select(track => track.Id).ToArray() : [];
                    if (tracks.Length > 0)
                    {
                        sounds.Play(GridSounds.Cue.Confirm);
                        _music.Play(tracks);
                        launchStatus.Text = T("Reproduciendo música.", "Playing music.");
                    }
                    break;
            }
        }

        InterfaceActionSet GridActions(Control opener)
        {
            var actions = new List<(string Text, Action Run)>();
            var organize = new List<(string Text, Action Run)>();
            int? focusedSlot = surface.SelectedSlot ?? (lastSlot >= 0 ? lastSlot : null);
            var focusedFolder = focusedSlot is int folderSlot && surface.FolderAt(folderSlot) is { } folderId ? byFolder.GetValueOrDefault(folderId) : null;
            var focusedGame = byId.GetValueOrDefault(SelectedGame());
            var focusedWidget = focusedSlot is int widgetSlot && surface.WidgetAt(widgetSlot) is { } widgetId ? byWidget.GetValueOrDefault(widgetId) : null;
            actions.Add((T("Personalizar Cuadrícula", "Customise the Grid"), () => ShowGridView(profile!, opener, () => Reopen(SelectedGame()))));
            if (hasItems)
                actions.Add((presentationShown ? T("Cambiar a cuadrícula completa", "Switch to the full grid") : T("Mostrar la presentación superior", "Show the presentation on top"),
                    () =>
                    {
                        _database.Collections.SaveGridPreferences(profile!.Id, preferences with
                        {
                            Appearance = appearance with { Distribution = presentationShown ? GridDistribution.Full : GridDistribution.Presentation }
                        });
                        Reopen(SelectedGame());
                    }));
            if (focusedFolder is {Id:<0} extra)
                actions.Insert(0,(T("Abrir carpeta","Open folder"),()=>OpenFolder(extra,opener)));
            if (focusedFolder is {Id:>0})
            {
                actions.Insert(0, (T("Abrir carpeta", "Open folder"), () => OpenFolder(focusedFolder, opener)));
                actions.Add((T("Editar carpeta", "Edit folder"), () => ShowGridFolderEditor(profile!, focusedFolder, opener, null, null,
                    _ => ShowGrid(profile!, -1, 0, selectedFolder: focusedFolder.Id))));
                actions.Add((T("Eliminar carpeta", "Delete folder"), () => ConfirmDataChange(T("¿Eliminar la carpeta?", "Delete the folder?"),
                    focusedFolder.Automatic ? T("Los juegos no se modifican.", "Games are not changed.")
                        : T("Sus juegos volverán a la cuadrícula.", "Its games return to the grid."),
                    T("Eliminar", "Delete"), () =>
                    {
                        _database.GridLayouts.DeleteFolder(profile!.Id, focusedFolder.Id);
                        ShowGrid(profile!);
                    })));
            }
            if (focusedWidget is {Id:>0})
            {
                var sizes = GridWidget.Sizes(focusedWidget.Kind);
                if (sizes.Count > 1)
                {
                    int current = Math.Max(0, sizes.ToList().IndexOf((focusedWidget.Width, focusedWidget.Height)));
                    var next = sizes[(current + 1) % sizes.Count];
                    actions.Add((T($"Tamaño del widget: {next.Width}×{next.Height}", $"Widget size: {next.Width}×{next.Height}"), () =>
                    {
                        _database.GridLayouts.ResizeWidget(profile!.Id, focusedWidget.Id, next.Width, next.Height);
                        ShowGrid(profile!, slot: focusedSlot ?? -1);
                    }));
                }
                actions.Add((T("Quitar widget", "Remove widget"), () =>
                {
                    _database.GridLayouts.DeleteWidget(profile!.Id, focusedWidget.Id);
                    ShowGrid(profile!);
                }));
            }
            if (focusedGame is not null)
                organize.Add((T("Icono en la Cuadrícula…", "Icon in the Grid…"), () => ShowGridGameIcon(profile!, focusedGame, opener, () => Reopen(focusedGame.Id))));
            if (openFolder is { Automatic: false } && focusedGame is not null)
                organize.Add((T("Sacar de la carpeta", "Take out of the folder"), () =>
                {
                    TakeOutOfDesignFolder(openFolder.Id, focusedGame.Id);
                    ShowGrid(profile!, -1, 0, folder: openFolder.Id);
                }));
            if (expanded is { Automatic: false } inline && focusedGame is not null && surface.FolderExpanded)
                organize.Add((T("Sacar de la carpeta", "Take out of the folder"), () =>
                {
                    TakeOutOfDesignFolder(inline.Id, focusedGame.Id);
                    ShowGrid(profile!, -1, focusedGame.Id);
                }));
            if (openFolder is not null)
                actions.Add((T("Volver a la cuadrícula", "Back to the grid"), () => ShowGrid(profile!, -1, 0, selectedFolder: openFolder.Id)));
            if (freeLayout)
            {
                if (focusedGame is not null && manualFolders.Length > 0 && !surface.FolderExpanded)
                    organize.Add((T("Mover a carpeta", "Move to folder"), () => ShowMoveToFolder(profile!, focusedGame, manualFolders, opener,
                        () => ShowGrid(profile!))));
                actions.Add((T("Añadir widget o acceso directo", "Add a widget or shortcut"), () => ShowAddWidget(profile!, opener, PlacedArrangement(),
                    editing ? surface.SelectedCell : null, id => ShowGrid(profile!))));
                actions.Add((T("Nueva carpeta", "New folder"), () => ShowGridFolderEditor(profile!, null, opener, PlacedArrangement(),
                    editing ? surface.SelectedCell : null, id => ShowGrid(profile!, -1, 0, selectedFolder: id))));
            }
            if (openFolder is null)
                actions.Add((T("Colección", "Collection"), () => ShowGridCollection(profile!, opener, () => ShowGrid(profile!))));
            if (editing)
            {
                int? cell = surface.SelectedCell;
                if (cell is int at)
                    actions.Add((T("Insertar hueco aquí", "Insert gap here"), () => EditLayout(placed => _database.GridLayouts.InsertGap(profile!.Id, placed, at), at)));
                if (cell is int gap && surface.SelectedSlot is int selectedSlot && surface.GameAt(selectedSlot) is null && surface.FolderAt(selectedSlot) is null
                    && surface.WidgetAt(selectedSlot) is null)
                    actions.Add((T("Quitar este hueco", "Remove this gap"), () => EditLayout(placed =>
                    {
                        if (gap < placed.Count && placed[gap] is null)
                            _database.GridLayouts.RemoveGap(profile!.Id, placed, gap);
                    }, gap)));
                actions.Add((T("Restablecer diseño", "Reset layout"), () => ConfirmDataChange(T("¿Restablecer el diseño?", "Reset the layout?"),
                    T("Los juegos volverán al orden alfabético y se quitarán los huecos.", "Games return to alphabetical order and gaps are removed."),
                    T("Restablecer", "Reset"), () => EditLayout(_ => _database.GridLayouts.Reset(profile!.Id), 0))));
                actions.Add((T("Terminar edición", "Finish editing"), () =>
                {
                    _gridEditing = false;
                    ShowGrid(profile!, -1, SelectedGame());
                }));
            }
            else if (freeLayout && hasItems)
                actions.Add((T("Editar diseño", "Edit layout"), () =>
                {
                    if(design.ContainsKey("layout") || design.ContainsKey("folders") || design.ContainsKey("widgets")){BeginDesign();return;}
                    _gridEditing = true;
                    sounds.Play(GridSounds.Cue.Open);
                    long game = SelectedGame();
                    long currentFolder = surface.SelectedSlot is int at ? surface.FolderAt(at) ?? 0 : 0;
                    ShowGrid(profile!, -1, game, selectedFolder: game == 0 ? currentFolder : 0);
                }));
            return new InterfaceActionSet(actions, organize);
        }

        // The layout exactly as seen, saved before an edit, so slots and on-screen cells are the same.
        IReadOnlyList<GridItem?> PlacedArrangement()
        {
            if (!freeLayout || profile is null)
                return arrangement;
            if(design.ContainsKey("widgets") || design.ContainsKey("folders") || design.ContainsKey("layout"))
                return _database.GridLayouts.Arrange(profile.Id,games);
            var placed = surface.PlacedCells();
            if (placed.All(cell => cell.Slot == cell.Cell))
                return arrangement;
            _database.GridLayouts.SavePlaced(profile.Id, arrangement, placed);
            return _database.GridLayouts.Arrange(profile.Id, games);
        }

        void Reopen(long game) => ShowGrid(profile!, -1, game, folder: openFolder?.Id ?? 0);

        void EditLayout(Action<IReadOnlyList<GridItem?>> change, int cell)
        {
            change(PlacedArrangement());
            ShowGrid(profile!, slot: cell);
        }

        void OpenDetails()
        {
            if (byId.TryGetValue(SelectedGame(), out var game))
                ShowMetadata(profile!, game, () => Reopen(game.Id));
        }

        void Inspect()
        {
            if (byId.TryGetValue(SelectedGame(), out var game))
                ShowInspection(profile!, game, surface);
        }
    }

    /// <summary>A rounded pill for the Grid's small labels (clock, name, status).</summary>
    private static string Shorten(string text, int limit) => text.Length <= limit ? text : text[..(limit - 1)].TrimEnd() + "…";

    private static PanelContainer Pill(string name, bool dark, bool accent = false)
    {
        var pill = new PanelContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        var box = new StyleBoxFlat
        {
            BgColor = accent ? new Color("5b6cf0") : dark ? new Color(1, 1, 1, 0.12f) : new Color(1, 1, 1, 0.88f),
            ShadowColor = new Color(0.1f, 0.15f, 0.3f, 0.12f), ShadowSize = 8, ShadowOffset = new Vector2(0, 2), AntiAliasing = true
        };
        box.SetCornerRadiusAll(60);
        box.ContentMarginLeft = box.ContentMarginRight = 26;
        box.ContentMarginTop = box.ContentMarginBottom = 8;
        pill.AddThemeStyleboxOverride("panel", box);
        return pill;
    }

    /// <summary>
    /// The launch curtain: the game's artwork and logo fade in over the Grid for a moment. It is shown at once and never
    /// holds the launch; when the game does not start (a store, an error) it leaves immediately.
    /// </summary>
    private Action<bool>? LaunchCurtain(Control root, GameEntry game, LauncherProfile profile, GridAppearance appearance, bool reduce, bool dark)
    {
        var curtain = new GridHero { Name = "GridLaunchCurtain", Fade = new Color(appearance.Color), Dark = dark, Full = true, ReduceMotion = true,
            MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0) };
        root.AddChild(curtain);
        // Anchored to the whole Grid, so it follows a window that changes size while the game starts.
        curtain.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var logo = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        curtain.AddChild(logo);
        logo.Position = root.Size * new Vector2(0.25f, 0.3f);
        logo.Size = root.Size * new Vector2(0.5f, 0.4f);
        var name = new Label { Text = game.Title, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, Position = logo.Position, Size = logo.Size };
        name.AddThemeFontOverride("font", GridFont());
        name.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(40, root.Size.Y * 0.06f));
        name.AddThemeColorOverride("font_color", dark ? Colors.White : new Color("26304a"));
        curtain.AddChild(name);
        RequestGameArt(profile, game.Id, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card], 1920, (texture, _) =>
        {
            if (IsInstanceValid(curtain))
                curtain.Show(texture);
        });
        RequestGameArt(profile, game.Id, [ResourceKind.Logo], 1024, (texture, _) =>
        {
            if (!IsInstanceValid(curtain) || texture is null)
                return;
            logo.Texture = texture;
            name.Visible = false;
        });
        var show = curtain.CreateTween();
        show.TweenProperty(curtain, "modulate:a", 1f, reduce ? 0.01 : 0.18);
        if (!reduce)
            show.Parallel().TweenProperty(logo, "scale", Vector2.One, 0.45).From(new Vector2(0.92f, 0.92f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        logo.PivotOffset = logo.Size / 2;
        return started =>
        {
            if (!IsInstanceValid(curtain))
                return;
            var hide = curtain.CreateTween();
            hide.TweenInterval(started ? 1.6 : 0.05);
            hide.TweenProperty(curtain, "modulate:a", 0f, reduce ? 0.01 : 0.35);
            hide.TweenCallback(Callable.From(curtain.QueueFree));
        };
    }
}

/// <summary>
/// The presentation of the selected game (R3, distribution A): its artwork bleeds to the edges and fades into the Grid
/// background at the foot and behind the text, so it never looks like a picture inside a box. Pictures cross-fade.
/// </summary>
public partial class GridHero : Control
{
    private Texture2D? _current;
    private Texture2D? _previous;
    private float _blend = 1;
    private Tween? _fade;

    /// <summary>The background colour the picture fades into.</summary>
    public Color Fade { get; set; } = new("eef2f8");
    public bool Dark { get; set; }
    /// <summary>Covers the whole area without the side wash (the launch curtain).</summary>
    public bool Full { get; set; }
    public bool ReduceMotion { get; set; }
    public Texture2D? Picture => _current;

    public GridHero() => MouseFilter = MouseFilterEnum.Ignore;

    public void Show(Texture2D? picture)
    {
        if (picture == _current)
            return;
        _previous = _current;
        _current = picture;
        _fade?.Kill();
        if (ReduceMotion)
        {
            _blend = 1;
            QueueRedraw();
            return;
        }
        _blend = 0;
        _fade = CreateTween();
        _fade.TweenMethod(Callable.From<float>(value =>
        {
            _blend = value;
            QueueRedraw();
        }), 0f, 1f, 0.28);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    public override void _Draw()
    {
        var area = new Rect2(Vector2.Zero, Size);
        if (Full)
            DrawRect(area, Fade);
        if (_previous is not null && _blend < 1)
            DrawTextureRectRegion(_previous, area, GridTile.Cover(_previous, area.Size), new Color(1, 1, 1, 1 - _blend));
        if (_current is not null)
            DrawTextureRectRegion(_current, area, GridTile.Cover(_current, area.Size), new Color(1, 1, 1, _blend));
        var clear = new Color(Fade, 0);
        if (Full)
        {
            DrawRect(area, new Color(Fade, 0.35f));
            return;
        }
        // A wash behind the text on the left, light or dark like the background, so the name always reads.
        float wash = Size.X * 0.62f;
        DrawPolygon([Vector2.Zero, new Vector2(wash, 0), new Vector2(wash, Size.Y), new Vector2(0, Size.Y)],
            [new Color(Fade, 0.86f), clear, clear, new Color(Fade, 0.86f)]);
        // The foot fades completely into the background, where the grid begins.
        float start = Size.Y * 0.5f;
        DrawPolygon([new Vector2(0, start), new Vector2(Size.X, start), Size, new Vector2(0, Size.Y)], [clear, clear, Fade, Fade]);
        // A light veil at the top keeps the clock and the pills readable.
        DrawPolygon([Vector2.Zero, new Vector2(Size.X, 0), new Vector2(Size.X, Size.Y * 0.18f), new Vector2(0, Size.Y * 0.18f)],
            [new Color(Fade, 0.45f), new Color(Fade, 0.45f), clear, clear]);
    }
}
