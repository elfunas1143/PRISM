using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ShowCommonsArtwork(LauncherProfile active, GameEntry game, Button opener, Label screenStatus)
    {
        var kinds = ResourceKinds.Where(kind => kind is not (ResourceKind.Music or ResourceKind.Manual)
            && active.Settings.Resources.Allows(active.Settings.Interfaces, kind)).ToArray();
        if (kinds.Length == 0)
        {
            screenStatus.Text = T("Activa un tipo de imagen en Preferencias de recursos.", "Enable an image type in Resource preferences.");
            return;
        }

        var (dialog, body, save, cancel) = CreatePreferencesDialog("CommonsArtwork", T("Imágenes de Wikimedia Commons", "Wikimedia Commons images"), opener);
        var query = AddTextField(T("Buscar o escribir File: seguido del nombre exacto", "Search or enter File: and the exact name"),
            game.Title, 160, body);
        var search = new Button { Text = T("Buscar", "Search"), Name = "CommonsFind" };
        body.AddChild(search);
        var files = new OptionButton { Name = "CommonsResults", Visible = false, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        body.AddChild(files);
        var detail = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(detail);
        var open = new Button { Text = T("Ver imagen y licencia", "View image and license"), Visible = false };
        body.AddChild(open);
        var kind = new OptionButton { Name = "CommonsResourceType", AccessibilityName = T("Tipo de recurso", "Resource type") };
        foreach (var resource in kinds)
            kind.AddItem(ResourceName(resource), (int)resource);
        kind.Select(0);
        body.AddChild(new Label { Text = T("Tipo de recurso", "Resource type") });
        body.AddChild(kind);
        save.Text = T("Añadir a la cola", "Add to queue");
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        var lifetime = new CancellationTokenSource();
        CancellationToken token = lifetime.Token;
        dialog.PopupHide += () => { lifetime.Cancel(); lifetime.Dispose(); };
        IReadOnlyList<CommonsArtworkCandidate> candidates = [];
        bool busy = false;

        search.Pressed += Search;
        query.TextSubmitted += _ => Search();
        files.ItemSelected += _ => Refresh();
        open.Pressed += () =>
        {
            if (files.Selected >= 0)
                OS.ShellOpen(candidates[files.Selected].Page.AbsoluteUri);
        };
        save.Pressed += () =>
        {
            if (files.Selected < 0 || busy)
                return;
            try
            {
                bool added = _database.Downloads.EnqueueCommons(active.Id, game.Id, (ResourceKind)kind.GetSelectedId(),
                    candidates[files.Selected], ready: false);
                screenStatus.Text = added ? T("Imagen añadida a Descargas de recursos.", "Image added to Resource downloads.")
                    : T("La imagen ya estaba en la cola.", "The image was already queued.");
                dialog.Hide();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Commons queue insertion unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudo añadir la imagen a la cola.", "Could not queue the image.");
            }
        };
        Refresh();
        OpenPreferencesDialog(dialog, new Vector2I(700, 510), query);

        async void Search()
        {
            if (busy || string.IsNullOrWhiteSpace(query.Text))
                return;
            busy = true;
            candidates = [];
            files.Clear();
            status.Text = T("Buscando imágenes CC0…", "Looking for CC0 images…");
            Refresh();
            try
            {
                candidates = await CommonsProvider.FindAsync(query.Text, token);
                if (token.IsCancellationRequested || !IsInstanceValid(dialog))
                    return;
                foreach (var image in candidates)
                    files.AddItem(image.Name);
                if (files.ItemCount > 0)
                    files.Select(0);
                status.Text = candidates.Count == 0 ? T("No se encontraron imágenes CC0 compatibles.", "No compatible CC0 images were found.") : "";
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error)
            {
                if (!token.IsCancellationRequested && IsInstanceValid(status))
                {
                    GD.PushWarning($"Commons lookup unavailable ({error.GetType().Name}).");
                    status.Text = error is MetadataThrottledException
                        ? T("Commons ha limitado las consultas. Intenta más tarde.", "Commons has limited requests. Try again later.")
                        : T("No se pudo buscar. Revisa la conexión e inténtalo de nuevo.", "Could not search. Check your connection and try again.");
                }
            }
            finally
            {
                if (!token.IsCancellationRequested && IsInstanceValid(dialog))
                {
                    busy = false;
                    Refresh();
                    (files.Visible ? (Control)files : search).GrabFocus();
                }
            }
        }

        void Refresh()
        {
            bool hasFile = !busy && files.Selected >= 0 && files.Selected < candidates.Count;
            files.Visible = open.Visible = hasFile;
            save.Disabled = !hasFile;
            search.Disabled = busy;
            detail.Text = hasFile ? $"{CommonsArtwork.License} · {FormatBytes(candidates[files.Selected].Bytes)}" : "";
            Control[] controls = hasFile ? [query, search, files, open, kind, save, cancel] : [query, search, kind, cancel];
            SetFocusCycle(controls.Where(control => control != search || !search.Disabled).ToArray());
            save.FocusNeighborLeft = save.FocusNeighborRight = save.GetPathTo(cancel);
            cancel.FocusNeighborLeft = cancel.FocusNeighborRight = cancel.GetPathTo(hasFile ? save : cancel);
        }
    }
}
