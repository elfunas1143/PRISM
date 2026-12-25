using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Community content (phase 11): installing, enabling and removing local packages, choosing their models and
/// templates, applying their materials, rendering their declarative widgets and the widget editor.
/// </summary>
public partial class ProfilesScreen
{
    private readonly Dictionary<string, SubViewport> _packageWidgets = [];
    private Node? _packageWidgetHost;

    private string ResourceTypeName(string type) => type switch
    {
        PackageResourceType.Model => T("Modelo de caja", "Case model"),
        PackageResourceType.Television => T("Televisor", "Television"),
        PackageResourceType.Turntable => T("Tornamesa", "Turntable"),
        PackageResourceType.Template => T("Plantilla", "Template"),
        PackageResourceType.Widget => T("Widget", "Widget"),
        PackageResourceType.Material => T("Material", "Material"),
        _ => T("Decoración", "Decoration")
    };

    /// <summary>Installs the official packages shipped next to the program when they are missing or newer.</summary>
    private void InstallOfficialPackages()
    {
        // Suspended community content installs nothing on start; packages already installed are kept.
        if (!LauncherFeatures.CommunityContent)
            return;
        string folder = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "packages");
        if (!Directory.Exists(folder))
            return;
        foreach (string file in Directory.EnumerateFiles(folder, "*" + PackageStore.Extension))
        {
            try
            {
                var manifest = _database.Packages.Inspect(file);
                if (_database.Packages.Get(manifest.Id) is { } installed
                    && System.Version.Parse(installed.Manifest.Version) >= System.Version.Parse(manifest.Version))
                    continue;
                _database.Packages.Install(file, official: true);
                GD.Print($"Official package installed: {manifest.Id} {manifest.Version}.");
            }
            catch (Exception error) when (error is PackageRejectedException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                GD.PushWarning($"Official package skipped ({Path.GetFileName(file)}: {error.Message}).");
            }
        }
    }

    // --- Declarative widgets ------------------------------------------------------------------------------------

    private static readonly (string Key, string Spanish, string English)[] WidgetBindingNames =
    [
        ("time", "Hora", "Time"), ("date", "Fecha", "Date"), ("weekday", "Día de la semana", "Weekday"), ("profile", "Perfil", "Profile"),
        ("last_game", "Último juego", "Last game"), ("play_time", "Tiempo jugado", "Play time"), ("games", "Número de juegos", "Number of games"),
        ("battery", "Batería", "Battery"), ("music", "Música actual", "Current music")
    ];

    /// <summary>The values a widget text can show. Only the ones the text uses are computed.</summary>
    private Dictionary<string, string> WidgetValues(string text)
    {
        var values = new Dictionary<string, string>();
        var now = DateTime.Now;
        var profile = _store.GetActiveProfile();
        bool Uses(string key) => text.Contains("{" + key + "}", StringComparison.Ordinal);
        if (Uses("time")) values["time"] = now.ToString("t", PlayCulture());
        if (Uses("date")) values["date"] = now.ToString("d MMM yyyy", PlayCulture());
        if (Uses("weekday")) values["weekday"] = now.ToString("dddd", PlayCulture());
        if (Uses("profile")) values["profile"] = profile?.Name ?? "";
        if (profile is not null && Uses("last_game"))
            values["last_game"] = _database.Sessions.History(profile.Id, limit: 1).FirstOrDefault()?.Title ?? T("Todavía no hay partidas", "No sessions yet");
        if (profile is not null && Uses("play_time"))
            values["play_time"] = FormatPlayTime(TimeSpan.FromTicks(_database.Sessions.ByPlatform(profile.Id).Sum(platform => platform.Observed.Ticks)));
        if (profile is not null && Uses("games"))
            values["games"] = _database.Library.ListAll(profile.Id).Count.ToString(PlayCulture());
        if (Uses("battery"))
        {
            try
            {
                values["battery"] = _windows.Snapshot().BatteryPercent is { } battery ? $"{battery} %" : T("Sin batería", "No battery");
            }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                values["battery"] = "—";
            }
        }
        if (Uses("music")) values["music"] = _music.Track?.Title ?? T("Sin música", "No music");
        return values;
    }

    /// <summary>
    /// Builds a declarative widget as plain controls: a background, rectangles, texts and images from the package.
    /// Texts refresh every second; nothing else runs.
    /// </summary>
    private Control BuildWidgetView(WidgetDefinition widget, Func<string, string?> file)
    {
        var size = new Vector2(widget.Width, widget.Height);
        var root = new Panel { Name = "PackageWidget", Size = size, CustomMinimumSize = size, ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Color.FromHtml(widget.Background) });
        var texts = new List<(Label Label, string Template)>();
        int index = 0;
        foreach (var element in widget.Elements)
        {
            Control node;
            var color = element.Color is { } html ? Color.FromHtml(html) : Colors.White;
            switch (element.Type)
            {
                case "rect":
                    var panel = new Panel();
                    var style = new StyleBoxFlat { BgColor = color };
                    style.SetCornerRadiusAll(element.Radius);
                    panel.AddThemeStyleboxOverride("panel", style);
                    node = panel;
                    break;
                case "image":
                    node = new TextureRect
                    {
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        Texture = element.File is { } name && file(name) is { } path ? LoadWidgetImage(path) : null
                    };
                    break;
                default:
                    var label = new Label
                    {
                        HorizontalAlignment = element.Align switch { "center" => HorizontalAlignment.Center, "right" => HorizontalAlignment.Right, _ => HorizontalAlignment.Left },
                        VerticalAlignment = VerticalAlignment.Center, ClipText = true, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        Text = WidgetDefinition.Fill(element.Text ?? "", WidgetValues(element.Text ?? ""))
                    };
                    label.AddThemeFontSizeOverride("font_size", element.Size);
                    label.AddThemeColorOverride("font_color", color);
                    texts.Add((label, element.Text ?? ""));
                    node = label;
                    break;
            }
            node.Name = $"WidgetElement{index++}";
            node.MouseFilter = Control.MouseFilterEnum.Ignore;
            node.Position = new Vector2(element.X * widget.Width, element.Y * widget.Height);
            node.Size = new Vector2(element.W * widget.Width, element.H * widget.Height);
            root.AddChild(node);
        }
        if (texts.Any(text => text.Template.Contains('{')))
        {
            var timer = new Godot.Timer { Name = "WidgetRefresh", WaitTime = 1, Autostart = true };
            timer.Timeout += () =>
            {
                foreach (var (label, template) in texts)
                    label.Text = WidgetDefinition.Fill(template, WidgetValues(template));
            };
            root.AddChild(timer);
        }
        return root;
    }

    private static Texture2D? LoadWidgetImage(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (GifDecoder.IsGif(bytes))
            {
                var animation = GifDecoder.Decode(bytes);
                using var frame = Image.CreateFromData(animation.Width, animation.Height, false, Image.Format.Rgba8, animation.Frames[0].Rgba);
                return ImageTexture.CreateFromImage(frame);
            }
            using var image = new Image();
            var loaded = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".png" => image.LoadPngFromBuffer(bytes),
                ".jpg" or ".jpeg" => image.LoadJpgFromBuffer(bytes),
                ".webp" => image.LoadWebpFromBuffer(bytes),
                _ => Error.FileUnrecognized
            };
            return loaded == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>A package widget as a live texture for the grid tiles and the shelf base.</summary>
    private (Texture2D[] Frames, float[] Delays)? RenderPackageWidget(string reference, string path)
    {
        if (_packageWidgets.TryGetValue(reference, out var existing) && IsInstanceValid(existing))
            return ([existing.GetTexture()], [1f]);
        WidgetDefinition widget;
        try
        {
            widget = WidgetDefinition.Parse(File.ReadAllText(path));
        }
        catch (Exception error) when (error is PackageRejectedException or IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Package widget unavailable ({error.Message}).");
            return null;
        }
        if (_packageWidgetHost is null || !IsInstanceValid(_packageWidgetHost))
        {
            _packageWidgetHost = new Node { Name = "PackageWidgets" };
            AddChild(_packageWidgetHost);
        }
        string packageId = reference[PackageStore.MediaPrefix.Length..].Split('/')[0];
        var viewport = new SubViewport
        {
            Name = $"PackageWidget{_packageWidgets.Count}", Size = new Vector2I(widget.Width, widget.Height), TransparentBg = true,
            Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, GuiDisableInput = true
        };
        viewport.AddChild(BuildWidgetView(widget, name => _database.Packages.Resolve(PackageStore.Reference(packageId, name))));
        _packageWidgetHost.AddChild(viewport);
        _packageWidgets[reference] = viewport;
        return ([viewport.GetTexture()], [1f]);
    }

    /// <summary>Forgets rendered package widgets after packages change; the next view renders them again.</summary>
    private void ClearPackageWidgets()
    {
        foreach (var viewport in _packageWidgets.Values.Where(IsInstanceValid))
            viewport.QueueFree();
        _packageWidgets.Clear();
    }

    /// <summary>The package widgets and decorations that can be placed on the grid or the shelf base.</summary>
    private IReadOnlyList<(string Text, string Media)> PlaceablePackageResources() => !LauncherFeatures.CommunityContent ? [] :
    [
        .. _database.Packages.Resources(PackageResourceType.Widget).Select(item =>
            ($"{T("Widget", "Widget")}: {item.Resource.Name ?? item.Resource.File} — {item.Package.Manifest.Name}", PackageStore.Reference(item.Package.Id, item.Resource.File!))),
        .. _database.Packages.Resources(PackageResourceType.Decoration).Select(item =>
            ($"{T("Decoración", "Decoration")}: {item.Resource.Name ?? item.Resource.File} — {item.Package.Manifest.Name}", PackageStore.Reference(item.Package.Id, item.Resource.File!)))
    ];

    // --- Models and templates from packages -----------------------------------------------------------------------

    /// <summary>The GLB/glTF chosen for a slot, loaded; null when nothing is chosen or it cannot be read.</summary>
    private Node3D? LoadPackageModel(string slot)
    {
        if (!LauncherFeatures.CommunityContent
            || _database.Packages.Chosen(slot) is not { } path || new FileInfo(path).Length is 0 or > PackageStore.FileLimit)
            return null;
        var document = new GltfDocument();
        var state = new GltfState();
        if (document.AppendFromFile(path, state) == Error.Ok && document.GenerateScene(state) is Node3D model)
            return model;
        GD.Print($"Package model ignored: {Path.GetFileName(path)} is unreadable.");
        return null;
    }

    /// <summary>The bounds of a model's meshes in its own coordinates.</summary>
    private static Aabb? ModelBounds(Node3D model)
    {
        Aabb? bounds = null;
        foreach (var mesh in FindNodes<MeshInstance3D>(model))
        {
            if (mesh.Mesh is null)
                continue;
            var box = LocalTransform(model, mesh) * mesh.Mesh.GetAabb();
            bounds = bounds is { } current ? current.Merge(box) : box;
        }
        return bounds;
    }

    /// <summary>A template chosen for the virtual case or the booklet: its colours and optional background.</summary>
    private (Color Main, Color Text, Texture2D? Background)? PackageTemplate(string target)
    {
        if (!LauncherFeatures.CommunityContent || !_database.Packages.Choices().TryGetValue("template:" + target, out var choice)
            || _database.Packages.Get(choice.PackageId) is not { Enabled: true } package)
            return null;
        var resource = package.Manifest.Resources.FirstOrDefault(item => item.Type == PackageResourceType.Template && item.For == target
            && item.Key == choice.File);
        if (resource is null || resource.Color is null || resource.TextColor is null)
            return null;
        var background = resource.File is { } file && _database.Packages.Resolve(PackageStore.Reference(package.Id, file)) is { } path ? LoadWidgetImage(path) : null;
        return (Color.FromHtml(resource.Color), Color.FromHtml(resource.TextColor), background);
    }

    // --- Package manager ------------------------------------------------------------------------------------------

    private void ShowPackages(LauncherProfile profile, Control? opener, string? select = null, string? message = null)
    {
        if (!LauncherFeatures.CommunityContent)
            return;
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("Packages", T("Contenido comunitario", "Community content"), opener);
        apply.Hide();
        cancel.Text = T("Cerrar", "Close");
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Paquetes locales de modelos, plantillas, widgets, materiales y decoraciones. Se comprueban antes de instalarse y nunca ejecutan código.",
                "Local packages of models, templates, widgets, materials and decorations. They are checked before installing and never run code.")
        });
        var packages = _database.Packages.List();
        var list = new ItemList { AccessibilityName = T("Paquetes instalados", "Installed packages"), Name = "PackageList", CustomMinimumSize = new Vector2(0, 150), SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var package in packages)
        {
            string text = $"{package.Manifest.Name} {package.Manifest.Version} · {package.Manifest.Author}";
            if (package.Official)
                text += " · " + T("Oficial", "Official");
            if (!package.Enabled)
                text += " · " + T("Desactivado", "Disabled");
            list.AddItem(text);
        }
        body.AddChild(list);
        var details = new Label { Name = "PackageDetails", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(details);
        var status = new Label { Name = "PackageStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = message ?? "" };
        body.AddChild(status);
        var install = new Button { Name = "PackageInstall", Text = T("Instalar paquete…", "Install package…") };
        var toggle = new Button { Name = "PackageToggle" };
        var remove = new Button { Name = "PackageRemove", Text = T("Desinstalar", "Uninstall") };
        var choices = new Button { Name = "PackageChoices", Text = T("Modelos y plantillas…", "Models and templates…") };
        var materials = new Button { Name = "PackageMaterials", Text = T("Materiales del Librero…", "Shelf materials…") };
        var editor = new Button { Name = "PackageWidgetEditor", Text = T("Editor de widgets…", "Widget editor…") };
        foreach (var button in new[] { install, toggle, remove, choices, materials, editor })
            body.AddChild(button);
        InstalledPackage? Selected() => list.GetSelectedItems() is [var index] && index < packages.Count ? packages[index] : null;
        void Refresh()
        {
            var package = Selected();
            toggle.Disabled = remove.Disabled = package is null;
            toggle.Text = package is { Enabled: false } ? T("Activar", "Enable") : T("Desactivar", "Disable");
            editor.Text = package?.Manifest.Resources.Any(resource => resource.Type == PackageResourceType.Widget) == true && package.Id.StartsWith("user.", StringComparison.Ordinal)
                ? T("Editar este widget…", "Edit this widget…") : T("Editor de widgets…", "Widget editor…");
            details.Text = package is null ? T("Todavía no hay paquetes instalados.", "No packages are installed yet.") : PackageSummary(package.Manifest);
        }
        list.ItemSelected += _ => Refresh();
        if (packages.Count > 0)
            list.Select(Math.Max(0, packages.ToList().FindIndex(package => package.Id == select)));
        Refresh();
        install.Pressed += () =>
        {
            dialog.Hide();
            ShowInstallPackage(profile, opener);
        };
        toggle.Pressed += () =>
        {
            if (Selected() is not { } package)
                return;
            try
            {
                _database.Packages.SetEnabled(package.Id, !package.Enabled);
                PackagesChanged(profile);
                // The list opens again at once: the closing one gives up its name first.
                dialog.Name = "PackagesClosing";
                dialog.Hide();
                ShowPackages(profile, opener, package.Id);
            }
            catch (InvalidOperationException)
            {
                status.Text = T("Otros paquetes activos lo necesitan.", "Other enabled packages need it.");
            }
        };
        remove.Pressed += () =>
        {
            if (Selected() is not { } package)
                return;
            if (_database.Packages.Dependents(package.Id) is { Count: > 0 } dependents)
            {
                status.Text = T($"No se puede desinstalar: lo necesita {dependents[0].Manifest.Name}.", $"It cannot be uninstalled: {dependents[0].Manifest.Name} needs it.");
                return;
            }
            dialog.Hide();
            var (confirm, confirmBody, yes, no) = CreatePreferencesDialog("PackageRemoveConfirm", T("Desinstalar paquete", "Uninstall package"), opener);
            yes.Text = T("Desinstalar", "Uninstall");
            confirmBody.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T($"¿Desinstalar {package.Manifest.Name}? Sus modelos, plantillas y widgets dejarán de usarse; las imágenes ya copiadas a tus decoraciones se conservan.",
                    $"Uninstall {package.Manifest.Name}? Its models, templates and widgets will stop being used; images already copied into your decorations are kept.")
            });
            yes.Pressed += () =>
            {
                _database.Packages.Uninstall(package.Id);
                PackagesChanged(profile);
                confirm.Hide();
                ShowPackages(profile, opener, message: T($"Se desinstaló {package.Manifest.Name}.", $"{package.Manifest.Name} was uninstalled."));
            };
            SetPreferencesFocus(yes, no);
            OpenPreferencesDialog(confirm, new Vector2I(480, 260), no);
        };
        choices.Pressed += () =>
        {
            dialog.Hide();
            ShowPackageChoices(profile, opener);
        };
        materials.Pressed += () =>
        {
            dialog.Hide();
            ShowPackageMaterials(profile, opener);
        };
        editor.Pressed += () =>
        {
            var package = Selected();
            dialog.Hide();
            ShowWidgetEditor(profile, opener, package is { } chosen && chosen.Id.StartsWith("user.", StringComparison.Ordinal)
                && chosen.Manifest.Resources.Any(resource => resource.Type == PackageResourceType.Widget) ? chosen : null);
        };
        BaseButton[] route = packages.Count > 0 ? [install, toggle, remove, choices, materials, editor] : [install, choices, materials, editor];
        SetFocusCycle([.. packages.Count > 0 ? new Control[] { list } : [], .. route, cancel]);
        OpenPreferencesDialog(dialog, new Vector2I(620, 640), packages.Count > 0 ? list : install);
    }

    private string PackageSummary(PackageManifest manifest)
    {
        var lines = new List<string>
        {
            $"{manifest.Name} {manifest.Version} — {manifest.Author}",
            $"{T("Licencia", "License")}: {manifest.License}"
        };
        if (manifest.Attribution is { Length: > 0 } attribution)
            lines.Add($"{T("Atribución", "Attribution")}: {attribution}");
        if (manifest.Description is { Length: > 0 } description)
            lines.Add(description);
        lines.Add($"{T("Contenido", "Contents")}: " + string.Join(", ", manifest.Resources.GroupBy(resource => resource.Type)
            .Select(group => $"{ResourceTypeName(group.Key)} × {group.Count()}")));
        if (manifest.Dependencies is { Count: > 0 } dependencies)
            lines.Add($"{T("Necesita", "Needs")}: " + string.Join(", ", dependencies.Select(dependency => $"{dependency.Id} {dependency.Version}")));
        return string.Join("\n", lines);
    }

    /// <summary>Package changes reach the open interface: rendered widgets and models are built again.</summary>
    private void PackagesChanged(LauncherProfile profile)
    {
        ClearPackageWidgets();
        switch (_interfaceBrowser?.Name.ToString())
        {
            case "GridBrowser": ShowGrid(profile); break;
            case "ShelfBrowser": ShowShelf(profile); break;
            case "XmbBrowser": ShowXmb(profile); break;
            case "PanelBrowser": ShowPanel(profile); break;
            case "WiiBrowser": ShowWii(profile); break;
            case "SpiralBrowser": ShowSpiral(profile); break;
            case "ConsoleBrowser" when _consoleDeck is { } console: ShowConsole(profile, console.Type); break;
        }
    }

    private void ShowInstallPackage(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("PackageInstall", T("Instalar paquete", "Install package"), opener);
        apply.Text = T("Instalar", "Install");
        apply.Disabled = true;
        var path = AddTextField(T($"Paquete ({PackageStore.Extension} o .zip)", $"Package ({PackageStore.Extension} or .zip)"), "", 1000, body);
        path.Name = "PackagePath";
        var browse = new Button { Name = "PackageBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.plpack,*.zip", T("Paquetes", "Packages"));
        body.AddChild(browse);
        var inspect = new Button { Name = "PackageInspect", Text = T("Comprobar", "Check") };
        body.AddChild(inspect);
        var status = new Label { Name = "PackageInstallStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        string? checkedPath = null;
        path.TextChanged += _ =>
        {
            checkedPath = null;
            apply.Disabled = true;
        };
        inspect.Pressed += () =>
        {
            try
            {
                var manifest = _database.Packages.Inspect(path.Text.Trim().Trim('"'));
                checkedPath = path.Text.Trim().Trim('"');
                string update = _database.Packages.Get(manifest.Id) is { } installed
                    ? "\n" + T($"Actualiza la versión instalada {installed.Manifest.Version}.", $"Updates the installed version {installed.Manifest.Version}.")
                    : "";
                status.Text = T("Paquete válido.", "Valid package.") + "\n" + PackageSummary(manifest) + update;
                apply.Disabled = false;
                apply.GrabFocus();
            }
            catch (Exception error) when (error is PackageRejectedException or IOException or UnauthorizedAccessException)
            {
                status.Text = PackageError(error);
            }
        };
        apply.Pressed += () =>
        {
            if (checkedPath is null)
                return;
            try
            {
                var package = _database.Packages.Install(checkedPath);
                PackagesChanged(profile);
                dialog.Hide();
                ShowPackages(profile, opener, package.Id, T($"Se instaló {package.Manifest.Name}.", $"{package.Manifest.Name} was installed."));
            }
            catch (Exception error) when (error is PackageRejectedException or IOException or UnauthorizedAccessException)
            {
                status.Text = PackageError(error);
            }
        };
        SetPreferencesFocus(apply, cancel, browse, inspect);
        path.FocusNeighborBottom = path.FocusNext = path.GetPathTo(browse);
        browse.FocusNeighborTop = browse.FocusPrevious = browse.GetPathTo(path);
        OpenPreferencesDialog(dialog, new Vector2I(580, 480), path);
    }

    private string PackageError(Exception error) => error switch
    {
        FileNotFoundException => T("No se encontró el archivo.", "The file was not found."),
        PackageRejectedException rejected => T($"El paquete se rechazó y no se instaló nada: {rejected.Spanish}.", $"The package was refused and nothing was installed: {rejected.Message}."),
        _ => T($"No se pudo leer el paquete: {error.Message}", $"The package could not be read: {error.Message}")
    };

    private void ShowPackageChoices(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("PackageChoices", T("Modelos y plantillas", "Models and templates"), opener);
        var slots = new List<(string Slot, string Caption, IReadOnlyList<(InstalledPackage Package, PackageResource Resource)> Options)>
        {
            ("tv", T("Televisor del Librero", "Shelf television"), _database.Packages.Resources(PackageResourceType.Television)),
            ("turntable", T("Tornamesa del Librero", "Shelf turntable"), _database.Packages.Resources(PackageResourceType.Turntable)),
            ("template:virtual-case", T("Plantilla de caja virtual", "Virtual case template"),
                [.. _database.Packages.Resources(PackageResourceType.Template).Where(item => item.Resource.For == "virtual-case")]),
            ("template:booklet", T("Plantilla de folleto", "Booklet template"),
                [.. _database.Packages.Resources(PackageResourceType.Template).Where(item => item.Resource.For == "booklet")])
        };
        foreach (var group in _database.Packages.Resources(PackageResourceType.Model).GroupBy(item => item.Resource.Format!))
        {
            var format = PhysicalFormats.Find(group.Key)!;
            slots.Add(("model:" + group.Key, T($"Modelo: {format.Spanish}", $"Model: {format.English}"), [.. group]));
        }
        var current = _database.Packages.Choices();
        var fields = new List<(string Slot, OptionButton Option, IReadOnlyList<(InstalledPackage Package, PackageResource Resource)> Options)>();
        foreach (var (slot, caption, options) in slots)
        {
            body.AddChild(new Label { Text = caption });
            var option = new OptionButton { Name = "Choice_" + slot.Replace(':', '_'), AccessibilityName = caption };
            option.AddItem(slot.StartsWith("template", StringComparison.Ordinal) ? T("Predeterminada", "Default") : T("Predeterminado (procedural)", "Default (procedural)"));
            foreach (var (package, resource) in options)
                option.AddItem($"{resource.Name ?? resource.File} — {package.Manifest.Name}");
            option.Select(0);
            if (current.TryGetValue(slot, out var chosen))
            {
                int index = options.ToList().FindIndex(item => item.Package.Id == chosen.PackageId && ChoiceFile(item.Resource) == chosen.File);
                if (index >= 0)
                    option.Select(index + 1);
            }
            option.Disabled = options.Count == 0;
            body.AddChild(option);
            fields.Add((slot, option, options));
        }
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Un modelo que no cumpla el contrato (pivotes, superficies o medidas) se ignora y se usa el procedural.",
                "A model that does not meet the contract (pivots, surfaces or dimensions) is ignored and the procedural one is used.")
        });
        apply.Pressed += () =>
        {
            foreach (var (slot, option, options) in fields)
                _database.Packages.Choose(slot, option.Selected <= 0 ? null : (options[option.Selected - 1].Package.Id, ChoiceFile(options[option.Selected - 1].Resource)));
            dialog.Hide();
            PackagesChanged(profile);
        };
        var enabled = fields.Select(field => field.Option).Where(option => !option.Disabled).Cast<BaseButton>().ToArray();
        SetPreferencesFocus(apply, cancel, enabled);
        OpenPreferencesDialog(dialog, new Vector2I(560, 560), enabled.FirstOrDefault() as Control ?? cancel);
    }

    /// <summary>What a choice remembers of a resource: its file, or its name for a template without a background.</summary>
    private static string ChoiceFile(PackageResource resource) => resource.Key;

    private void ShowPackageMaterials(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("PackageMaterials", T("Materiales del Librero", "Shelf materials"), opener);
        var materials = _database.Packages.Resources(PackageResourceType.Material);
        var material = new OptionButton { Name = "MaterialResource", AccessibilityName = T("Material", "Material") };
        foreach (var (package, resource) in materials)
            material.AddItem($"{resource.Name} — {package.Manifest.Name}");
        var target = new OptionButton { Name = "MaterialTarget", AccessibilityName = T("Superficie", "Surface") };
        target.AddItem(T("Mueble", "Furniture"));
        target.AddItem(T("Paredes", "Walls"));
        target.AddItem(T("Suelo", "Floor"));
        body.AddChild(new Label { Text = T("Material", "Material") });
        body.AddChild(material);
        body.AddChild(new Label { Text = T("Aplicar a", "Apply to") });
        body.AddChild(target);
        var status = new Label { Name = "MaterialStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        if (materials.Count == 0)
        {
            status.Text = T("Ningún paquete activo trae materiales.", "No enabled package brings materials.");
            apply.Disabled = material.Disabled = true;
        }
        else
            material.Select(0);
        apply.Pressed += () =>
        {
            if (material.Selected < 0)
                return;
            var (package, resource) = materials[material.Selected];
            try
            {
                string? texture = resource.Texture is { } file && _database.Packages.Resolve(PackageStore.Reference(package.Id, file)) is { } path
                    ? _database.GridMedia.Import(path) : null;
                var surface = new ShelfSurface(resource.Color!.TrimStart('#')[..6].ToLowerInvariant(), Enum.Parse<ShelfMaterial>(resource.Material!, ignoreCase: true), texture);
                var preferences = _database.Shelves.GetPreferences(profile.Id);
                preferences = target.Selected switch
                {
                    0 => preferences with { Furniture = surface },
                    1 => preferences with { Walls = surface },
                    _ => preferences with { Floor = surface }
                };
                _database.Shelves.SavePreferences(profile.Id, preferences);
                dialog.Hide();
                PackagesChanged(profile);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
            {
                status.Text = T($"No se pudo aplicar: {error.Message}", $"It could not be applied: {error.Message}");
            }
        };
        SetPreferencesFocus(apply, cancel, material, target);
        OpenPreferencesDialog(dialog, new Vector2I(520, 380), materials.Count == 0 ? cancel : material);
    }
}
