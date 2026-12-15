using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The icon of a single game in the Grid. The Grid's own options are in «Editar interfaz»
/// (<see cref="ShowGridEditPanel"/>).
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The icon of one game in the Grid: like the rest of the Grid, its full image, or its logo over a screenshot.</summary>
    private void ShowGridGameIcon(LauncherProfile profile, GameEntry game, Control? opener, Action applied)
    {
        var icons = _database.GridLayouts.GameIcons(profile.Id);
        icons.TryGetValue(game.Id, out var current);
        var window = CreateGridWindow("GridGameIcon", T($"Icono · {game.Title}", $"Icon · {game.Title}"), opener);
        var (dialog, body, apply, cancel) = (window.Dialog, window.Body, window.Apply, window.Cancel);
        GridIconStyle[] styles = [GridIconStyle.Auto, GridIconStyle.Image, GridIconStyle.Logo];
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        row.AddChild(GridOptionHeading(T("Formato", "Format"),
            T("Las imágenes y logotipos se toman de los recursos del juego; sin logotipo, se escribe su nombre.",
                "Images and logos come from the game's resources; without a logo, its name is written.")));
        var style = new GridStepper("GridGameIconStyle", [T("Como el resto", "Like the rest"), T("Imagen completa", "Full image"), T("Logotipo", "Logo")],
            Math.Max(0, Array.IndexOf(styles, current?.Style ?? GridIconStyle.Auto))) { AccessibilityName = T("Formato", "Format"), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(style);
        body.AddChild(row);
        apply.Pressed += () =>
        {
            // The logo's own background of earlier versions is gone: the logo goes over the game's screenshot.
            _database.GridLayouts.SetGameIcon(profile.Id, game.Id, styles[style.Index], null);
            dialog.Hide();
            applied();
        };
        SetFocusRows(apply, [style], [cancel, apply]);
        OpenPreferencesDialog(dialog, new Vector2I(560, 360), style);
    }
}
