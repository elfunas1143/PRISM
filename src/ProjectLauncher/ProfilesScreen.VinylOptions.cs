using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The options of a record in the Shelf's cabinet (instrucción del usuario, 2026-12-12): the same window as a game's
/// options, opened with the options key on a sleeve or on the turntable. It plays the album, inspects it, finds its
/// images with the providers of the resource manager (MusicBrainz, Discogs and the web search) and edits its data.
/// </summary>
public partial class ProfilesScreen
{
    private void ShowVinylOptions(InterfaceContext context, MusicAlbum album, Control? opener, Action play, Action refresh)
    {
        var window = CreateOwnWindow(SkinOver(context.Type), "VinylOptions", album.Title, opener);
        var dialog = window.Dialog;
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        window.Actions.Hide();
        var profile = context.Profile;
        var rows = new List<UniversalRow>();
        var indicator = AddSelection(window);

        void Item(string name, string icon, string text, Action run, string? description = null)
        {
            var row = new UniversalRow(name, icon, text, description, RowTrail.None) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.Pressed += () =>
            {
                dialog.Hide();
                run();
            };
            window.Body.AddChild(row);
            rows.Add(row);
        }

        bool current = _music.Album?.Id == album.Id;
        Item("VinylOptionsPlay", current && _music.Playing ? "pause" : "play",
            current ? (_music.Playing ? T("Pausar", "Pause") : T("Reanudar", "Resume")) : T("Reproducir el álbum", "Play the album"),
            current ? _music.Toggle : play);
        Item("VinylOptionsInspect", "inspect", T("Inspeccionar vinilo", "Inspect record"), () => ShowVinylInspection(profile, album, context.Surface),
            T("Funda, disco y etiqueta en 3D", "Sleeve, record and label in 3D"));
        Item("VinylOptionsColor", "palette", T("Color del vinilo", "Record colour"), () => ShowVinylColor(album, context.Surface),
            T("Color HEX o colores de la portada, visto al momento", "HEX colour or the colours of the cover, seen at once"));
        // The images come back to the cabinet as it is, not to the games: the cabinet is rebuilt with them.
        var here = context with { ReturnToSelection = () => refresh };
        Item("VinylOptionsImages", "image", T("Imágenes del vinilo", "Record images"), () => ShowAlbumResources(here, album, context.Surface),
            T("Portada, contraportada y arte del vinilo", "Front cover, back cover and vinyl art"));
        Item("VinylOptionsEdit", "settings", T("Editar álbum", "Edit album"), () => ShowMusicAlbumEditor(profile, context.Surface, album, refresh),
            T("Título, artista, año, clasificación e imágenes propias", "Title, artist, year, classification and own images"));

        indicator.Scope = window.Scroll;
        SetFocusCycle(rows);
        OpenPreferencesDialog(dialog, new Vector2I(600, 640), rows[0]);
    }
}
