using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>The launcher's global shortcuts, each with a controller button and a keyboard key.</summary>
/// <remarks>
/// The numbers are stored with the user's own assignments, so they never change. Since the redesign (R1)
/// <see cref="ViewOptions"/> opens the options of the selected game (or of the open inspection or player).
/// </remarks>
public enum ShortcutAction { Menu, Interfaces, ViewOptions, Inspect, Music, Universal, Search }

/// <summary>A user's own assignment; a null part keeps the automatic one.</summary>
public sealed record ShortcutBinding(int? Button = null, long? Key = null);

/// <summary>The assignment in effect for one shortcut: a controller button (engine index) and a physical key code.</summary>
public readonly record struct ShortcutInput(int Button, long Key);

public enum ShortcutConflictKind { SameButton, SameKey, ConfirmOrBack, ButtonNotAllowed, KeyReserved }

public sealed record ShortcutConflict(ShortcutAction Action, ShortcutConflictKind Kind, ShortcutAction? Other = null);

/// <summary>
/// Works out the shortcuts in effect and their conflicts. Buttons use the engine's joypad indices and keys its
/// physical key codes, so the core needs no engine types.
/// </summary>
public static class ControlShortcuts
{
    // Engine joypad indices (SDL order).
    public const int ButtonA = 0, ButtonB = 1, ButtonX = 2, ButtonY = 3, ButtonBack = 4, ButtonGuide = 5, ButtonStart = 6,
        LeftStick = 7, RightStick = 8, LeftShoulder = 9, RightShoulder = 10, Misc1 = 15, Paddle1 = 16, Paddle2 = 17, Touchpad = 20;

    // Engine key codes of the special keys.
    private const long SpecialKeys = 1L << 22;
    public const long KeyEscape = SpecialKeys | 0x01, KeyTab = SpecialKeys | 0x02, KeyBacktab = SpecialKeys | 0x03,
        KeyBackspace = SpecialKeys | 0x04, KeyEnter = SpecialKeys | 0x05, KeyPadEnter = SpecialKeys | 0x06,
        KeyLeft = SpecialKeys | 0x0F, KeyShift = SpecialKeys | 0x15, KeyAlt = SpecialKeys | 0x18, KeyUp = SpecialKeys | 0x10, KeyRight = SpecialKeys | 0x11, KeyDown = SpecialKeys | 0x12,
        KeyF1 = SpecialKeys | 0x1C, KeyPadSubtract = SpecialKeys | 0x83, KeyPadAdd = SpecialKeys | 0x85,
        KeySpace = 0x20, KeyPlus = 0x2B, KeyMinus = 0x2D, KeyEqual = 0x3D, KeyF = 0x46, KeyI = 0x49, KeyO = 0x4F;

    // Engine modifier masks: a key with modifiers is its code combined with them, as in Ctrl+F.
    public const long KeyCodeMask = (1L << 23) - 1, KeyMaskShift = 1L << 25, KeyMaskAlt = 1L << 26, KeyMaskMeta = 1L << 27,
        KeyMaskCtrl = 1L << 28;

    public static IReadOnlyList<ShortcutAction> Actions { get; } = Enum.GetValues<ShortcutAction>();

    /// <summary>
    /// Buttons a shortcut may take: the face buttons (not the ones that confirm or go back), Back, Guide, Start, the
    /// stick presses, Share and the extra paddles. The D-pad and the shoulders already move and zoom in the interfaces.
    /// </summary>
    public static bool ButtonAllowed(int button) => button is >= ButtonA and <= RightStick or >= Misc1 and <= Touchpad;

    /// <summary>
    /// Keys the launcher already uses to move, confirm, go back and zoom, with or without modifiers, and the modifiers
    /// alone. Tab is free since it opens the universal menu; Shift+Tab still moves the focus back.
    /// </summary>
    public static bool KeyReserved(long key) => key == (KeyTab | KeyMaskShift) || (key & KeyCodeMask) is KeyEscape or KeyBacktab
        or KeyBackspace or KeyEnter or KeyPadEnter or KeyLeft or KeyUp or KeyRight or KeyDown or KeySpace or KeyPlus or KeyMinus
        or KeyEqual or KeyPadAdd or KeyPadSubtract or (>= KeyShift and <= KeyAlt) or <= 0;

