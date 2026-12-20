using System.Globalization;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void AddGridClockThemeOptions(Func<GridClockThemeOptions> read, bool analog,
        Action<string, string, string[], int, Action<int>> step, Action<string, string, string, Action<string>> colour,
        Action<GridClockThemes, string?> change)
    {
        var options = read();
        int design = options.SelectedDigital;
        string original = T("Predeterminado", "Default");
        string[] variants = options.Theme switch
        {
            GridClockTheme.DarkHour => [original, T("Hora oscura", "Dark Hour"),
                analog ? T("Reloj de Tártaro", "Tartarus Clock") : T("Calendario SEES", "SEES Calendar"), T("Océano", "Ocean")],
            GridClockTheme.Fog => [analog ? T("Calle abandonada", "Abandoned street") : original, T("Otro Mundo", "Otherworld"),
                T("Linterna", "Flashlight"), T("Punto de guardado", "Save Point")],
            _ => [T("Cristales", "Crystals"), "Biboo Clock", "Pebble Clock", T("Corazón de cristal", "Crystal Heart"),
                T("Stickers del momento", "Stickers of the moment"), T("Ilustración", "Illustration"), T("Sigilo", "Stealth"),
                T("Biboo animada", "Animated Biboo")]
        };
        Choice("variant", T("Diseño", "Design"), 0, variants, rebuild: true);
        Toggle("date", T("Mostrar fecha", "Show date"));

        string[] levels = [T("Bajo", "Low"), T("Medio", "Medium"), T("Alto", "High")];
        string hand = T("Color de las manecillas", "Hand colour");
        string seconds = T("Color del segundero", "Second hand colour");
        string animations = T("Animaciones decorativas", "Decorative animations");
        switch (options.Theme)
        {
            case GridClockTheme.DarkHour:
                if (analog)
                {
                    Hex("hands", hand, GridAnalogDesigns.HandColour(options.Theme, design));
                    Hex("seconds", seconds, GridAnalogDesigns.SecondColour(options.Theme, design));
                }
                Toggle("animation", animations);
                if (analog ? design == 3 : design is 0 or 3)
                    Toggle("water", T("Partículas y efectos acuáticos", "Particles and water effects"));
                if (!analog && design == 2)
                    Toggle("daypart", T("Mostrar momento del día", "Show time of day"));
                break;
            case GridClockTheme.Fog:
                if (analog)
                {
                    Hex("hands", hand, GridAnalogDesigns.HandColour(options.Theme, design));
                    Hex("seconds", seconds, GridAnalogDesigns.SecondColour(options.Theme, design));
                    if (design != 3)
                        Toggle("numbers", T("Mostrar números", "Show numerals"));
                }
                Toggle("animation", animations);
                if (design == 0)
                    Choice("mist", T("Intensidad de la niebla", "Fog intensity"), 1, levels);
                if (!analog)
                {
                    Choice("wear", T("Nivel de desgaste", "Wear level"), 1, levels);
                    Toggle("film", T("Grano y película antigua", "Grain and old film"));
                    if (design < 3)
                        Toggle("flicker", T("Parpadeo de la iluminación", "Light flicker"), false);
                }
                if (design == 2)
                {
                    Choice("beam", T("Intensidad del haz", "Beam intensity"), 1, levels);
                    Choice("beamSize", T("Tamaño del haz", "Beam size"), 1, levels);
                }
                if (design == 3)
                    Choice("glow", T("Resplandor rojo", "Red glow"), 1, levels);
                break;
            case GridClockTheme.Jewel:
                if (design <= 4)
                {
                    Choice("palette", T("Color principal", "Main colour"), 0,
                        [T("Morado", "Purple"), T("Lavanda", "Lavender"), T("Rosa", "Pink"), T("Azul", "Blue"), T("Blanco", "White"), T("Personalizado", "Custom")], rebuild: true);
                    if (options.Choice("palette", 0, 5) == 5)
                        Hex("colour", T("Color personalizado", "Custom colour"), "9874c8");
                }
                if (analog)
                    Hex("seconds", seconds, GridAnalogDesigns.SecondColour(options.Theme, design));
                if (design is 0 or 3)
                {
                    Toggle("sparkles", T("Destellos de cristal", "Crystal sparkles"));
                    if (!analog)
                        Choice("glow", T("Intensidad del resplandor", "Glow intensity"), 1, levels);
                }
                if (design is 1 or 2)
                    Toggle("characters", T("Animar personajes", "Animate characters"));
                if (analog && design == 2)
                    Choice("pebbles", T("Cantidad de Pebbles", "Pebble count"), 3, ["1", "2", "3", "4"]);
                if (design == 5)
                    Choice("scene", T("Escena", "Scene"), 0,
                        [T("Automática (playa en verano)", "Automatic (beach in summer)"), T("Escenario", "Stage"), T("Playa", "Beach")]);
                if (design == 6)
                    Choice("hours", T("Cuándo se muestra", "When it shows"), 0,
                        [T("Siempre", "Always"), T("De 22:00 a 6:00 (Biboo Clock el resto)", "10 pm to 6 am (Biboo Clock otherwise)")]);
                break;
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
