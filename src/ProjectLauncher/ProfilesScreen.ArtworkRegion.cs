using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int InheritArtworkRegion = 100;
    private string ArtworkRegionName(ArtworkRegion region) => region switch
    {
        ArtworkRegion.LatinAmerica => T("América Latina", "Latin America"),
        ArtworkRegion.Spain => T("España", "Spain"),
        ArtworkRegion.Brazil => T("Brasil", "Brazil"),
        ArtworkRegion.Japan => T("Japón", "Japan"),
        ArtworkRegion.SouthKorea => T("Corea del Sur", "South Korea"),
        _ => T("Sin preferencia", "No preference")
    };

    private void ShowArtworkRegion(GameEntry? game, Button opener)
    {
        var preference = _database.Preferences.GetArtworkRegion(game?.Id);
        var (window, ui, column) = CreatePrismBox("ArtworkRegionDialog", T("Región del arte", "Artwork region"), opener, 760, 0, heading: false);
        RetireActions(window);
        var dialog = window.Dialog;
        var cancel = BoxHeading(ui, column, T("Región del arte", "Artwork region"), dialog);
        column.AddChild(ui.Label(game?.Title ?? T("Para todos los juegos", "For every game"), 20, 700, ui.Soft, 28, cut: true));
        var picker = new PrismStepper(ui, "ArtworkRegionPicker", T("Región del arte", "Artwork region"));
        if (game is not null)
        {
            string name = ArtworkRegionName(preference.Global);
            picker.AddItem(T($"La general ({name})", $"The general one ({name})"), InheritArtworkRegion);
        }
        foreach (ArtworkRegion region in Enum.GetValues<ArtworkRegion>())
            picker.AddItem(ArtworkRegionName(region), (int)region);
        int current = game is null ? (int)preference.Global : (int?)preference.GameOverride ?? InheritArtworkRegion;
        picker.Select(picker.GetItemIndex(current));
        column.AddChild(picker);
        column.AddChild(ui.Label(T("Se aplica a las variantes regionales que ya estén en la caché de Steam.",
            "This applies to regional variants already available in the Steam cache."), 18, 400, ui.Dim, 26, wrap: true));
        var status = ui.Label("", 18, 500, ui.Error, 25, wrap: true);
        column.AddChild(status);
        var foot = ui.Row(12);
        column.AddChild(foot);
        foot.AddChild(PrismUi.Spring());
        var apply = ui.Button("Apply", T("Guardar", "Save"), "check", PrismButton.Main, 58);
        foot.AddChild(apply);
        apply.Pressed += () =>
        {
            try
            {
                int selected = picker.GetSelectedId();
                if (game is null)
                    _database.Preferences.SetArtworkRegion((ArtworkRegion)selected);
                else
                    _database.Preferences.SetGameArtworkRegion(game.Id, selected == InheritArtworkRegion ? null : (ArtworkRegion)selected);
                dialog.Hide();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Artwork region update unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar la región.", "Could not save the region.");
            }
        };
        SetFocusRows(null, [[cancel], [picker], [apply]]);
        OpenFullScreenWindow(dialog, picker);
    }
}
