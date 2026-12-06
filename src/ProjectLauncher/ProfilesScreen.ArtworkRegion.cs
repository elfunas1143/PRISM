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
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ArtworkRegionDialog",
            T("Región del arte", "Artwork region"), opener);
        body.AddChild(new Label
        {
            Text = game?.Title ?? T("Preferencia global", "Global preference"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var picker = new OptionButton { Name = "ArtworkRegionPicker" };
        if (game is not null)
        {
            string name = ArtworkRegionName(preference.Global);
            picker.AddItem(T($"Usar preferencia global ({name})", $"Use global preference ({name})"), InheritArtworkRegion);
        }
        foreach (ArtworkRegion region in Enum.GetValues<ArtworkRegion>())
            picker.AddItem(ArtworkRegionName(region), (int)region);
        int current = game is null ? (int)preference.Global : (int?)preference.GameOverride ?? InheritArtworkRegion;
        picker.Select(picker.GetItemIndex(current));
        body.AddChild(picker);
        body.AddChild(new Label
        {
            Text = T("Se aplica a las variantes regionales que ya estén en la caché de Steam.",
                "This applies to regional variants already available in the Steam cache."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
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
        SetPreferencesFocus(apply, cancel, picker);
        OpenPreferencesDialog(dialog, new Vector2I(600, 335), picker);
    }
}
