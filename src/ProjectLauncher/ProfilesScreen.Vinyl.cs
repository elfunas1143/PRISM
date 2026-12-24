using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The 12-inch record of an album: a 314 mm sleeve with its cover and back, and its 300 mm record. With the album's
/// record art the record shows it over its whole face, in its original colours; without it (R9) the record is pressed
/// in a dark tone of the cover's colours, with grooves and a label designed from the same palette. The CD's disc art is
/// never used for the sleeve or the record, and the record is never replaced by a CD. Shared by the music section, the Shelf and the
/// XMB; 1 unit = 100 mm.
/// </summary>
public partial class ProfilesScreen
{
    public const float SleeveSize = 3.14f, SleeveDepth = 0.04f, RecordRadius = 1.5f, LabelRadius = 0.5f;

    private sealed record VinylModel(Node3D Root, Node3D Sleeve, Node3D Record, Vector3 RecordOut);

    private VinylModel BuildVinyl(Node3D parent, MusicAlbum album, bool contrast, string name = "VinylModel")
    {
        var root = new Node3D { Name = name };
        parent.AddChild(root);
        var sleeve = new Node3D { Name = "VinylSleeve" };
        root.AddChild(sleeve);
        // The sleeve wears the album's front and back (of a vinyl, CD or digital edition). The CD's disc art is a picture
        // of the CD itself: it never dresses the sleeve or the record, which keep their default look without art.
        var coverTexture = LoadAlbumArt(album.Cover);
        var backTexture = LoadAlbumArt(album.Back);
        var palette = coverTexture is null ? CoverPalette.Neutral : PaletteOf(coverTexture);
        var card = PhysicalMaterial(contrast ? Colors.White : ToColor(palette.Background, 1).Lightened(0.12f), contrast, 0.85f);
        Box(sleeve, "SleeveBody", new Vector3(SleeveSize, SleeveSize, SleeveDepth), Vector3.Zero, card);
        // Surfaces without artwork stay plain, as a sleeve without its print would.
        if (coverTexture is not null)
            Quad(sleeve, "SleeveFront", coverTexture, new Vector2(SleeveSize, SleeveSize), new Vector3(0, 0, SleeveDepth / 2 + 0.002f), Vector3.Zero, false);
        if (backTexture is not null)
            Quad(sleeve, "SleeveBack", backTexture, new Vector2(SleeveSize, SleeveSize), new Vector3(0, 0, -SleeveDepth / 2 - 0.002f), new Vector3(0, 180, 0), false);
        else
            sleeve.AddChild(new Label3D
            {
                Name = "SleeveBackText", Text = string.Join("\n", new[] { album.Title, album.Artist, album.Year }.Where(value => value.Length > 0)),
                PixelSize = 0.004f, FontSize = 48, Modulate = contrast ? Colors.Black : Colors.White, OutlineSize = 0, DoubleSided = false,
                Position = new Vector3(0, 0, -SleeveDepth / 2 - 0.004f), RotationDegrees = new Vector3(0, 180, 0), Shaded = false,
                AutowrapMode = TextServer.AutowrapMode.WordSmart, Width = SleeveSize * 0.8f / 0.004f
            });
        sleeve.AddChild(new Label3D
        {
            Name = "SleeveSpine", Text = album.Title, PixelSize = 0.0016f, FontSize = 24, OutlineSize = 0, Modulate = contrast ? Colors.Black : Colors.White,
            Position = new Vector3(SleeveSize / 2 + 0.002f, 0, 0), RotationDegrees = new Vector3(0, 90, 90), Shaded = false
        });

        var record = new Node3D { Name = "VinylRecord" };
        root.AddChild(record);
        var recordArt = LoadAlbumArt(album.Vinyl);
        // Without record art, the vinyl takes a deep tone of the cover; black in high contrast.
        var pressing = contrast ? Colors.Black : recordArt is not null ? new Color("0d0d0f") : ToColor(palette.Deep, 1).Lerp(ToColor(palette.Accent, 1), 0.18f).Darkened(0.35f);
        record.SetMeta("pressing", pressing);
        record.SetMeta("album", album.Id);
        using (var disc = new CylinderMesh { TopRadius = RecordRadius, BottomRadius = RecordRadius, Height = 0.02f, RadialSegments = 96 })
            record.AddChild(new MeshInstance3D { Name = "RecordDisc", Mesh = disc, MaterialOverride = new StandardMaterial3D { AlbedoColor = pressing, Roughness = 0.28f, Metallic = 0.2f },
                RotationDegrees = new Vector3(90, 0, 0) });
        var front = recordArt is null ? null : CircularLabel(recordArt);
        bool art = front is not null;
        if (front is not null)
        {
            // The record art shows the whole record, label included, in its original colours.
            Quad(record, "RecordArtFront", front, new Vector2(RecordRadius * 2, RecordRadius * 2), new Vector3(0, 0, 0.011f), Vector3.Zero, true);
            Quad(record, "RecordArtBack", front, new Vector2(RecordRadius * 2, RecordRadius * 2), new Vector3(0, 0, -0.011f), new Vector3(0, 180, 0), true);
        }
        // The grooves and the designed label are always built: a record with its art wears them only with a colour
        // chosen by the user, which replaces the art (instrucción del usuario, 2026-12-14).
        if (!contrast)
        {
            Quad(record, "RecordGrooves", Grooves, new Vector2(RecordRadius * 2, RecordRadius * 2), new Vector3(0, 0, 0.0105f), Vector3.Zero, true);
            Quad(record, "RecordGroovesBack", Grooves, new Vector2(RecordRadius * 2, RecordRadius * 2), new Vector3(0, 0, -0.0105f), new Vector3(0, 180, 0), true);
        }
        var label = GeneratedLabel(contrast ? Colors.White : ToColor(palette.Accent, 1), contrast ? Colors.Black : ToColor(palette.Background, 1));
        Quad(record, "RecordLabelFront", label, new Vector2(LabelRadius * 2, LabelRadius * 2), new Vector3(0, 0, 0.011f), Vector3.Zero, true);
        Quad(record, "RecordLabelBack", label, new Vector2(LabelRadius * 2, LabelRadius * 2), new Vector3(0, 0, -0.011f), new Vector3(0, 180, 0), true);
        record.AddChild(new Label3D
        {
            Name = "RecordLabelTitle", Text = album.Title, PixelSize = 0.0012f, FontSize = 32, OutlineSize = 4, Modulate = Colors.White,
            OutlineModulate = new Color(0, 0, 0, 0.6f), Position = new Vector3(0, -LabelRadius * 0.55f, 0.013f), Shaded = false, DoubleSided = false,
            Width = LabelRadius * 1.4f / 0.0012f, AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        record.SetMeta("art", art);
        PaintRecord(record, VinylColorOf(album.Id));
        // The record waits inside the sleeve and slides out of its open side.
        return new VinylModel(root, sleeve, record, new Vector3(SleeveSize * 0.78f, 0, 0));
    }

    /// <summary>The colour the active profile chose for an album's record, or null for its own colour.</summary>
    private Color? VinylColorOf(long albumId) =>
        _store.GetActiveProfile() is { } profile && _database.Music.GetPreferences(profile.Id).VinylColors.TryGetValue(albumId, out var hex)
            ? new Color("#" + hex) : null;

    /// <summary>
    /// Paints a record in place, even while it turns on the platter: a chosen colour presses it in that colour with its
    /// grooves and label (over any record art); null gives it back its own look.
    /// </summary>
    private static void PaintRecord(Node3D record, Color? color)
    {
        if (!GodotObject.IsInstanceValid(record))
            return;
        bool art = record.HasMeta("art") && record.GetMeta("art").AsBool() && color is null;
        if (record.GetNodeOrNull<MeshInstance3D>("RecordDisc")?.MaterialOverride is StandardMaterial3D vinyl)
            vinyl.AlbedoColor = color ?? record.GetMeta("pressing", new Color("0d0d0f")).AsColor();
        foreach (string name in new[] { "RecordArtFront", "RecordArtBack" })
            if (record.GetNodeOrNull<Node3D>(name) is { } node)
                node.Visible = art;
        foreach (string name in new[] { "RecordGrooves", "RecordGroovesBack", "RecordLabelFront", "RecordLabelBack", "RecordLabelTitle" })
            if (record.GetNodeOrNull<Node3D>(name) is { } node)
                node.Visible = !art;
    }

    private static ImageTexture? _grooves;

    /// <summary>
    /// Fine concentric grooves with a soft sheen, drawn over the record's colour (shared by every record): a run-out
    /// area near the label and a smooth lead-in at the edge, as on a pressed record.
    /// </summary>
    private static ImageTexture Grooves
    {
        get
        {
            if (_grooves is not null)
                return _grooves;
            const int size = 512;
            using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            float radius = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var offset = new Vector2(x + 0.5f - radius, y + 0.5f - radius);
                    float ring = offset.Length() / radius;
                    if (ring > 1 || ring < LabelRadius / RecordRadius)
                        continue;
                    bool lead = ring > 0.975f, runout = ring < 0.39f;
                    // Alternating fine rings, and a band of light across the record like a lamp's reflection.
                    float groove = lead || runout ? 0.04f : 0.10f + 0.08f * MathF.Sin(ring * 900);
                    float sheen = MathF.Pow(MathF.Abs(MathF.Cos(MathF.Atan2(offset.Y, offset.X) * 2 + 0.6f)), 18) * 0.22f;
                    image.SetPixel(x, y, new Color(1, 1, 1, Math.Clamp(groove * 0.5f + sheen, 0, 0.4f)));
                }
            }
            return _grooves = ImageTexture.CreateFromImage(image);
        }
    }

