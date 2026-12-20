using System.Globalization;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void AddGridAnalogOptions(Func<GridAnalogClock> read,
        Action<string, string, string[], int, Action<int>> step,
        Action<string, string, string, Action<string>> colour, Action<GridAnalogClock> change)
    {
        var clock = read();
        step("GridAnalogStyle", T("Estilo", "Style"),
            [T("Clásico", "Classic"), T("Minimalista", "Minimal"), "Retro", T("Elegante", "Elegant"),
                T("Mecánico Skeleton", "Mechanical Skeleton"), T("Neón", "Neon"), "Pixel Art", "Pip-Boy",
                T("Astronómico", "Astronomical"), "Steampunk", T("Holográfico", "Holographic"), "Glassmorphism",
                T("Día y noche", "Day and night"), T("Ladrón fantasma", "Phantom thief"), "PlayStation", "Game Boy",
                T("Hora oscura", "Dark Hour"), T("Niebla", "Fog"), T("Joya preciosa", "Precious Jewel"),
                T("Reloj mundial", "World clock"), T("Complicaciones", "Complications"), T("Tarta de minutos", "Minute pie"),
                T("Anillo giratorio", "Rotating ring"), T("Órbitas", "Orbits"), T("Radar", "Radar"), T("Velocímetro", "Speedometer"),
                T("Runas", "Runes"), T("Vinilo", "Vinyl"), "Bauhaus", T("Papel recortado", "Paper cut"), T("Brújula", "Compass")],
            (int)clock.Style, value => change(read() with { Style = (GridAnalogStyle)value }));
        Bool("GridAnalogSecondHand", T("Mostrar segundero", "Show second hand"), clock.ShowSecondHand,
            value => change(read() with { ShowSecondHand = value }));
        step("GridAnalogSweep", T("Movimiento del segundero", "Second hand motion"),
            [T("Por saltos", "Stepped"), T("Continuo", "Continuous")], clock.Sweep ? 1 : 0, value => change(read() with { Sweep = value == 1 }));
        if (clock.SupportsDate)
            Bool("GridAnalogDate", clock.Style == GridAnalogStyle.Elegant ? T("Mostrar ventana del día", "Show day window") : T("Mostrar fecha", "Show date"),
                clock.ShowDate, value => change(read() with { ShowDate = value }));

        string face = T("Color de la esfera", "Dial colour");
        string hands = T("Color de las manecillas", "Hand colour");
        string frame = T("Color del marco", "Frame colour");
        string glow = T("Intensidad del resplandor", "Glow intensity");
        string[] metals = [T("Oro", "Gold"), T("Plata", "Silver"), T("Cobre", "Copper"), T("Oro rosa", "Rose gold")];
        string[] intensity = [T("Baja", "Low"), T("Media", "Medium"), T("Alta", "High")];
        switch (clock.Style)
        {
            case GridAnalogStyle.Classic:
                Hex("face", face, "ffffff");
                Hex("hand", hands, "16191d");
                Hex("second", T("Color del segundero", "Second hand colour"), "c62a3a");
                Hex("frame", frame, "c9d0d8");
                Choice("numbers", T("Numeración", "Numerals"), 0, [T("Arábiga", "Arabic"), T("Romana", "Roman")]);
                Toggle("rim", T("Mostrar marco", "Show frame"));
                break;
            case GridAnalogStyle.Minimal:
                Hex("face", face, "f4f1ea");
                Hex("hand", hands, "1d1d1b");
                Hex("marks", T("Color de las marcas", "Tick colour"), "1d1d1b");
                Toggle("ticks", T("Mostrar marcas", "Show ticks"));
                Choice("weight", T("Grosor de las manecillas", "Hand weight"), 1, [T("Fino", "Thin"), T("Medio", "Medium"), T("Grueso", "Heavy")]);
                break;
            case GridAnalogStyle.Retro:
                Hex("frame", frame, "8a6a3a");
                Hex("face", face, "f4e4bd");
                Choice("font", T("Tipografía retro", "Retro typeface"), 1, [T("Redonda", "Rounded"), T("Condensada", "Condensed"), T("Con serifas", "Serif")]);
                Toggle("patina", T("Efecto de envejecimiento", "Aging effect"));
                break;
            case GridAnalogStyle.Elegant:
                Choice("metal", T("Acabado metálico", "Metal finish"), 0, metals);
                Toggle("reflections", T("Reflejos metálicos", "Metal reflections"));
                break;
            case GridAnalogStyle.Skeleton:
                Choice("metal", T("Acabado de los engranajes", "Gear finish"), 0, metals[..3]);
                Hex("hand", hands, "e9e9e9");
                Toggle("gears", T("Animar engranajes", "Animate gears"));
                break;
            case GridAnalogStyle.Neon:
                Hex("neon", T("Color del neón", "Neon colour"), "51e9fc");
                Choice("glow", glow, 1, intensity);
                Toggle("rgb", T("Ciclo de color RGB", "RGB colour cycle"), false);
                Toggle("numbers", T("Mostrar números", "Show numerals"), false);
                break;
            case GridAnalogStyle.Pixel:
                Choice("palette", T("Paleta", "Palette"), 0, ["NES", "SNES", "Mega Drive", "Game Gear", T("Personalizada", "Custom")]);
                if (clock.Choice("palette", 0, 4) == 4)
                {
                    Hex("face", T("Fondo personalizado", "Custom background"), "20204a");
                    Hex("hand", T("Tinta personalizada", "Custom ink"), "f8dec1");
                    Hex("accent", T("Acento personalizado", "Custom accent"), "ee6580");
                }
                Toggle("crt", T("Efecto CRT", "CRT effect"), false);
                Choice("shape", T("Forma de la esfera", "Dial shape"), 0, [T("Circular", "Round"), T("Cuadrada", "Square")]);
                break;
            case GridAnalogStyle.Terminal:
                Choice("phosphor", T("Color de pantalla", "Screen colour"), 0,
                    [T("Verde", "Green"), T("Ámbar", "Amber"), T("Azul", "Blue"), T("Blanco", "White")]);
                Toggle("scan", T("Líneas de escaneo", "Scanlines"));
                Toggle("flicker", T("Parpadeo de pantalla", "Screen flicker"), false);
                Choice("glow", glow, 1, intensity);
                break;
            case GridAnalogStyle.Astronomical:
                Toggle("constellations", T("Mostrar constelaciones", "Show constellations"));
                Toggle("moon", T("Mostrar fase lunar", "Show moon phase"));
                Toggle("stars", T("Animar estrellas", "Animate stars"));
                Toggle("daycolour", T("Fondo según la hora", "Time-dependent background"), false);
                break;
            case GridAnalogStyle.Steampunk:
                Choice("metal", T("Material del marco", "Frame material"), 2,
                    [T("Cobre", "Copper"), T("Bronce", "Bronze"), T("Latón", "Brass"), T("Hierro", "Iron")]);
                Choice("age", T("Nivel de envejecimiento", "Aging level"), 1, intensity);
                Toggle("gears", T("Animar engranajes", "Animate gears"));
                Toggle("steam", T("Mostrar vapor", "Show steam"), false);
                break;
            case GridAnalogStyle.Holographic:
                Hex("main", T("Color principal", "Primary colour"), "61f2ff");
                Hex("accent", T("Color secundario", "Secondary colour"), "ff6bd6");
                Choice("opacity", T("Transparencia del fondo", "Background transparency"), 2, Percentages());
                Toggle("animation", T("Animaciones decorativas", "Decorative animations"));
                Toggle("digital", T("Mostrar hora digital", "Show digital time"));
                break;
            case GridAnalogStyle.Glass:
                Choice("opacity", T("Transparencia del cristal", "Glass transparency"), 3, Percentages());
                Choice("blur", T("Intensidad del desenfoque", "Blur intensity"), 2,
                    [T("Ninguna", "None"), .. intensity]);
                Hex("face", T("Color del cristal", "Glass tint"), "d8edff");
                Toggle("reflections", T("Mostrar reflejos", "Show reflections"));
                break;
            case GridAnalogStyle.DayNight:
                Toggle("sunmoon", T("Mostrar sol y luna", "Show sun and moon"));
                Choice("art", T("Color del cielo", "Sky colour"), 1, [T("Suave", "Soft"), T("Claro", "Light"), T("Intenso", "Deep")]);
                break;
            case GridAnalogStyle.Phantom:
                Hex("main", T("Color principal", "Primary colour"), "e21a38");
                Toggle("mask", T("Mostrar antifaz central", "Show centre mask"));
                Toggle("animation", T("Animaciones decorativas", "Decorative animations"));
                Toggle("collage", T("Estrellas y recortes", "Stars and paper cutouts"));
                break;
            case GridAnalogStyle.PlayStation:
                Choice("design", T("Generación", "Generation"), 0, ["PS1", "PS2", "PS3", "PS4", "PS5"]);
                Toggle("colour", T("Símbolos de colores", "Coloured symbols"));
                Toggle("animation", T("Animar el fondo", "Animate background"));
                break;
            case GridAnalogStyle.GameBoy:
                Choice("design", T("Diseño de consola", "Console design"), 0, ["Game Boy", "Game Boy Pocket", "Game Boy Light", "Game Boy Color", "Game Boy Advance"]);
                Hex("frame", frame, GridAnalogDesigns.GameBoyFrame(clock.Choice("design", 0, 4)));
                Toggle("rim", T("Mostrar marco de consola", "Show console frame"));
                Toggle("grid", T("Cuadrícula de píxeles", "Pixel grid"));
                Toggle("ghost", T("Persistencia de imagen", "Image persistence"), false);
                Choice("contrast", T("Contraste de pantalla", "Screen contrast"), 2, [T("Mínimo", "Lowest"), .. intensity, T("Máximo", "Highest")]);
                break;
            case GridAnalogStyle.WorldClock:
                string[] cities = GridClockZones.Cities.Select(city => T(city.Spanish, city.English)).ToArray();
                Choice("city", T("Otra ciudad", "Other city"), 0, cities);
                Choice("city2", T("Tercera ciudad (2 × 1)", "Third city (2 × 1)"), 1, cities);
                break;
            case GridAnalogStyle.MinutePie:
                Hex("slice", T("Color de la porción", "Slice colour"), "ff8a3d");
                break;
            case GridAnalogStyle.Radar:
                Hex("screen", T("Color de la pantalla", "Screen colour"), "49f2a1");
                break;
            case GridAnalogStyle.Speedometer:
                Hex("hourColour", T("Color de las horas", "Hour colour"), "ff4d4d");
                Hex("minuteColour", T("Color de los minutos", "Minute colour"), "ffb02e");
                break;
            case GridAnalogStyle.Runes:
                Hex("gem", T("Color de la gema", "Gem colour"), "7cf2ff");
                break;
            case GridAnalogStyle.Vinyl:
                Hex("label", T("Color de la etiqueta", "Label colour"), "e94e77");
                break;
            case GridAnalogStyle.PaperCut:
                Choice("paper", T("Papel", "Paper"), 0, [T("Melocotón", "Peach"), T("Menta", "Mint"), T("Lavanda", "Lavender"), T("Cielo", "Sky")]);
                break;
        }

        void Bool(string name, string label, bool initial, Action<bool> set) =>
            step(name, label, [T("No", "Off"), T("Sí", "On")], initial ? 1 : 0, index => set(index == 1));
        void Toggle(string key, string label, bool fallback = true) =>
            Bool("GridAnalog_" + key, label, clock.Toggle(key, fallback), value => change(read().With(key, value.ToString())));
        void Choice(string key, string label, int fallback, string[] values, string? name = null) =>
            step(name ?? "GridAnalog_" + key, label, values, clock.Choice(key, fallback, values.Length - 1),
                index => change(read().With(key, index.ToString(CultureInfo.InvariantCulture))));
        void Hex(string key, string label, string fallback) =>
            colour("GridAnalog_" + key, label, clock.Colour(key, fallback), value => change(read().With(key, value)));
        static string[] Percentages() => ["0 %", "20 %", "40 %", "60 %", "80 %", "100 %"];
    }
}
