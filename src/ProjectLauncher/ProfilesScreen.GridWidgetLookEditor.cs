using System.Globalization;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    /// <summary>The design and options of a last game, random game, image, application or music widget (2026-12-20).</summary>
    private void AddGridWidgetLookOptions(GridWidgetKind kind, Func<GridWidgetLook> read, IReadOnlyList<ExternalApp> apps,
        Action<string, string, string[], int, Action<int>> step, Action<string, string, string, Action<string>> colour,
        Action<GridWidgetLook, string?> change)
    {
        var look = read();
        string[] styles = kind switch
        {
            GridWidgetKind.LastGame =>
            [
                T("Portada", "Poster"), T("Caja del juego", "Game box"), T("Disco", "Disc"), T("Ficha", "Fact sheet"), T("Últimos juegos", "Recent games"),
                T("Recuerdo", "Memory"), T("Pantalla de título", "Title screen"), T("Minimalista", "Minimal"), T("Cartucho", "Cartridge"),
                T("Carta coleccionable", "Trading card"), T("Racha", "Streak"), T("Joya preciosa", "Precious Jewel")
            ],
            GridWidgetKind.RandomGame =>
                [T("Tragaperras", "Slot machine"), T("Ruleta", "Wheel"), T("Carta boca abajo", "Face-down card"), T("Máquina de cápsulas", "Capsule machine"),
                    T("Dado", "Die"), T("Barajar portadas", "Shuffle covers")],
            GridWidgetKind.Image =>
                [T("A sangre", "Full bleed"), T("Marco de galería", "Gallery frame"), T("Foto instantánea", "Instant photo"), T("Televisor", "Television"),
                    T("Pase de diapositivas", "Slideshow"), T("Pegatina", "Sticker")],
            GridWidgetKind.App =>
                [T("Icono", "Icon"), T("Tarjeta", "Card"), T("Grupo de aplicaciones", "App group"), T("Botón grande", "Big button"),
                    T("Con estado", "With status"), T("Cristal", "Glass")],
            _ => [T("Portada", "Cover"), T("Vinilo", "Vinyl"), T("Casete", "Cassette"), T("Reproductor", "Player"), T("Ondas", "Waves"), T("Lista", "Track list")]
        };
        step("GridWidgetLook", T("Estilo", "Style"), styles, Math.Clamp(look.Style, 0, styles.Length - 1),
            index => change(read() with { Style = index }, "GridWidgetLook"));
        switch (kind)
        {
            case GridWidgetKind.RandomGame:
                var platforms = _database.Library.ListAll(_store.GetActiveProfile()?.Id ?? 0).Select(game => game.Platform)
                    .Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).Take(40).ToArray();
                Choice("filter", T("Elige entre", "Picks from"), 0,
                    [T("Toda la biblioteca", "The whole library"), T("Pendientes", "Pending"), T("Favoritos", "Favourites"), T("No jugados", "Never played"),
                        .. platforms.Length > 0 ? new[] { T("Una plataforma", "One platform") } : []], rebuild: true);
                if (look.Choice("filter", 0, 4) == 4 && platforms.Length > 0)
                    step("GridWidgetLook_platform", T("Plataforma", "Platform"), platforms, Math.Max(0, Array.IndexOf(platforms, look.Text("platform"))),
                        index => change(read().With("platform", platforms[index]), null));
                break;
            case GridWidgetKind.Image:
                if (look.Style is 0 or 1 or 2 or 3 or 4)
                    Choice("focus", T("Encuadre", "Framing"), 0,
                        [T("Centrado", "Centred"), T("Arriba", "Top"), T("Abajo", "Bottom"), T("Izquierda", "Left"), T("Derecha", "Right")]);
                if (look.Style == 0)
                {
                    Choice("fit", T("Ajuste", "Fit"), 0, [T("Rellenar", "Fill"), T("Sin recortar", "Without cropping")], rebuild: true);
                    if (look.Choice("fit", 0, 1) == 1)
                        colour("GridWidgetLook_colour", T("Color del fondo", "Background colour"), look.Colour("colour", "111111"),
                            value => change(read().With("colour", value), null));
                }
                if (look.Style == 1)
                {
                    Choice("frame", T("Marco", "Frame"), 0, [T("Madera", "Wood"), T("Negro", "Black"), T("Blanco", "White")]);
                    Caption(T("Cartela", "Label"), [T("Sin cartela", "No label"), T("«Mi colección»", "\"My collection\""), T("«Mi juego favorito»", "\"My favourite game\"")]);
                }
                if (look.Style == 2)
                    Caption(T("Pie de foto", "Caption"), [T("La fecha de hoy", "Today's date"), T("«¡Qué recuerdo!»", "\"What a memory!\""), T("«Mi juego favorito»", "\"My favourite game\"")]);
                break;
            case GridWidgetKind.App when look.Style == 2 && apps.Count > 1:
                string[] names = [T("Ninguna", "None"), .. apps.Select(app => app.Name)];
                foreach (var (key, label) in new[] { ("app2", T("Segunda aplicación", "Second application")), ("app3", T("Tercera aplicación", "Third application")),
                    ("app4", T("Cuarta aplicación", "Fourth application")) })
                {
                    int at = long.TryParse(look.Text(key), out long id) ? apps.ToList().FindIndex(app => app.Id == id) + 1 : 0;
                    step("GridWidgetLook_" + key, label, names, Math.Max(0, at),
                        index => change(read().With(key, index == 0 ? "" : apps[index - 1].Id.ToString(CultureInfo.InvariantCulture)), null));
                }
                break;
        }

        void Choice(string key, string label, int fallback, string[] values, bool rebuild = false)
        {
            string name = "GridWidgetLook_" + key;
            step(name, label, values, look.Choice(key, fallback, values.Length - 1),
                index => change(read().With(key, index.ToString(CultureInfo.InvariantCulture)), rebuild ? name : null));
        }

        // Captions come from a short list: the controller has no keyboard here.
        void Caption(string label, string[] values)
        {
            string[] texts = look.Style == 2
                ? ["", T("¡Qué recuerdo!", "What a memory!"), T("Mi juego favorito", "My favourite game")]
                : ["", T("Mi colección", "My collection"), T("Mi juego favorito", "My favourite game")];
            int at = Math.Max(0, Array.IndexOf(texts, look.Text("caption")));
            step("GridWidgetLook_caption", label, values, at, index => change(read().With("caption", texts[index]), null));
        }
    }
}
