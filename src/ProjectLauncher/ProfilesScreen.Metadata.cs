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

    private void ShowMetadataPreferences(MetadataMode current, Action<MetadataMode> save, Button opener)
    {
        var dialog = new ConfirmationDialog
        {
            Title = T("Fuentes de metadatos", "Metadata sources"),
            OkButtonText = T("Aplicar", "Apply"),
            CancelButtonText = T("Cancelar", "Cancel"),
            Exclusive = true,
            Transient = true
        };
        var content = new VBoxContainer();
        content.AddChild(new Label { Text = "Wikidata" });
        var options = new OptionButton();
        foreach (var mode in Enum.GetValues<MetadataMode>())
            options.AddItem(ModeLabel(mode), (int)mode);
        options.Select((int)current);
        content.AddChild(options);
        content.AddChild(new Label
        {
            Text = T("La configuración se comparte entre perfiles. Las búsquedas envían el título a Wikidata. Tú confirmas cada coincidencia.",
                "This setting is shared by profiles. Searches send the title to Wikidata. You approve each match."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        dialog.AddChild(content);
        dialog.Confirmed += () =>
        {
            try { save((MetadataMode)options.GetSelectedId()); }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata preference unavailable ({error.GetType().Name}).");
                _content.AddChild(new Label { Text = T("No se pudo guardar la fuente.", "Could not save the metadata source.") });
            }
        };
        dialog.WindowInput += input =>
        {
            if (input.IsActionPressed("ui_cancel") && !options.GetPopup().Visible)
            {
                dialog.SetInputAsHandled();
                dialog.Hide();
            }
        };
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                dialog.QueueFree();
                if (IsInstanceValid(opener) && opener.IsInsideTree())
                    opener.GrabFocus();
            }
        };
        AddChild(dialog);
        var apply = dialog.GetOkButton();
        var cancel = dialog.GetCancelButton();
        options.FocusNeighborBottom = options.FocusNext = options.GetPathTo(apply);
        apply.FocusNeighborTop = apply.GetPathTo(options);
        apply.FocusNeighborBottom = apply.FocusNext = apply.GetPathTo(cancel);
        apply.FocusNeighborLeft = apply.FocusNeighborRight = apply.GetPathTo(cancel);
        cancel.FocusNeighborLeft = cancel.FocusNeighborRight = cancel.GetPathTo(apply);
        cancel.FocusNeighborTop = cancel.GetPathTo(options);
        dialog.PopupCentered(new Vector2I(490, 210));
        options.GrabFocus();
    }

    private void ShowMetadata(LauncherProfile active, GameEntry game, string search)
    {
        ClearScreen();
        _back = () => ShowLibrary(active, search);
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
        AddButton(T("Editar campos", "Edit fields"), () => ShowMetadataEditor(active, game, search));
        AddButton(T("Volver", "Back"), () => ShowLibrary(active, search));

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
                MetadataState.Waiting => T("Búsqueda en cola. Requiere conexión y una fuente habilitada.",
                    "Lookup queued. It needs a connection and an enabled source."),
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

    private void ShowMetadataEditor(LauncherProfile active, GameEntry game, string search)
    {
        ClearScreen();
        _back = () => ShowMetadata(active, game, search);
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
                ShowMetadata(active, game, search);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Game details save unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar. Si indicas un año, usa cuatro dígitos.",
                    "Could not save. Enter four digits if you specify a year.");
            }
        });
        AddButton(T("Volver", "Back"), () => ShowMetadata(active, game, search));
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
