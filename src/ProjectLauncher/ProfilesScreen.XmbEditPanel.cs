using Godot;
using ProjectLauncher.Core;

/// <summary>
/// «Editar interfaz» of the XMB (instrucción del usuario, 2026-12-16): the Grid's panel by categories in the XMB's own
/// look, a PS3 options band along the right edge with the waves still in view. The theme, the background and the
/// presentation change at once and are kept with Guardar; logos are saved as they are chosen, and collections leave
/// the panel for their own windows.
/// </summary>
public partial class ProfilesScreen
{
    private enum XmbEditCategory { Theme, Background, Presentation, Logos, Collections }

    /// <summary>What the panel can ask of the XMB underneath.</summary>
    private sealed record XmbEditHooks(
        Action Reload,
        ShelfRow? Category,
        IReadOnlyList<ShelfRow> Categories,
        Action NewCollection,
        Action? EditCollection,
        Action? DeleteCollection,
        Action<XmbSoundCue>? Sound);

    private void ShowXmbEditPanel(LauncherProfile profile, Control? opener, XmbEditHooks hooks, XmbEditCategory start = XmbEditCategory.Theme)
    {
        long id = profile.Id;
        var original = _database.Xmb.GetPreferences(id);
        string? customImage = original.BackgroundImage;
        bool waitingForImage = false;
        bool replaceLogos = false;
        bool downloading = false;
        string logosStatus = "";
        var categories = new EditCategory[]
        {
            new(nameof(XmbEditCategory.Theme), T("Tema", "Theme"), T("Tema", "Theme")),
            new(nameof(XmbEditCategory.Background), T("Fondo", "Background"), T("Fondo", "Background")),
            new(nameof(XmbEditCategory.Presentation), T("Presentación de los juegos", "Game presentation"), T("Juegos", "Games")),
            new(nameof(XmbEditCategory.Logos), T("Logotipos de las categorías", "Category logos"), T("Logotipos", "Logos")),
            new(nameof(XmbEditCategory.Collections), T("Colecciones", "Collections"), T("Colecciones", "Collections"))
        };

        XmbPreferences Current() => _database.Xmb.GetPreferences(id);
        // Only what the panel changes counts; the navigation sounds are set in Audio.
        static XmbPreferences Look(XmbPreferences target, XmbPreferences look) => target with
        {
            WaveColor = look.WaveColor, BackgroundColor = look.BackgroundColor, BackgroundImage = look.BackgroundImage, Theme = look.Theme,
            Brightness = look.Brightness, Representation = look.Representation, Music = look.Music
        };
        bool Dirty() => Look(Current(), original) != Current();

        EditPanel panel = null!;
        panel = ShowEditPanel(new EditPanelSpec("XmbEditInterface", EditSkin.Xmb, categories, Build, Dirty, () =>
        {
            _database.Xmb.SavePreferences(id, Look(Current(), original));
            hooks.Reload();
        })
        {
            Sound = cue => hooks.Sound?.Invoke(cue == EditCue.Page ? XmbSoundCue.Category : XmbSoundCue.Cursor),
            SavedText = T("Conserva el nuevo aspecto de la XMB.", "Keeps the XMB's new look."),
            DiscardedText = T("Deja la XMB como estaba al abrir el panel.", "Leaves the XMB as it was when the panel opened.")
        }, opener, start.ToString());

        void Change(Func<XmbPreferences, XmbPreferences> change, string? focusName = null, bool rebuild = false) => panel.Live(() =>
        {
            _database.Xmb.SavePreferences(id, change(Current()).Validated());
            hooks.Reload();
        }, focusName, rebuild);

        void Build(EditPanel page)
        {
            var p = Current();
            switch (Enum.Parse<XmbEditCategory>(page.Category))
            {
                case XmbEditCategory.Theme:
                {
                    var card = page.Card("XmbEditThemeCard");
                    var theme = page.Stepper(card, "XmbEditTheme", T("Tema", "Theme"),
                        _display.HighContrast ? T("Con alto contraste activado, el fondo se muestra negro.", "With high contrast on, the background is black.")
                            : T("El color del mes cambia cada mes y oscurece de noche, como en PS3.", "The colour of the month changes every month and darkens at night, as on PS3."),
                        [T("Color del mes (PS3)", "Colour of the month (PS3)"), T("Clásico azul", "Classic blue"), T("Oscuro", "Dark"), T("Personalizado", "Custom")],
                        (int)p.Theme, index => Change(look => look with { Theme = (XmbTheme)index }));
                    var colours = page.Card("XmbEditColoursCard");
                    page.Heading(colours, T("Colores propios", "Own colours"),
                        T("Elegir un color pasa al tema personalizado.", "Choosing a colour switches to the custom theme."));
                    var line = page.Line(colours, "XmbEditColours");
                    // Choosing a colour is choosing the custom theme: the theme shows it without rebuilding the band.
                    var wave = page.Colour(line, "XmbEditWaveColor", T("Ondas", "Waves"), p.WaveColor, value =>
                    {
                        theme.Index = (int)XmbTheme.Custom;
                        Change(look => look with { WaveColor = value, Theme = XmbTheme.Custom });
                    });
                    var back = page.Colour(line, "XmbEditBackgroundColor", T("Fondo", "Background"), p.BackgroundColor, value =>
                    {
                        theme.Index = (int)XmbTheme.Custom;
                        Change(look => look with { BackgroundColor = value, Theme = XmbTheme.Custom });
                    });
                    page.Row(wave, back);
                    page.Action(page.Card("XmbEditDefaultsCard"), "XmbEditAppearanceDefaults", T("Restablecer apariencia", "Restore appearance"),
                        T("Tema, colores, brillo e imagen de fondo como al principio.", "Theme, colours, brightness and background image as at first."), _ =>
                        {
                            customImage = null;
                            waitingForImage = false;
                            var defaults = XmbPreferences.Default;
                            Change(look => look with
                            {
                                WaveColor = defaults.WaveColor, BackgroundColor = defaults.BackgroundColor, BackgroundImage = null, Theme = defaults.Theme,
                                Brightness = defaults.Brightness
                            }, "XmbEditAppearanceDefaults", rebuild: true);
                        }, T("Restablecer", "Restore"));
                    break;
                }
                case XmbEditCategory.Background:
                {
                    int[] levels = [.. Enumerable.Range(0, 21).Select(step => 50 + step * 5)];
                    page.Stepper("XmbEditBrightness", T("Brillo del fondo", "Background brightness"), null, [.. levels.Select(value => $"{value} %")],
                        Math.Max(0, Array.IndexOf(levels, p.Brightness / 5 * 5)), index => Change(look => look with { Brightness = levels[index] }));
                    var card = page.Card("XmbEditImageCard");
                    page.Stepper(card, "XmbEditImage", T("Imagen de fondo propia", "Own background image"),
                        T("Se muestra bajo las ondas. PNG, JPEG, WebP, BMP o GIF.", "It shows under the waves. PNG, JPEG, WebP, BMP or GIF."),
                        [T("Ninguna", "None"), T("Imagen propia", "Own image")], waitingForImage || p.BackgroundImage is not null ? 1 : 0, index =>
                        {
                            bool own = index == 1;
                            waitingForImage = own && (customImage is null || _database.GridMedia.PathOf(customImage) is null);
                            if (waitingForImage)
                            {
                                page.Rebuild("XmbEditImage");
                                return;
                            }
                            Change(look => look with { BackgroundImage = own ? customImage : null }, "XmbEditImage", rebuild: true);
                        });
                    if (waitingForImage || p.BackgroundImage is not null)
                        page.Action(card, "XmbEditImageBrowse", p.BackgroundImage is null ? T("Elegir imagen", "Choose image") : T("Cambiar imagen", "Change image"),
                            null, _ => page.BrowseImage("XmbEditImageBrowser", T("Elegir una imagen de fondo", "Choose a background image"), gif: true, path =>
                            {
                                customImage = _database.GridMedia.Import(path);
                                waitingForImage = false;
                                Change(look => look with { BackgroundImage = customImage }, "XmbEditImage", rebuild: true);
                            }), T("Explorar…", "Browse…"));
                    break;
                }
                case XmbEditCategory.Presentation:
                {
                    var card = page.Card("XmbEditPresentationCard");
                    page.Stepper(card, "XmbEditRepresentation", T("Tras tres segundos", "After three seconds"),
                        T("Lo que aparece cuando un juego se queda seleccionado.", "What appears when a game stays selected."),
                        XmbRepresentationNames(), (int)p.Representation, index => Change(look => look with { Representation = (XmbRepresentation)index }));
                    page.Toggle(card, "XmbEditMusic", T("Música del juego", "The game's music"),
                        T("Los juegos sin música quedan en silencio. La música de la biblioteca tiene prioridad.",
                            "Games without music stay silent. The music library takes priority."), p.Music, on => Change(look => look with { Music = on }));
                    page.Note(card, "XmbEditPresentationNote", T("Cada juego puede tener su excepción en sus opciones (△), «Presentación de este juego».",
                        "Each game can have its own exception in its options (△), \"This game's presentation\"."));
                    break;
                }
                case XmbEditCategory.Logos:
                {
                    var known = hooks.Categories.Where(row => row.Collection is null && row.Key.StartsWith("platform:", StringComparison.Ordinal))
                        .Select(row => (Row: row, Logo: PlatformLogos.For(row.Name))).Where(item => item.Logo is not null).ToArray();
                    var stored = _database.Shelves.Logos();
                    int missing = known.Count(item => !stored.ContainsKey(item.Row.Key));
                    var card = page.Card("XmbEditLogosCard");
                    page.Heading(card, T("Logotipos originales", "Original logos"),
                        T($"De {known.Length} de tus plataformas en Wikimedia Commons ({missing} sin logotipo). Se descargan para tu uso personal; son marcas de sus propietarios.",
                            $"For {known.Length} of your platforms on Wikimedia Commons ({missing} without a logo). They are downloaded for your personal use; they are trademarks of their owners."));
                    page.Toggle(card, "XmbEditLogosReplace", T("Sustituir los que ya hay", "Replace the ones there are"), null, replaceLogos, on => replaceLogos = on);
                    var download = page.Action(card, "XmbEditLogosDownload", T("Descargar", "Download"), null, button => _ = DownloadLogos(known),
                        T("Descargar", "Download"));
                    download.Disabled = known.Length == 0 || downloading;
                    page.Note(card, "XmbEditLogosStatus", logosStatus);
                    if (hooks.Category is { } selected)
                    {
                        var own = page.Card("XmbEditOwnLogoCard");
                        page.Heading(own, T($"Logotipo propio de «{selected.Name}»", $"Own logo for \"{selected.Name}\""),
                            T("Se guarda al elegirlo y se muestra en blanco.", "It is saved when chosen and shown in white."));
                        page.Action(own, "XmbEditLogoBrowse", T("Elegir imagen", "Choose image"), null, _ =>
                            page.BrowseImage("XmbEditLogoBrowser", T("Elegir un logotipo", "Choose a logo"), gif: true, path =>
                            {
                                _database.Shelves.SetLogo(selected.Key, path);
                                _xmbLogos.Clear();
                                panel.Live(hooks.Reload, "XmbEditLogoBrowse", rebuild: true);
                            }), T("Explorar…", "Browse…"));
                        if (stored.ContainsKey(selected.Key))
                            page.Action(own, "XmbEditLogoClear", T("Quitar el logotipo", "Remove the logo"), null, _ =>
                            {
                                _database.Shelves.SetLogo(selected.Key, null);
                                _xmbLogos.Clear();
                                panel.Live(hooks.Reload, "XmbEditLogoBrowse", rebuild: true);
                            }, T("Quitar", "Remove"));
                    }
                    break;
                }
                default:
                {
                    var card = page.Card("XmbEditCollectionsCard");
                    page.Heading(card, T("Colecciones", "Collections"),
                        T("Cada colección es una categoría propia, con los juegos que elijas.", "Each collection is a category of its own, with the games you choose."));
                    page.Action(card, "XmbEditNewCollection", T("Nueva colección", "New collection"), null, _ => page.Away(hooks.NewCollection), T("Crear", "Create"));
                    if (hooks.EditCollection is { } edit)
                        page.Action(card, "XmbEditEditCollection", T("Editar colección", "Edit collection"), T($"«{hooks.Category?.Name}»", $"\"{hooks.Category?.Name}\""),
                            _ => page.Away(edit), T("Editar", "Edit"));
                    if (hooks.DeleteCollection is { } delete)
                        page.Action(card, "XmbEditDeleteCollection", T("Eliminar colección", "Delete collection"),
                            T("Pregunta antes de quitar la categoría.", "Asks before removing the category."), _ => page.Away(delete), T("Eliminar", "Delete"));
                    break;
                }
            }
        }

        // The original platform logos (R6-03), downloaded gently from Wikimedia Commons; the panel may be gone meanwhile.
        async Task DownloadLogos((ShelfRow Row, PlatformLogo? Logo)[] known)
        {
            downloading = true;
            logosStatus = "";
            panel.Rebuild("XmbEditLogosDownload");
            int saved = 0, failed = 0;
            string folder = Path.Combine(_dataDirectory, "cache", "logos");
            var stored = _database.Shelves.Logos();
            void Say(string text)
            {
                logosStatus = text;
                if (panel.IsOpen && panel.Body.FindChild("XmbEditLogosStatus", true, false) is Label shown)
                    shown.Text = text;
            }
            foreach (var (row, logo) in known.Where(item => replaceLogos || !stored.ContainsKey(item.Row.Key)))
            {
                Say(T($"Descargando {row.Name}…", $"Downloading {row.Name}…"));
                try
                {
                    string file = await PlatformLogos.DownloadAsync(DownloadClient, logo!, folder);
                    _database.Shelves.SetLogo(row.Key, file);
                    File.Delete(file);
                    saved++;
                    GD.Print($"XMB logo saved for {row.Name} from {logo!.Page}");
                }
                catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or TaskCanceledException
                    or MetadataThrottledException or ArgumentException or System.Text.Json.JsonException)
                {
                    failed++;
                    GD.Print($"XMB logo unavailable for {row.Name}: {error.GetType().Name}");
                }
                // Commons asks automated clients to go gently.
                await ToSignal(GetTree().CreateTimer(0.6), SceneTreeTimer.SignalName.Timeout);
            }
            downloading = false;
            _xmbLogos.Clear();
            string done = failed == 0
                ? T($"Logotipos guardados: {saved}.", $"Logos saved: {saved}.")
                : T($"Logotipos guardados: {saved}. Sin conexión o no disponibles: {failed}.", $"Logos saved: {saved}. Offline or unavailable: {failed}.");
            logosStatus = done;
            if (panel.IsOpen)
                panel.Live(hooks.Reload, "XmbEditLogosDownload", rebuild: true);
        }
    }
}