    /// <summary>A label designed from two colours: rings around a centre hole, for albums without record art.</summary>
    private static ImageTexture GeneratedLabel(Color main, Color accent)
    {
        const int size = 256;
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float radius = size / 2f, hole = radius * 0.07f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - radius, y + 0.5f - radius).Length();
                if (distance > radius || distance < hole)
                    continue;
                float ring = distance / radius;
                var color = ring > 0.86f ? accent : ring is > 0.18f and < 0.24f ? accent : main;
                if (y > size * 0.6f && ring < 0.86f)
                    color = color.Darkened(0.12f);
                image.SetPixel(x, y, color);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>
    /// Inspects an album's sleeve and record in the shared inspection, exactly as a game's case (instrucción del usuario,
    /// 2026-12-18): Confirm slides the record out of its sleeve and brings it to the centre while the sleeve leaves; Back
    /// puts it away, then closes.
    /// </summary>
    /// <param name="siblings">The albums around this one where the inspection was opened, to go to the previous or next without closing.</param>
    /// <param name="turntable">Opened from the Shelf's cabinet: Play puts the record on the turntable, which plays it.</param>
    private void ShowVinylInspection(LauncherProfile profile, MusicAlbum album, Control? opener, IReadOnlyList<MusicAlbum>? siblings = null,
        bool turntable = false) =>
        ShowInspection(profile, VinylInspection(profile, album, siblings, turntable), opener);

