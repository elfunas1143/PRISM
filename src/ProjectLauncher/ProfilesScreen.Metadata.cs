using Godot;
using ProjectLauncher.Core;
using System.Net;
using HttpClient = System.Net.Http.HttpClient;

public partial class ProfilesScreen
{
    private static readonly WikidataGameProvider GameMetadataProvider = new(
        new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            UseCookies = false
        }));

    private string ModeLabel(MetadataMode mode) => mode switch
    {
        MetadataMode.Automatic => T("Buscar al importar", "Search on import"),
        MetadataMode.Disabled => T("Desactivado", "Disabled"),
        _ => T("Solo al buscar", "Only when searching")
    };

    private void ShowMetadataPreferences(MetadataPreferences current, Action<MetadataPreferences> save, Button opener)
    {
        var (dialog, content, apply, cancel) = CreatePreferencesDialog("MetadataSourcesDialog",
            T("Fuentes de metadatos", "Metadata sources"), opener);
        content.AddChild(new Label { Text = T("Cuándo buscar", "When to search") });
        var mode = new OptionButton { Name = "LookupMode" };
        foreach (var choice in Enum.GetValues<MetadataMode>())
            mode.AddItem(ModeLabel(choice), (int)choice);
        mode.Select((int)current.Mode);
        content.AddChild(mode);
        content.AddChild(new Label { Text = T("Fuentes activas", "Enabled sources") });
        var local = new CheckBox { Name = "LocalSource", Text = T("Biblioteca local", "Local library"), ButtonPressed = current.Sources.HasFlag(MetadataSources.LocalLibrary) };
        var remote = new CheckBox { Name = "WikidataSource", Text = "Wikidata", ButtonPressed = current.Sources.HasFlag(MetadataSources.Wikidata) };
        content.AddChild(local);
        content.AddChild(remote);
        content.AddChild(new Label { Text = T("Orden de las sugerencias", "Suggestion order") });
        var priority = new OptionButton { Name = "SourceOrder" };
        priority.AddItem(T("Biblioteca local primero", "Local library first"));
        priority.AddItem(T("Wikidata primero", "Wikidata first"));
        priority.Select(current.PreferLocal ? 0 : 1);
        content.AddChild(priority);
        content.AddChild(new Label
        {
            Text = T("El ajuste es compartido. La biblioteca local propone fichas guardadas de otras ediciones. Wikidata recibe el título de búsqueda. Tú confirmas cada coincidencia.",
                "This setting is shared. The local library suggests saved details from other editions. Wikidata receives the search title. You approve each match."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var notice = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        content.AddChild(notice);

        apply.Pressed += () =>
        {
            var enabled = (local.ButtonPressed ? MetadataSources.LocalLibrary : 0)
                | (remote.ButtonPressed ? MetadataSources.Wikidata : 0);
            try
            {
                save(new MetadataPreferences((MetadataMode)mode.GetSelectedId(), enabled, priority.Selected == 0));
                dialog.Hide();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata preference unavailable ({error.GetType().Name}).");
                notice.Text = T("No se pudieron guardar las fuentes.", "Could not save the sources.");
            }
        };
        local.Toggled += _ => UpdateNavigation();
        remote.Toggled += _ => UpdateNavigation();
        UpdateNavigation();
        OpenPreferencesDialog(dialog, new Vector2I(540, 370), mode);

        void UpdateNavigation()
        {
            priority.Disabled = !local.ButtonPressed || !remote.ButtonPressed;
            apply.Disabled = !local.ButtonPressed && !remote.ButtonPressed;
            notice.Text = apply.Disabled ? T("Selecciona al menos una fuente.", "Select at least one source.") : "";
            SetPreferencesFocus(apply, cancel, mode, local, remote, priority);
        }
    }

    /// <summary>The fields of a game in four groups at the left (look «Portada» of the canvas); one Save for all of them.</summary>
    private void ShowMetadataEditor(GameEntry game, Button opener, Action saved)
    {
        var (window, ui, column) = CreatePrismBox("MetadataEditor", T("Editar campos", "Edit fields"), opener, 1240, 800, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Editar campos", "Edit fields"), window.Dialog);
        (string Title, MetadataField[][] Rows)[] groups =
        [
            (T("Lo principal", "The essentials"), [[MetadataField.OriginalTitle], [MetadataField.Description], [MetadataField.Genre, MetadataField.Franchise], [MetadataField.Tags]]),
            (T("Publicación", "Release"), [[MetadataField.Developer, MetadataField.Publisher], [MetadataField.ReleaseYear, MetadataField.ReleaseDate], [MetadataField.Platforms, MetadataField.Region],
                [MetadataField.DistributionFormat, MetadataField.DiscCount]]),
            (T("Cómo se juega", "How it plays"), [[MetadataField.Players, MetadataField.GameModes], [MetadataField.Languages, MetadataField.InputDevices], [MetadataField.AgeRatings, MetadataField.ExternalRatings]]),
            (T("Datos técnicos", "Technical data"), [[MetadataField.SystemRequirements], [MetadataField.RequiredStorage, MetadataField.TechnicalDetails], [MetadataField.CatalogIds]])
        ];
        string[] names = MetadataLabels();
        string[] data = _database.Metadata.GetDetails(game.Id).Values();
        var fields = new LineEdit[names.Length];
        var body = ui.Row(30);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(body);
        var tabColumn = ui.Column(8, "MetadataGroups");
        tabColumn.CustomMinimumSize = ui.V(250, 0);
        body.AddChild(tabColumn);
        var scroll = ui.Scroll("MetadataEditorScroll");
        var pages = ui.Column();
        var inset = ui.Inset(pages, 6, 0, 14, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        body.AddChild(ScrollRoom(ui, scroll));
        Action<int> show = _ => { };
        var tabs = new List<Button>();
        var groupPages = new List<VBoxContainer>();
        var groupRows = new List<Control[][]>();
        var groupOf = new int[names.Length];
        for (int group = 0; group < groups.Length; group++)
        {
            int own = group;
            var tab = ui.SideTab("MetadataGroup" + group, groups[group].Title, null, false);
            tab.Pressed += () => show(own);
            tab.FocusEntered += () => show(own);
            tabColumn.AddChild(tab);
            tabs.Add(tab);
            var page = ui.Column(18, "MetadataGroupPage" + group);
            pages.AddChild(page);
            groupPages.Add(page);
            var rows = new List<Control[]>();
            foreach (var line in groups[group].Rows)
            {
                var row = ui.Row(16);
                page.AddChild(row);
                var controls = new List<Control>();
                foreach (var field in line)
                {
                    int index = (int)field;
                    groupOf[index] = group;
                    string caption = field == MetadataField.ReleaseDate ? names[index] + T(" (AAAA-MM-DD)", " (YYYY-MM-DD)") : names[index];
                    var input = fields[index] = ui.Input(field.ToString(), data[index], T("Sin rellenar", "Empty"));
                    input.MaxLength = GameDetails.MaxLength(field);
                    input.AccessibilityName = caption;
                    Control shown = input;
                    if (field == MetadataField.Description)
                    {
                        // Several lines on the screen; the one-line field behind it is what the on-screen keyboard writes to.
                        var text = new TextEdit { Name = "DescriptionText", Text = data[index], PlaceholderText = T("Sin rellenar", "Empty"), WrapMode = TextEdit.LineWrappingMode.Boundary,
                            CustomMinimumSize = new Vector2(0, ui.Ph(150)), AccessibilityName = caption, CaretBlink = true };
                        ui.Style(text, 19, 500);
                        input.Visible = false;
                        bool syncing = false;
                        void Sync(Action copy)
                        {
                            if (syncing)
                                return;
                            syncing = true;
                            copy();
                            syncing = false;
                        }
                        text.TextChanged += () => Sync(() => input.Text = text.Text.Replace("\r", "").Replace('\n', ' '));
                        input.TextChanged += value => Sync(() => text.Text = value);
                        text.GuiInput += pressed =>
                        {
                            if (pressed is InputEventJoypadButton && pressed.IsActionPressed("ui_accept"))
                            {
                                text.AcceptEvent();
                                OpenKeyboard(input, text);
                            }
                            else if (pressed is InputEventKey { Pressed: true, Keycode: Key.Tab } key)
                            {
                                text.AcceptEvent();
                                (key.ShiftPressed ? text.FindPrevValidFocus() : text.FindNextValidFocus())?.GrabFocus();
                            }
                        };
                        var both = ui.Column();
                        both.AddChild(text);
                        both.AddChild(input);
                        SetWide(both);
                        shown = both;
                        controls.Add(text);
                    }
                    else
                        controls.Add(input);
                    var titled = ui.Field(caption, shown);
                    SetWide(titled);
                    row.AddChild(titled);
                }
                rows.Add([.. controls]);
            }
            groupRows.Add([.. rows]);
        }
        var foot = ui.Row(14);
        column.AddChild(foot);
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "MetadataEditorStatus");
        foot.AddChild(status);
        var apply = ui.Button("Apply", T("Guardar ficha", "Save details"), "check", PrismButton.Main);
        foot.AddChild(apply);
        show = ShowGroup;
        ShowGroup(0);
        apply.Pressed += () =>
        {
            var values = new string[fields.Length];
            for (int index = 0; index < fields.Length; index++)
            {
                try { values[index] = GameDetails.ValidateValue((MetadataField)index, fields[index].Text); }
                catch (ArgumentException)
                {
                    status.Text = MetadataInputError((MetadataField)index);
                    ShowGroup(groupOf[index]);
                    if (fields[index].Visible)
                        fields[index].GrabFocus();
                    return;
                }
            }
            try
            {
                _database.Metadata.SaveDetails(game.Id, GameDetails.FromValues(values));
                saved();
                window.Dialog.Hide();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Game details save unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar la ficha.", "Could not save the game details.");
            }
        };
        OpenFullScreenWindow(window.Dialog, tabs[0]);

        void ShowGroup(int group)
        {
            for (int index = 0; index < tabs.Count; index++)
            {
                ui.MarkTab(tabs[index], index == group);
                groupPages[index].Visible = index == group;
            }
            var rows = groupRows[group];
            SetFocusRows(null, [[close], .. rows, [apply]]);
            LinkFocus(tabs, vertical: true);
            foreach (var tab in tabs)
            {
                tab.FocusNeighborRight = tab.GetPathTo(rows[0][0]);
                tab.FocusNeighborLeft = tab.GetPathTo(tab);
            }
            tabs[0].FocusNeighborTop = tabs[0].GetPathTo(close);
            tabs[^1].FocusNeighborBottom = tabs[^1].GetPathTo(apply);
            foreach (var row in rows)
                row[0].FocusNeighborLeft = row[0].GetPathTo(tabs[group]);
            close.FocusNeighborLeft = close.GetPathTo(tabs[group]);
            apply.FocusNeighborLeft = apply.GetPathTo(tabs[group]);
        }
    }

    private string Summary(GameDetails details)
    {
        string[] names = MetadataLabels();
        string[] values = details.Values();
        return string.Join("\n", names.Select((name, index) => (name, index))
            .Where(item => values[item.index].Length > 0)
            .Select(item => $"{item.name} · {values[item.index]}"));
    }

    private string[] MetadataLabels() =>
    [
        T("Título original", "Original title"), T("Descripción", "Description"), T("Año", "Year"),
        T("Desarrollo", "Developer"), T("Distribución", "Publisher"), T("Género", "Genre"),
        T("Plataformas publicadas", "Release platforms"), T("Fecha de publicación", "Release date"),
        T("Franquicia", "Franchise"), T("Etiquetas", "Tags"), T("Jugadores", "Players"),
        T("Modos de juego", "Game modes"), T("Idiomas", "Languages"),
        T("Clasificación de edad", "Age ratings"), T("Dispositivos de entrada", "Input devices"),
        T("Región", "Region"), T("Formato de distribución", "Distribution format"), T("Número de discos", "Disc count"),
        T("Identificadores de catálogo", "Catalog IDs"), T("Requisitos del sistema", "System requirements"),
        T("Espacio requerido", "Required storage"), T("Datos técnicos", "Technical details"),
        T("Valoraciones externas", "External ratings")
    ];

    private string MetadataInputError(MetadataField field) => field switch
    {
        MetadataField.ReleaseYear => T("Escribe un año de cuatro dígitos o deja el campo vacío.", "Enter a four-digit year or leave it blank."),
        MetadataField.ReleaseDate => T("Escribe una fecha válida en formato AAAA-MM-DD o deja el campo vacío.",
            "Enter a valid date in YYYY-MM-DD format or leave it blank."),
        MetadataField.DiscCount => T("Escribe un número de discos mayor que cero o deja el campo vacío.",
            "Enter a disc count greater than zero or leave it blank."),
        _ => T("Revisa la longitud del campo.", "Check the field length.")
    };
}
