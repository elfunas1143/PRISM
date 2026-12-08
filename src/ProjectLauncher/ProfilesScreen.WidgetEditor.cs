using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The widget editor: builds a declarative widget with the controller (texts with live values, rectangles and
/// images), previews it, installs it as the user's own package and exports it to share.
/// </summary>
public partial class ProfilesScreen
{
    private static readonly (string Html, string Spanish, string English)[] WidgetPalette =
    [
        ("#10141c", "Noche", "Night"), ("#ffffff", "Blanco", "White"), ("#000000", "Negro", "Black"), ("#f3ae65", "Ámbar", "Amber"),
        ("#3d7bd9", "Azul", "Blue"), ("#2e9e5b", "Verde", "Green"), ("#c23b3b", "Rojo", "Red"), ("#8e5bd6", "Violeta", "Violet"),
        ("#e9dcc0", "Sepia", "Sepia"), ("#00000080", "Sombra translúcida", "Translucent shade")
    ];

    private sealed class WidgetDraft
    {
        public string? PackageId;
        public string Name = "";
        public int Width = 384, Height = 192;
        public string Background = "#10141c";
        public List<WidgetElement> Elements = [];
        /// <summary>Where each image of the draft comes from, by its name inside the package.</summary>
        public Dictionary<string, string> Images = [];

        public WidgetDefinition Definition() => new(Name.Trim().Length > 0 ? Name.Trim() : "Widget", Width, Height, Background, [.. Elements]);
    }

    private void ShowWidgetEditor(LauncherProfile profile, Control? opener, InstalledPackage? editing = null)
    {
        if (!LauncherFeatures.CommunityContent)
            return;
        var draft = new WidgetDraft();
        if (editing?.Manifest.Resources.FirstOrDefault(resource => resource.Type == PackageResourceType.Widget) is { File: { } widgetFile })
        {
            try
            {
                var loaded = WidgetDefinition.Parse(File.ReadAllText(Path.Combine(editing.Folder, widgetFile.Replace('/', Path.DirectorySeparatorChar))));
                draft = new WidgetDraft
                {
                    PackageId = editing.Id, Name = loaded.Name, Width = loaded.Width, Height = loaded.Height, Background = loaded.Background,
                    Elements = [.. loaded.Elements],
                    Images = loaded.Elements.Select(element => element.File).OfType<string>().Distinct()
                        .ToDictionary(file => file, file => Path.Combine(editing.Folder, file.Replace('/', Path.DirectorySeparatorChar)))
                };
            }
            catch (Exception error) when (error is PackageRejectedException or IOException or UnauthorizedAccessException)
            {
                GD.PushWarning($"Widget could not be opened for editing ({error.Message}).");
            }
        }
        else
        {
            draft.Name = T("Mi widget", "My widget");
            draft.Elements.Add(new WidgetElement("text", 0.05f, 0.1f, 0.9f, 0.5f, "{time}", 64, "#ffffff", "center"));
            draft.Elements.Add(new WidgetElement("text", 0.05f, 0.6f, 0.9f, 0.3f, "{weekday} · {date}", 24, "#f3ae65", "center"));
        }

        var (dialog, body, apply, cancel) = CreatePreferencesDialog("WidgetEditor", T("Editor de widgets", "Widget editor"), opener);
        apply.Text = T("Guardar e instalar", "Save and install");
        var preview = new Control { Name = "WidgetPreview", MouseFilter = Control.MouseFilterEnum.Ignore };
        body.AddChild(preview);
        var name = AddTextField(T("Nombre", "Name"), draft.Name, 80, body);
        name.Name = "WidgetName";
        var (width, widthLabel) = EditorSlider(body, "WidgetWidth", T("Ancho", "Width"), 64, 1024, 16, draft.Width);
        var (height, heightLabel) = EditorSlider(body, "WidgetHeight", T("Alto", "Height"), 64, 1024, 16, draft.Height);
        var background = PaletteOption(body, "WidgetBackground", T("Fondo", "Background"), draft.Background);

        body.AddChild(new Label { Text = T("Elementos", "Elements") });
        var elements = new ItemList { AccessibilityName = T("Elementos del widget", "Widget elements"), Name = "WidgetElements", CustomMinimumSize = new Vector2(0, 110) };
        body.AddChild(elements);
        var addRow = new HFlowContainer();
        var addText = new Button { Name = "WidgetAddText", Text = T("+ Texto", "+ Text") };
        var addRect = new Button { Name = "WidgetAddRect", Text = T("+ Rectángulo", "+ Rectangle") };
        var addImage = new Button { Name = "WidgetAddImage", Text = T("+ Imagen", "+ Image") };
        var removeElement = new Button { Name = "WidgetRemoveElement", Text = T("Quitar elemento", "Remove element") };
        foreach (var button in new[] { addText, addRect, addImage, removeElement })
            addRow.AddChild(button);
        body.AddChild(addRow);

        var section = new VBoxContainer { Name = "WidgetElementSection" };
        body.AddChild(section);
        var (x, xLabel) = EditorSlider(section, "ElementX", T("Posición horizontal %", "Horizontal position %"), 0, 100, 1, 0);
        var (y, yLabel) = EditorSlider(section, "ElementY", T("Posición vertical %", "Vertical position %"), 0, 100, 1, 0);
        var (w, wLabel) = EditorSlider(section, "ElementW", T("Ancho %", "Width %"), 1, 100, 1, 100);
        var (h, hLabel) = EditorSlider(section, "ElementH", T("Alto %", "Height %"), 1, 100, 1, 100);
        var text = AddTextField(T("Texto", "Text"), "", 200, section);
        text.Name = "ElementText";
        var binding = new OptionButton { Name = "ElementBinding", AccessibilityName = T("Insertar valor", "Insert value") };
        binding.AddItem(T("Insertar valor…", "Insert value…"));
        foreach (var (_, spanish, english) in WidgetBindingNames)
            binding.AddItem(T(spanish, english));
        section.AddChild(binding);
        var (size, sizeLabel) = EditorSlider(section, "ElementSize", T("Tamaño de letra", "Font size"), 8, 160, 1, 32);
        var color = PaletteOption(section, "ElementColor", T("Color", "Colour"), "#ffffff");
        var align = new OptionButton { Name = "ElementAlign", AccessibilityName = T("Alineación", "Alignment") };
        align.AddItem(T("Izquierda", "Left"));
        align.AddItem(T("Centro", "Centre"));
        align.AddItem(T("Derecha", "Right"));
        section.AddChild(align);
        var (radius, radiusLabel) = EditorSlider(section, "ElementRadius", T("Redondeo de esquinas", "Corner rounding"), 0, 128, 1, 0);
        var image = AddTextField(T("Imagen PNG, JPEG, WebP o GIF", "PNG, JPEG, WebP or GIF image"), "", 1000, section);
        image.Name = "ElementImage";
        var browse = new Button { Name = "ElementBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(image, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.gif", T("Imágenes", "Images"));
        section.AddChild(browse);

        var exportPath = AddTextField(T($"Exportar a ({PackageStore.Extension})", $"Export to ({PackageStore.Extension})"),
            Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), "widget" + PackageStore.Extension), 1000, body);
        exportPath.Name = "WidgetExportPath";
        var export = new Button { Name = "WidgetExport", Text = T("Exportar paquete", "Export package") };
        body.AddChild(export);
        var status = new Label { Name = "WidgetEditorStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);

        bool loading = false;
        int Selected() => elements.GetSelectedItems() is [var index] && index < draft.Elements.Count ? index : -1;
        string Describe(WidgetElement element) => element.Type switch
        {
            "text" => $"{T("Texto", "Text")}: {element.Text}",
            "rect" => T("Rectángulo", "Rectangle"),
            _ => $"{T("Imagen", "Image")}: {Path.GetFileName(element.File ?? "")}"
        };
        void FillList(int select)
        {
            elements.Clear();
            foreach (var element in draft.Elements)
                elements.AddItem(Describe(element));
            if (draft.Elements.Count > 0)
                elements.Select(Math.Clamp(select, 0, draft.Elements.Count - 1));
            LoadElement();
        }
        void LoadElement()
        {
            int index = Selected();
            section.Visible = index >= 0;
            removeElement.Disabled = index < 0;
            if (index < 0)
            {
                Route();
                return;
            }
            loading = true;
            var element = draft.Elements[index];
            x.Value = element.X * 100;
            y.Value = element.Y * 100;
            w.Value = element.W * 100;
            h.Value = element.H * 100;
            text.Text = element.Text ?? "";
            size.Value = element.Size;
            SelectPalette(color, element.Color ?? "#ffffff");
            align.Select(element.Align switch { "center" => 1, "right" => 2, _ => 0 });
            radius.Value = element.Radius;
            image.Text = element.File is { } file && draft.Images.TryGetValue(file, out var source) ? source : "";
            bool isText = element.Type == "text", isImage = element.Type == "image";
            foreach (var control in new Control[] { text, binding, size, sizeLabel, align })
                control.Visible = isText;
            text.GetParent<Control>().GetChild<Control>(text.GetIndex() - 1).Visible = isText;
            color.Visible = color.GetParent<Control>().GetChild<Control>(color.GetIndex() - 1).Visible = !isImage;
            radius.Visible = radiusLabel.Visible = element.Type == "rect";
            image.Visible = browse.Visible = image.GetParent<Control>().GetChild<Control>(image.GetIndex() - 1).Visible = isImage;
            loading = false;
            Route();
        }
        void Store()
        {
            if (loading)
                return;
            int index = Selected();
            if (index >= 0)
            {
                var element = draft.Elements[index];
                string? file = element.File;
                string source = image.Text.Trim().Trim('"');
                if (element.Type == "image" && source.Length > 0 && (file is null || draft.Images.GetValueOrDefault(file) != source))
                {
                    string extension = Path.GetExtension(source).ToLowerInvariant();
                    file = $"images/{Guid.NewGuid():N}{(extension == ".jpeg" ? ".jpg" : extension)}";
                    draft.Images[file] = source;
                }
                draft.Elements[index] = element with
                {
                    X = (float)x.Value / 100, Y = (float)y.Value / 100,
                    W = (float)Math.Min(w.Value, 100 - x.Value + 1) / 100, H = (float)Math.Min(h.Value, 100 - y.Value + 1) / 100,
                    Text = element.Type == "text" ? (text.Text.Length > 0 ? text.Text : " ") : null,
                    Size = (int)size.Value, Color = element.Type == "image" ? null : PaletteValue(color),
                    Align = element.Type == "text" ? align.Selected switch { 1 => "center", 2 => "right", _ => "left" } : null,
                    Radius = element.Type == "rect" ? (int)radius.Value : 0, File = element.Type == "image" ? file : null
                };
                elements.SetItemText(index, Describe(draft.Elements[index]));
            }
            draft.Name = name.Text;
            draft.Width = (int)width.Value;
            draft.Height = (int)height.Value;
            draft.Background = PaletteValue(background);
            Preview();
        }
        void Preview()
        {
            foreach (var child in preview.GetChildren())
            {
                preview.RemoveChild(child);
                child.QueueFree();
            }
            var definition = draft.Definition();
            var view = BuildWidgetView(definition with { Elements = [.. definition.Elements.Where(element => element.Type != "image" || element.File is not null)] },
                file => draft.Images.GetValueOrDefault(file));
            float scale = Math.Min(1f, Math.Min(480f / definition.Width, 200f / definition.Height));
            view.Scale = Vector2.One * scale;
            preview.CustomMinimumSize = new Vector2(definition.Width, definition.Height) * scale;
            preview.AddChild(view);
            widthLabel.Text = $"{T("Ancho", "Width")}: {draft.Width} px";
            heightLabel.Text = $"{T("Alto", "Height")}: {draft.Height} px";
        }
        void Route()
        {
            var route = new List<Control> { name, width, height, background, elements, addText, addRect, addImage };
            if (!removeElement.Disabled)
                route.Add(removeElement);
            if (section.Visible)
                route.AddRange(new Control[] { x, y, w, h, text, binding, size, color, align, radius, image, browse }.Where(control => control.Visible));
            route.AddRange([exportPath, export, apply, cancel]);
            SetFocusCycle(route);
            apply.FocusNeighborLeft = apply.FocusNeighborRight = apply.GetPathTo(cancel);
            cancel.FocusNeighborLeft = cancel.FocusNeighborRight = cancel.GetPathTo(apply);
        }
        void Add(WidgetElement element)
        {
            if (draft.Elements.Count >= WidgetDefinition.ElementLimit)
            {
                status.Text = T($"Un widget tiene como máximo {WidgetDefinition.ElementLimit} elementos.", $"A widget has at most {WidgetDefinition.ElementLimit} elements.");
                return;
            }
            draft.Elements.Add(element);
            FillList(draft.Elements.Count - 1);
            Preview();
            x.GrabFocus();
        }

        name.TextChanged += _ => Store();
        foreach (var slider in new[] { width, height, x, y, w, h, size, radius })
            slider.ValueChanged += _ => Store();
        foreach (var option in new[] { background, color, align })
            option.ItemSelected += _ => Store();
        text.TextChanged += _ => Store();
        image.TextChanged += _ => Store();
        binding.ItemSelected += index =>
        {
            if (index <= 0)
                return;
            text.Text += "{" + WidgetBindingNames[index - 1].Key + "}";
            binding.Select(0);
            Store();
        };
        elements.ItemSelected += _ => LoadElement();
        addText.Pressed += () => Add(new WidgetElement("text", 0.1f, 0.1f, 0.8f, 0.3f, T("Texto", "Text"), 32, "#ffffff", "left"));
        addRect.Pressed += () => Add(new WidgetElement("rect", 0, 0, 1, 0.15f, Color: "#f3ae65"));
        addImage.Pressed += () => Add(new WidgetElement("image", 0.7f, 0.1f, 0.25f, 0.5f));
        removeElement.Pressed += () =>
        {
            int index = Selected();
            if (index < 0)
                return;
            draft.Elements.RemoveAt(index);
            FillList(index - 1);
            Preview();
            (draft.Elements.Count > 0 ? elements : (Control)addText).GrabFocus();
        };

        (PackageManifest Manifest, Dictionary<string, byte[]> Files)? Build()
        {
            Store();
            try
            {
                var definition = draft.Definition();
                if (definition.Elements.Any(element => element.Type == "image" && element.File is null))
                    throw new PackageRejectedException("an image element has no image yet", "falta elegir la imagen de un elemento");
                definition.Validated();
                var files = new Dictionary<string, byte[]> { ["widget.json"] = System.Text.Encoding.UTF8.GetBytes(definition.ToJson()) };
                foreach (string file in definition.Elements.Select(element => element.File).OfType<string>().Distinct())
                {
                    var info = new FileInfo(draft.Images[file]);
                    if (!info.Exists)
                        throw new FileNotFoundException("The image was not found.", info.FullName);
                    if (info.Length > 32L * 1024 * 1024)
                        throw new PackageRejectedException("an image is larger than 32 MB", "una imagen supera 32 MB");
                    files[file] = File.ReadAllBytes(info.FullName);
                }
                string id = draft.PackageId ?? "user." + PackageStore.SafeId(definition.Name);
                var installed = _database.Packages.Get(id);
                string version = installed is null ? "1.0.0"
                    : System.Version.Parse(installed.Manifest.Version) is var current ? new System.Version(current.Major, Math.Max(0, current.Minor), Math.Max(0, current.Build) + 1).ToString(3) : "1.0.0";
                var manifest = new PackageManifest(id, definition.Name, profile.Name, version, T("Obra propia", "Own work"),
                    [new PackageResource(PackageResourceType.Widget, definition.Name, "widget.json")],
                    T($"Creado con el editor de widgets de Project Launcher por {profile.Name}.", $"Made with the Project Launcher widget editor by {profile.Name}."),
                    Launcher: LauncherVersion.Text);
                return (manifest, files);
            }
            catch (Exception error) when (error is PackageRejectedException or IOException or UnauthorizedAccessException)
            {
                status.Text = PackageError(error);
                return null;
            }
        }

        apply.Pressed += () =>
        {
            if (Build() is not var (manifest, files))
                return;
            string folder = Path.Combine(_dataDirectory, "widget-projects");
            string package = Path.Combine(folder, $"{manifest.Id}-{manifest.Version}{PackageStore.Extension}");
            try
            {
                PackageStore.Write(package, manifest, files);
                var installed = _database.Packages.Install(package);
                PackagesChanged(profile);
                dialog.Hide();
                ShowPackages(profile, opener, installed.Id, T($"Se guardó e instaló {manifest.Name}. Añádelo desde «Añadir widget» en la Cuadrícula o «Añadir decoración» en el Librero.",
                    $"{manifest.Name} was saved and installed. Add it with “Add widget” in the Grid or “Add decoration” in the Shelf."));
            }
            catch (Exception error) when (error is PackageRejectedException or IOException or UnauthorizedAccessException)
            {
                status.Text = PackageError(error);
            }
        };
        export.Pressed += () =>
        {
            if (Build() is not var (manifest, files))
                return;
            string target = exportPath.Text.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(target))
            {
                status.Text = T("Escribe una ruta completa para exportar.", "Type a full path to export to.");
                return;
            }
            if (!target.EndsWith(PackageStore.Extension, StringComparison.OrdinalIgnoreCase))
                target += PackageStore.Extension;
            try
            {
                PackageStore.Write(target, manifest, files);
                _database.Packages.Inspect(target);
                status.Text = T($"Paquete exportado: {target}", $"Package exported: {target}");
            }
            catch (Exception error) when (error is PackageRejectedException or IOException or UnauthorizedAccessException)
            {
                status.Text = PackageError(error);
            }
        };

        FillList(0);
        Preview();
        OpenPreferencesDialog(dialog, new Vector2I(640, 720), name);
    }

    private static (HSlider Slider, Label Label) EditorSlider(VBoxContainer parent, string name, string caption, double minimum, double maximum, double step, double value)
    {
        var label = new Label { Text = caption };
        parent.AddChild(label);
        var slider = new HSlider
        {
            Name = name, MinValue = minimum, MaxValue = maximum, Step = step, Value = value, AccessibilityName = caption,
            CustomMinimumSize = new Vector2(0, 28), FocusMode = Control.FocusModeEnum.All
        };
        slider.ValueChanged += current => label.Text = $"{caption}: {current:0}";
        label.Text = $"{caption}: {value:0}";
        parent.AddChild(slider);
        return (slider, label);
    }

    private OptionButton PaletteOption(VBoxContainer parent, string name, string caption, string value)
    {
        parent.AddChild(new Label { Text = caption });
        var option = new OptionButton { Name = name, AccessibilityName = caption };
        foreach (var (html, spanish, english) in WidgetPalette)
        {
            option.AddItem(T(spanish, english));
            option.SetItemIcon(option.ItemCount - 1, Swatch(html));
            option.SetItemMetadata(option.ItemCount - 1, html);
        }
        SelectPalette(option, value);
        parent.AddChild(option);
        return option;
    }

    private static ImageTexture Swatch(string html)
    {
        using var image = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8);
        image.Fill(Color.FromHtml(html));
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Selects a colour in a palette, adding it when a loaded widget uses one outside the palette.</summary>
    private void SelectPalette(OptionButton option, string html)
    {
        for (int index = 0; index < option.ItemCount; index++)
        {
            if (string.Equals(option.GetItemMetadata(index).AsString(), html, StringComparison.OrdinalIgnoreCase))
            {
                option.Select(index);
                return;
            }
        }
        option.AddItem(html);
        option.SetItemIcon(option.ItemCount - 1, Swatch(html));
        option.SetItemMetadata(option.ItemCount - 1, html);
        option.Select(option.ItemCount - 1);
    }

    private static string PaletteValue(OptionButton option) => option.GetItemMetadata(Math.Max(0, option.Selected)).AsString();
}
