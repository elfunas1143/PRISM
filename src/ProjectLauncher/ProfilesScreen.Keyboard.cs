using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The on-screen keyboard (R13-02; look «Franja» of the canvas approved 2026-12-24): a sheet at the foot of the screen,
/// so what is being written stays in view above it, with the typed text, a row of suggestions, a traditional QWERTY layout with ñ, rounded keys and the function keys (shift, symbols, space,
/// delete, cursor and Done). It works entirely with the controller (□ deletes, △ adds a space, L1/R1 move the cursor,
/// L2 shifts, R2 or Start confirm, ○ cancels), with the physical keyboard (typing, Backspace, Delete, Enter, Ctrl+V) and
/// with the mouse. It writes in any field: Done copies the text to the field; cancelling leaves the field untouched.
/// </summary>
public partial class ProfilesScreen
{
    private const string KeyboardName = "OnScreenKeyboard";

    private static readonly string[] KeyboardLetters = ["1234567890", "qwertyuiop", "asdfghjklñ", "zxcvbnm"];
    private static readonly string[] KeyboardSymbols = ["~[]{}<>|^\"", "!@#$%&*()=", "áéíóúü¿¡?+", "-_/\\:;'"];

    private void OpenKeyboard(LineEdit field, Control returnTo)
    {
        if (!IsInstanceValid(field) || !field.IsInsideTree() || AllPopups().Any(popup => popup.Name == KeyboardName && popup.Visible))
            return;
        // The focus coming back to the field when the keyboard closes does not open it again.
        if (returnTo == field)
            TextEntry.SkipNextFocus(field);
        string caption = field.PlaceholderText.Trim().Length > 0 ? field.PlaceholderText.Trim() : T("Teclado", "Keyboard");
        var (window, ui, board) = CreatePrismWindow(KeyboardName, caption, returnTo, back: new Color(13 / 255f, 9 / 255f, 26 / 255f, _display.HighContrast ? 0.75f : 0.45f));
        RetireActions(window);
        var sheet = ui.Panel(ui.Window, padX: 120, padY: 24);
        sheet.Name = "Box";
        sheet.MouseFilter = MouseFilterEnum.Stop;
        sheet.CustomMinimumSize = ui.V(0, 640);
        var edge = (StyleBoxFlat)sheet.GetThemeStylebox("panel");
        edge.BorderColor = ui.Stroke;
        edge.BorderWidthTop = Math.Max(1, ui.Pi(2));
        edge.ContentMarginTop = ui.Px(28);
        ui.Pin(board, sheet, 0, null, 0, 0);
        var body = ui.Column(14, "KeyboardBody");
        // Over the search of the Panel X, the keys take the place of the results, on the same plate.
        var plate = field.Name == "GlobalSearchField" && SkinOver(FrontInterface()?.Type) == EditSkin.Panel && FreshProfile(_store.GetActiveProfile()!) is var writer
            ? new PanelPlate(this, writer, T("BUSCAR", "SEARCH"), window.Dialog) : null;
        if (plate is null)
            sheet.AddChild(body);
        else
        {
            sheet.Visible = false;
            plate.Inner.AddChild(body);
        }

        string draft = field.Text;
        int caret = draft.Length;
        bool shift = false, symbols = false, confirmed = false;

        var written = ui.Row(22);
        ((Container?)plate?.Entry ?? body).AddChild(written);
        var about = ui.Caption(caption.Length > 42 ? caption[..41] + "…" : caption);
        written.AddChild(about);
        var text = ui.Input("KeyboardText", draft, height: 64, size: 26);
        text.MaxLength = field.MaxLength;
        text.Secret = field.Secret;
        text.FocusMode = FocusModeEnum.None;
        text.MouseFilter = MouseFilterEnum.Ignore;
        text.CaretBlink = true;
        text.ContextMenuEnabled = false;
        text.AccessibilityName = T("Texto escrito", "Typed text");
        text.AddThemeStyleboxOverride("normal", ui.Box(ui.Card, 14, 2, ui.Main, 20));
        if (plate is not null)
        {
            about.Visible = false;
            PanelFieldLook(text, ui.Pi(38));
        }
        text.AddThemeConstantOverride("caret_width", Math.Max(1, ui.Pi(3)));
        SetWide(text);
        text.Set("caret_force_displayed", true);
        written.AddChild(text);

        // The row keeps its place without suggestions, so the keys never move while writing.
        var suggested = ui.Row(12);
        suggested.CustomMinimumSize = new Vector2(0, ui.Ph(44));
        body.AddChild(suggested);
        var suggestedCaption = ui.Label(T("Sugerencias", "Suggestions"), 18, 400, ui.Dim);
        suggested.AddChild(suggestedCaption);
        var suggestions = ui.Row(12, "KeyboardSuggestions");
        SetWide(suggestions);
        suggested.AddChild(suggestions);
        var pool = (TextEntry.SuggestionsFor(field)?.Invoke() ?? KeyboardDefaultSuggestions())
            .Where(item => item.Trim().Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(4000).ToList();

        var keys = ui.Column(10, "KeyboardKeys");
        body.AddChild(keys);

        Button Key(HBoxContainer row, string name, string label, float units, Action press, string? spoken = null, PrismButton kind = PrismButton.Plain, string? icon = null)
        {
            bool word = label.Length > 1;
            var key = ui.Button(name, label, icon, kind, 64, word ? 19 : 26, 22, padLeft: 6, padRight: 6);
            // Every row shares its width among its keys.
            key.CustomMinimumSize = new Vector2(ui.Px(40), ui.Ph(64));
            key.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            key.SizeFlagsStretchRatio = units;
            key.Alignment = HorizontalAlignment.Center;
            key.ClipText = true;
            key.AccessibilityName = spoken ?? label;
            if (kind == PrismButton.Plain)
            {
                ui.Style(key, word ? 19 : 26, 500);
                ui.Paint(key, units != 1 && name != "KeySpace" || icon is not null ? ui.PanelMid : ui.Card, ui.Edge, ui.Text, 14, 2, 6, 6);
                // The key selected is the one filled with lavender.
                key.AddThemeStyleboxOverride("focus", ui.Box(ui.Main, 14, 2, ui.Main));
                key.AddThemeColorOverride("font_focus_color", ui.Ink);
                key.AddThemeColorOverride("icon_focus_color", ui.Ink);
            }
            if (plate is not null)
            {
                PanelKeyLook(key, ui.Pi(word ? 22 : 28), left: units != 1);
                if (word)
                    key.Text = label.ToUpper(PlayCulture());
            }
            key.Pressed += press;
            row.AddChild(key);
            return key;
        }

        HBoxContainer Row()
        {
            var row = ui.Row(10);
            keys.AddChild(row);
            return row;
        }

        Button layer = null!;
        var characterKeys = new List<(Button Key, int Row, int Column)>();
        var rows = new HBoxContainer[5];
        for (int line = 0; line < 4; line++)
        {
            rows[line] = Row();
            if (line == 3)
                Key(rows[line], "KeyShift", T("Mayús", "Shift"), 1.6f, ToggleShift, T("Mayúsculas", "Shift"));
            for (int column = 0; column < KeyboardLetters[line].Length; column++)
            {
                var key = Key(rows[line], $"Key{line}_{column}", "", 1, () => { });
                characterKeys.Add((key, line, column));
                key.Pressed += () => Insert(key.Text);
            }
            if (line == 3)
                Key(rows[line], "KeyDelete", T("Borrar", "Delete"), 1.6f, Delete, icon: "back");
        }
        rows[4] = Row();
        layer = Key(rows[4], "KeySymbols", "?123", 1.6f, () =>
        {
            symbols = !symbols;
            Relabel();
        }, T("Símbolos", "Symbols"));
        Key(rows[4], "KeyComma", ",", 1, () => Insert(","), TextEntry.SpokenName(',', Spanish));
        Key(rows[4], "KeySpace", T("Espacio", "Space"), 4, () => Insert(" "));
        Key(rows[4], "KeyPeriod", ".", 1, () => Insert("."), TextEntry.SpokenName('.', Spanish));
        Key(rows[4], "KeyLeft", "", 1, () => MoveCaret(-1), T("Mover el cursor a la izquierda", "Move the cursor left"), icon: "back");
        Key(rows[4], "KeyRight", "", 1, () => MoveCaret(1), T("Mover el cursor a la derecha", "Move the cursor right"), icon: "chevron");
        Key(rows[4], "KeyDone", T("Confirmar", "Done"), 2.2f, Confirm, kind: PrismButton.Main, icon: "check");

        body.AddChild(PrismUi.Spring(vertical: true));
        var help = PrismHintRow(ui, "KeyboardHelp");
        help.Alignment = BoxContainer.AlignmentMode.Center;
        if (plate is not null)
            help.Modulate = suggestedCaption.Modulate = PanelInk("#b8f060");
        body.AddChild(help);
        PrismWindowHints(window.Dialog, help, (confirm, back) =>
        {
            if (_lastInput != InputKind.Controller)
                return [new(confirm, T("Confirmar", "Done"), Confirm), new(T("Retroceso", "Backspace"), T("Borrar", "Delete"), Delete),
                    new(T("Inicio|Fin", "Home|End"), T("Mover el cursor", "Move the cursor"), null), new("Ctrl|V", T("Pegar", "Paste"), null), new(back, T("Cancelar", "Cancel"), window.Dialog.Hide)];
            string Of(JoyButton button) => LauncherInput.ButtonName(button, CurrentSymbols());
            bool sony = Of(JoyButton.LeftShoulder) == "L1";
            return [new(Of(JoyButton.X), T("Borrar", "Delete"), Delete), new(Of(JoyButton.Y), T("Espacio", "Space"), () => Insert(" ")),
                new($"{Of(JoyButton.LeftShoulder)}|{Of(JoyButton.RightShoulder)}", T("Mover el cursor", "Move the cursor"), null),
                new(sony ? "L2" : "LT", T("Mayúsculas", "Shift"), ToggleShift), new(sony ? "R2" : "RT", T("Confirmar", "Done"), Confirm), new(back, T("Cancelar", "Cancel"), window.Dialog.Hide)];
        });

        Relabel();
        Render();

        window.Dialog.WindowInput += input =>
        {
            if (!IsInstanceValid(window.Dialog) || !window.Dialog.Visible)
                return;
            if (input is InputEventJoypadButton { Pressed: true } button)
            {
                Action? act = button.ButtonIndex switch
                {
                    JoyButton.X => Delete,
                    JoyButton.Y => () => Insert(" "),
                    JoyButton.LeftShoulder => () => MoveCaret(-1),
                    JoyButton.RightShoulder => () => MoveCaret(1),
                    JoyButton.Start => Confirm,
                    JoyButton.LeftStick => ToggleShift,
                    _ => null
                };
                if (act is null)
                    return;
                window.Dialog.SetInputAsHandled();
                act();
            }
            else if (input is InputEventJoypadMotion motion && motion.AxisValue > 0.6f && !input.IsEcho()
                && motion.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight)
            {
                // A trigger is held across several motion events; only the first crossing acts.
                string meta = motion.Axis == JoyAxis.TriggerLeft ? "trigger_left" : "trigger_right";
                if (window.Dialog.HasMeta(meta))
                    return;
                window.Dialog.SetMeta(meta, true);
                _spentTriggers.Add(motion.Axis);
                window.Dialog.SetInputAsHandled();
                if (motion.Axis == JoyAxis.TriggerLeft)
                    ToggleShift();
                else
                    Confirm();
            }
            else if (input is InputEventJoypadMotion release && release.AxisValue < 0.3f && release.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight)
                window.Dialog.RemoveMeta(release.Axis == JoyAxis.TriggerLeft ? "trigger_left" : "trigger_right");
            else if (input is InputEventKey { Pressed: true } key)
            {
                bool handled = true;
                switch (key.Keycode)
                {
                    case Godot.Key.Backspace: Delete(); break;
                    case Godot.Key.Delete: DeleteForward(); break;
                    case Godot.Key.Enter or Godot.Key.KpEnter: Confirm(); break;
                    case Godot.Key.Home: caret = 0; Render(); break;
                    case Godot.Key.End: caret = draft.Length; Render(); break;
                    case Godot.Key.V when key.CtrlPressed: Insert(DisplayServer.ClipboardGet().ReplaceLineEndings(" ")); break;
                    default:
                        handled = key.Unicode >= 32 && !key.CtrlPressed && !key.AltPressed && key.Keycode != Godot.Key.Escape;
                        if (handled)
                            Insert(char.ConvertFromUtf32((int)key.Unicode));
                        break;
                }
                if (handled)
                    window.Dialog.SetInputAsHandled();
            }
        };

        OpenFullScreenWindow(window.Dialog, characterKeys[0].Key);

        void Insert(string characters)
        {
            if (characters.Length == 0)
                return;
            if (field.MaxLength > 0 && draft.Length + characters.Length > field.MaxLength)
                characters = characters[..Math.Max(0, field.MaxLength - draft.Length)];
            draft = draft.Insert(caret, characters);
            caret += characters.Length;
            // As on the console, the shift is for one letter; a double use is not kept.
            if (shift && characters.Length == 1 && char.IsLetter(characters[0]))
            {
                shift = false;
                Relabel();
            }
            Render();
        }

        void Delete()
        {
            if (caret == 0)
                return;
            int[] starts = System.Globalization.StringInfo.ParseCombiningCharacters(draft[..caret]);
            int from = starts.Length == 0 ? 0 : starts[^1];
            draft = draft.Remove(from, caret - from);
            caret = from;
            Render();
        }

        void DeleteForward()
        {
            if (caret >= draft.Length)
                return;
            draft = draft.Remove(caret, 1);
            Render();
        }

        void MoveCaret(int step)
        {
            caret = Math.Clamp(caret + step, 0, draft.Length);
            Render();
        }

        void ToggleShift()
        {
            shift = !shift;
            Relabel();
        }

        void Relabel()
        {
            string[] source = symbols ? KeyboardSymbols : KeyboardLetters;
            foreach (var (key, line, column) in characterKeys)
            {
                bool present = column < source[line].Length;
                key.Visible = present;
                if (!present)
                    continue;
                char character = source[line][column];
                if (shift && char.IsLetter(character))
                    character = char.ToUpperInvariant(character);
                key.Text = character.ToString();
                key.AccessibilityName = TextEntry.SpokenName(character, Spanish);
            }
            layer.Text = symbols ? "ABC" : "?123";
            layer.AccessibilityName = symbols ? T("Letras", "Letters") : T("Símbolos", "Symbols");
            if (keys.FindChild("KeyShift", true, false) is Button shiftKey)
                shiftKey.Text = shift || plate is not null ? T("MAYÚS", "SHIFT") : T("Mayús", "Shift");
            if (plate is not null && keys.FindChild("KeyShift", true, false) is Button plateShift)
                plateShift.AddThemeStyleboxOverride("normal", plateShift.GetThemeStylebox(shift ? "hover_pressed" : "disabled"));
        }

        void Render()
        {
            text.Text = draft;
            text.CaretColumn = caret;
            foreach (Node old in suggestions.GetChildren())
            {
                suggestions.RemoveChild(old);
                old.QueueFree();
            }
            foreach (string suggestion in draft.Trim().Length == 0 ? [] : SearchText.Rank(pool, draft, item => [item], 4)
                .Where(item => !string.Equals(item, draft, StringComparison.OrdinalIgnoreCase)))
            {
                var chip = ui.Chip("KeyboardSuggestion", suggestion.Length > 34 ? suggestion[..33] + "…" : suggestion, false, 44);
                chip.AccessibilityName = T($"Sugerencia: {suggestion}", $"Suggestion: {suggestion}");
                if (plate is not null)
                    PanelKeyLook(chip, ui.Pi(20), left: false);
                string chosen = suggestion;
                chip.Pressed += () =>
                {
                    draft = field.MaxLength > 0 && chosen.Length > field.MaxLength ? chosen[..field.MaxLength] : chosen;
                    caret = draft.Length;
                    Render();
                    characterKeys[0].Key.GrabFocus();
                };
                suggestions.AddChild(chip);
            }
            suggestedCaption.Visible = suggestions.GetChildCount() > 0;
            // Each row of keys goes round with left and right; up and down change row, the suggestions above them.
            SetFocusCycle([.. suggestions.GetChildren().OfType<Button>(),
                .. keys.GetChildren().OfType<HBoxContainer>().SelectMany(row => row.GetChildren().OfType<Button>())]);
        }

        void Confirm()
        {
            if (confirmed)
                return;
            confirmed = true;
            if (IsInstanceValid(field))
            {
                field.Text = draft;
                field.CaretColumn = draft.Length;
                field.EmitSignal(LineEdit.SignalName.TextChanged, field.Text);
            }
            window.Dialog.Hide();
        }
    }

    private bool Spanish => _language == LauncherLanguage.Spanish;

    /// <summary>What the keyboard suggests when a field has no list of its own: titles, platforms, albums and artists.</summary>
    private IEnumerable<string> KeyboardDefaultSuggestions()
    {
        var words = new List<string>();
        try
        {
            long profile = _store.GetActiveProfile()?.Id ?? 0;
            foreach (var game in _library.ListAll(profile))
            {
                words.Add(game.Title);
                words.Add(game.Platform);
            }
            foreach (var album in _database.Music.Albums())
            {
                words.Add(album.Title);
                words.Add(album.Artist);
            }
        }
        catch (Exception error) when (error is Microsoft.Data.Sqlite.SqliteException or InvalidOperationException or IOException)
        {
            GD.PushWarning($"Keyboard suggestions unavailable ({error.GetType().Name}).");
        }
        return words;
    }
}