    private InspectionSubject VinylInspection(LauncherProfile profile, MusicAlbum album, IReadOnlyList<MusicAlbum>? siblings, bool onTurntable)
    {
        return new InspectionSubject("VinylInspection", album.Title, T($"Vinilo de {album.Title}", $"Record of {album.Title}"),
            turntable =>
            {
                var vinyl = BuildVinyl(turntable, album, profile.Settings.Display.HighContrast);
                return new PhysicalModel(vinyl.Root, new Vector3(SleeveSize, SleeveSize, SleeveDepth), null, 0, Vector3.Up,
                    [(vinyl.Record, Vector3.Zero)], Vector3.Zero, null, null, new Dictionary<Node3D, AnimationPlayer>(),
                    Exits: new Dictionary<Node3D, Vector3> { [vinyl.Record] = vinyl.RecordOut });
            },
            _ => string.Join(" · ", new[] { album.Artist, MusicKindName(album.Kind) }.Where(value => value.Length > 0)),
            _ => Groups(),
            () => T("Sacar vinilo", "Take record out"), () => T("Guardar vinilo", "Put the record back"),
            onTurntable ? T("Poner en la tornamesa", "Put on the turntable") : T("Reproducir álbum", "Play album"), (_, _, _) =>
            {
                // On the Shelf the inspection closes and the turntable takes the record and plays it (instrucción del
                // usuario, 2026-12-18); the album already on it keeps playing where it was.
                if (onTurntable && _music.Album?.Id == album.Id)
                {
                    if (!_music.Playing)
                        _music.Toggle();
                    return true;
                }
                var tracks = _database.Music.Tracks(album.Id).Select(track => track.Id).ToArray();
                if (tracks.Length > 0)
                    _music.Play(tracks);
                return onTurntable && tracks.Length > 0;
            }, PlayNeedsMedium: false,
            "VinylColorButton", T("Color del vinilo", "Record colour"), "palette", (button, _) => ShowVinylColor(album, button),
            Open: true, SpineYaw: -90, InsideTakesOut: true,
            Neighbour: InspectionNeighbours(siblings, siblings?.ToList().FindIndex(item => item.Id == album.Id) ?? -1,
                item => VinylInspection(profile, item, siblings, onTurntable)));

        IReadOnlyList<InspectionGroup> Groups()
        {
            static IReadOnlyList<(string, string)> Filled(params (string Label, string Value)[] rows) => [.. rows.Where(row => row.Value.Length > 0)];
            return
            [
                new("InspectionInfo", T("Álbum", "Album"), Filled((T("Artista", "Artist"), album.Artist),
                    (T("Canciones", "Songs"), album.TrackCount > 0 ? album.TrackCount.ToString(System.Globalization.CultureInfo.CurrentCulture) : ""),
                    (T("Duración", "Length"), album.TrackCount > 0 ? MusicTime(album.DurationMs) : ""))),
                new("InspectionOrigin", T("Origen", "Origin"), Filled((T("Año", "Year"), album.Year), (T("Género", "Genre"), album.Genre),
                    (T("Tipo", "Type"), MusicKindName(album.Kind)), (T("Juego", "Game"), album.GameTitle ?? ""))),
                new("InspectionFormat", T("Objeto físico", "Physical object"),
                [
                    (T("Formato", "Format"), T("Vinilo de 12 pulgadas", "12-inch record")),
                    (T("Funda", "Sleeve"), $"{SleeveSize * 100:0} × {SleeveSize * 100:0} mm"),
                    (T("Disco", "Record"), $"{RecordRadius * 200:0} mm")
                ])
            ];
        }
    }
}
