using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum ControllerSymbols { Auto, Xbox, PlayStation, Nintendo }
public enum FaceButton { Bottom, Right, Left, Top }
public enum NavigationInput { Both, Dpad, Stick }

public sealed record ControlPreferences(
    ControllerSymbols Symbols = ControllerSymbols.Auto,
    FaceButton Confirm = FaceButton.Bottom,
    FaceButton Back = FaceButton.Right,
    NavigationInput Navigation = NavigationInput.Both,
    bool Sounds = false)
{
    internal void Validate()
    {
        if (!Enum.IsDefined(Symbols) || !Enum.IsDefined(Confirm) || !Enum.IsDefined(Back)
            || !Enum.IsDefined(Navigation) || Confirm == Back)
            throw new ArgumentException("Invalid control preferences.");
    }
}

public sealed record DisplayPreferences(int TextPercent = 100, bool HighContrast = false, bool ReduceMotion = false, int Fps = 60)
{
    public static DisplayPreferences Default { get; } = new();

    internal void Validate()
    {
        if (TextPercent is not (100 or 115 or 130 or 145) || Fps is not (0 or 30 or 60 or 120 or 144))
            throw new ArgumentException("Invalid display preferences.");
    }
}

public sealed class LauncherPreferences(LauncherDatabase database)
{
    public ControlPreferences GetControls()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT symbols, confirm_button, back_button, navigation, sounds FROM control_preferences WHERE id=1;", connection);
        using var rows = command.ExecuteReader();
        return rows.Read() ? new ControlPreferences((ControllerSymbols)rows.GetInt32(0), (FaceButton)rows.GetInt32(1),
            (FaceButton)rows.GetInt32(2), (NavigationInput)rows.GetInt32(3), rows.GetBoolean(4)) : new ControlPreferences();
    }

    public void SaveControls(ControlPreferences preferences)
    {
        preferences.Validate();
        using var connection = database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO control_preferences VALUES (1, $symbols, $confirm, $back, $navigation, $sounds)
            ON CONFLICT(id) DO UPDATE SET symbols=excluded.symbols, confirm_button=excluded.confirm_button,
                back_button=excluded.back_button, navigation=excluded.navigation, sounds=excluded.sounds;
            """, connection);
        command.Parameters.AddWithValue("$symbols", (int)preferences.Symbols);
        command.Parameters.AddWithValue("$confirm", (int)preferences.Confirm);
        command.Parameters.AddWithValue("$back", (int)preferences.Back);
        command.Parameters.AddWithValue("$navigation", (int)preferences.Navigation);
        command.Parameters.AddWithValue("$sounds", preferences.Sounds);
        command.ExecuteNonQuery();
    }
}
