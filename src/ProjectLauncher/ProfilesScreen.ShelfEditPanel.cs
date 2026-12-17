using Godot;
using ProjectLauncher.Core;

/// <summary>
/// «Editar interfaz» of the Shelf (instrucción del usuario, 2026-12-16): the Grid's panel by categories in the Shelf's
/// own look, at the left so the room stays in view. Each category aims the camera at what it edits: the bookcase, the
/// whole room, the record cabinet or the television. The order, the room, the light, the cabinet and the television
/// change at once and are kept with Guardar; moving shelves, decorations and collections leave the panel for their own
/// mode or window.
/// </summary>
public partial class ProfilesScreen
{
    private enum ShelfEditCategory { Shelves, Room, Light, Records, Television, Decoration }

    /// <summary>What the panel can ask of the Shelf underneath.</summary>
    private sealed record ShelfEditHooks(
        Action<ShelfPreferences> Apply,
        Action Refresh,
        Action<ShelfEditView, bool> Aim,
        Action EndAim,
        Action? MoveShelf,
        Action Decorate,
        Action AddDecoration,
        Action? RemoveDecoration,
        Action NewCollection,
        Action? EditCollection,
        Action? DeleteCollection,
        string? ShelfName);

    /// <summary>What the camera shows while the panel is open (2026-12-17: the floor and the turntable on their own).</summary>
    private enum ShelfEditView { Shelves, Room, Floor, Records, Turntable, Television, Decoration }

    private static ShelfEditView View(ShelfEditCategory category) => category switch
    {
        ShelfEditCategory.Room or ShelfEditCategory.Light => ShelfEditView.Room,
        ShelfEditCategory.Records => ShelfEditView.Records,
        ShelfEditCategory.Television => ShelfEditView.Television,
        ShelfEditCategory.Decoration => ShelfEditView.Decoration,
        _ => ShelfEditView.Shelves
    };

