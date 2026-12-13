using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Grid's own options (R3): distribution, presentation height, icon size, scrolling, background, icon format,
/// folders, trailers, sounds and indicators; and the icon of a single game. Saved per profile.
/// </summary>
public partial class ProfilesScreen
{
    private void ShowGridView(LauncherProfile profile, Control? opener, Action applied)
    {
        var preferences = _database.Collections.GetGridPreferences(profile.Id);
        var appearance = preferences.Appearance;
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridView", T("Personalizar Cuadrícula", "Customise the Grid"), opener);
        var fields = new List<BaseButton>();

        OptionButton Choice(string name, string label, IEnumerable<(int Id, string Text)> items, int selected)
        {
            body.AddChild(new Label { Text = label });
            var option = new OptionButton { Name = name, AccessibilityName = label };
            foreach (var (id, text) in items)
                option.AddItem(text, id);
            int index = option.GetItemIndex(selected);
            option.Select(index >= 0 ? index : 0);
            body.AddChild(option);
            fields.Add(option);
            return option;
        }

        var distribution = Choice("GridDistribution", T("Distribución", "Layout"),
        [
            ((int)GridDistribution.Presentation, T("Presentación superior y cuadrícula", "Presentation on top and grid")),
            ((int)GridDistribution.Full, T("Cuadrícula completa", "Full grid"))
        ], (int)appearance.Distribution);
        var height = Choice("GridPresentationHeight", T("Altura de la presentación", "Presentation height"),
            Enumerable.Range(0, 9).Select(step => 25 + step * 5).Select(value => (value, $"{value} %")), appearance.PresentationHeight / 5 * 5);
        var size = Choice("GridTileSize", T("Tamaño de los iconos", "Icon size"),
        [
            ((int)GridTileSize.ExtraSmall, T("Muy pequeño", "Extra small")),
            ((int)GridTileSize.Small, T("Pequeño", "Small")),
            ((int)GridTileSize.Medium, T("Mediano", "Medium")),
            ((int)GridTileSize.Large, T("Grande", "Large")),
            ((int)GridTileSize.ExtraLarge, T("Muy grande", "Extra large"))
        ], (int)preferences.TileSize);
        var navigation = Choice("GridNavigation", T("Desplazamiento", "Scrolling"),
        [
            ((int)GridNavigation.Pages, T("Por páginas", "By pages")),
            ((int)GridNavigation.Horizontal, T("Horizontal continuo", "Continuous horizontal")),
            ((int)GridNavigation.Vertical, T("Vertical continuo", "Continuous vertical"))
        ], (int)preferences.Navigation);
        var background = Choice("GridBackground", T("Fondo", "Background"),
        [
            ((int)GridBackgroundKind.Gradient, T("Degradado", "Gradient")),
            ((int)GridBackgroundKind.Solid, T("Color sólido", "Solid colour")),
            ((int)GridBackgroundKind.Image, T("Imagen personalizada", "Custom image")),
            ((int)GridBackgroundKind.Game, T("Imagen del juego seleccionado", "Selected game's image"))
        ], (int)appearance.Background);
        int paletteIndex = Array.FindIndex(GridPalettes, palette => palette.First == appearance.Color && palette.Second == appearance.Color2);
        var palette = Choice("GridPalette", T("Colores del fondo", "Background colours"),
            GridPalettes.Select((item, index) => (index, T(item.Spanish, item.English)))
                .Concat(paletteIndex < 0 ? [(-1, T("Personalizados", "Custom"))] : []), paletteIndex);
        var dots = new CheckBox { Name = "GridDots", Text = T("Trama de puntos", "Dot pattern"), ButtonPressed = appearance.Dots };
        body.AddChild(dots);
        fields.Add(dots);
        var imageBox = new VBoxContainer { Name = "GridBackgroundImageBox" };
        body.AddChild(imageBox);
        var imagePath = new LineEdit
        {
            Name = "GridBackgroundImage", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = appearance.BackgroundImage is null ? T("Ruta de la imagen", "Image path") : T("Imagen actual (elige otra para cambiarla)", "Current image (choose another to change it)"),
            AccessibilityName = T("Imagen de fondo", "Background image")
        };
        imageBox.AddChild(imagePath);
        var browse = new Button { Name = "GridBackgroundBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(imagePath, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp", T("Imágenes", "Images"));
        imageBox.AddChild(browse);
        var iconStyle = Choice("GridIconStyle", T("Formato de los iconos", "Icon format"),
        [
            ((int)GridIconStyle.Auto, T("Automático: icono, logotipo o carátula", "Automatic: icon, logo or cover")),
            ((int)GridIconStyle.Image, T("Imagen completa", "Full image")),
            ((int)GridIconStyle.Logo, T("Logotipo sobre fondo", "Logo over a background"))
        ], (int)appearance.IconStyle);
        int logoIndex = Array.FindIndex(LogoPalettes, item => item.First == appearance.LogoBackground.Color && item.Second == appearance.LogoBackground.Color2);
        var logoColours = Choice("GridLogoBackground", T("Fondo de los logotipos", "Logo background"),
            LogoPalettes.Select((item, index) => (index, T(item.Spanish, item.English)))
                .Concat(logoIndex < 0 ? [(-1, T("Personalizado", "Custom"))] : []), logoIndex);
        var logoGradient = new CheckBox { Name = "GridLogoGradient", Text = T("Fondo de logotipo en degradado", "Gradient logo background"),
            ButtonPressed = appearance.LogoBackground.Kind != GridIconBackgroundKind.Solid };
        body.AddChild(logoGradient);
        fields.Add(logoGradient);
        var folderOpen = Choice("GridFolderOpenDefault", T("Abrir las carpetas nuevas", "Open new folders"),
        [
            ((int)GridFolderOpen.Inline, T("Expandidas dentro de la cuadrícula", "Expanded inside the grid")),
            ((int)GridFolderOpen.Window, T("En una ventana", "In a window")),
            ((int)GridFolderOpen.FullScreen, T("A pantalla completa", "Full screen"))
        ], (int)appearance.FolderOpen);
        var trailer = Choice("GridTrailerMode", T("Tráileres", "Trailers"),
        [
            ((int)GridTrailerMode.Presentation, T("En la presentación superior", "In the presentation on top")),
            ((int)GridTrailerMode.Window, T("En una ventana", "In a window")),
            ((int)GridTrailerMode.FullScreen, T("A pantalla completa", "Full screen"))
        ], (int)appearance.Trailer);
        var sounds = new CheckBox { Name = "GridSoundsEnabled", Text = T("Sonidos de navegación de la Cuadrícula", "Grid navigation sounds"), ButtonPressed = appearance.Sounds };
        body.AddChild(sounds);
        fields.Add(sounds);
        var indicators = new CheckBox { Name = "GridIndicators", Text = T("Indicadores de favorito, instalación y progreso", "Favourite, installation and progress indicators"),
            ButtonPressed = appearance.Indicators };
        body.AddChild(indicators);
        fields.Add(indicators);
        var status = new Label { Name = "GridViewStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        body.AddChild(new Label
        {
            Text = T("La organización se conserva al cambiar de distribución, tamaño o desplazamiento.",
                "The organisation is kept when the layout, size or scrolling changes."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        background.ItemSelected += _ => Refresh();
        distribution.ItemSelected += _ => Refresh();
        iconStyle.ItemSelected += _ => Refresh();
        apply.Pressed += () => Save(final: true);
        // The Grid underneath shows each change at once; without Apply it returns to how it was.
        LivePreview(dialog, body, apply, () => Save(final: false), () =>
        {
            _database.Collections.SaveGridPreferences(profile.Id, preferences);
            applied();
        });
        Refresh();
        OpenPreferencesDialog(dialog, new Vector2I(640, 820), distribution);

        // Final: imports a new background image and closes. A preview keeps the image in use and leaves the window open.
        void Save(bool final)
        {
            var kind = (GridBackgroundKind)background.GetSelectedId();
            string? image = appearance.BackgroundImage;
            try
            {
                if (final && kind == GridBackgroundKind.Image && imagePath.Text.Trim().Length > 0)
                    image = _database.GridMedia.Import(imagePath.Text.Trim());
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                status.Text = T("Elige una imagen PNG, JPEG, WebP o BMP válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP or BMP image up to 20 MB.");
                return;
            }
            if (kind == GridBackgroundKind.Image && image is null)
            {
                if (final)
                    status.Text = T("Elige una imagen para el fondo.", "Choose an image for the background.");
                return;
            }
            var colours = palette.GetSelectedId() is int chosen and >= 0 ? (GridPalettes[chosen].First, GridPalettes[chosen].Second) : (appearance.Color, appearance.Color2);
            var logo = logoColours.GetSelectedId() is int logoChosen and >= 0
                ? appearance.LogoBackground with { Color = LogoPalettes[logoChosen].First, Color2 = LogoPalettes[logoChosen].Second }
                : appearance.LogoBackground;
            logo = logo with
            {
                Kind = logo.Kind == GridIconBackgroundKind.Image ? logo.Kind : logoGradient.ButtonPressed ? GridIconBackgroundKind.Gradient : GridIconBackgroundKind.Solid
            };
            _database.Collections.SaveGridPreferences(profile.Id, preferences with
            {
                Navigation = (GridNavigation)navigation.GetSelectedId(),
                TileSize = (GridTileSize)size.GetSelectedId(),
                Appearance = appearance with
                {
                    Distribution = (GridDistribution)distribution.GetSelectedId(),
                    PresentationHeight = height.GetSelectedId(),
                    Background = kind,
                    Color = colours.Item1,
                    Color2 = colours.Item2,
                    // The managed copy is kept only while it is the background; another choice frees it.
                    BackgroundImage = kind == GridBackgroundKind.Image ? image : null,
                    Dots = dots.ButtonPressed,
                    IconStyle = (GridIconStyle)iconStyle.GetSelectedId(),
                    LogoBackground = logo,
                    FolderOpen = (GridFolderOpen)folderOpen.GetSelectedId(),
                    Trailer = (GridTrailerMode)trailer.GetSelectedId(),
                    Sounds = sounds.ButtonPressed,
                    Indicators = indicators.ButtonPressed
                }
            });
            if (final && (kind == GridBackgroundKind.Image ? image : null) != appearance.BackgroundImage)
                _database.GridMedia.PruneUnused();
            if (final)
                dialog.Hide();
            applied();
        }

        void Refresh()
        {
            var kind = (GridBackgroundKind)background.GetSelectedId();
            imageBox.Visible = kind == GridBackgroundKind.Image;
            bool coloured = kind is GridBackgroundKind.Solid or GridBackgroundKind.Gradient;
            palette.Disabled = !coloured && kind != GridBackgroundKind.Game;
            dots.Disabled = !coloured;
            height.Disabled = distribution.GetSelectedId() != (int)GridDistribution.Presentation;
            var shown = fields.ToList();
            if (imageBox.Visible)
                shown.Insert(shown.IndexOf(dots) + 1, browse);
            SetPreferencesFocus(apply, cancel, shown.ToArray());
        }
    }

    /// <summary>The icon of one game in the Grid: automatic, full image, or logo over its own background.</summary>
    private void ShowGridGameIcon(LauncherProfile profile, GameEntry game, Control? opener, Action applied)
    {
        var icons = _database.GridLayouts.GameIcons(profile.Id);
        icons.TryGetValue(game.Id, out var current);
        var appearance = _database.Collections.GetGridPreferences(profile.Id).Appearance;
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridGameIcon", T($"Icono · {game.Title}", $"Icon · {game.Title}"), opener);
        body.AddChild(new Label { Text = T("Formato", "Format") });
        var style = new OptionButton { Name = "GridGameIconStyle", AccessibilityName = T("Formato", "Format") };
        style.AddItem(T("Como el resto de la Cuadrícula", "Like the rest of the Grid"), (int)GridIconStyle.Auto);
        style.AddItem(T("Imagen completa", "Full image"), (int)GridIconStyle.Image);
        style.AddItem(T("Logotipo sobre fondo", "Logo over a background"), (int)GridIconStyle.Logo);
        style.Select(style.GetItemIndex((int)(current?.Style ?? GridIconStyle.Auto)));
        body.AddChild(style);
        var backgroundBox = new VBoxContainer { Name = "GridGameIconBackgroundBox" };
        body.AddChild(backgroundBox);
        backgroundBox.AddChild(new Label { Text = T("Fondo del logotipo", "Logo background") });
        var colours = new OptionButton { Name = "GridGameIconColours", AccessibilityName = T("Fondo del logotipo", "Logo background") };
        colours.AddItem(T("El de la Cuadrícula", "The Grid's"), -1);
        for (int index = 0; index < LogoPalettes.Length; index++)
            colours.AddItem(T(LogoPalettes[index].Spanish, LogoPalettes[index].English), index);
        colours.AddItem(T("Imagen propia…", "Own image…"), 100);
        int own = current?.Background is { } saved
            ? saved.Kind == GridIconBackgroundKind.Image ? 100 : Array.FindIndex(LogoPalettes, item => item.First == saved.Color && item.Second == saved.Color2)
            : -1;
        colours.Select(Math.Max(0, colours.GetItemIndex(own)));
        backgroundBox.AddChild(colours);
        var imagePath = new LineEdit
        {
            Name = "GridGameIconImage", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = current?.Background?.Image is null ? T("Ruta de la imagen", "Image path") : T("Imagen actual", "Current image"),
            AccessibilityName = T("Imagen de fondo del logotipo", "Logo background image")
        };
        backgroundBox.AddChild(imagePath);
        var browse = new Button { Name = "GridGameIconBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(imagePath, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp", T("Imágenes", "Images"));
        backgroundBox.AddChild(browse);
        var status = new Label { Name = "GridGameIconStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        body.AddChild(new Label
        {
            Text = T("Las imágenes y logotipos se toman de los recursos del juego; sin logotipo, se escribe su nombre.",
                "Images and logos come from the game's resources; without a logo, its name is written."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        style.ItemSelected += _ => Refresh();
        colours.ItemSelected += _ => Refresh();
        apply.Pressed += () =>
        {
            GridIconBackground? chosen = null;
            int id = colours.GetSelectedId();
            try
            {
                if (id == 100)
                {
                    string? media = imagePath.Text.Trim().Length > 0 ? _database.GridMedia.Import(imagePath.Text.Trim()) : current?.Background?.Image;
                    if (media is null)
                    {
                        status.Text = T("Elige una imagen para el fondo.", "Choose an image for the background.");
                        return;
                    }
                    chosen = new GridIconBackground(GridIconBackgroundKind.Image, appearance.LogoBackground.Color, appearance.LogoBackground.Color2, media);
                }
                else if (id >= 0)
                    chosen = new GridIconBackground(appearance.LogoBackground.Kind == GridIconBackgroundKind.Solid ? GridIconBackgroundKind.Solid : GridIconBackgroundKind.Gradient,
                        LogoPalettes[id].First, LogoPalettes[id].Second);
                _database.GridLayouts.SetGameIcon(profile.Id, game.Id, (GridIconStyle)style.GetSelectedId(), chosen);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                status.Text = T("Elige una imagen PNG, JPEG, WebP o BMP válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP or BMP image up to 20 MB.");
                return;
            }
            dialog.Hide();
            applied();
        };
        Refresh();
        OpenPreferencesDialog(dialog, new Vector2I(560, 480), style);

        void Refresh()
        {
            bool image = colours.GetSelectedId() == 100;
            imagePath.Visible = browse.Visible = image;
            SetPreferencesFocus(apply, cancel, image ? [style, colours, browse] : [style, colours]);
        }
    }
}
