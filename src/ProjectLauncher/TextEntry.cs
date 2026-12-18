using Godot;

/// <summary>
/// The on-screen keyboard of every text field (R13-02). The screen sets <see cref="Host"/> with its universal keyboard
/// window; every field of the program gets it from Confirm on the controller (<see cref="Attach"/>, called for each field
/// that enters the tree) and, for the fields marked with <see cref="OpenOnFocus"/> (the searches), as soon as the
/// controller reaches them. There are no «On-screen keyboard» buttons (instrucción del usuario, 2026-12-18).
/// </summary>
internal static class TextEntry
{
    /// <summary>Opens the keyboard for a field; the focus returns to the given control when it closes.</summary>
    public static Action<LineEdit, Control>? Host;

    /// <summary>Whether the controller is the device in use now.</summary>
    public static Func<bool>? ControllerActive;

    private const string SkipMeta = "keyboard_skip_focus";
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LineEdit, Func<IEnumerable<string>>> Suggestions = new();

    private const string AttachedMeta = "keyboard_attached";

    /// <summary>Confirm on the controller over the field opens the keyboard. A spin box's own field is left alone.</summary>
    public static void Attach(LineEdit field)
    {
        if (field.HasMeta(AttachedMeta) || field.GetParent() is SpinBox)
            return;
        field.SetMeta(AttachedMeta, true);
        field.GuiInput += input =>
        {
            if (input is not InputEventJoypadButton || !input.IsActionPressed("ui_accept") || !field.Editable)
                return;
            field.AcceptEvent();
            Host?.Invoke(field, field);
        };
    }

    /// <summary>With the controller, the keyboard appears as soon as the field is reached (R13 §5).</summary>
    public static void OpenOnFocus(LineEdit field) => field.FocusEntered += () =>
    {
        if (field.HasMeta(SkipMeta))
        {
            field.RemoveMeta(SkipMeta);
            return;
        }
        if (ControllerActive?.Invoke() != true)
            return;
        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(field) && field.HasFocus())
                Host?.Invoke(field, field);
        }).CallDeferred();
    };

    /// <summary>The focus coming back from the keyboard does not open it again.</summary>
    public static void SkipNextFocus(LineEdit field)
    {
        if (GodotObject.IsInstanceValid(field))
            field.SetMeta(SkipMeta, true);
    }

    /// <summary>The words the keyboard's suggestion row offers for this field, instead of the library's titles.</summary>
    public static void SetSuggestions(LineEdit field, Func<IEnumerable<string>> source) => Suggestions.AddOrUpdate(field, source);

    public static Func<IEnumerable<string>>? SuggestionsFor(LineEdit field) => Suggestions.TryGetValue(field, out var source) ? source : null;

    /// <summary>What a screen reader says for a key: the letter or digit itself, or the name of a symbol.</summary>
    public static string SpokenName(char character, bool spanish) => character switch
    {
        ':' => spanish ? "dos puntos" : "colon",
        '/' => spanish ? "barra" : "slash",
        '\\' => spanish ? "barra invertida" : "backslash",
        '.' => spanish ? "punto" : "period",
        '_' => spanish ? "guion bajo" : "underscore",
        '-' => spanish ? "guion" : "hyphen",
        '?' => spanish ? "cerrar interrogación" : "question mark",
        '¿' => spanish ? "abrir interrogación" : "inverted question mark",
        '!' => spanish ? "cerrar exclamación" : "exclamation mark",
        '¡' => spanish ? "abrir exclamación" : "inverted exclamation mark",
        '&' => spanish ? "et" : "ampersand",
        '=' => spanish ? "igual" : "equals",
        '%' => spanish ? "por ciento" : "percent",
        '#' => spanish ? "almohadilla" : "number sign",
        '@' => spanish ? "arroba" : "at sign",
        '+' => spanish ? "más" : "plus",
        '*' => spanish ? "asterisco" : "asterisk",
        '~' => spanish ? "virgulilla" : "tilde",
        '(' => spanish ? "abrir paréntesis" : "left parenthesis",
        ')' => spanish ? "cerrar paréntesis" : "right parenthesis",
        '[' => spanish ? "abrir corchete" : "left bracket",
        ']' => spanish ? "cerrar corchete" : "right bracket",
        '{' => spanish ? "abrir llave" : "left brace",
        '}' => spanish ? "cerrar llave" : "right brace",
        '<' => spanish ? "menor que" : "less than",
        '>' => spanish ? "mayor que" : "greater than",
        '|' => spanish ? "barra vertical" : "vertical bar",
        '^' => spanish ? "circunflejo" : "caret",
        '"' => spanish ? "comillas" : "quotation mark",
        '\'' => spanish ? "apóstrofo" : "apostrophe",
        '$' => spanish ? "dólar" : "dollar",
        ',' => spanish ? "coma" : "comma",
        ';' => spanish ? "punto y coma" : "semicolon",
        _ when char.IsUpper(character) => (spanish ? "mayúscula " : "capital ") + character,
        _ => character.ToString()
    };
}
