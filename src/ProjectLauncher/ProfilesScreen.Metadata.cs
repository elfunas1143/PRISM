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
    private void ShowMetadata(LauncherProfile active, GameEntry game, string search, Action? returnTo = null)
    {
        ClearScreen();
        _interfaceShortcut = true;
        Action close = returnTo ?? (() => ShowLibrary(active, search));
        _back = close;
        AddHeading(T("Ficha y metadatos", "Game details and metadata"));
        _content.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var saved = new Label
        {
            Text = Summary(_database.Metadata.GetDetails(game.Id)),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _content.AddChild(saved);

        var title = AddTextField(T("Título de búsqueda", "Search title"), game.Title, 160);
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);
        var matches = new OptionButton { Visible = false };
        _content.AddChild(matches);
        var description = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(description);
        var apply = new Button { Text = T("Confirmar coincidencia", "Confirm match"), Visible = false };
        var dismiss = new Button { Text = T("Descartar sugerencias", "Dismiss suggestions"), Visible = false };
        _content.AddChild(apply);
        _content.AddChild(dismiss);

        MetadataReview? current = null;
        var lookup = new Button { Text = T("Buscar coincidencias", "Find matches") };
        _content.AddChild(lookup);
        lookup.Pressed += () =>
        {
            try
            {
                _database.Metadata.Request(game.Id, title.Text, active.Settings.Language);
                Refresh();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata search unavailable ({error.GetType().Name}).");
                status.Text = _database.Metadata.Mode == MetadataMode.Disabled
                    ? T("La búsqueda está desactivada en Fuentes de metadatos.", "Lookup is disabled in Metadata sources.")
                    : T("No se pudo iniciar la búsqueda. Revisa el título.", "Could not start the search. Check the title.");
            }
        };
        AddButton(T("Editar campos", "Edit fields"), () => ShowMetadataEditor(active, game, search, close));
        AddButton(T("Volver", "Back"), close);

        matches.ItemSelected += _ => ShowCandidate();
        apply.Pressed += () =>
        {
            if (current is not { State: MetadataState.Ready } || matches.Selected < 0)
                return;
            try
            {
                var candidate = current.Candidates[matches.Selected];
                if (_database.Metadata.Accept(game.Id, current.Revision, candidate.SourceId))
                    saved.Text = Summary(_database.Metadata.GetDetails(game.Id));
                Refresh();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata approval unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar la coincidencia.", "Could not save the match.");
            }
        };
        dismiss.Pressed += () =>
        {
            if (current is not { State: MetadataState.Ready })
                return;
            try
            {
                _database.Metadata.Dismiss(game.Id, current.Revision);
                Refresh();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata dismissal unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudieron descartar las sugerencias.", "Could not dismiss the suggestions.");
            }
        };

        var timer = new Godot.Timer { WaitTime = 1.5, Autostart = true };
        status.AddChild(timer);
        timer.Timeout += Refresh;
        Render(_database.Metadata.Review(game.Id));
        (matches.Visible ? (Control)matches : lookup).GrabFocus();

        void Refresh()
        {
            try
            {
                MetadataReview? newest = _database.Metadata.Review(game.Id);
                if (newest?.Revision != current?.Revision || newest?.State != current?.State)
                    Render(newest);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata review unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudieron leer los metadatos.", "Could not read metadata.");
            }
        }

        void Render(MetadataReview? review)
        {
            current = review;
            bool show = review is { State: MetadataState.Ready };
            bool changingFocus = matches.HasFocus() || apply.HasFocus() || dismiss.HasFocus();
            matches.Visible = apply.Visible = dismiss.Visible = description.Visible = show;
            matches.Clear();
            if (show)
            {
                foreach (var candidate in review!.Candidates)
                    matches.AddItem(candidate.Details.ReleaseYear.Length == 0
                        ? candidate.Label : $"{candidate.Label} · {candidate.Details.ReleaseYear}");
                matches.Select(0);
                ShowCandidate();
            }
            else if (changingFocus)
                lookup.GrabFocus();

            status.Text = review?.State switch
            {
                MetadataState.Waiting => T("Búsqueda en cola. Las fuentes en línea requieren conexión.",
                    "Lookup queued. Online sources need a connection."),
                MetadataState.Ready => T("Revisa la coincidencia antes de aplicarla.", "Review the match before applying it."),
                MetadataState.Empty => T("Sin coincidencias de videojuegos para este título.", "No video game matches for this title."),
                MetadataState.Unavailable => T("El proveedor no aceptó la búsqueda.", "The provider did not accept the lookup."),
                MetadataState.Approved => T("Coincidencia confirmada.", "Match approved."),
                MetadataState.Dismissed => T("Sugerencias descartadas.", "Suggestions dismissed."),
                _ => ""
            };
        }

        void ShowCandidate()
        {
            if (current is { State: MetadataState.Ready } && matches.Selected >= 0)
                description.Text = Summary(current.Candidates[matches.Selected].Details);
        }
    }

    private void ShowMetadataEditor(LauncherProfile active, GameEntry game, string search, Action returnTo)
    {
        ClearScreen();
        _back = () => ShowMetadata(active, game, search, returnTo);
        AddHeading(T("Editar ficha", "Edit game details"));
        string[] names = MetadataLabels();
        string[] data = _database.Metadata.GetDetails(game.Id).Values();
        var fields = new LineEdit[names.Length];
        for (int index = 0; index < names.Length; index++)
            fields[index] = AddTextField(names[index], data[index], index == 2 ? 4 : 500);
        var status = new Label();
        _content.AddChild(status);
        AddButton(T("Guardar ficha", "Save details"), () =>
        {
            try
            {
                _database.Metadata.SaveDetails(game.Id, GameDetails.FromValues(fields.Select(field => field.Text).ToArray()));
                ShowMetadata(active, game, search, returnTo);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Game details save unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar. Si indicas un año, usa cuatro dígitos.",
                    "Could not save. Enter four digits if you specify a year.");
            }
        });
        AddButton(T("Volver", "Back"), () => ShowMetadata(active, game, search, returnTo));
        fields[0].GrabFocus();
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
        T("Plataformas publicadas", "Release platforms")
    ];
}
