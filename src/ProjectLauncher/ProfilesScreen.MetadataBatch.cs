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
            var screen = BeginUniversalPage("EditBatch", "text", T("Editar metadatos en lote", "Edit metadata in batch"),
                T("Marca los juegos, elige un campo y escribe su nuevo valor", "Mark the games, choose a field and type its new value"));
            _back = returnToLibrary;
            var count = new Label { ThemeTypeVariation = "UniversalCaption" };
            screen.HeaderEnd.AddChild(count);

            var searchRow = new HBoxContainer();
            searchRow.AddThemeConstantOverride("separation", screen.Px(10));
            screen.Main.AddChild(searchRow);
            var filterInput = PageField(screen, searchRow, "EditBatchFilter", T("Buscar por título", "Search by title"), filter, 160);
            filterInput.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var search = PageButton(screen, searchRow, "EditBatchSearch", "search", T("Buscar", "Search"), () => { });
            var games = PageList(screen, screen.Main, "EditBatchGame", T("Juegos", "Games"));
            foreach (var game in results.Entries)
                games.AddItem(Caption(game));
            if (games.ItemCount > 0)
                games.Select(0);
            var empty = PageNote(screen.Main, "EditBatchEmpty", T("Ningún juego coincide con la búsqueda.", "No game matches the search."));
            empty.Visible = games.ItemCount == 0;
            var listActions = new HFlowContainer();
            listActions.AddThemeConstantOverride("h_separation", screen.Px(10));
            screen.Main.AddChild(listActions);
            var select = PageButton(screen, listActions, "EditBatchMark", "check", "", () => { });
            select.Visible = games.ItemCount > 0;
            var previous = PageButton(screen, listActions, "EditBatchPrevious", "previous", T("Página anterior", "Previous page"), () => { });
            var next = PageButton(screen, listActions, "EditBatchNext", "next", T("Página siguiente", "Next page"), () => { });
            previous.Visible = page > 0;
            next.Visible = results.HasMore;
            // The change: the field and its new value, in one row under the games.
            var change = new HBoxContainer();
            change.AddThemeConstantOverride("separation", screen.Px(10));
            screen.Main.AddChild(change);
            var field = new OptionButton { Name = "EditBatchField", AccessibilityName = T("Campo", "Field"), CustomMinimumSize = new Vector2(screen.Px(240), screen.Px(42)),
                TooltipText = T("Campo", "Field") };
            foreach (string label in labels)
                field.AddItem(label);
            field.Select(fieldIndex);
            change.AddChild(field);
            var value = PageField(screen, change, "EditBatchValue", T("Nuevo valor", "New value"), draft, 500);
            value.RightIcon = null;
            value.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;

            PageSection(screen, screen.Side, T("Juegos marcados", "Marked games"));
            var included = new ItemList { Name = "EditBatchMarked", AccessibilityName = T("Juegos marcados", "Marked games"), FocusMode = FocusModeEnum.None,
                SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, screen.Px(80)), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            screen.Side.AddChild(included);
            var status = PageNote(screen.Side, "EditBatchStatus", notice);
            var apply = PageButton(screen, screen.Actions, "EditBatchApply", "check", T("Revisar cambios", "Review changes"), () => { }, primary: true);
            var back = PageButton(screen, screen.Actions, "EditBatchBack", "back", T("Volver a la biblioteca", "Back to library"), returnToLibrary);

            filterInput.TextSubmitted += text => Continue(text, 0);
            search.Pressed += () => Continue(filterInput.Text, 0);
            previous.Pressed += () => Continue(filter, page - 1);
            next.Pressed += () => Continue(filter, page + 1);
            games.ItemSelected += _ => RefreshSelection();
            // Confirm on a game marks or unmarks it, like the button.
            games.ItemActivated += _ => Toggle();
            select.Pressed += Toggle;
            apply.Pressed += Confirm;
            var keyboard = filterInput.GetParent().GetChild<Control>(1);
            SetFocusRows(null, [filterInput, keyboard, search], [games], listActions.GetChildren().OfType<Control>(),
                [field, value, value.GetParent().GetChild<Control>(1)], [apply, back]);
            RefreshSelection();
            (games.ItemCount > 0 ? (Control)games : filterInput).GrabFocus();

            int Current() => games.GetSelectedItems() is { Length: > 0 } chosen ? chosen[0] : -1;

            void Toggle()
            {
                if (Current() is not (>= 0 and var index))
                    return;
                var game = results.Entries[index];
                if (!marked.Remove(game.Id))
                    marked[game.Id] = GameName(game);
                games.SetItemText(index, Caption(game));
                RefreshSelection();
            }

            string Caption(GameEntry game) => (marked.ContainsKey(game.Id) ? "✓ " : "") + GameName(game);

            void RefreshSelection()
            {
                bool selected = Current() >= 0 && marked.ContainsKey(results.Entries[Current()].Id);
                select.Text = selected ? T("Quitar juego del lote", "Remove game from batch") : T("Añadir juego al lote", "Add game to batch");
                count.Text = T($"Juegos marcados: {marked.Count}", $"Games marked: {marked.Count}");
                apply.Disabled = marked.Count == 0;
                included.Clear();
                foreach (string title in marked.Values)
                    included.AddItem(title);
                if (marked.Count == 0)
                    included.AddItem(T("Ninguno todavía", "None yet"), selectable: false);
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
                string newValue;
                try { newValue = GameDetails.ValidateValue((MetadataField)column, value.Text); }
                catch (ArgumentException)
                {
                    status.Text = MetadataInputError((MetadataField)column);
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
                    AccessibilityName = T("Juegos afectados", "Affected games"),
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
            var screen = BeginUniversalPage("MetadataBatch", "document", T("Revisar metadatos en lote", "Review metadata in batch"),
                T("Coincidencias listas para aprobar; nada se aplica sin tu confirmación", "Matches ready to approve; nothing is applied without your confirmation"));
            _back = returnToLibrary;
            var markedCount = new Label { ThemeTypeVariation = "UniversalCaption" };
            screen.HeaderEnd.AddChild(markedCount);

            PageSection(screen, screen.Main, T("Juegos", "Games"));
            var games = PageList(screen, screen.Main, "BatchGame", T("Juegos con coincidencias", "Games with matches"));
            var status = PageNote(screen.Main, "BatchStatus", notice);
            var pages = new HFlowContainer();
            pages.AddThemeConstantOverride("h_separation", screen.Px(10));
            screen.Main.AddChild(pages);
            var previous = PageButton(screen, pages, "BatchPrevious", "previous", T("Página anterior", "Previous page"), () => Render(page - 1));
            var next = PageButton(screen, pages, "BatchNext", "next", T("Página siguiente", "Next page"), () => Render(page + 1));
            previous.Visible = page > 0;
            next.Visible = pending.HasMore;

            PageSection(screen, screen.Side, T("Coincidencia", "Match"));
            var candidates = new OptionButton { Name = "BatchCandidate", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                AccessibilityName = T("Coincidencia", "Match"), CustomMinimumSize = new Vector2(0, screen.Px(42)) };
            screen.Side.AddChild(candidates);
            var factsScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                CustomMinimumSize = new Vector2(0, screen.Px(120)) };
            screen.Side.AddChild(factsScroll);
            var fields = new GridContainer { Name = "BatchFields", Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            fields.AddThemeConstantOverride("h_separation", screen.Px(16));
            fields.AddThemeConstantOverride("v_separation", screen.Px(6));
            factsScroll.AddChild(fields);
            var apply = PageButton(screen, screen.Actions, "BatchApply", "check", T("Aplicar lote", "Apply batch"), ApplyBatch, primary: true);
            var mark = PageButton(screen, screen.Actions, "BatchMark", "flag", T("Marcar coincidencia", "Mark match"), () => { });
            var refresh = PageButton(screen, screen.Actions, "BatchRefresh", "refresh", T("Actualizar coincidencias", "Refresh matches"), () => Render(page));
            var back = PageButton(screen, screen.Actions, "BatchBack", "back", T("Volver a la biblioteca", "Back to library"), returnToLibrary);
            mark.Pressed += ToggleMark;

            for (int index = 0; index < pending.Games.Count; index++)
            {
                var game = pending.Games[index];
                games.AddItem(Caption(game));
            }
            games.ItemSelected += _ => SelectGame();
            // Confirm on a game marks or unmarks its match.
            games.ItemActivated += _ => ToggleMark();
            candidates.ItemSelected += _ => ShowCandidate();
            bool available = pending.Games.Count > 0;
            games.Visible = candidates.Visible = factsScroll.Visible = mark.Visible = available;
            screen.Side.GetParent<Control>().Visible = available;
            SetFocusRows(null, [games, candidates], pages.GetChildren().OfType<Control>(), screen.Actions.GetChildren().OfType<Control>());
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
            _ = back;

            int SelectedGame() => games.GetSelectedItems() is { Length: > 0 } chosen ? chosen[0] : -1;

            string Caption(PendingMetadata game) => (marked.ContainsKey(game.GameId) ? "✓ " : "") +
                $"{game.Title} · {game.Platform}" + (game.Edition.Length > 0 ? $" · {game.Edition}" : "");

            void SelectGame()
            {
                if (SelectedGame() < 0)
                    return;
                var game = pending.Games[SelectedGame()];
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
                if (SelectedGame() < 0 || candidates.Selected < 0)
                    return null;
                var game = pending.Games[SelectedGame()];
                return new(game.GameId, game.Review.Revision, game.Review.Candidates[candidates.Selected].SourceId);
            }

            void ShowCandidate()
            {
                var approval = CurrentApproval();
                mark.Disabled = approval is null;
                mark.Text = T("Marcar coincidencia", "Mark match");
                foreach (var child in fields.GetChildren())
                {
                    fields.RemoveChild(child);
                    child.QueueFree();
                }
                if (approval is null)
                    return;
                if (marked.TryGetValue(approval.GameId, out var old) && old == approval)
                    mark.Text = T("Desmarcar coincidencia", "Unmark match");
                // Each field as a caption and its value, like a details card.
                foreach (string line in Summary(pending.Games[SelectedGame()].Review.Candidates[candidates.Selected].Details).Split('\n'))
                {
                    int split = line.IndexOf(" · ", StringComparison.Ordinal);
                    fields.AddChild(new Label { Text = split < 0 ? "" : line[..split], ThemeTypeVariation = "UniversalCaption", VerticalAlignment = VerticalAlignment.Top });
                    fields.AddChild(new Label { Text = split < 0 ? line : line[(split + 3)..], AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(screen.Px(160), 0) });
                }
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
                games.SetItemText(SelectedGame(), Caption(pending.Games[SelectedGame()]));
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
