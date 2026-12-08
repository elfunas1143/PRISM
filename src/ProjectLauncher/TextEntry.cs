using Godot;

internal static class TextEntry
{
    public static Button KeyboardButton(LineEdit field, Func<bool> spanish)
    {
        var opener = new Button();
        UpdateLabel(opener, spanish());
        opener.Pressed += () => Open(field, opener, spanish());
        // A on the field itself also works, without going through the extra button.
        field.GuiInput += input =>
        {
            if (input is not InputEventJoypadButton || !input.IsActionPressed("ui_accept"))
                return;
            field.AcceptEvent();
            opener.EmitSignal(BaseButton.SignalName.Pressed);
        };
        return opener;
    }

    public static void UpdateLabel(Button button, bool spanish) =>
        button.Text = spanish ? "Teclado en pantalla" : "On-screen keyboard";

    private static void Open(LineEdit field, Button opener, bool spanish)
    {
        var popup = new PopupPanel { Name = "OnScreenKeyboard", Exclusive = true, Transient = true };
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{edge}", 12);
        var content = new VBoxContainer();
        var draft = new LineEdit { Text = field.Text, MaxLength = field.MaxLength, FocusMode = Control.FocusModeEnum.None, Editable = false,
            AccessibilityName = spanish ? "Texto escrito" : "Typed text" };
        content.AddChild(draft);
        var grid = new GridContainer { Columns = 10 };
        content.AddChild(grid);
        var commands = new HBoxContainer();
        content.AddChild(commands);
        margin.AddChild(content);
        popup.AddChild(margin);
        field.AddChild(popup);

        void Append(string characters)
        {
            if (field.MaxLength == 0 || draft.Text.Length + characters.Length <= field.MaxLength)
                SetDraft(draft.Text + characters);
        }

        void SetDraft(string value)
        {
            draft.Text = value;
            draft.CaretColumn = value.Length;
        }

        Button? first = null;
        foreach (char character in "abcdefghijklmnopqrstuvwxyzñáéíóúü0123456789:/\\._-?&=%#@+~()!$,[];")
        {
            var key = new Button { Text = character.ToString(), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AccessibilityName = SpokenName(character, spanish) };
            key.Pressed += () => Append(key.Text);
            grid.AddChild(key);
            first ??= key;
        }

        bool uppercase = false;
        Key(commands, spanish ? "Mayús." : "Shift", () =>
        {
            uppercase = !uppercase;
            foreach (Button key in grid.GetChildren().OfType<Button>())
            {
                key.Text = uppercase ? key.Text.ToUpperInvariant() : key.Text.ToLowerInvariant();
                key.AccessibilityName = SpokenName(key.Text[0], spanish);
            }
        });
        Key(commands, spanish ? "Espacio" : "Space", () => Append(" "));
        Key(commands, spanish ? "Borrar" : "Backspace", () =>
        {
            if (draft.Text.Length > 0)
            {
                int last = System.Globalization.StringInfo.ParseCombiningCharacters(draft.Text)[^1];
                SetDraft(draft.Text[..last]);
            }
        });
        Key(commands, spanish ? "Aceptar" : "Apply", () =>
        {
            field.Text = draft.Text;
            field.EmitSignal(LineEdit.SignalName.TextChanged, field.Text);
            popup.Hide();
        });
        Key(commands, spanish ? "Cancelar" : "Cancel", () => popup.Hide());
        popup.PopupHide += () =>
        {
            popup.QueueFree();
            opener.GrabFocus();
        };
        popup.WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel"))
                return;
            popup.SetInputAsHandled();
            popup.Hide();
        };
        popup.PopupCentered(new Vector2I(500, 410));
        first?.GrabFocus();
    }

    /// <summary>What a screen reader says for a key: the letter or digit itself, or the name of a symbol.</summary>
    private static string SpokenName(char character, bool spanish) => character switch
    {
        ':' => spanish ? "dos puntos" : "colon",
        '/' => spanish ? "barra" : "slash",
        '\\' => spanish ? "barra invertida" : "backslash",
        '.' => spanish ? "punto" : "period",
        '_' => spanish ? "guion bajo" : "underscore",
        '-' => spanish ? "guion" : "hyphen",
        '?' => spanish ? "interrogación" : "question mark",
        '&' => spanish ? "et" : "ampersand",
        '=' => spanish ? "igual" : "equals",
        '%' => spanish ? "por ciento" : "percent",
        '#' => spanish ? "almohadilla" : "number sign",
        '@' => spanish ? "arroba" : "at sign",
        '+' => spanish ? "más" : "plus",
        '~' => spanish ? "virgulilla" : "tilde",
        '(' => spanish ? "abrir paréntesis" : "left parenthesis",
        ')' => spanish ? "cerrar paréntesis" : "right parenthesis",
        '!' => spanish ? "exclamación" : "exclamation mark",
        '$' => spanish ? "dólar" : "dollar",
        ',' => spanish ? "coma" : "comma",
        '[' => spanish ? "abrir corchete" : "left bracket",
        ']' => spanish ? "cerrar corchete" : "right bracket",
        ';' => spanish ? "punto y coma" : "semicolon",
        _ when char.IsUpper(character) => (spanish ? "mayúscula " : "capital ") + character,
        _ => character.ToString()
    };

    private static Button Key(Container parent, string text, Action activate)
    {
        var key = new Button { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        key.Pressed += activate;
        parent.AddChild(key);
        return key;
    }
}
