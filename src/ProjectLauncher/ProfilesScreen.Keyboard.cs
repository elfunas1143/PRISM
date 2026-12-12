using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The on-screen keyboard (R13-02), inspired by the PlayStation 5 one: a centred universal window with the typed text,
/// a row of suggestions, a traditional QWERTY layout with ñ, rounded keys and the function keys (shift, symbols, space,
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
        var window = CreateUniversalWindow(KeyboardName, caption, returnTo);
        window.Actions.Visible = false;
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        bool high = _display.HighContrast;

        string draft = field.Text;
        int caret = draft.Length;
        bool shift = false, symbols = false, confirmed = false;

        var text = new LineEdit
        {
            Name = "KeyboardText", Text = draft, MaxLength = field.MaxLength, Secret = field.Secret, Editable = true,
            FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore, CaretBlink = true, ContextMenuEnabled = false,
            PlaceholderText = caption, AccessibilityName = T("Texto escrito", "Typed text"), CustomMinimumSize = new Vector2(0, Px(54))
        };
        text.Set("caret_force_displayed", true);
        text.AddThemeFontSizeOverride("font_size", Px(22));
        text.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = high ? Colors.Black : new Color(0, 0, 0, 0.35f), BorderColor = new Color(1, 1, 1, high ? 1 : 0.22f),
            BorderWidthBottom = 2, CornerRadiusTopLeft = Px(12), CornerRadiusTopRight = Px(12), CornerRadiusBottomLeft = Px(12),
            CornerRadiusBottomRight = Px(12), ContentMarginLeft = Px(16), ContentMarginRight = Px(16)
        });
        window.Body.AddChild(text);

        var suggestions = new HBoxContainer { Name = "KeyboardSuggestions", CustomMinimumSize = new Vector2(0, Px(40)) };
        suggestions.AddThemeConstantOverride("separation", Px(8));
        window.Body.AddChild(suggestions);
        var pool = (TextEntry.SuggestionsFor(field)?.Invoke() ?? KeyboardDefaultSuggestions())
            .Where(item => item.Trim().Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(4000).ToList();

        var keys = new VBoxContainer { Name = "KeyboardKeys" };
        keys.AddThemeConstantOverride("separation", Px(8));
        window.Body.AddChild(keys);
        float keyWidth = Px(58), keyHeight = Px(50);

        Button Key(HBoxContainer row, string name, string label, float units, Action press, string? spoken = null, bool accent = false)
        {
            var key = new Button
            {
                Name = name, Text = label, CustomMinimumSize = new Vector2(keyWidth * units + Px(8) * (units - 1), keyHeight),
                AccessibilityName = spoken ?? label, FocusMode = FocusModeEnum.All
            };
            KeyboardKeyStyle(key, Px(12), accent, high);
            key.AddThemeFontSizeOverride("font_size", Px(20));
            key.Pressed += press;
            row.AddChild(key);
            return key;
        }

        HBoxContainer Row()
        {
            var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            row.AddThemeConstantOverride("separation", Px(8));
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
                Key(rows[line], "KeyShift", T("Mayús", "Shift"), 1.5f, ToggleShift, T("Mayúsculas", "Shift"));
            for (int column = 0; column < KeyboardLetters[line].Length; column++)
            {
                var key = Key(rows[line], $"Key{line}_{column}", "", 1, () => { });
                characterKeys.Add((key, line, column));
                key.Pressed += () => Insert(key.Text);
            }
            if (line == 3)
                Key(rows[line], "KeyDelete", T("Borrar", "Delete"), 1.5f, Delete);
        }
        rows[4] = Row();
        layer = Key(rows[4], "KeySymbols", "?123", 1.5f, () =>
        {
            symbols = !symbols;
            Relabel();
        }, T("Símbolos", "Symbols"));
        Key(rows[4], "KeyComma", ",", 1, () => Insert(","), TextEntry.SpokenName(',', Spanish));
        Key(rows[4], "KeySpace", T("Espacio", "Space"), 3, () => Insert(" "));
        Key(rows[4], "KeyPeriod", ".", 1, () => Insert("."), TextEntry.SpokenName('.', Spanish));
        Key(rows[4], "KeyLeft", "←", 1, () => MoveCaret(-1), T("Mover el cursor a la izquierda", "Move the cursor left"));
        Key(rows[4], "KeyRight", "→", 1, () => MoveCaret(1), T("Mover el cursor a la derecha", "Move the cursor right"));
        Key(rows[4], "KeyDone", T("Confirmar", "Done"), 1.5f, Confirm, accent: true);

        window.Body.AddChild(new Label
        {
            Name = "KeyboardHelp", ThemeTypeVariation = "UniversalCaption", HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Mando: □/X borra · △/Y espacio · L1/R1 mueven el cursor · L2 mayúsculas · R2 o Start confirman · ○/B cancela. También puedes escribir con el teclado físico.",
                "Controller: □/X deletes · △/Y space · L1/R1 move the cursor · L2 shift · R2 or Start confirm · ○/B cancels. You can also type on a physical keyboard.")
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

        OpenPreferencesDialog(window.Dialog, new Vector2I(Px(860), Px(640)), characterKeys[0].Key);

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
                shiftKey.Text = shift ? T("MAYÚS", "SHIFT") : T("Mayús", "Shift");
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
            foreach (string suggestion in draft.Trim().Length == 0 ? [] : SearchText.Rank(pool, draft, item => [item], 5)
                .Where(item => !string.Equals(item, draft, StringComparison.OrdinalIgnoreCase)))
            {
                var chip = new Button
                {
                    Name = "KeyboardSuggestion", Text = suggestion, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                    CustomMinimumSize = new Vector2(0, Px(38)), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    AccessibilityName = T($"Sugerencia: {suggestion}", $"Suggestion: {suggestion}")
                };
                KeyboardKeyStyle(chip, Px(19), false, high);
                chip.AddThemeFontSizeOverride("font_size", Px(16));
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

    /// <summary>The rounded keys of the PlayStation 5 keyboard: dark at rest, white with dark text when selected.</summary>
    private static void KeyboardKeyStyle(Button key, int radius, bool accent, bool high)
    {
        StyleBoxFlat Box(Color fill, Color? border = null) => new()
        {
            BgColor = fill, CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius, BorderColor = border ?? Colors.Transparent, BorderWidthBottom = border is null ? 0 : 2,
            BorderWidthTop = border is null ? 0 : 2, BorderWidthLeft = border is null ? 0 : 2, BorderWidthRight = border is null ? 0 : 2,
            ContentMarginLeft = 6, ContentMarginRight = 6
        };
        Color rest = high ? Colors.Black : accent ? new Color("2f6fde") : new Color(1, 1, 1, 0.10f);
        key.AddThemeStyleboxOverride("normal", Box(rest, high ? Colors.White : null));
        key.AddThemeStyleboxOverride("hover", Box(high ? Colors.Black : accent ? new Color("3d7ff0") : new Color(1, 1, 1, 0.18f), high ? Colors.Yellow : null));
        key.AddThemeStyleboxOverride("pressed", Box(high ? Colors.Black : accent ? new Color("2559b5") : new Color(1, 1, 1, 0.28f), high ? Colors.White : null));
        key.AddThemeStyleboxOverride("hover_pressed", Box(high ? Colors.Black : new Color(1, 1, 1, 0.32f), high ? Colors.Yellow : null));
        key.AddThemeStyleboxOverride("focus", Box(high ? Colors.Yellow : Colors.White));
        key.AddThemeStyleboxOverride("disabled", Box(new Color(1, 1, 1, 0.04f)));
        key.AddThemeColorOverride("font_color", Colors.White);
        key.AddThemeColorOverride("font_hover_color", Colors.White);
        key.AddThemeColorOverride("font_pressed_color", Colors.White);
        key.AddThemeColorOverride("font_focus_color", new Color("101318"));
        key.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
    }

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
