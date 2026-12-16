using System.Globalization;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void AddGridClockThemeOptions(Func<GridClockThemeOptions> read, bool analog,
        Action<string, string, string[], int, Action<int>> step, Action<string, string, string, Action<string>> colour,
        Action<GridClockThemes, string?> change)
    {
        var options = read();
        int design = options.Selected;
        string original = T("Predeterminado", "Default");
        string[] variants = options.Theme switch
        {
            GridClockTheme.DarkHour => [original, T("Hora oscura", "Dark Hour"),
                analog ? T("Reloj de Tártaro", "Tartarus Clock") : T("Calendario SEES", "SEES Calendar"), T("Océano", "Ocean")],
            GridClockTheme.Fog => [original, T("Otro Mundo", "Otherworld"), T("Linterna", "Flashlight"), T("Punto de guardado", "Save Point")],
            _ => [original, "Biboo Clock", "Pebble Clock", T("Corazón de cristal", "Crystal Heart")]
        };
        Choice("variant", T("Diseño", "Design"), 0, variants, rebuild: true);
        if (!analog)
            Toggle("date", T("Mostrar fecha", "Show date"));

        string[] levels = [T("Bajo", "Low"), T("Medio", "Medium"), T("Alto", "High")];
        string hand = T("Color de las manecillas", "Hand colour");
        string seconds = T("Color del segundero", "Second hand colour");
        string numbers = T("Mostrar números", "Show numerals");
        string rim = T("Mostrar marco", "Show frame");
        string animations = T("Animaciones decorativas", "Decorative animations");
        switch (options.Theme)
        {
            case GridClockTheme.DarkHour:
                if (analog)
                {
                    Hex("hands", hand, GridClockThemeArt.HandColour(options.Theme, design));
                    Toggle("numbers", numbers);
                    Toggle("rim", rim);
                    Choice("handStyle", T("Diseño de las manecillas", "Hand design"), 0,
                        [T("Normales", "Standard"), T("Hojas estilizadas", "Stylised blades")]);
                    if (design == 1)
                    {
                        Toggle("moon", T("Mostrar luna", "Show moon"), rebuild: true);
                        if (options.Enabled("moon"))
                            Toggle("moonPhase", T("Usar la fase lunar actual", "Use current moon phase"), false);
                    }
                }
                Toggle("animation", animations);
                if (design is 0 or 3)
                    Toggle("water", T("Partículas y efectos acuáticos", "Particles and water effects"));
                if (!analog && design == 2)
                    Toggle("daypart", T("Mostrar momento del día", "Show time of day"));
                Schedule(T("Hora oscura automática", "Automatic Dark Hour"), allowManual: design == 1);
                break;
            case GridClockTheme.Fog:
                if (analog)
                {
                    Hex("hands", hand, GridClockThemeArt.HandColour(options.Theme, design));
                    Hex("seconds", seconds, GridClockThemeArt.SecondColour(options.Theme, design));
                    if (design != 3)
                        Toggle("numbers", numbers);
                    if (design < 2)
                        Toggle("rim", rim);
                }
                Toggle("animation", animations);
                if (design == 0)
                    Choice("mist", T("Intensidad de la niebla", "Fog intensity"), 1, levels);
                Choice("wear", T("Nivel de desgaste", "Wear level"), 1, levels);
                Toggle("film", T("Grano y película antigua", "Grain and old film"));
                if (design < 3)
                    Toggle("flicker", T("Parpadeo de la iluminación", "Light flicker"), false);
                if (design == 2)
                {
                    Choice("beam", T("Intensidad del haz", "Beam intensity"), 1, levels);
                    Choice("beamSize", T("Tamaño del haz", "Beam size"), 1, levels);
                }
                if (design == 3)
                    Choice("glow", T("Resplandor rojo", "Red glow"), 1, levels);
                Schedule(T("Otro Mundo por la noche", "Otherworld at night"));
                Toggle("radio", T("Estática de radio", "Radio static"), false);
                break;
            case GridClockTheme.Jewel:
                Choice("palette", T("Color principal", "Main colour"), 0,
                    [T("Morado", "Purple"), T("Lavanda", "Lavender"), T("Rosa", "Pink"), T("Azul", "Blue"), T("Blanco", "White"), T("Personalizado", "Custom")], rebuild: true);
                if (options.Choice("palette", 0, 5) == 5)
                    Hex("colour", T("Color personalizado", "Custom colour"), "9874c8");
                if (analog)
                {
                    Hex("hands", hand, GridClockThemeArt.HandColour(options.Theme, design));
                    Hex("seconds", seconds, GridClockThemeArt.SecondColour(options.Theme, design));
                    if (design is 0 or 1)
                        Toggle("numbers", numbers);
                    Toggle("reflections", T("Reflejos de los cristales", "Crystal reflections"));
                    Toggle("timedReflections", T("Reflejos según la hora", "Time-dependent reflections"), false);
                }
                Toggle("sparkles", T("Destellos de cristal", "Crystal sparkles"));
                Choice("glow", T("Intensidad del resplandor", "Glow intensity"), 1, levels);
                if (design is 1 or 2)
                {
                    Toggle("characters", T("Animar personajes", "Animate characters"));
                    Toggle("dayCharacters", T("Comportamiento según la hora", "Time-dependent behaviour"));
                    Choice("outfit", T("Paleta del atuendo", "Outfit palette"), 0, [T("Original", "Original"), "Idol"]);
                }
                if (design == 1)
                    Choice("expression", T("Expresión de Bijou", "Bijou expression"), 0,
                        [T("Chibi", "Chibi"), T("Simplificada", "Simplified"), T("Alegre", "Joyful"), T("Soñolienta", "Sleepy")]);
                if (design == 2)
                {
                    Choice("pebbles", T("Cantidad de Pebbles", "Pebble count"), analog ? 0 : 2,
                        Enumerable.Range(analog ? 4 : 1, analog ? 9 : 8).Select(value => value.ToString(CultureInfo.InvariantCulture)).ToArray());
                    if (analog)
                        Toggle("reactions", T("Reacción al paso de las manecillas", "React to passing hands"));
                }
                break;
        }

        void Schedule(string label, bool allowManual = false)
        {
            Toggle("auto", label, false, rebuild: true);
            if (options.Scheduled || allowManual)
            {
                Time("start", T("Inicio", "Start"), options.Start);
                Time("end", T("Fin", "End"), options.End);
            }
        }

        void Time(string key, string label, int at)
        {
            string name = "GridThemeTime_" + key;
            int fallback = key == "start" ? (options.Theme == GridClockTheme.Fog ? 1320 : 0)
                : (options.Theme == GridClockTheme.Fog ? 360 : 60);
            step(name + "Hour", label + T(" · hora", " · hour"), TimeValues(24), at / 60,
                hour => Set(hour * 60 + read().Choice(key, fallback, 1439) % 60));
            step(name + "Minute", label + T(" · minuto", " · minute"), TimeValues(60), at % 60,
                minute => Set(read().Choice(key, fallback, 1439) / 60 * 60 + minute));
            void Set(int value) => change(read().Set(key, value.ToString(CultureInfo.InvariantCulture)), null);
            static string[] TimeValues(int count) => Enumerable.Range(0, count).Select(value => value.ToString("00", CultureInfo.InvariantCulture)).ToArray();
        }

        void Choice(string key, string label, int fallback, string[] values, bool rebuild = false)
        {
            string name = "GridTheme_" + key;
            step(name, label, values, options.Choice(key, fallback, values.Length - 1),
                index => change(read().Set(key, index.ToString(CultureInfo.InvariantCulture)), rebuild ? name : null));
        }

        void Toggle(string key, string label, bool fallback = true, bool rebuild = false)
        {
            string name = "GridTheme_" + key;
            step(name, label, [T("No", "Off"), T("Sí", "On")], options.Enabled(key, fallback) ? 1 : 0,
                index => change(read().Set(key, (index == 1).ToString()), rebuild ? name : null));
        }

        void Hex(string key, string label, string fallback) =>
            colour("GridTheme_" + key, label, options.Colour(key, fallback), value => change(read().Set(key, value), null));
    }
}