    private void ShowShelfEditPanel(LauncherProfile profile, Control? opener, ShelfEditHooks hooks, ShelfEditCategory start = ShelfEditCategory.Shelves)
    {
        long id = profile.Id;
        var originalShelf = _database.Shelves.GetPreferences(id);
        var originalMusic = _database.Music.GetPreferences(id);
        var originalVideo = _database.GetVideoPreferences(id);
        var categories = new EditCategory[]
        {
            new(nameof(ShelfEditCategory.Shelves), T("Estantes y orden", "Shelves and order"), T("Estantes", "Shelves")),
            new(nameof(ShelfEditCategory.Room), T("Habitación", "Room"), T("Sala", "Room")),
            new(nameof(ShelfEditCategory.Light), T("Iluminación", "Lighting"), T("Luz", "Light")),
            new(nameof(ShelfEditCategory.Records), T("Mueble de vinilos", "Record cabinet"), T("Vinilos", "Records")),
            new(nameof(ShelfEditCategory.Television), T("Televisor", "Television"), T("Televisor", "Television")),
            new(nameof(ShelfEditCategory.Decoration), T("Decoración", "Decoration"), T("Decorar", "Decor"))
        };

        ShelfPreferences Shelf() => _database.Shelves.GetPreferences(id);
        MusicPreferences Music() => _database.Music.GetPreferences(id);
        VideoPreferences Video() => _database.GetVideoPreferences(id);
        static VideoPreferences Television(VideoPreferences target, VideoPreferences look) => target with
        {
            Television = look.Television, Stand = look.Stand, Aspect = look.Aspect, Curvature = look.Curvature, Scanlines = look.Scanlines,
            Phosphor = look.Phosphor, Vignette = look.Vignette, Sharpness = look.Sharpness, Reflection = look.Reflection, PowerAnimation = look.PowerAnimation
        };
        // Only what the panel changes counts: the volume and the music go on changing by themselves meanwhile.
        bool Dirty() => Shelf() != originalShelf || Music().Cabinet != originalMusic.Cabinet || Music().Turntable != originalMusic.Turntable
            || Television(Video(), originalVideo) != Video();

        EditPanel panel = null!;
        panel = ShowEditPanel(new EditPanelSpec("ShelfEditInterface", EditSkin.Shelf, categories, Build, Dirty, () =>
        {
            _database.Music.SavePreferences(id, Music() with { Cabinet = originalMusic.Cabinet, Turntable = originalMusic.Turntable });
            _database.SaveVideoPreferences(id, Television(Video(), originalVideo));
            hooks.Apply(originalShelf);
            hooks.Refresh();
        })
        {
            Entered = key => hooks.Aim(View(Enum.Parse<ShelfEditCategory>(key)), false),
            // The television stays in view at the left while its options are changed (2026-12-17).
            OnRight = key => key == nameof(ShelfEditCategory.Television),
            Closed = hooks.EndAim,
            SavedText = T("Conserva el nuevo aspecto del librero y de la habitación.", "Keeps the new look of the shelf and the room."),
            DiscardedText = T("Deja el librero como estaba al abrir el panel.", "Leaves the shelf as it was when the panel opened.")
        }, opener, start.ToString());

        void Change(ShelfPreferences changed, string? focusName = null, bool rebuild = false) =>
            panel.Live(() => hooks.Apply(changed.Validated()), focusName, rebuild);

        void ChangeMusic(MusicPreferences changed, string? focusName = null, bool rebuild = false) => panel.Live(() =>
        {
            _database.Music.SavePreferences(id, changed);
            hooks.Refresh();
        }, focusName, rebuild);

        void ChangeVideo(Func<VideoPreferences, VideoPreferences> change, string? focusName = null, bool rebuild = false) => panel.Live(() =>
        {
            _database.SaveVideoPreferences(id, change(Video()));
            hooks.Refresh();
        }, focusName, rebuild);

        void Build(EditPanel page)
        {
            var p = Shelf();
            switch (Enum.Parse<ShelfEditCategory>(page.Category))
            {
                case ShelfEditCategory.Shelves:
                {
                    var order = page.Card("ShelfEditOrderCard");
                    page.Stepper(order, "ShelfEditGameOrder", T("Orden de los juegos", "Game order"), null,
                        [T("Título", "Title"), T("Año de lanzamiento", "Release year"), T("Jugado recientemente", "Recently played"), T("Manual", "Manual")],
                        (int)p.Order, index => Change(Shelf() with { Order = (ShelfGameOrder)index }));
                    page.Stepper(order, "ShelfEditRowOrder", T("Orden de los estantes", "Shelf order"), null,
                        [T("Automático", "Automatic"), T("Manual", "Manual")], (int)p.RowOrder, index => Change(Shelf() with { RowOrder = (ShelfRowOrder)index }));
                    page.Note(order, "ShelfEditOrderNote", T("Automático: plataformas y después colecciones. Mover un juego o un estante cambia ese orden a manual.",
                        "Automatic: platforms, then collections. Moving a game or a shelf switches that order to manual."));
                    page.Stepper("ShelfEditZoom", T("Zoom", "Zoom"), T("La distancia de la cámara al librero.", "How far the camera stands from the bookcase."),
                        [T("Cercano", "Near"), T("Normal", "Normal"), T("Lejano", "Far")], (int)p.Zoom, index =>
                        {
                            Change(Shelf() with { Zoom = (ShelfZoom)index });
                            // The new zoom is seen at once on the bookcase.
                            hooks.Aim(ShelfEditView.Shelves, true);
                        });
                    if (hooks.MoveShelf is { } move)
                        page.Action(page.Card("ShelfEditMoveShelfCard"), "ShelfEditMoveShelf", T("Mover estante", "Move shelf"),
                            T("Sube o baja el estante seleccionado con la cruceta.", "Move the selected shelf up or down with the d-pad."), _ => page.Away(move));
                    var collections = page.Card("ShelfEditCollectionsCard");
                    page.Heading(collections, T("Colecciones", "Collections"),
                        T("Cada colección es un estante propio, con los juegos que elijas.", "Each collection is a shelf of its own, with the games you choose."));
                    page.Action(collections, "ShelfEditNewCollection", T("Nueva colección", "New collection"), null, _ => page.Away(hooks.NewCollection));
                    if (hooks.EditCollection is { } edit)
                        page.Action(collections, "ShelfEditEditCollection", T("Editar colección", "Edit collection"),
                            T($"«{hooks.ShelfName}»", $"\"{hooks.ShelfName}\""), _ => page.Away(edit));
                    if (hooks.DeleteCollection is { } delete)
                        page.Action(collections, "ShelfEditDeleteCollection", T("Eliminar colección", "Delete collection"),
                            T("Pregunta antes de quitar el estante.", "Asks before removing the shelf."), _ => page.Away(delete));
                    break;
                }
                case ShelfEditCategory.Room:
                {
                    var presets = ShelfRoomPresets.All;
                    int at = Math.Max(0, presets.ToList().FindIndex(item => item.Key == p.Preset));
                    page.Stepper("ShelfEditPreset", T("Habitación prediseñada", "Ready-made room"),
                        T("Sus superficies y su luz se aplican al momento.", "Its surfaces and light apply at once."),
                        [.. presets.Select(item => item.Name(_language))], at,
                        index => Change(Shelf().WithPreset(presets[index]), "ShelfEditPreset", rebuild: true));
                    foreach (var (key, caption) in new[]
                    {
                        ("Furniture", T("Librero", "Bookcase")), ("Walls", T("Paredes", "Walls")), ("Floor", T("Suelo", "Floor")),
                        ("Rug", T("Alfombra", "Rug")), ("Trim", T("Zócalo, friso y moldura", "Skirting, wainscot and cornice"))
                    })
                    {
                        string part = key;
                        SurfaceCard(page, part, caption, Surface(p, part), surface => Change(With(Shelf(), part, surface)),
                            surface => Change(With(Shelf(), part, surface), $"ShelfEdit{part}Texture", rebuild: true));
                    }
                    page.Action(page.Card("ShelfEditRoomDefaultsCard"), "ShelfEditRoomDefaults", T("Restablecer la habitación", "Restore the room"),
                        T("Vuelve a las superficies de la habitación prediseñada elegida.", "Returns to the surfaces of the chosen ready-made room."), _ =>
                        {
                            var chosen = ShelfRoomPresets.Find(Shelf().Preset) ?? ShelfRoomPresets.Default;
                            Change(Shelf() with { Furniture = chosen.Furniture, Walls = chosen.Walls, Floor = chosen.Floor, Rug = chosen.Rug, Trim = chosen.Trim },
                                "ShelfEditRoomDefaults", rebuild: true);
                        }, T("Restablecer", "Restore"));
                    // The floor and the rug are seen from a lower camera; the rest of the room from the usual one.
                    Watch(page, control => InCard(control, "ShelfEditFloorCard") || InCard(control, "ShelfEditRugCard")
                        ? ShelfEditView.Floor : ShelfEditView.Room);
                    break;
                }
                case ShelfEditCategory.Light:
                {
                    var light = page.Card("ShelfEditLightCard");
                    page.Stepper(light, "ShelfEditIntensity", T("Intensidad", "Intensity"), null,
                        [.. ShelfIntensities.Select(value => $"{value * 100:0} %")],
                        Array.IndexOf(ShelfIntensities, ShelfIntensities.MinBy(value => Math.Abs(value - p.LightIntensity))),
                        index => Change(Shelf() with { LightIntensity = ShelfIntensities[index] }));
                    page.Stepper(light, "ShelfEditTemperature", T("Temperatura de color", "Colour temperature"), null,
                        [.. ShelfTemperatures.Select(value => value switch
                        {
                            <= 3000 => T($"{value} K · cálida", $"{value} K · warm"),
                            >= 5500 => T($"{value} K · fría", $"{value} K · cool"),
                            _ => T($"{value} K · neutra", $"{value} K · neutral")
                        })],
                        Array.IndexOf(ShelfTemperatures, ShelfTemperatures.MinBy(value => Math.Abs(value - p.LightTemperature))),
                        index => Change(Shelf() with { LightTemperature = ShelfTemperatures[index] }));
                    // R5: natural light without an automatic cycle: afternoon, bright day or night with the lamps lit.
                    ShelfDayCycle[] moments = [ShelfDayCycle.Off, ShelfDayCycle.Day, ShelfDayCycle.Night];
                    page.Stepper(page.Card("ShelfEditDayCycleCard"), "ShelfEditDayCycle", T("Luz natural", "Natural light"),
                        T("La luz que entra en la habitación.", "The light that comes into the room."),
                        [T("Tarde cálida", "Warm afternoon"), T("Día luminoso", "Bright day"), T("Noche con lámparas", "Night with lamps")],
                        Math.Max(0, Array.IndexOf(moments, p.DayCycle)), index => Change(Shelf() with { DayCycle = moments[index] }));
                    page.Toggle(page.Card("ShelfEditShadowsCard"), "ShelfEditShadows", T("Sombras", "Shadows"),
                        T("Las cajas y los muebles proyectan sombras.", "Boxes and furniture cast shadows."), p.Shadows, on => Change(Shelf() with { Shadows = on }));
                    break;
                }
                case ShelfEditCategory.Records:
                {
                    var music = Music();
                    SurfaceCard(page, "Cabinet", T("Mueble de vinilos", "Record cabinet"), music.Cabinet,
                        surface => ChangeMusic(Music() with { Cabinet = surface }),
                        surface => ChangeMusic(Music() with { Cabinet = surface }, "ShelfEditCabinetTexture", rebuild: true));
                    // R9: three turntable models.
                    page.Stepper("ShelfEditTurntable", T("Tornamesa", "Turntable"), T("El modelo sobre el mueble.", "The model on the cabinet."),
                        [.. Enum.GetValues<TurntableStyle>().Select(style => TurntableName(style, T))], (int)music.Turntable,
                        index => ChangeMusic(Music() with { Turntable = (TurntableStyle)index }));
                    // The turntable's model is chosen with the camera over the turntable.
                    Watch(page, control => control.Name == "ShelfEditTurntable" ? ShelfEditView.Turntable : ShelfEditView.Records);
                    break;
                }
                case ShelfEditCategory.Television:
                {
                    var video = Video();
                    var styles = TelevisionStyles.Ordered;
                    var model = page.Card("ShelfEditTelevisionCard");
                    page.Stepper(model, "ShelfEditTelevisionStyle", T("Modelo", "Model"), null, [.. styles.Select(item => TelevisionName(item, T))],
                        Math.Max(0, styles.ToList().IndexOf(video.Television)), index => ChangeVideo(look => look with { Television = styles[index] }));
                    page.Stepper(model, "ShelfEditTelevisionAspect", T("Relación de aspecto", "Aspect ratio"), null,
                        [T("Automática", "Automatic"), "16:9", "4:3"], (int)video.Aspect, index => ChangeVideo(look => look with { Aspect = (TelevisionAspect)index }));
                    SurfaceCard(page, "TelevisionStand", T("Mueble del televisor", "Television unit"), video.Stand,
                        surface => ChangeVideo(look => look with { Stand = surface }),
                        surface => ChangeVideo(look => look with { Stand = surface }, "ShelfEditTelevisionStandTexture", rebuild: true));
                    var tube = page.Card("ShelfEditTubeCard");
                    page.Heading(tube, T("Efectos de los televisores de tubo", "Tube television effects"));
                    page.Toggle(tube, "ShelfEditCurvature", T("Pantalla curvada", "Curved screen"), null, video.Curvature, on => ChangeVideo(look => look with { Curvature = on }));
                    page.Toggle(tube, "ShelfEditScanlines", T("Líneas de barrido", "Scanlines"), null, video.Scanlines, on => ChangeVideo(look => look with { Scanlines = on }));
                    page.Toggle(tube, "ShelfEditPhosphor", T("Máscara de fósforo", "Phosphor mask"), null, video.Phosphor, on => ChangeVideo(look => look with { Phosphor = on }));
                    page.Toggle(tube, "ShelfEditVignette", T("Esquinas más oscuras", "Darker corners"), null, video.Vignette, on => ChangeVideo(look => look with { Vignette = on }));
                    var modern = page.Card("ShelfEditModernCard");
                    page.Heading(modern, T("Efectos de los televisores modernos", "Modern television effects"));
                    page.Toggle(modern, "ShelfEditSharpness", T("Nitidez", "Sharpness"), null, video.Sharpness, on => ChangeVideo(look => look with { Sharpness = on }));
                    page.Toggle(modern, "ShelfEditReflection", T("Reflejo en el cristal", "Reflection on the glass"), null, video.Reflection,
                        on => ChangeVideo(look => look with { Reflection = on }));
                    page.Toggle(modern, "ShelfEditPower", T("Animación de encendido y apagado", "Power on and off animation"), null, video.PowerAnimation,
                        on => ChangeVideo(look => look with { PowerAnimation = on }));
                    break;
                }
                default:
                {
                    var card = page.Card("ShelfEditDecorationCard");
                    page.Action(card, "ShelfEditDecorate", T("Decorar la base", "Decorate the base"),
                        T("Mueve, gira y escala las decoraciones de la base y la pared; Opciones cambia su imagen, lugar, acabado y tamaño.", "Move, rotate and scale the decorations on the base and the wall; Options changes their image, place, finish and size."),
                        _ => page.Away(hooks.Decorate));
                    page.Action(card, "ShelfEditAddDecoration", T("Añadir decoración", "Add decoration"),
                        T("En la base o la pared: imagen o GIF como sticker o lámina enmarcada, reloj, último juego y tiempo jugado.", "On the base or the wall: image or GIF as a sticker or framed print, clock, last game and time played."),
                        _ => page.Away(hooks.AddDecoration));
                    if (hooks.RemoveDecoration is { } remove)
                        page.Action(card, "ShelfEditRemoveDecoration", T("Quitar decoración", "Remove decoration"),
                            T("Elige cuál quitar de la lista.", "Choose which one to remove from the list."), _ => page.Away(remove));
                    break;
                }
            }
        }

        // Each control of the category aims the camera at what it edits as it takes the focus.
        void Watch(EditPanel page, Func<Control, ShelfEditView> view)
        {
            foreach (var control in FindChildrenIn<Control>(page.Body).Where(item => item.FocusMode != Control.FocusModeEnum.None))
            {
                var target = view(control);
                control.FocusEntered += () => hooks.Aim(target, false);
            }
        }

        static bool InCard(Control control, string card)
        {
            for (Node? node = control; node is not null; node = node.GetParent())
                if (node.Name == card)
                    return true;
            return false;
        }

        // A surface of the room: its colour, its material and the user's own texture, each shown at once.
        void SurfaceCard(EditPanel page, string key, string caption, ShelfSurface value, Action<ShelfSurface> changed, Action<ShelfSurface> textured)
        {
            var card = page.Card($"ShelfEdit{key}Card");
            page.Heading(card, caption);
            // The material first, then the colour beside the texture buttons (2026-12-17): up and down follow what is
            // seen, and the stepper, which takes left and right for its values, has a row of its own.
            ShelfMaterial[] materials = Enum.GetValues<ShelfMaterial>();
            var material = new GridStepper($"ShelfEdit{key}Material",
                [T("Madera", "Wood"), T("Pintado", "Painted"), T("Lacado", "Lacquer"), T("Metal", "Metal"), T("Piedra", "Stone"), T("Tela", "Fabric")],
                Array.IndexOf(materials, value.Material))
            {
                AccessibilityName = caption + " · " + T("material", "material"), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ArrowColor = EditKit.Arrow(EditSkin.Shelf), CustomMinimumSize = new Vector2(200, 0)
            };
            material.Changed += index => changed(Current() with { Material = materials[index] });
            card.AddChild(material);
            var line = page.Line(card, $"ShelfEdit{key}Line");
            var colour = page.Colour(line, $"ShelfEdit{key}Color", T("Color", "Colour"), value.Color,
                hex => changed(Current() with { Color = hex }));
            var buttons = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkBegin };
            buttons.AddThemeConstantOverride("separation", 8);
            line.AddChild(buttons);
            var texture = page.Small(buttons, $"ShelfEdit{key}Texture", value.Texture is null ? T("Textura propia…", "Own texture…") : T("Cambiar textura…", "Change texture…"),
                _ => page.BrowseImage($"ShelfEdit{key}TextureBrowser", T("Elegir una textura", "Choose a texture"), gif: true,
                    path => textured(Current() with { Texture = _database.GridMedia.Import(path) })));
            Control? clear = value.Texture is null ? null
                : page.Small(buttons, $"ShelfEdit{key}NoTexture", T("Quitar textura", "Remove texture"), _ => textured(Current() with { Texture = null }));
            page.Row(material);
            page.Row(colour, texture, clear);
            // The surface as it is now, so a colour and then a material keep each other.
            ShelfSurface Current() => key switch
            {
                "Cabinet" => Music().Cabinet,
                "TelevisionStand" => Video().Stand,
                _ => Surface(Shelf(), key)
            };
        }

        static ShelfSurface Surface(ShelfPreferences p, string key) => key switch
        {
            "Furniture" => p.Furniture,
            "Walls" => p.Walls,
            "Floor" => p.Floor,
            "Rug" => p.Rug,
            _ => p.Trim
        };

        static ShelfPreferences With(ShelfPreferences p, string key, ShelfSurface surface) => key switch
        {
            "Furniture" => p with { Furniture = surface },
            "Walls" => p with { Walls = surface },
            "Floor" => p with { Floor = surface },
            "Rug" => p with { Rug = surface },
            _ => p with { Trim = surface }
        };
    }
}
