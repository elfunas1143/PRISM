using Godot;
using ProjectLauncher.Core;

/// <summary>
/// «Metadatos en lote» (look «Cartel» of the canvas approved 2026-12-23): one window with its two parts, the matches found
/// that wait for an approval and the edit of one field in many games. Nothing is saved without a confirmation.
/// </summary>
public partial class ProfilesScreen
{
    private void ShowBulkMetadataEdit(Action returnToLibrary) => ShowBatch(true, returnToLibrary);
    private void ShowMetadataBatch(Action returnToLibrary) => ShowBatch(false, returnToLibrary);

    /// <param name="onlyIfChanged">The return runs only when something was saved (the library under the window is then built again).</param>
    private void ShowBatch(bool edit, Action returnTo, bool onlyIfChanged = false)
    {
        var (window, ui, column) = CreatePrismBox("MetadataBatch", T("Metadatos en lote", "Batch metadata"), GetViewport().GuiGetFocusOwner(), 1240, 920);
        bool changed = false;
        var parts = ui.Row(10, "BatchParts");
        column.AddChild(parts);
        var reviewPart = ui.Chip("BatchPartReview", T("Revisar coincidencias", "Review matches"), !edit);
        var editPart = ui.Chip("BatchPartEdit", T("Editar un campo", "Edit a field"), edit);
        parts.AddChild(reviewPart);
        parts.AddChild(editPart);
        var body = ui.Row(28, "BatchBody");
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(body);
        var status = ui.Label("", 18, 500, ui.Soft, 26, wrap: true, name: "BatchStatus");
        status.Visible = false;
        column.AddChild(status);
        var footer = ui.Row(14, "BatchActions");
        column.AddChild(footer);
        var back = ui.Button("BatchBack", T("Biblioteca", "Library"), "prism-back");
        back.Pressed += window.Dialog.Hide;
        footer.AddChild(back);
        footer.AddChild(PrismUi.Spring());
        var actions = ui.Row(14);
        footer.AddChild(actions);
        Control? entry = null;
        MetadataCandidate? shownMatch = null;

        var approvals = new Dictionary<long, MetadataApproval>();
        var marked = new Dictionary<long, string>();
        int field = 0;
        reviewPart.Pressed += () => Show(false);
        editPart.Pressed += () => Show(true);
        Show(edit, first: true);
        // Each part has its own button.
        AddFinish(window, ui, () => actions.GetChildren().OfType<Button>().LastOrDefault(button => button.Name == "BatchApply" || button.Name == "EditBatchApply") is { } apply
            ? (apply, apply.Name == "BatchApply" ? T("Aplicar", "Apply") : T("Revisar cambios", "Review changes")) : (null, ""));
        OpenPrismPage(window, entry ?? (edit ? editPart : reviewPart), () =>
        {
            if (!onlyIfChanged || changed)
                returnTo();
        });

        void Say(string text)
        {
            status.Text = text;
            status.Visible = text.Length > 0;
        }

        void Show(bool editing, bool first = false)
        {
            if (!first && editing == edit)
                return;
            edit = editing;
            ui.MarkChip(reviewPart, !edit);
            ui.MarkChip(editPart, edit);
            Say("");
            Build();
        }

        void Build(string notice = "")
        {
            foreach (var host in new Container[] { body, actions })
                foreach (var child in host.GetChildren())
                {
                    host.RemoveChild(child);
                    child.QueueFree();
                }
            entry = null;
            Say(notice);
            if (edit)
                BuildEdit();
            else
                BuildReview();
        }

        (VBoxContainer Column, VBoxContainer List) Side(string caption, string name, string listName, Control? above = null)
        {
            var side = ui.Column(10, name);
            SetWide(side);
            body.AddChild(side);
            side.AddChild(ui.Label(caption, 20, 700, ui.Soft, 28));
            if (above is not null)
                side.AddChild(above);
            var scroll = ui.Scroll(listName + "Scroll", bar: false);
            side.AddChild(ScrollRoom(ui, scroll));
            var list = ui.Column(10, listName);
            var inset = ui.Inset(list, 6, 6, 6, 6);
            SetWide(inset);
            scroll.AddChild(inset);
            return (side, list);
        }

        PrismCard Row(string name, string title, string caption, long game, float height, float width, float cover, bool on, out PrismTick tick)
        {
            var row = new PrismCard(name, ui.Ph(height)) { AccessibilityName = title };
            row.Pad(ui, 18, 4, 18, 4);
            var line = ui.Row(16);
            row.Content.AddChild(line);
            tick = new PrismTick(ui, on) { Name = "Tick" };
            line.AddChild(tick);
            line.AddChild(GamePicture(ui, game, width, cover, 7, 128));
            var texts = ui.Column(0);
            texts.Alignment = BoxContainer.AlignmentMode.Center;
            SetWide(texts);
            line.AddChild(texts);
            texts.AddChild(ui.Label(title, 20, 700, line: 27, cut: true));
            if (caption.Length > 0)
                texts.AddChild(ui.Label(caption, 16, 400, ui.Dim, 23, cut: true));
            return row;
        }

        void Paint(PrismCard row, bool on) => ui.Paint(row, on ? ui.CardOn : ui.Card, on ? ui.Stroke : ui.EdgeLow, ui.Text);

        // ---- The matches ----
        void BuildReview()
        {
            var pending = new List<PendingMetadata>();
            var rows = new List<(PrismCard Row, PrismTick Tick)>();
            int page = 0, current = -1;
            var (_, list) = Side(T("Juegos con coincidencias", "Games with matches"), "BatchReview", "BatchGames");
            var (matchColumn, match) = Side(T("Coincidencia", "Match"), "BatchMatch", "BatchCandidate");
            var refresh = ui.Button("BatchRefresh", T("Actualizar", "Refresh"), "refresh");
            refresh.Pressed += () =>
            {
                Build();
                (entry ?? refresh).GrabFocus();
            };
            actions.AddChild(refresh);
            var apply = ui.Button("BatchApply", T("Aplicar", "Apply"), "check", PrismButton.Main);
            apply.Pressed += Apply;
            actions.AddChild(apply);
            var chips = new List<Control>();
            Button? more = null;
            Load();
            if (pending.Count == 0)
            {
                matchColumn.Visible = false;
                list.AddChild(ui.Label(T("No hay coincidencias listas para revisar.", "No matches are ready for review."), 18, 400, ui.Dim, 26, wrap: true, name: "BatchEmpty"));
            }
            else
                Look(0);
            Count();
            Wire();

            void Load()
            {
                var found = _database.Metadata.ListPendingApprovals(page++);
                more?.QueueFree();
                more = null;
                foreach (var game in found.Games)
                {
                    int index = pending.Count;
                    pending.Add(game);
                    var row = Row($"BatchGame{game.GameId}", game.Title, game.Platform + (game.Edition.Length > 0 ? " · " + game.Edition : ""), game.GameId, 92, 46, 68, approvals.ContainsKey(game.GameId), out var tick);
                    row.FocusEntered += () => Look(index);
                    row.Pressed += () => Toggle(index);
                    list.AddChild(row);
                    rows.Add((row, tick));
                    Paint(row, false);
                }
                if (found.HasMore)
                {
                    more = ui.Button("BatchMore", T("Ver más juegos", "Show more games"), "plus", height: 56);
                    more.Pressed += () =>
                    {
                        int first = pending.Count;
                        Load();
                        Wire();
                        if (first < rows.Count)
                            rows[first].Row.GrabFocus();
                    };
                    list.AddChild(more);
                }
                entry = rows.FirstOrDefault().Row;
            }

            MetadataCandidate Chosen(PendingMetadata game) => approvals.TryGetValue(game.GameId, out var approval)
                && game.Review.Candidates.FirstOrDefault(item => item.SourceId == approval.SourceId) is { } own ? own : game.Review.Candidates[0];

            void Look(int index)
            {
                if (index == current)
                    return;
                if (current >= 0)
                    Paint(rows[current].Row, false);
                current = index;
                Paint(rows[index].Row, true);
                ShowMatch(Chosen(pending[index]));
                Wire();
            }

            void ShowMatch(MetadataCandidate candidate)
            {
                var game = pending[current];
                foreach (var child in match.GetChildren())
                {
                    match.RemoveChild(child);
                    child.QueueFree();
                }
                chips.Clear();
                // Several games share a name: each match is a choice, with its year.
                if (game.Review.Candidates.Count > 1)
                {
                    var flow = new HFlowContainer { Name = "BatchCandidates" };
                    flow.AddThemeConstantOverride("h_separation", ui.Pi(8));
                    flow.AddThemeConstantOverride("v_separation", ui.Pi(8));
                    match.AddChild(flow);
                    foreach (var each in game.Review.Candidates)
                    {
                        var chip = ui.Chip($"BatchCandidate{chips.Count}", each.Details.ReleaseYear.Length == 0 ? each.Label : $"{each.Label} · {each.Details.ReleaseYear}", each == candidate);
                        chip.ClipText = true;
                        chip.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                        chip.CustomMinimumSize = new Vector2(Math.Min(chip.GetThemeFont("font").GetStringSize(chip.Text, fontSize: chip.GetThemeFontSize("font_size")).X + ui.Px(40), ui.Px(520)), chip.CustomMinimumSize.Y);
                        int at = chips.Count;
                        chip.Pressed += () =>
                        {
                            if (approvals.ContainsKey(game.GameId))
                                approvals[game.GameId] = new(game.GameId, game.Review.Revision, each.SourceId);
                            ShowMatch(each);
                            Wire();
                            chips[at].GrabFocus();
                        };
                        flow.AddChild(chip);
                        chips.Add(chip);
                    }
                }
                shownMatch = candidate;
                var card = ui.Panel(ui.CardOn, 18, 0, null, 24, 24);
                match.AddChild(card);
                var facts = ui.Column(0, "BatchFields");
                card.AddChild(facts);
                var top = ui.Row(22);
                facts.AddChild(top);
                top.AddChild(GamePicture(ui, game.GameId, 120, 179, 12, 256));
                var names = ui.Column(6);
                SetWide(names);
                top.AddChild(names);
                names.AddChild(ui.Label(candidate.Label, 28, 700, line: 38, wrap: true));
                names.AddChild(ui.Label("Wikidata", 18, 400, ui.Soft, 26));
                foreach (string line in Summary(candidate.Details).Split('\n').Where(text => text.Length > 0))
                {
                    int split = line.IndexOf(" · ", StringComparison.Ordinal);
                    facts.AddChild(ui.Gap(12));
                    facts.AddChild(new ColorRect { Color = ui.EdgeLow, CustomMinimumSize = ui.V(0, 2) });
                    facts.AddChild(ui.Gap(12));
                    var pair = ui.Row(18);
                    facts.AddChild(pair);
                    var caption = ui.Label(split < 0 ? "" : line[..split], 19, 400, ui.Faint, 27, wrap: true);
                    caption.CustomMinimumSize = new Vector2(ui.Ph(150), 0);
                    caption.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                    pair.AddChild(caption);
                    var value = ui.Label(split < 0 ? line : line[(split + 3)..], 19, 700, line: 27, wrap: true);
                    SetWide(value);
                    pair.AddChild(value);
                }
                match.GetParent().GetParent<ScrollContainer>().ScrollVertical = 0;
            }

            void Toggle(int index)
            {
                Look(index);
                var game = pending[index];
                if (!approvals.Remove(game.GameId))
                    approvals[game.GameId] = new(game.GameId, game.Review.Revision, (shownMatch ?? Chosen(game)).SourceId);
                rows[index].Tick.On = approvals.ContainsKey(game.GameId);
                Count();
            }

            void Count()
            {
                int count = approvals.Count;
                apply.Text = count == 0 ? T("Aplicar", "Apply") : count == 1 ? T("Aplicar a 1 juego", "Apply to 1 game") : T($"Aplicar a {count} juegos", $"Apply to {count} games");
                apply.Disabled = count == 0;
            }

            void Wire()
            {
                SetFocusRows(null, [[reviewPart, editPart], .. rows.Select(row => (IEnumerable<Control?>)[row.Row]), [more], [back, refresh, apply]]);
                // The matches of the game on show stand beside its row.
                LinkFocus(chips, vertical: false);
                foreach (var chip in chips)
                {
                    chip.FocusNeighborTop = chip.GetPathTo(editPart);
                    chip.FocusNeighborBottom = chip.GetPathTo(apply);
                }
                foreach (var (row, _) in rows)
                {
                    row.FocusNeighborLeft = row.GetPathTo(row);
                    row.FocusNeighborRight = row.GetPathTo(chips.FirstOrDefault() ?? row);
                }
                if (chips.Count > 0 && current >= 0)
                    chips[0].FocusNeighborLeft = chips[0].GetPathTo(rows[current].Row);
            }

            void Apply()
            {
                int count = approvals.Count;
                try
                {
                    bool saved = _database.Metadata.AcceptBatch(approvals.Values);
                    approvals.Clear();
                    changed |= saved;
                    Build(saved ? T($"Juegos actualizados: {count}", $"Games updated: {count}")
                        : T("Las coincidencias cambiaron. Vuelve a revisar y marcar el lote.", "The matches changed. Review and mark the batch again."));
                    (entry ?? reviewPart).GrabFocus();
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Metadata batch unavailable ({error.GetType().Name}).");
                    Say(T("No se pudo aplicar el lote.", "Could not apply the batch."));
                }
            }
        }

        // ---- One field in many games ----
        void BuildEdit()
        {
            string[] labels = MetadataLabels();
            var rows = new List<PrismCard>();
            int page = 0;
            Button? more = null;
            var filter = ui.Input("EditBatchFilter", placeholder: T("Buscar por título", "Search by title"), strong: false);
            filter.MaxLength = 160;
            var (_, list) = Side(T("1. Marca los juegos", "1. Mark the games"), "EditBatchLeft", "EditBatchGames", ui.Inset(filter, 0, 0, 0, 0));
            var debounce = new Godot.Timer { OneShot = true, WaitTime = 0.3 };
            filter.AddChild(debounce);
            filter.TextChanged += _ => debounce.Start();

            var side = ui.Column(22, "EditBatchForm");
            SetWide(side);
            body.AddChild(side);
            var (fieldGroup, flow) = ChipGroup(ui, T("2. Elige el campo", "2. Choose the field"), "EditBatchFields");
            var fields = new List<Button>();
            for (int index = 0; index < labels.Length; index++)
            {
                var chip = ui.Chip($"EditBatchField{(MetadataField)index}", labels[index], index == field);
                flow.AddChild(chip);
                fields.Add(chip);
            }
            var scroll = ui.Scroll("EditBatchFormScroll", bar: false);
            side.AddChild(ScrollRoom(ui, scroll));
            var inset = ui.Inset(fieldGroup, 6, 0, 6, 6);
            SetWide(inset);
            scroll.AddChild(inset);
            var value = ui.Input("EditBatchValue", placeholder: T("Vacío borra el campo", "Empty clears the field"));
            value.MaxLength = 500;
            side.AddChild(ui.Field(T("3. Escribe el nuevo valor", "3. Type the new value"), value));
            var note = ui.Note("info", "", "EditBatchSentence");
            side.AddChild(note);
            var sentence = (Label)note.FindChild("EditBatchSentence", true, false);
            var apply = ui.Button("EditBatchApply", T("Revisar cambios", "Review changes"), "check", PrismButton.Main);
            apply.Pressed += Confirm;
            actions.AddChild(apply);
            for (int index = 0; index < fields.Count; index++)
            {
                int own = index;
                fields[index].Pressed += () =>
                {
                    field = own;
                    for (int at = 0; at < fields.Count; at++)
                        ui.MarkChip(fields[at], at == field);
                    Explain();
                };
            }
            value.TextChanged += _ => Explain();
            debounce.Timeout += Restart;
            filter.TextSubmitted += _ => Restart();
            Load();
            Explain();

            void Restart()
            {
                page = 0;
                foreach (var child in list.GetChildren())
                {
                    list.RemoveChild(child);
                    child.QueueFree();
                }
                rows.Clear();
                more = null;
                Load();
            }

            void Load()
            {
                var results = _library.ListPage(filter.Text, page++);
                more?.QueueFree();
                more = null;
                foreach (var game in results.Entries)
                {
                    string title = $"{game.Title} · {game.Platform}" + (game.Edition.Length > 0 ? $" · {game.Edition}" : "");
                    var row = Row($"EditBatchGame{game.Id}", game.Title, "", game.Id, 72, 38, 56, marked.ContainsKey(game.Id), out var tick);
                    row.AccessibilityName = row.TooltipText = title;
                    Paint(row, marked.ContainsKey(game.Id));
                    row.Pressed += () =>
                    {
                        if (!marked.Remove(game.Id))
                            marked[game.Id] = title;
                        tick.On = marked.ContainsKey(game.Id);
                        Paint(row, tick.On);
                        Explain();
                    };
                    list.AddChild(row);
                    rows.Add(row);
                }
                if (rows.Count == 0)
                    list.AddChild(ui.Label(T("Ningún juego coincide con la búsqueda.", "No game matches the search."), 18, 400, ui.Dim, 26, wrap: true, name: "EditBatchEmpty"));
                if (results.HasMore)
                {
                    more = ui.Button("EditBatchMore", T("Ver más juegos", "Show more games"), "plus", height: 56);
                    more.Pressed += () =>
                    {
                        int first = rows.Count;
                        Load();
                        if (first < rows.Count)
                            rows[first].GrabFocus();
                    };
                    list.AddChild(more);
                }
                entry = rows.FirstOrDefault() ?? (Control)filter;
                Wire();
            }

            void Wire()
            {
                SetFocusRows(null, [[reviewPart, editPart], [filter], .. rows.Select(row => (IEnumerable<Control?>)[row]), [more], [back, apply]]);
                // The right column: the fields, in the lines the window gives them, and the value.
                foreach (var control in rows.Append<Control>(filter))
                {
                    control.FocusNeighborRight = control.GetPathTo(fields[field]);
                    control.FocusNeighborLeft = control.GetPathTo(control);
                }
                Callable.From(() =>
                {
                    if (!IsInstanceValid(value) || !value.IsInsideTree())
                        return;
                    var lines = fields.GroupBy(chip => Mathf.RoundToInt(chip.Position.Y)).OrderBy(group => group.Key).Select(group => group.Cast<Control?>()).ToArray();
                    var left = rows.FirstOrDefault() ?? (Control)filter;
                    for (int at = 0; at < lines.Length; at++)
                    {
                        var line = lines[at].OfType<Control>().ToList();
                        LinkFocus(line, vertical: false);
                        line[0].FocusNeighborLeft = line[0].GetPathTo(left);
                        foreach (var chip in line)
                        {
                            Control Near(IEnumerable<Control?> other) => other.OfType<Control>().MinBy(each => Math.Abs(each.Position.X - chip.Position.X))!;
                            chip.FocusNeighborTop = chip.GetPathTo(at == 0 ? editPart : Near(lines[at - 1]));
                            chip.FocusNeighborBottom = chip.GetPathTo(at == lines.Length - 1 ? value : Near(lines[at + 1]));
                        }
                    }
                    value.FocusNeighborTop = value.GetPathTo(fields[^1]);
                    value.FocusNeighborBottom = value.GetPathTo(apply);
                    value.FocusNeighborLeft = value.GetPathTo(left);
                    value.FocusNeighborRight = value.GetPathTo(value);
                }).CallDeferred();
            }

            string Sentence(string text)
            {
                string games = marked.Count == 1 ? T("1 juego", "1 game") : T($"{marked.Count} juegos", $"{marked.Count} games");
                return text.Length == 0 ? T($"Vaciar {labels[field]} en {games}.", $"Clear {labels[field]} in {games}.")
                    : T($"Cambiar {labels[field]} en {games} a «{text}».", $"Set {labels[field]} to “{text}” in {games}.");
            }

            void Explain()
            {
                sentence.Text = marked.Count == 0 ? T("Marca los juegos que quieres cambiar.", "Mark the games you want to change.") : Sentence(value.Text.Trim());
                apply.Disabled = marked.Count == 0;
            }

            void Confirm()
            {
                string newValue;
                try { newValue = GameDetails.ValidateValue((MetadataField)field, value.Text); }
                catch (ArgumentException)
                {
                    Say(MetadataInputError((MetadataField)field));
                    value.GrabFocus();
                    return;
                }
                Say("");
                var (dialog, content, save, cancel) = CreatePreferencesDialog("ConfirmMetadataEditBatch", T("Confirmar edición en lote", "Confirm batch edit"), apply);
                content.AddChild(new Label { Text = Sentence(newValue), AutowrapMode = TextServer.AutowrapMode.WordSmart });
                var included = new ItemList
                {
                    Name = "EditBatchMarked", AccessibilityName = T("Juegos afectados", "Affected games"),
                    CustomMinimumSize = new Vector2(0, 120), WraparoundItems = false,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
                };
                foreach (string title in marked.Values)
                    included.AddItem(title);
                content.AddChild(included);
                included.Select(0);
                save.FocusNeighborTop = save.GetPathTo(included);
                cancel.FocusNeighborTop = cancel.GetPathTo(included);
                included.FocusNeighborBottom = included.GetPathTo(save);
                save.Pressed += () =>
                {
                    int total = marked.Count;
                    try
                    {
                        _database.Metadata.EditBatch(marked.Keys, (MetadataField)field, newValue);
                        dialog.Hide();
                        marked.Clear();
                        changed = true;
                        Build(T($"Juegos actualizados: {total}", $"Games updated: {total}"));
                        entry?.GrabFocus();
                    }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Manual metadata batch unavailable ({error.GetType().Name}).");
                        dialog.Hide();
                        Say(T("No se pudo guardar la edición.", "Could not save the edit."));
                    }
                };
                OpenPreferencesDialog(dialog, new Vector2I(560, 390), cancel);
            }
        }
    }
}
