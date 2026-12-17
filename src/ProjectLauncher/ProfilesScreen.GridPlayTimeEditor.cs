using System.Globalization;
using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ChoosePlayTimeStyle(Control opener, GridPlayTime options, (int, int) size, Action<PlayTimeStyle> confirmed)
    {
        var window = CreateGridWindow("GridPlayTimeStyles", T("Estilos de tiempo jugado", "Play time styles"), opener);
        window.Apply.Hide();
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        window.Body.AddChild(grid);
        var buttons = new List<Button>();
        foreach (var style in Enum.GetValues<PlayTimeStyle>())
        {
            var button = new Button
            {
                Name = "GridPlayTimeStyle" + style, Text = PlayTimeStyleName(style), ButtonPressed = style == options.Style,
                ToggleMode = true, CustomMinimumSize = new Vector2(135, 146), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            button.AddThemeConstantOverride("outline_size", 0);
            var preview = new Control
            {
                Name = "Preview", MouseFilter = MouseFilterEnum.Ignore, ClipContents = true,
                AnchorLeft = 0.08f, AnchorRight = 0.92f, AnchorTop = 0.08f, AnchorBottom = 0.72f
            };
            var visual = PlayTimeFace(options with { Style = style, Specific = false, ShowTitle = false }, size, null);
            visual.Sample();
            preview.Draw += () =>
            {
                var dimensions = preview.Size;
                if (size.Item1 == size.Item2)
                {
                    float side = Mathf.Min(dimensions.X, dimensions.Y);
                    dimensions = new Vector2(side, side);
                }
                else
                {
                    float height = Mathf.Min(dimensions.Y, dimensions.X / 2.12f);
                    dimensions = new Vector2(height * 2.12f, height);
                }
                visual.Draw(preview, new Rect2((preview.Size - dimensions) / 2, dimensions), GridFont(800));
            };
            var label = new Label
            {
                Text = button.Text, MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, AnchorLeft = 0, AnchorRight = 1, AnchorTop = 0.72f, AnchorBottom = 1,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            button.AccessibilityName = button.Text;
            button.Text = "";
            label.AddThemeFontOverride("font", GridFont(800));
            label.AddThemeColorOverride("font_color", _display.HighContrast ? Colors.White : GridKit.Ink);
            button.AddChild(preview);
            button.AddChild(label);
            button.Pressed += () =>
            {
                window.Dialog.Hide();
                confirmed(style);
            };
            grid.AddChild(button);
            buttons.Add(button);
        }
        SetFocusRows(window.Cancel, [.. buttons.Chunk(2).Select(row => (IEnumerable<Control?>)row), [window.Cancel]]);
        OpenPreferencesDialog(window.Dialog, new Vector2I(710, 700), buttons[(int)options.Style]);
    }

    private void AddPlayTimeVisualOptions(Func<GridPlayTime> read,
        Action<string, string, string[], int, Action<int>> step, Action<string, string, string, Action<string>> colour,
        Action<string, string, string, Action<string>> text, Action<GridPlayTime, string?> change)
    {
        var options = read();
        var style = options.Style;
        int variant = options.Choice("variant", 0, style == PlayTimeStyle.GameBoy ? 4 : 3);
        var defaults = GridPlayTimeFace.Defaults(style, variant);
        string[] levels = [T("Nulo", "None"), T("Bajo", "Low"), T("Medio", "Medium"), T("Alto", "High")];
        string[] imageModes = [T("A color", "Colour"), T("Monocromática", "Monochrome")];
        string clean = T("Limpio", "Clean");
        string aged = T("Envejecido", "Aged");
        string worn = T("Desgastado", "Worn");
        string normal = T("Predeterminado", "Default");

        switch (style)
        {
            case PlayTimeStyle.Mechanical:
                Hex("main", T("Color de los rodillos", "Roller colour"), defaults.Main);
                Ink();
                if (options.Format >= PlayTimeFormat.Minutes)
                    Hex("minute", T("Color de los minutos", "Minute colour"), "ff9b44");
                if (options.Format == PlayTimeFormat.Seconds)
                    Hex("second", T("Color de los segundos", "Second colour"), "ffc47d");
                Options("material", T("Material del marco", "Frame material"), 0,
                    [T("Metal", "Metal"), T("Plástico", "Plastic"), T("Madera", "Wood"), T("Metal envejecido", "Aged metal")]);
                Toggle("separators", T("Separadores entre rodillos", "Roller separators"));
                Toggle("screws", T("Tornillos decorativos", "Decorative screws"));
                Flag("worn", T("Acabado", "Finish"), false, [clean, worn]);
                break;
            case PlayTimeStyle.Led:
                Hex("ink", T("Color de los segmentos", "Segment colour"), defaults.Ink);
                Hex("main", T("Fondo de pantalla", "Display background"), defaults.Main);
                Hex("secondary", T("Color del marco", "Frame colour"), defaults.Secondary);
                Glow();
                Toggle("unlit", T("Segmentos apagados visibles", "Show unlit segments"));
                Level("thickness", T("Grosor de los segmentos", "Segment thickness"));
                Flag("rounded", T("Estilo de segmentos", "Segment shape"), false, [T("Rectos", "Straight"), T("Redondeados", "Rounded")]);
                if (options.Format >= PlayTimeFormat.Minutes)
                    Flag("units", T("Separadores", "Separators"), false, [T("Dos puntos", "Colons"), T("Unidades", "Units")]);
                break;
            case PlayTimeStyle.Flip:
                Hex("main", T("Color de las tarjetas", "Card colour"), defaults.Main);
                Ink();
                Hex("secondary", T("Color del fondo", "Background colour"), defaults.Secondary);
                Level("radius", T("Redondeado de esquinas", "Corner rounding"));
                Level("seam", T("Grosor de la separación horizontal", "Horizontal split thickness"));
                Level("shadow", T("Intensidad de las sombras", "Shadow strength"));
                Level("gap", T("Separación entre tarjetas", "Card spacing"));
                Flag("group", T("Agrupación de las tarjetas", "Card grouping"), false, [T("Por dígito", "By digit"), T("Por unidad", "By unit")]);
                break;
            case PlayTimeStyle.ArcadeTicket:
                Paper();
                Hex("secondary", T("Color del fondo exterior", "Outer background colour"), defaults.Secondary);
                Options("variant", T("Estado del papel", "Paper finish"), 0, [T("Nuevo", "New"), aged, worn]);
                Options("tilt", T("Inclinación del boleto", "Ticket angle"), 1, ["−5°", "−2.5°", "0°", "+2.5°", "+5°"]);
                Toggle("barcode", T("Código de barras", "Barcode"));
                Stars();
                Options("edge", T("Bordes", "Edges"), 2, [T("Rectos", "Straight"), T("Dentados", "Serrated"), T("Perforados", "Perforated")]);
                ImageMode(imageModes);
                break;
            case PlayTimeStyle.Newspaper:
                Toggle("masthead", T("Mostrar encabezado", "Show masthead"), rebuild: true);
                if (options.Enabled("masthead"))
                    text("GridPlayTime_mastheadName", T("Nombre del periódico", "Newspaper name"), options.Value("mastheadName", "The Gaming Times"),
                        value => change(read().Set("mastheadName", value), null));
                Paper();
                Options("variant", T("Diseño del periódico", "Newspaper design"), 0,
                    [T("Clásico", "Classic"), T("Moderno", "Modern"), T("Antiguo", "Antique")]);
                Level("grain", T("Textura del papel", "Paper texture"));
                Rules();
                ImageMode([T("A color", "Colour"), T("Blanco y negro", "Black and white"), T("Sepia", "Sepia")]);
                Options("align", T("Alineación del titular", "Headline alignment"), 1, [T("Izquierda", "Left"), T("Centro", "Centre"), T("Derecha", "Right")]);
                break;
            case PlayTimeStyle.GameBoy:
                Options("variant", T("Modelo", "Model"), 0,
                    ["Game Boy", "Game Boy Pocket", "Game Boy Light", "Game Boy Color", "Game Boy Advance"], rebuild: true);
                Hex("main", T("Color de la carcasa", "Case colour"), defaults.Main);
                Hex("secondary", T("Color de la pantalla", "Screen colour"), defaults.Secondary);
                Ink();
                Level("pixels", T("Intensidad del pixelado", "Pixelation"));
                Level("contrast", T("Contraste de pantalla", "Screen contrast"), 2);
                Toggle("frame", T("Mostrar marco", "Show frame"), rebuild: true);
                if (options.Enabled("frame"))
                    Toggle("buttons", T("Botones decorativos", "Decorative buttons"));
                Flag("palette", T("Imagen del videojuego", "Game image"), true,
                    [T("Colores originales", "Original colours"), T("Paleta de pantalla", "Screen palette")]);
                break;
            case PlayTimeStyle.Crt:
                Options("variant", T("Tipo de carcasa", "Case type"), 0,
                    [T("Televisor doméstico", "Home television"), T("Monitor de computadora", "Computer monitor"), T("Monitor arcade", "Arcade monitor")], rebuild: true);
                Hex("main", T("Color de la carcasa", "Case colour"), defaults.Main);
                Ink();
                Flag("colourScreen", T("Pantalla", "Screen"), false, [T("Monocromática", "Monochrome"), T("A color", "Colour")]);
                Level("scanlines", T("Líneas de escaneo", "Scanlines"));
                Level("curve", T("Curvatura de pantalla", "Screen curvature"));
                Level("aberration", T("Aberración cromática", "Chromatic aberration"));
                Glow();
                Toggle("buttons", T("Botones y altavoces decorativos", "Decorative buttons and speakers"));
                break;
            case PlayTimeStyle.Synthwave:
                Options("palette", T("Paleta", "Palette"), 0, [T("Rosa y morado", "Pink and purple"), T("Azul y cian", "Blue and cyan"),
                    T("Naranja y rojo", "Orange and red"), T("Personalizada", "Custom")], rebuild: true);
                if (options.Choice("palette", 0, 3) == 3)
                    MainAndSecondary();
                Ink();
                Hex("outline", T("Color del contorno", "Outline colour"), "fb52b5");
                Glow();
                Toggle("sun", T("Mostrar sol", "Show sun"));
                Toggle("grid", T("Mostrar cuadrícula", "Show grid"));
                Toggle("mountains", T("Mostrar montañas", "Show mountains"));
                Stars();
                Options("type", T("Acabado de los números", "Number finish"), 0,
                    [T("Sólido", "Solid"), T("Cromado", "Chrome"), T("Delineado", "Outline")]);
                break;
            case PlayTimeStyle.Steampunk:
                Options("material", T("Material", "Material"), 1,
                    [T("Cobre", "Copper"), T("Latón", "Brass"), T("Bronce", "Bronze"), T("Hierro", "Iron"), T("Madera", "Wood")]);
                Ink();
                Hex("secondary", T("Color de la placa", "Plate colour"), defaults.Secondary);
                Count("gears", T("Cantidad de engranajes", "Gear count"), 0, 6, 3);
                Toggle("pipes", T("Mostrar tuberías", "Show pipes"));
                Toggle("rivets", T("Mostrar remaches", "Show rivets"));
                Level("wear", T("Intensidad del desgaste", "Wear strength"));
                Options("finish", T("Acabado", "Finish"), 0, [T("Pulido", "Polished"), aged, T("Oxidado", "Tarnished")]);
                ImageFrame();
                break;
            case PlayTimeStyle.PhantomThief:
                Options("variant", T("Variante", "Variant"), 0, [normal, "Calling Card", "All-Out Attack", "Mementos"]);
                MainAndSecondary();
                Ink();
                Level("tilt", T("Inclinación tipográfica", "Type slant"));
                Stars();
                Toggle("paper", T("Mostrar recortes de papel", "Show paper cutouts"));
                Level("outline", T("Grosor del contorno de imagen", "Image outline thickness"));
                ImageMode(imageModes);
                break;
            case PlayTimeStyle.DarkHour:
                Options("variant", T("Variante", "Variant"), 0,
                    [normal, T("Hora oscura", "Dark Hour"), T("Tártaro", "Tartarus"), T("Océano", "Ocean")], rebuild: true);
                MainAndSecondary();
                Ink();
                Level("tilt", T("Inclinación geométrica", "Panel slant"));
                Rules();
                Level("gradient", T("Intensidad del degradado", "Gradient strength"));
                if (variant == 3)
                    Toggle("bubbles", T("Mostrar burbujas", "Show bubbles"));
                if (variant == 1)
                    Toggle("moon", T("Mostrar luna", "Show moon"));
                Level("opacity", T("Opacidad de la imagen", "Image opacity"));
                break;
            case PlayTimeStyle.Fog:
                Options("variant", T("Variante", "Variant"), 0,
                    [normal, T("Otro Mundo", "Otherworld"), T("Linterna", "Flashlight"), T("Punto de guardado", "Save Point")], rebuild: true);
                Ink();
                if (variant == 0)
                    Level("mist", T("Intensidad de la niebla", "Fog strength"));
                Level("wear", T("Desgaste de la tipografía", "Text wear"));
                Level("grain", T("Grano visual", "Grain strength"));
                if (variant == 1)
                    Level("rust", T("Intensidad del óxido", "Rust strength"));
                if (variant == 2)
                {
                    Level("beamSize", T("Tamaño del haz", "Beam size"));
                    Level("beam", T("Intensidad del haz", "Beam strength"));
                }
                if (variant == 3)
                {
                    Hex("square", T("Color del cuadrado", "Square colour"), "e3293d");
                    Glow();
                }
                ImageMode([T("A color", "Colour"), T("Desaturada", "Desaturated"), T("Monocromática", "Monochrome")]);
                break;
            case PlayTimeStyle.Jewel:
                Options("variant", T("Variante", "Variant"), 0, [normal, "Biboo", "Pebbles", T("Corazón de cristal", "Crystal Heart")], rebuild: true);
                Hex("main", T("Color principal de los cristales", "Main crystal colour"), defaults.Main);
                Hex("secondary", T("Color secundario de los cristales", "Secondary crystal colour"), defaults.Secondary);
                Hex("background", T("Color del fondo", "Background colour"), "301b56");
                Ink();
                Glow();
                Stars();
                Count("crystals", T("Cantidad de cristales", "Crystal count"), 0, 9, 4);
                if (variant == 1)
                    Options("illustration", T("Ilustración de Bijou", "Bijou illustration"), 0, ["Biboo chibi"]);
                if (variant == 2)
                    Count("pebbles", T("Cantidad de Pebbles", "Pebble count"), 1, 8, 3);
                if (variant is 1 or 2)
                    Options("position", T("Posición de las ilustraciones", "Illustration position"), 0,
                        [T("Abajo a la izquierda", "Bottom left"), T("Abajo a la derecha", "Bottom right"), T("Arriba", "Top")]);
                ImageFrame();
                break;
        }

        void Hex(string key, string label, string fallback) =>
            colour("GridPlayTime_" + key, label, options.Colour(key, fallback), value => change(read().Set(key, value), null));
        void Options(string key, string label, int fallback, string[] values, bool rebuild = false)
        {
            string name = "GridPlayTime_" + key;
            step(name, label, values, options.Choice(key, fallback, values.Length - 1),
                index => change(read().Set(key, index.ToString(CultureInfo.InvariantCulture)), rebuild ? name : null));
        }
        void Flag(string key, string label, bool fallback, string[] values, bool rebuild = false)
        {
            string name = "GridPlayTime_" + key;
            step(name, label, values, options.Enabled(key, fallback) ? 1 : 0,
                index => change(read().Set(key, (index == 1).ToString()), rebuild ? name : null));
        }
        void Count(string key, string label, int min, int max, int fallback) =>
            Options(key, label, fallback, [.. Enumerable.Range(min, max - min + 1).Select(number => number.ToString(CultureInfo.InvariantCulture))]);
        void Toggle(string key, string label, bool fallback = true, bool rebuild = false) =>
            Flag(key, label, fallback, [T("No", "Off"), T("Sí", "On")], rebuild);
        void Level(string key, string label, int fallback = 1) => Options(key, label, fallback, levels);
        void Ink() => Hex("ink", T("Color de los números", "Number colour"), defaults.Ink);
        void Stars() => Toggle("stars", T("Mostrar estrellas", "Show stars"));
        void Rules() => Toggle("rules", T("Mostrar líneas divisorias", "Show rules"));
        void Glow() => Level("glow", T("Intensidad del resplandor", "Glow strength"));
        void Paper()
        {
            Hex("main", T("Color del papel", "Paper colour"), defaults.Main);
            Hex("ink", T("Color de la tinta", "Ink colour"), defaults.Ink);
        }
        void MainAndSecondary()
        {
            Hex("main", T("Color principal", "Main colour"), defaults.Main);
            Hex("secondary", T("Color secundario", "Secondary colour"), defaults.Secondary);
        }
        void ImageMode(string[] values) => Options("image", T("Tratamiento de la imagen", "Image treatment"), 0, values);
        void ImageFrame() => Options("imageFrame", T("Forma del marco de la imagen", "Image frame shape"), 0,
            [T("Rectangular", "Rectangle"), T("Circular", "Circle"), T("Ornamental", "Ornamental")]);
    }
}