    /// <summary>
    /// The automatic assignment approved for the redesign (R1): the left face button inspects (I), the top one opens
    /// the game options (O), View searches (Ctrl+F) and Menu opens the universal menu (Tab), in every interface; the
    /// keyboard keys were F3 and F6 until the user changed them. When the left or top button
    /// confirms or goes back the stick presses take over, and the music menu moves to whatever press is left, or Share.
    /// R2: F1 and F2 open the universal menu at its settings and at the switch of interface; the extra paddles are
    /// optional alternatives, where a controller has them. Nothing depends on them: both sections are in the menu.
    /// </summary>
    public static ShortcutInput Automatic(ShortcutAction action, ControlPreferences settings)
    {
        int inspect = settings.Confirm == FaceButton.Left || settings.Back == FaceButton.Left ? RightStick : ButtonX;
        int options = settings.Confirm == FaceButton.Top || settings.Back == FaceButton.Top ? LeftStick : ButtonY;
        return action switch
        {
            ShortcutAction.Menu => new(Paddle1, KeyF1),
            ShortcutAction.Interfaces => new(Paddle2, KeyF1 + 1),
            ShortcutAction.ViewOptions => new(options, KeyO),
            ShortcutAction.Inspect => new(inspect, KeyI),
            ShortcutAction.Music => new(inspect != RightStick ? RightStick : options != LeftStick ? LeftStick : Misc1, KeyF1 + 4),
            ShortcutAction.Universal => new(ButtonStart, KeyTab),
            ShortcutAction.Search => new(ButtonBack, KeyMaskCtrl | KeyF),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
    }

    /// <summary>
    /// The Guide button also opens the universal menu while no shortcut takes it. Windows may keep Guide for itself,
    /// so the universal menu always has its own button as well.
    /// </summary>
    public static bool GuideOpensUniversal(IReadOnlyDictionary<ShortcutAction, ShortcutInput> inputs) =>
        inputs.Values.All(input => input.Button != ButtonGuide);

    public static IReadOnlyDictionary<ShortcutAction, ShortcutInput> Resolve(ControlPreferences settings,
        IReadOnlyDictionary<ShortcutAction, ShortcutBinding> custom) =>
        Actions.ToDictionary(action => action, action =>
        {
            var automatic = Automatic(action, settings);
            var own = custom.GetValueOrDefault(action);
            return new ShortcutInput(own?.Button ?? automatic.Button, own?.Key ?? automatic.Key);
        });

    /// <summary>Every problem of an assignment: shared buttons or keys, the confirm or back button, and reserved inputs.</summary>
    public static IReadOnlyList<ShortcutConflict> Conflicts(ControlPreferences settings,
        IReadOnlyDictionary<ShortcutAction, ShortcutBinding> custom)
    {
        var inputs = Resolve(settings, custom);
        var conflicts = new List<ShortcutConflict>();
        foreach (var action in Actions)
        {
            var input = inputs[action];
            if (!ButtonAllowed(input.Button))
                conflicts.Add(new(action, ShortcutConflictKind.ButtonNotAllowed));
            else if (input.Button == (int)settings.Confirm || input.Button == (int)settings.Back)
                conflicts.Add(new(action, ShortcutConflictKind.ConfirmOrBack));
            if (KeyReserved(input.Key))
                conflicts.Add(new(action, ShortcutConflictKind.KeyReserved));
            foreach (var other in Actions.Where(other => other < action))
            {
                if (inputs[other].Button == input.Button)
                    conflicts.Add(new(action, ShortcutConflictKind.SameButton, other));
                if (inputs[other].Key == input.Key)
                    conflicts.Add(new(action, ShortcutConflictKind.SameKey, other));
            }
        }
        return conflicts;
    }
}

public sealed class ShortcutStore(LauncherDatabase database)
{
    public IReadOnlyDictionary<ShortcutAction, ShortcutBinding> Get()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT action, button, key FROM control_shortcuts;", connection);
        using var rows = command.ExecuteReader();
        var found = new Dictionary<ShortcutAction, ShortcutBinding>();
        while (rows.Read())
        {
            var action = (ShortcutAction)rows.GetInt32(0);
            if (Enum.IsDefined(action))
                found[action] = new ShortcutBinding(rows.IsDBNull(1) ? null : rows.GetInt32(1), rows.IsDBNull(2) ? null : rows.GetInt64(2));
        }
        return found;
    }

    /// <summary>Saves the controls and the shortcuts together; refuses an assignment with any conflict.</summary>
    public void Save(ControlPreferences settings, IReadOnlyDictionary<ShortcutAction, ShortcutBinding> custom)
    {
        if (ControlShortcuts.Conflicts(settings, custom).Count > 0)
            throw new ArgumentException("The shortcuts have conflicts.");
        database.Preferences.SaveControls(settings);
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        using (var clear = new SqliteCommand("DELETE FROM control_shortcuts;", connection, transaction))
            clear.ExecuteNonQuery();
        foreach (var (action, binding) in custom)
        {
            if (!Enum.IsDefined(action))
                throw new ArgumentException("Unknown shortcut.");
            if (binding.Button is null && binding.Key is null)
                continue;
            using var insert = new SqliteCommand("INSERT INTO control_shortcuts(action, button, key) VALUES($action, $button, $key);",
                connection, transaction);
            insert.Parameters.AddWithValue("$action", (int)action);
            insert.Parameters.AddWithValue("$button", (object?)binding.Button ?? DBNull.Value);
            insert.Parameters.AddWithValue("$key", (object?)binding.Key ?? DBNull.Value);
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }
}
