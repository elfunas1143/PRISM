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
    private void ShowMetadataEditor(GameEntry game, Button opener, Action saved)
    {
        var (dialog, body, apply, cancel) = CreateGameDialog("MetadataEditor",
            T("Editar ficha", "Edit game details"), opener);
        apply.Text = T("Guardar ficha", "Save details");
        string[] names = MetadataLabels();
        string[] data = _database.Metadata.GetDetails(game.Id).Values();
        var fields = new LineEdit[names.Length];
        for (int index = 0; index < names.Length; index++)
        {
            var field = (MetadataField)index;
            string caption = field == MetadataField.ReleaseDate ? names[index] + T(" (AAAA-MM-DD)", " (YYYY-MM-DD)") : names[index];
            fields[index] = AddTextField(caption, data[index], GameDetails.MaxLength(field), body);
            fields[index].Name = field.ToString();
        }
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var actions = apply.GetParent();
        var frame = actions.GetParent();
        frame.AddChild(status);
        frame.MoveChild(status, actions.GetIndex());
        SetFocusCycle([.. fields, apply, cancel]);
        apply.FocusNeighborLeft = apply.FocusNeighborRight = apply.GetPathTo(cancel);
        cancel.FocusNeighborLeft = cancel.FocusNeighborRight = cancel.GetPathTo(apply);
        apply.Pressed += () =>
        {
            var values = new string[fields.Length];
            for (int index = 0; index < fields.Length; index++)
            {
                try { values[index] = GameDetails.ValidateValue((MetadataField)index, fields[index].Text); }
                catch (ArgumentException)
                {
                    status.Text = MetadataInputError((MetadataField)index);
                    fields[index].GrabFocus();
                    return;
                }
            }
            try
            {
                _database.Metadata.SaveDetails(game.Id, GameDetails.FromValues(values));
                saved();
                dialog.Hide();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Game details save unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar la ficha.", "Could not save the game details.");
            }
        };
        OpenPreferencesDialog(dialog, new Vector2I(730, 620), fields[0]);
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
