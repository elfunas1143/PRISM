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
                T("Hora oscura", "Dark Hour"), T("Niebla", "Fog"), T("Joya preciosa", "Precious Jewel")],
            (int)clock.Style, value => change(read() with { Style = (GridAnalogStyle)value }));
        Bool("GridAnalogSecondHand", T("Mostrar segundero", "Show second hand"), clock.ShowSecondHand,
            value => change(read() with { ShowSecondHand = value }));
        step("GridAnalogSweep", T("Movimiento del segundero", "Second hand motion"),
            [T("Por saltos", "Stepped"), T("Continuo", "Continuous")], clock.Sweep ? 1 : 0, value => change(read() with { Sweep = value == 1 }));
        if (clock.SupportsDate)
            Bool("GridAnalogDate", clock.Style == GridAnalogStyle.Elegant ? T("Mostrar ventana del día", "Show day window") : T("Mostrar fecha", "Show date"),
                clock.ShowDate, value => change(read() with { ShowDate = value }));
        Bool("GridAnalogTick", T("Sonido de tic-tac", "Tick-tock sound"), clock.TickSound,
            value => change(read() with { TickSound = value }));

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
                Hex("hand", hands, "131313");
                Hex("second", T("Color del segundero", "Second hand colour"), "b62534");
                Hex("frame", frame, "b3bac3");
                Choice("numbers", T("Numeración", "Numerals"), 0, [T("Arábiga", "Arabic"), T("Romana", "Roman")]);
                Toggle("rim", T("Mostrar marco", "Show frame"));
                break;
            case GridAnalogStyle.Minimal:
                Hex("face", face, "ffffff");
                Hex("hand", hands, "17191b");
                Hex("marks", T("Color de las marcas", "Tick colour"), "777c85");
                Toggle("ticks", T("Mostrar marcas", "Show ticks"));
                Choice("weight", T("Grosor de las manecillas", "Hand weight"), 1, [T("Fino", "Thin"), T("Medio", "Medium"), T("Grueso", "Heavy")]);
                break;
            case GridAnalogStyle.Retro:
                Hex("frame", frame, "b74e25");
                Hex("face", face, "f4dfb0");
                Choice("font", T("Tipografía retro", "Retro typeface"), 0, [T("Redonda", "Rounded"), T("Condensada", "Condensed"), T("Con serifas", "Serif")]);
                Toggle("patina", T("Efecto de envejecimiento", "Aging effect"));
                break;
            case GridAnalogStyle.Elegant:
                Choice("metal", T("Acabado metálico", "Metal finish"), 0, metals);
                Hex("face", face, "151317");
                Toggle("reflections", T("Reflejos metálicos", "Metal reflections"));
                break;
            case GridAnalogStyle.Skeleton:
                Choice("metal", T("Acabado de los engranajes", "Gear finish"), 0, metals[..3]);
                Hex("hand", hands, "f4ede0");
                Hex("face", face, "292417");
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
                Hex("hand", hands, "f1cb7c");
                break;
            case GridAnalogStyle.Steampunk:
                Choice("metal", T("Material del marco", "Frame material"), 0,
                    [T("Cobre", "Copper"), T("Bronce", "Bronze"), T("Latón", "Brass"), T("Hierro", "Iron")]);
                Choice("age", T("Nivel de envejecimiento", "Aging level"), 1, intensity);
                Toggle("gears", T("Animar engranajes", "Animate gears"));
                Toggle("steam", T("Mostrar vapor", "Show steam"), false);
                break;
            case GridAnalogStyle.Holographic:
                Hex("main", T("Color principal", "Primary colour"), "69eeff");
                Hex("accent", T("Color secundario", "Secondary colour"), "a08bff");
                Choice("opacity", T("Transparencia del fondo", "Background transparency"), 2, Percentages());
                Toggle("animation", T("Animaciones decorativas", "Decorative animations"));
                Toggle("digital", T("Mostrar hora digital", "Show digital time"));
                break;
            case GridAnalogStyle.Glass:
                Choice("opacity", T("Transparencia del cristal", "Glass transparency"), 3, Percentages());
                Choice("blur", T("Intensidad del desenfoque", "Blur intensity"), 2,
                    [T("Ninguna", "None"), .. intensity]);
                Hex("face", T("Color del cristal", "Glass tint"), "d8edff");
                Hex("hand", hands, "283d67");
                Toggle("reflections", T("Mostrar reflejos", "Show reflections"));
                break;
            case GridAnalogStyle.DayNight:
                Toggle("transition", T("Transiciones animadas", "Animated transitions"));
                Toggle("sunmoon", T("Mostrar sol y luna", "Show sun and moon"));
                Choice("art", T("Diseño del cielo", "Sky style"), 1, [T("Realista", "Realistic"), T("Ilustrado", "Illustrated"), "Pixel Art"]);
                Time("dawn", T("Amanecer", "Sunrise"), 360);
                Time("day", T("Inicio del día", "Day start"), 540);
                Time("sunset", T("Atardecer", "Sunset"), 1080);
                Time("night", T("Inicio de la noche", "Night start"), 1260);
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
                Toggle("logo", T("Mostrar logotipo", "Show logo"));
                Toggle("animation", T("Animar el fondo", "Animate background"));
                break;
            case GridAnalogStyle.GameBoy:
                Choice("design", T("Diseño de consola", "Console design"), 0, ["Game Boy", "Game Boy Pocket", "Game Boy Light", "Game Boy Color", "Game Boy Advance"]);
                Hex("frame", frame, GridAnalogFace.GameBoyFrame(clock.Choice("design", 0, 4)));
                Toggle("rim", T("Mostrar marco de consola", "Show console frame"));
                Toggle("grid", T("Cuadrícula de píxeles", "Pixel grid"));
                Toggle("ghost", T("Persistencia de imagen", "Image persistence"), false);
                Choice("contrast", T("Contraste de pantalla", "Screen contrast"), 2, [T("Mínimo", "Lowest"), .. intensity, T("Máximo", "Highest")]);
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
        void Time(string key, string label, int fallback)
        {
            int current = clock.Choice(key, fallback, 1439);
            step($"GridAnalogTime_{key}Hour", label + T(" · hora", " · hour"), TimeValues(24), current / 60,
                hour => SetTime(hour * 60 + read().Choice(key, fallback, 1439) % 60));
            step($"GridAnalogTime_{key}Minute", label + T(" · minuto", " · minute"), TimeValues(60), current % 60,
                minute => SetTime(read().Choice(key, fallback, 1439) / 60 * 60 + minute));

            void SetTime(int value) => change(read().With(key, value.ToString(CultureInfo.InvariantCulture)));
            static string[] TimeValues(int count) => Enumerable.Range(0, count).Select(value => value.ToString("00", CultureInfo.InvariantCulture)).ToArray();
        }
        static string[] Percentages() => ["0 %", "20 %", "40 %", "60 %", "80 %", "100 %"];
    }
}
