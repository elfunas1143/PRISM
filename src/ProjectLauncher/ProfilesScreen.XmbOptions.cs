using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The XMB's options (R6): the PS3-style side menu that Triangle opens, and the windows for the theme, the sounds, the
/// category logos and the presentation. Extracted from the XMB itself (R6-12.1): each window gets what it changes and
/// the way back to the same selection.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>
    /// The PS3 options menu: a dark band sliding in from the right edge with one line per option. Up and down move,
    /// Confirm runs the option (closing the menu first), Back or Triangle close it.
    /// </summary>
    private Control OpenXmbSideMenu(Control surface, IReadOnlyList<(string Text, Action Run)> entries, XmbSounds? sounds, bool reduceMotion, Action close)
    {
        var size = surface.Size;
        float scale = Math.Max(1f, Theme.DefaultFontSize / 16f);
        float u = Math.Max(0.5f, Math.Min(size.Y / 720f, size.X / 1100f));
        float width = Math.Clamp(size.X * 0.3f, Math.Min(size.X, 260 * scale), Math.Min(size.X, 520 * scale));
        var menu = new Control { Name = "XmbOptionsMenu", MouseFilter = Control.MouseFilterEnum.Stop };
        menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        surface.AddChild(menu);
        menu.GuiInput += input =>
        {
            // A click beside the band closes it, like Back.
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && click.Position.X < menu.Size.X - width)
            {
                menu.AcceptEvent();
                sounds?.Play(XmbSoundCue.Back);
                close();
            }
        };
        var band = new Panel { Name = "XmbOptionsBand", MouseFilter = Control.MouseFilterEnum.Ignore };
        band.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0.72f), BorderColor = new Color(1, 1, 1, 0.16f), BorderWidthLeft = 1,
            ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = (int)(24 * u)
        });
        band.AnchorLeft = band.AnchorRight = 1;
        band.AnchorBottom = 1;
        band.OffsetLeft = -width;
        menu.AddChild(band);
        var list = new VBoxContainer { Name = "XmbOptionsList", Alignment = BoxContainer.AlignmentMode.Center };
        list.AddThemeConstantOverride("separation", (int)(4 * u));
        list.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        list.OffsetLeft = 18 * u;
        list.OffsetRight = -12 * u;
        band.AddChild(list);
        var rows = new List<Button>();
        int fontSize = Math.Max(12, (int)Math.Round(19 * u * scale));
        foreach (var (text, run) in entries)
        {
            var row = new Button
            {
                Name = $"XmbOption{rows.Count}", Text = text, Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.All,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(0, fontSize * 2.1f),
                AccessibilityName = text
            };
            row.AddThemeFontOverride("font", XmbKit.Regular);
            row.AddThemeFontSizeOverride("font_size", fontSize);
            foreach (string state in new[] { "normal", "hover", "pressed", "disabled" })
                row.AddThemeStyleboxOverride(state, new StyleBoxEmpty { ContentMarginLeft = 14 * u });
            // The selected line: a soft white band that fades to the right, as on the console.
            var lit = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.16f), ContentMarginLeft = 14 * u, BorderColor = new Color(1, 1, 1, 0.5f), BorderWidthLeft = 3 };
            row.AddThemeStyleboxOverride("focus", lit);
            row.AddThemeStyleboxOverride("hover_pressed", lit);
            foreach (string color in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                row.AddThemeColorOverride(color, Colors.White);
            row.FocusEntered += () => sounds?.Play(XmbSoundCue.Cursor);
            row.Pressed += () =>
            {
                sounds?.Play(XmbSoundCue.Confirm);
                // The menu closes before the option runs, so a window it opens returns to the XMB itself.
                close();
                run();
            };
            list.AddChild(row);
            rows.Add(row);
        }
        if (rows.Count > 0)
        {
            SetFocusCycle(rows);
            rows[0].GrabFocus();
        }
        if (!reduceMotion)
        {
            menu.Modulate = new Color(1, 1, 1, 0);
            var slide = menu.CreateTween().SetParallel();
            slide.TweenProperty(menu, "modulate:a", 1f, 0.16);
            slide.TweenProperty(band, "offset_left", -width, 0.18).From(0f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        return menu;
    }

    private static void CloseXmbSideMenu(Control menu, bool reduceMotion)
    {
        menu.Name = "XmbOptionsMenuClosing";
        menu.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var row in menu.FindChildren("XmbOption*", "Button", true, false).OfType<Button>())
            row.FocusMode = Control.FocusModeEnum.None;
        if (reduceMotion)
        {
            menu.QueueFree();
            return;
        }
        var fade = menu.CreateTween();
        fade.TweenProperty(menu, "modulate:a", 0f, 0.12);
        fade.TweenCallback(Callable.From(menu.QueueFree));
    }

    /// <summary>Theme and appearance (R6-10): a preset theme or the user's own colours, brightness and background image.</summary>
    private void ShowXmbAppearance(long profileId, XmbPreferences preferences, DisplayPreferences display, Control opener, Action reload)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbAppearance", T("Tema y apariencia de la XMB", "XMB theme and appearance"), opener);
        Action keep = () => { };
        var theme = ShelfChoice(body, "XmbTheme", T("Tema", "Theme"), (int)preferences.Theme,
            T("Color del mes (PS3)", "Colour of the month (PS3)"), T("Clásico azul", "Classic blue"), T("Oscuro", "Dark"), T("Personalizado", "Custom"));
        body.AddChild(new Label { Text = T("Color de las ondas (tema personalizado)", "Wave colour (custom theme)") });
        var wave = new ColorPickerButton { Name = "XmbWaveColor", Color = new Color("#" + preferences.WaveColor), EditAlpha = false,
            CustomMinimumSize = new Vector2(120, 36), AccessibilityName = T("Color de las ondas", "Wave colour") };
        body.AddChild(wave);
        body.AddChild(new Label { Text = T("Color del fondo (tema personalizado)", "Background colour (custom theme)") });
        var back = new ColorPickerButton { Name = "XmbBackgroundColor", Color = new Color("#" + preferences.BackgroundColor), EditAlpha = false,
            CustomMinimumSize = new Vector2(120, 36), AccessibilityName = T("Color del fondo", "Background colour") };
        body.AddChild(back);
        // Choosing a colour is choosing the custom theme.
        wave.ColorChanged += _ => theme.Select((int)XmbTheme.Custom);
        back.ColorChanged += _ => theme.Select((int)XmbTheme.Custom);
        var brightnessRow = new HBoxContainer();
        brightnessRow.AddChild(new Label { Text = T("Brillo del fondo", "Background brightness"), CustomMinimumSize = new Vector2(200, 0) });
        var brightness = new HSlider { Name = "XmbBrightness", MinValue = 50, MaxValue = 150, Step = 5, Value = preferences.Brightness,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AccessibilityName = T("Brillo del fondo", "Background brightness") };
        brightnessRow.AddChild(brightness);
        body.AddChild(brightnessRow);
        var image = new LineEdit { Name = "XmbBackgroundImage", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            PlaceholderText = T("Imagen de fondo propia (opcional): PNG, JPEG, WebP, BMP o GIF", "Own background image (optional): PNG, JPEG, WebP, BMP or GIF") };
        var imageRow = new HBoxContainer();
        imageRow.AddChild(image);
        var browse = new Button { Name = "XmbBackgroundBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(image, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
        imageRow.AddChild(browse);
        body.AddChild(imageRow);
        var clear = new CheckBox { Name = "XmbClearBackground", Text = T("Sin imagen de fondo propia", "No own background image"),
            ButtonPressed = preferences.BackgroundImage is null };
        body.AddChild(clear);
        image.TextChanged += _ => clear.ButtonPressed = image.Text.Trim().Length == 0 && preferences.BackgroundImage is null;
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = display.HighContrast
                ? T("Con alto contraste activado, el fondo se muestra negro.", "With high contrast on, the background is black.")
                : T("El color del mes cambia cada mes y oscurece de noche, como en PS3. La XMB no tiene widgets ni decoraciones.",
                    "The colour of the month changes every month and darkens at night, as on PS3. The XMB has no widgets or decorations.")
        });
        var restore = new Button { Name = "XmbAppearanceDefaults", Text = T("Restablecer apariencia", "Restore appearance") };
        body.AddChild(restore);
        var status = new Label { Name = "XmbAppearanceStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        restore.Pressed += () => Save(preferences with
        {
            WaveColor = XmbPreferences.Default.WaveColor, BackgroundColor = XmbPreferences.Default.BackgroundColor, BackgroundImage = null,
            Theme = XmbPreferences.Default.Theme, Brightness = XmbPreferences.Default.Brightness
        });
        apply.Pressed += () =>
        {
            try
            {
                // A path written in the field always wins over the checkbox, which only clears the image already in use.
                string? own = image.Text.Trim().Length > 0 ? _database.GridMedia.Import(image.Text.Trim())
                    : clear.ButtonPressed ? null : preferences.BackgroundImage;
                string waveHex = wave.Color.ToHtml(false), backHex = back.Color.ToHtml(false);
                var chosen = (XmbTheme)theme.Selected;
                if (waveHex != preferences.WaveColor || backHex != preferences.BackgroundColor)
                    chosen = XmbTheme.Custom;
                Save(preferences with
                {
                    WaveColor = waveHex, BackgroundColor = backHex, BackgroundImage = own, Theme = chosen, Brightness = (int)brightness.Value
                });
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                GD.Print($"XMB background rejected: {error.GetType().Name}");
                status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                    : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
            }
        };
        // The XMB behind shows the theme, colours and brightness at once; a new image waits for Apply.
        keep = LivePreview(dialog, body, apply, () =>
        {
            string waveHex = wave.Color.ToHtml(false), backHex = back.Color.ToHtml(false);
            var chosen = waveHex != preferences.WaveColor || backHex != preferences.BackgroundColor ? XmbTheme.Custom : (XmbTheme)theme.Selected;
            _database.Xmb.SavePreferences(profileId, preferences with
            {
                WaveColor = waveHex, BackgroundColor = backHex, Theme = chosen, Brightness = (int)brightness.Value,
                BackgroundImage = clear.ButtonPressed ? null : preferences.BackgroundImage
            });
            reload();
        }, () =>
        {
            _database.Xmb.SavePreferences(profileId, preferences);
            reload();
        });
        SetPreferencesFocus(apply, cancel, theme, wave, back, browse, clear, restore);
        OpenPreferencesDialog(dialog, new Vector2I(620, 640), theme);

        void Save(XmbPreferences changed)
        {
            keep();
            _database.Xmb.SavePreferences(profileId, changed);
            dialog.Hide();
            reload();
        }
    }

    /// <summary>
    /// The XMB sounds (R6-09): on or off, their volume, and the user's copies of the original PS3 sounds, imported from
    /// a folder (D-PLAN-02). Without them the XMB uses its own.
    /// </summary>
    private void ShowXmbSounds(long profileId, XmbPreferences preferences, Control opener, Action reload)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbSoundSettings", T("Sonidos de la XMB", "XMB sounds"), opener);
        var enabled = new CheckBox { Name = "XmbSoundsEnabled", Text = T("Sonidos de navegación", "Navigation sounds"), ButtonPressed = preferences.Sounds };
        body.AddChild(enabled);
        var volumeRow = new HBoxContainer();
        volumeRow.AddChild(new Label { Text = T("Volumen", "Volume"), CustomMinimumSize = new Vector2(200, 0) });
        var volume = new HSlider { Name = "XmbSoundVolume", MinValue = 0, MaxValue = 100, Step = 5, Value = preferences.SoundVolume,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AccessibilityName = T("Volumen de los sonidos", "Sound volume") };
        volumeRow.AddChild(volume);
        body.AddChild(volumeRow);
        string folder = XmbSoundFiles.Folder(_dataDirectory);
        var installed = new Label { Name = "XmbSoundsInstalled", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(installed);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Para usar los sonidos originales de PS3, elige la carpeta donde tengas tus copias (por ejemplo snd_cursor, snd_decide, snd_cancel, snd_option, snd_system_ok; WAV, OGG o MP3). Se copian a tus datos y nunca se distribuyen.",
                "To use the original PS3 sounds, choose the folder with your copies (for example snd_cursor, snd_decide, snd_cancel, snd_option, snd_system_ok; WAV, OGG or MP3). They are copied to your data and never distributed.")
        });
        var source = new LineEdit { Name = "XmbSoundsFolder", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            PlaceholderText = T("Carpeta con los sonidos originales", "Folder with the original sounds") };
        var sourceRow = new HBoxContainer();
        sourceRow.AddChild(source);
        var browse = new Button { Name = "XmbSoundsBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(source, GameSource.Rom, folder: true);
        sourceRow.AddChild(browse);
        body.AddChild(sourceRow);
        var import = new Button { Name = "XmbSoundsImport", Text = T("Importar sonidos originales", "Import original sounds") };
        body.AddChild(import);
        var remove = new Button { Name = "XmbSoundsClear", Text = T("Volver a los sonidos propios", "Back to the own sounds") };
        body.AddChild(remove);
        var status = new Label { Name = "XmbSoundsStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        Describe();
        import.Pressed += () =>
        {
            try
            {
                var cues = XmbSoundFiles.Import(source.Text.Trim(), folder);
                status.Text = cues.Count == 0
                    ? T("No se reconoció ningún sonido en esa carpeta.", "No sound was recognised in that folder.")
                    : T($"Importados: {string.Join(", ", cues.Select(CueName))}.", $"Imported: {string.Join(", ", cues.Select(CueName))}.");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                GD.Print($"XMB sounds not imported: {error.GetType().Name}");
                status.Text = T("No se pudo leer esa carpeta.", "That folder could not be read.");
            }
            Describe();
        };
        remove.Pressed += () =>
        {
            XmbSoundFiles.Clear(folder);
            status.Text = T("Se usan de nuevo los sonidos propios de la XMB.", "The XMB's own sounds are used again.");
            Describe();
        };
        apply.Pressed += () =>
        {
            _database.Xmb.SavePreferences(profileId, preferences with { Sounds = enabled.ButtonPressed, SoundVolume = (int)volume.Value });
            dialog.Hide();
            reload();
        };
        SetPreferencesFocus(apply, cancel, enabled, browse, import, remove);
        OpenPreferencesDialog(dialog, new Vector2I(620, 560), enabled);

        void Describe()
        {
            var found = XmbSoundFiles.Installed(folder);
            installed.Text = found.Count == 0
                ? T("Ahora: sonidos propios de la XMB.", "Now: the XMB's own sounds.")
                : T($"Ahora: sonidos originales importados ({string.Join(", ", found.Keys.Select(CueName))}).",
                    $"Now: imported original sounds ({string.Join(", ", found.Keys.Select(CueName))}).");
        }
    }

    private string CueName(XmbSoundCue cue) => cue switch
    {
        XmbSoundCue.Cursor => T("mover", "move"),
        XmbSoundCue.Category => T("categoría", "category"),
        XmbSoundCue.Confirm => T("confirmar", "confirm"),
        XmbSoundCue.Back => T("volver", "back"),
        XmbSoundCue.Options => T("opciones", "options"),
        XmbSoundCue.Launch => T("iniciar juego", "launch"),
        _ => T("error", "error")
    };

    /// <summary>
    /// Category logos (R6-03): the original platform logos downloaded from Wikimedia Commons for the user's personal
    /// installation (P-PLAN-03), or a picture of the user's own for the selected category. The store is the one the
    /// Shelf plaques use (R5-02.5).
    /// </summary>
    private void ShowXmbLogos(long profileId, ShelfRow selected, IReadOnlyList<ShelfRow> categories, Control opener, Action reload)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbLogos", T("Logotipos de las categorías", "Category logos"), opener);
        var known = categories.Where(row => row.Collection is null && row.Key.StartsWith("platform:", StringComparison.Ordinal))
            .Select(row => (Row: row, Logo: PlatformLogos.For(row.Name))).Where(item => item.Logo is not null).ToArray();
        var stored = _database.Shelves.Logos();
        int missing = known.Count(item => !stored.ContainsKey(item.Row.Key));
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T($"Logotipos originales de {known.Length} de tus plataformas en Wikimedia Commons ({missing} sin logotipo). Se descargan para tu uso personal; son marcas de sus propietarios.",
                $"Original logos of {known.Length} of your platforms on Wikimedia Commons ({missing} without a logo). They are downloaded for your personal use; they are trademarks of their owners.")
        });
        var download = new Button { Name = "XmbLogosDownload", Text = T("Descargar logotipos originales", "Download original logos"), Disabled = known.Length == 0 };
        body.AddChild(download);
        var replace = new CheckBox { Name = "XmbLogosReplace", Text = T("Sustituir también los que ya tienen logotipo", "Also replace the ones that already have a logo") };
        body.AddChild(replace);
        body.AddChild(new HSeparator());
        body.AddChild(new Label { Text = T($"Logotipo propio para «{selected.Name}»", $"Own logo for \"{selected.Name}\""), AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var path = new LineEdit { Name = "XmbLogoImage", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            PlaceholderText = T("Imagen PNG, JPEG, WebP, BMP o GIF", "PNG, JPEG, WebP, BMP or GIF image") };
        var pathRow = new HBoxContainer();
        pathRow.AddChild(path);
        var browse = new Button { Name = "XmbLogoBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
        pathRow.AddChild(browse);
        body.AddChild(pathRow);
        var clear = new CheckBox { Name = "XmbLogoClear", Text = T("Quitar el logotipo de esta categoría", "Remove this category's logo"),
            Disabled = !stored.ContainsKey(selected.Key) };
        body.AddChild(clear);
        var status = new Label { Name = "XmbLogosStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        download.Pressed += async () =>
        {
            download.Disabled = true;
            int saved = 0, failed = 0;
            string folder = Path.Combine(_dataDirectory, "cache", "logos");
            foreach (var (row, logo) in known.Where(item => replace.ButtonPressed || !stored.ContainsKey(item.Row.Key)))
            {
                status.Text = T($"Descargando {row.Name}…", $"Downloading {row.Name}…");
                try
                {
                    string file = await PlatformLogos.DownloadAsync(DownloadClient, logo!, folder);
                    if (!IsInstanceValid(dialog))
                        return;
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
                if (!IsInstanceValid(dialog))
                    return;
                // Commons asks automated clients to go gently.
                await ToSignal(GetTree().CreateTimer(0.6), SceneTreeTimer.SignalName.Timeout);
            }
            if (!IsInstanceValid(dialog))
                return;
            _xmbLogos.Clear();
            status.Text = failed == 0
                ? T($"Logotipos guardados: {saved}.", $"Logos saved: {saved}.")
                : T($"Logotipos guardados: {saved}. Sin conexión o no disponibles: {failed}.", $"Logos saved: {saved}. Offline or unavailable: {failed}.");
            download.Disabled = false;
        };
        apply.Pressed += () =>
        {
            try
            {
                if (clear.ButtonPressed)
                    _database.Shelves.SetLogo(selected.Key, null);
                else if (path.Text.Trim().Length > 0)
                    _database.Shelves.SetLogo(selected.Key, path.Text.Trim());
                _xmbLogos.Clear();
                dialog.Hide();
                reload();
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                GD.Print($"XMB logo rejected: {error.GetType().Name}");
                status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                    : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
            }
        };
        _ = profileId;
        SetPreferencesFocus(apply, cancel, download, replace, browse, clear);
        OpenPreferencesDialog(dialog, new Vector2I(620, 520), download.Disabled ? browse : download);
    }

    private void ShowXmbPresentation(long profileId, XmbPreferences preferences, Control opener, Action reload)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbPresentationSettings", T("Presentación de los juegos", "Game presentation"), opener);
        var representation = ShelfChoice(body, "XmbRepresentation", T("Tras tres segundos", "After three seconds"), (int)preferences.Representation,
            XmbRepresentationNames());
        var withMusic = new CheckBox { Name = "XmbMusicEnabled", Text = T("Reproducir la música del juego", "Play the game's music"), ButtonPressed = preferences.Music };
        body.AddChild(withMusic);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Cada juego puede tener su propia excepción desde «Presentación de este juego». Los juegos sin música quedan en silencio. La música de la biblioteca tiene prioridad.",
                "Each game can have its own exception from \"This game's presentation\". Games without music stay silent. The music library takes priority.")
        });
        apply.Pressed += () =>
        {
            _database.Xmb.SavePreferences(profileId, preferences with { Representation = (XmbRepresentation)representation.Selected, Music = withMusic.ButtonPressed });
            dialog.Hide();
            reload();
        };
        LivePreview(dialog, body, apply, () =>
        {
            _database.Xmb.SavePreferences(profileId, preferences with { Representation = (XmbRepresentation)representation.Selected, Music = withMusic.ButtonPressed });
            reload();
        }, () =>
        {
            _database.Xmb.SavePreferences(profileId, preferences);
            reload();
        });
        SetPreferencesFocus(apply, cancel, representation, withMusic);
        OpenPreferencesDialog(dialog, new Vector2I(560, 360), representation);
    }

    private void ShowXmbGamePresentation(long profileId, XmbPreferences preferences, Control opener, GameEntry game, Action reload)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbGamePresentation", T("Presentación de este juego", "This game's presentation"), opener);
        body.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var exception = _database.Xmb.GetException(profileId, game.Id);
        string global = XmbRepresentationNames()[(int)preferences.Representation];
        var choice = ShelfChoice(body, "XmbGameRepresentation", T("Mostrar", "Show"), exception is { } value ? (int)value + 1 : 0,
            [T($"Como la opción global ({global})", $"As the global choice ({global})"), .. XmbRepresentationNames()]);
        apply.Pressed += () =>
        {
            _database.Xmb.SetException(profileId, game.Id, choice.Selected == 0 ? null : (XmbRepresentation)(choice.Selected - 1));
            dialog.Hide();
            reload();
        };
        SetPreferencesFocus(apply, cancel, choice);
        OpenPreferencesDialog(dialog, new Vector2I(560, 300), choice);
    }

    private string[] XmbRepresentationNames() =>
    [
        T("Caja o formato físico", "Case or physical format"), T("Folleto digital", "Digital booklet"), T("Solo fondo y música", "Background and music only")
    ];
}
