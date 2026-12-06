using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ShowBulkMetadataEdit(Action returnToLibrary)
    {
        var marked = new Dictionary<long, string>();
        string[] labels = MetadataLabels();
        int fieldIndex = 0;
        string draft = "";
        Render();

        void Render(string filter = "", int page = 0, string notice = "")
        {
            var results = _library.ListPage(filter, page);
            ClearScreen();
            _back = returnToLibrary;
            AddHeading(T("Editar metadatos en lote", "Edit metadata in batch"));
            var filterInput = AddTextField(T("Buscar por título", "Search by title"), filter, 160);
            var search = new Button { Text = T("Buscar", "Search") };
            _content.AddChild(search);

            var games = new OptionButton { Name = "EditBatchGame", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            foreach (var game in results.Entries)
                games.AddItem(Caption(game));
            games.Visible = games.ItemCount > 0;
            if (games.Visible)
                games.Select(0);
            _content.AddChild(games);
            var select = new Button { Visible = games.Visible };
            _content.AddChild(select);
            var count = new Label();
            _content.AddChild(count);
            var previous = new Button { Text = T("Página anterior", "Previous page"), Visible = page > 0 };
            var next = new Button { Text = T("Página siguiente", "Next page"), Visible = results.HasMore };
            _content.AddChild(previous);
            _content.AddChild(next);
            var field = AddOptions(T("Campo", "Field"), labels);
            field.Name = "EditBatchField";
            field.Select(fieldIndex);
            var value = AddTextField(T("Nuevo valor", "New value"), draft, 500);
            var status = new Label { Text = notice, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _content.AddChild(status);
            var apply = new Button { Text = T("Revisar cambios", "Review changes") };
            _content.AddChild(apply);
            AddButton(T("Volver a la biblioteca", "Back to library"), returnToLibrary);

            filterInput.TextSubmitted += text => Continue(text, 0);
            search.Pressed += () => Continue(filterInput.Text, 0);
            previous.Pressed += () => Continue(filter, page - 1);
            next.Pressed += () => Continue(filter, page + 1);
            games.ItemSelected += _ => RefreshSelection();
            select.Pressed += () =>
            {
                var game = results.Entries[games.Selected];
                if (!marked.Remove(game.Id))
                    marked[game.Id] = GameName(game);
                games.SetItemText(games.Selected, Caption(game));
                RefreshSelection();
            };
            apply.Pressed += Confirm;
            RefreshSelection();
            (games.Visible ? (Control)games : filterInput).GrabFocus();

            string Caption(GameEntry game) => (marked.ContainsKey(game.Id) ? "✓ " : "") + GameName(game);

            void RefreshSelection()
            {
                bool selected = games.Selected >= 0 && marked.ContainsKey(results.Entries[games.Selected].Id);
                select.Text = selected ? T("Quitar juego del lote", "Remove game from batch") : T("Añadir juego al lote", "Add game to batch");
                count.Text = T($"Juegos marcados: {marked.Count}", $"Games marked: {marked.Count}");
                apply.Disabled = marked.Count == 0;
            }

            void Continue(string query, int targetPage)
            {
                fieldIndex = field.Selected;
                draft = value.Text;
                Render(query, targetPage);
            }

            void Confirm()
            {
                int column = field.Selected;
                string newValue = value.Text.Trim();
                if (column == (int)MetadataField.ReleaseYear && newValue.Length > 0
                    && (newValue.Length != 4 || !newValue.All(char.IsAsciiDigit) || newValue == "0000"))
                {
                    status.Text = T("Escribe un año de cuatro dígitos o deja el campo vacío.", "Enter a four-digit year or leave the field blank.");
                    value.GrabFocus();
                    return;
                }
                var (dialog, body, save, cancel) = CreatePreferencesDialog("ConfirmMetadataEditBatch",
                    T("Confirmar edición en lote", "Confirm batch edit"), apply);
                body.AddChild(new Label
                {
                    Text = newValue.Length == 0 ? T($"Vaciar {labels[column]} en {marked.Count} juegos.", $"Clear {labels[column]} in {marked.Count} games.")
                        : T($"Cambiar {labels[column]} en {marked.Count} juegos a «{newValue}».", $"Set {labels[column]} to “{newValue}” in {marked.Count} games."),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                });
                var included = new ItemList
                {
                    CustomMinimumSize = new Vector2(0, 120), WraparoundItems = false,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
                };
                foreach (string title in marked.Values)
                    included.AddItem(title);
                body.AddChild(included);
                included.Select(0);
                save.FocusNeighborTop = save.GetPathTo(included);
                cancel.FocusNeighborTop = cancel.GetPathTo(included);
                included.FocusNeighborBottom = included.GetPathTo(save);
                save.Pressed += () =>
                {
                    int total = marked.Count;
                    try
                    {
                        _database.Metadata.EditBatch(marked.Keys, (MetadataField)column, newValue);
                        dialog.Hide();
                        marked.Clear();
                        fieldIndex = column;
                        draft = "";
                        Render(filter, page, T($"Juegos actualizados: {total}", $"Games updated: {total}"));
                    }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Manual metadata batch unavailable ({error.GetType().Name}).");
                        dialog.Hide();
                        status.Text = T("No se pudo guardar la edición.", "Could not save the edit.");
                    }
                };
                OpenPreferencesDialog(dialog, new Vector2I(560, 390), cancel);
            }
        }

        static string GameName(GameEntry game) => $"{game.Title} · {game.Platform}" + (game.Edition.Length > 0 ? $" · {game.Edition}" : "");
    }

    private void ShowMetadataBatch(Action returnToLibrary)
    {
        var marked = new Dictionary<long, MetadataApproval>();
        Render();

        void Render(int page = 0, string notice = "")
        {
            var pending = _database.Metadata.ListPendingApprovals(page);
            if (page > 0 && pending.Games.Count == 0)
            {
                page = 0;
                pending = _database.Metadata.ListPendingApprovals();
            }
            ClearScreen();
            _back = returnToLibrary;
            AddHeading(T("Revisar metadatos en lote", "Review metadata in batch"));
            var status = new Label { Text = notice, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _content.AddChild(status);

            var games = new OptionButton { Name = "BatchGame", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            var candidates = new OptionButton { Name = "BatchCandidate", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            _content.AddChild(games);
            _content.AddChild(candidates);
            var fields = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _content.AddChild(fields);
            var mark = new Button { Text = T("Marcar coincidencia", "Mark match") };
            _content.AddChild(mark);
            var markedCount = new Label();
            _content.AddChild(markedCount);
            var previous = AddButton(T("Página anterior", "Previous page"), () => Render(page - 1));
            var next = AddButton(T("Página siguiente", "Next page"), () => Render(page + 1));
            previous.Visible = page > 0;
            next.Visible = pending.HasMore;
            var apply = AddButton(T("Aplicar lote", "Apply batch"), ApplyBatch);
            var refresh = AddButton(T("Actualizar coincidencias", "Refresh matches"), () => Render(page));
            AddButton(T("Volver a la biblioteca", "Back to library"), returnToLibrary);
            mark.Pressed += ToggleMark;

            for (int index = 0; index < pending.Games.Count; index++)
            {
                var game = pending.Games[index];
                games.AddItem(Caption(game));
            }
            games.ItemSelected += _ => SelectGame();
            candidates.ItemSelected += _ => ShowCandidate();
            bool available = pending.Games.Count > 0;
            games.Visible = candidates.Visible = fields.Visible = mark.Visible = available;
            if (available)
            {
                games.Select(0);
                SelectGame();
                games.GrabFocus();
            }
            else
            {
                if (status.Text.Length == 0)
                    status.Text = T("No hay coincidencias listas para revisar.", "No matches are ready for review.");
                refresh.GrabFocus();
            }
            UpdateCount();

            string Caption(PendingMetadata game) => (marked.ContainsKey(game.GameId) ? "✓ " : "") +
                $"{game.Title} · {game.Platform}" + (game.Edition.Length > 0 ? $" · {game.Edition}" : "");

            void SelectGame()
            {
                var game = pending.Games[games.Selected];
                candidates.Clear();
                int selection = 0;
                for (int index = 0; index < game.Review.Candidates.Count; index++)
                {
                    var candidate = game.Review.Candidates[index];
                    candidates.AddItem(candidate.Details.ReleaseYear.Length == 0 ? candidate.Label : $"{candidate.Label} · {candidate.Details.ReleaseYear}");
                    if (marked.TryGetValue(game.GameId, out var item) && item.SourceId == candidate.SourceId)
                        selection = index;
                }
                if (candidates.ItemCount > 0)
                    candidates.Select(selection);
                ShowCandidate();
            }

            MetadataApproval? CurrentApproval()
            {
                if (games.Selected < 0 || candidates.Selected < 0)
                    return null;
                var game = pending.Games[games.Selected];
                return new(game.GameId, game.Review.Revision, game.Review.Candidates[candidates.Selected].SourceId);
            }

            void ShowCandidate()
            {
                var approval = CurrentApproval();
                mark.Disabled = approval is null;
                mark.Text = T("Marcar coincidencia", "Mark match");
                fields.Text = "";
                if (approval is null)
                    return;
                if (marked.TryGetValue(approval.GameId, out var old) && old == approval)
                    mark.Text = T("Desmarcar coincidencia", "Unmark match");
                fields.Text = Summary(pending.Games[games.Selected].Review.Candidates[candidates.Selected].Details);
            }

            void UpdateCount()
            {
                markedCount.Text = T($"Juegos marcados: {marked.Count}", $"Games marked: {marked.Count}");
                apply.Disabled = marked.Count == 0;
            }

            void ToggleMark()
            {
                if (CurrentApproval() is not { } approval)
                    return;
                if (marked.TryGetValue(approval.GameId, out var old) && old == approval)
                    marked.Remove(approval.GameId);
                else
                    marked[approval.GameId] = approval;
                games.SetItemText(games.Selected, Caption(pending.Games[games.Selected]));
                ShowCandidate();
                UpdateCount();
            }

            void ApplyBatch()
            {
                int count = marked.Count;
                try
                {
                    bool saved = _database.Metadata.AcceptBatch(marked.Values);
                    marked.Clear();
                    Render(notice: saved
                        ? T($"Juegos actualizados: {count}", $"Games updated: {count}")
                        : T("Las coincidencias cambiaron. Vuelve a revisar y marcar el lote.", "The matches changed. Review and mark the batch again."));
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Metadata batch unavailable ({error.GetType().Name}).");
                    status.Text = T("No se pudo aplicar el lote.", "Could not apply the batch.");
                }
            }
        }
    }
}
