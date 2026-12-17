using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The last game and the time played on the Shelf (instrucción del usuario, 2026-12-17), as pieces of the room instead of a
/// black plate with text: a brass plaque screwed on the base for either; the real case of the last game (or of the last
/// three) on an acrylic stand on top of the bookcase, each with a label of when it was played and for how long; and the
/// time played as a mechanical counter, an LED scoreboard or a screen with any face of the Grid on top of the bookcase,
/// or as a framed newspaper on the wall. The counters show the Grid's own face, and their digits turn when the time
/// grows, only while in view.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The room a case has on the stand: the larger formats are made smaller to fit, the smaller ones stay.</summary>
    private static readonly Vector2 ShelfCaseSlot = new(1.5f, 1.95f);
    private const float ShelfCaseGap = 0.25f;

    /// <summary>
    /// A decoration's size at scale 1, in Shelf units: front width, height and depth. A standing piece's origin is the
    /// middle of its foot; a wall or base piece's, its centre.
    /// </summary>
    private static Vector3 ShelfObjectSize(GridWidgetKind kind, ShelfClock? clock, ShelfWidgetLook? look)
    {
        if (kind == GridWidgetKind.Clock)
            return ShelfClockSize(clock?.Model ?? ShelfClockModel.Alarm);
        look ??= new ShelfWidgetLook();
        if (kind == GridWidgetKind.LastGame)
        {
            if (look.LastGame != ShelfLastGameModel.Stand)
                return new Vector3(2.8f, 1.1f, 0.06f);
            int count = look.Count;
            return new Vector3(count * ShelfCaseSlot.X + (count - 1) * ShelfCaseGap + 0.3f, ShelfCaseSlot.Y + 0.45f, 1.3f);
        }
        return look.PlayTime switch
        {
            ShelfPlayTimeModel.Counter => new Vector3(2.6f, 1.45f, 0.9f),
            ShelfPlayTimeModel.Scoreboard => new Vector3(2.8f, 1.65f, 0.4f),
            ShelfPlayTimeModel.Screen => new Vector3(2.2f, 1.6f, 0.8f),
            ShelfPlayTimeModel.Newspaper => new Vector3(1.2f, 1.2f, 0.1f),
            _ => new Vector3(2.8f, 1.1f, 0.06f)
        };
    }

    /// <summary>When a game was last played, as the stand's label says it: "hace 2 h", "ayer", "hace 3 días".</summary>
    private string TimeAgo(DateTimeOffset when)
    {
        var since = DateTimeOffset.Now - when;
        if (since < TimeSpan.FromMinutes(1))
            return T("Ahora mismo", "Just now");
        if (since < TimeSpan.FromHours(1))
            return T($"Hace {(int)since.TotalMinutes} min", $"{(int)since.TotalMinutes} min ago");
        if (since < TimeSpan.FromDays(1))
            return T($"Hace {(int)since.TotalHours} h", $"{(int)since.TotalHours} h ago");
        int days = (DateTime.Today - when.LocalDateTime.Date).Days;
        if (days <= 1)
            return T("Ayer", "Yesterday");
        if (days < 30)
            return T($"Hace {days} días", $"{days} days ago");
        return when.LocalDateTime.ToString("d", PlayCulture());
    }

    private static StandardMaterial3D ShelfBrass(bool highContrast) =>
        PlainMaterial(highContrast ? new Color("ffd75e") : new Color("d8b670"), 0.38f, 0.45f);

    /// <summary>A brass plaque screwed on the base, its heading and its text engraved.</summary>
    private static Vector2 AddShelfPlaque(Node3D holder, string heading, string text, bool highContrast)
    {
        var size = new Vector2(2.8f, 1.1f);
        ShelfBox(holder, "ShelfPlaqueEdge", new Vector3(size.X + 0.08f, size.Y + 0.08f, 0.03f), new Vector3(0, 0, 0.015f),
            PlainMaterial(highContrast ? Colors.Black : new Color("6d5330"), 0.4f, 0.8f));
        ShelfBox(holder, "ShelfPlaque", new Vector3(size.X, size.Y, 0.05f), new Vector3(0, 0, 0.03f), ShelfBrass(highContrast));
        var screw = PlainMaterial(new Color("8a7553"), 0.3f, 0.9f);
        foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            Disc(holder, "ShelfPlaqueScrew", 0.055f, 0.02f, new Vector3(corner.X * (size.X / 2 - 0.13f), corner.Y * (size.Y / 2 - 0.13f), 0.062f), screw);
        var ink = highContrast ? Colors.Black : new Color("140c04");
        holder.AddChild(new Label3D
        {
            Name = "ShelfDecorationHeading", Text = heading.ToUpperInvariant(), FontSize = 26, PixelSize = 0.005f, Modulate = ink,
            OutlineSize = 0, Position = new Vector3(0, 0.27f, 0.057f), Width = 2.3f / 0.005f, AutowrapMode = TextServer.AutowrapMode.Off
        });
        holder.AddChild(new Label3D
        {
            Name = "ShelfDecorationText", Text = text, FontSize = 44, PixelSize = 0.005f, Modulate = ink, OutlineSize = 0,
            Position = new Vector3(0, -0.1f, 0.057f), Width = 2.4f / 0.005f, AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        return size;
    }

    /// <summary>One case on the stand, with the label in front of it.</summary>
    private sealed record ShelfShowcaseGame(GameEntry Game, PhysicalAssignment Assignment, string Ago, string Played);

    /// <summary>
    /// The acrylic stand with the last games' real cases, the most recent at the left. <paramref name="part"/> is the case
    /// the selection is on (-1 for none).
    /// </summary>
    private Vector2 AddShelfShowcase(Node3D holder, LauncherProfile profile, IReadOnlyList<ShelfShowcaseGame> games, int count, int part,
        Color focus, bool highContrast)
    {
        var size = ShelfObjectSize(GridWidgetKind.LastGame, null, new ShelfWidgetLook { LastGame = ShelfLastGameModel.Stand, Count = count });
        var acrylic = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.86f, 0.93f, 1f, highContrast ? 0.9f : 0.28f), Roughness = 0.05f, Metallic = 0.1f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };
        ShelfBox(holder, "ShelfShowcaseBase", new Vector3(size.X, 0.12f, size.Z), new Vector3(0, 0.06f, 0), acrylic);
        var card = PlainMaterial(highContrast ? Colors.White : new Color("f3ecdc"), 0.8f);
        for (int index = 0; index < count; index++)
        {
            float x = -size.X / 2 + 0.15f + ShelfCaseSlot.X / 2 + index * (ShelfCaseSlot.X + ShelfCaseGap);
            // The easel behind each case.
            var easel = ShelfBox(holder, "ShelfShowcaseEasel", new Vector3(ShelfCaseSlot.X * 0.6f, ShelfCaseSlot.Y * 0.62f, 0.03f),
                new Vector3(x, 0.12f + ShelfCaseSlot.Y * 0.31f, -0.32f), acrylic);
            easel.RotationDegrees = new Vector3(-12, 0, 0);
            if (index == part)
                ShelfBox(holder, "ShelfDecorationFocus", new Vector3(ShelfCaseSlot.X + 0.22f, ShelfCaseSlot.Y + 0.22f, 0.02f),
                    new Vector3(x, 0.12f + ShelfCaseSlot.Y / 2, -0.42f), new StandardMaterial3D { AlbedoColor = focus, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
            if (index >= games.Count)
            {
                if (index == 0)
                    AddCardText(new Vector3(x, 0, 0), T("Todavía no hay partidas", "No sessions yet"), "");
                continue;
            }
            var shown = games[index];
            var stand = new Node3D { Name = $"ShelfShowcaseCase{index}" };
            holder.AddChild(stand);
            var built = BuildPhysicalModel(stand, "ShelfShowcaseModel", profile, shown.Game, shown.Assignment, _database.Metadata.GetDetails(shown.Game.Id));
            float fit = Math.Min(1.25f, Math.Min(ShelfCaseSlot.X / Math.Max(0.01f, built.Size.X), ShelfCaseSlot.Y / Math.Max(0.01f, built.Size.Y)));
            stand.Scale = Vector3.One * fit;
            stand.Position = new Vector3(x, 0.12f + built.Size.Y * fit / 2, -0.05f);
            stand.RotationDegrees = new Vector3(-8, 0, 0);
            AddCardText(new Vector3(x, 0, 0), shown.Ago, shown.Played);
        }
        return new Vector2(size.X, size.Y);

        // The museum label leaning in front of a case.
        void AddCardText(Vector3 at, string first, string second)
        {
            var label = new Node3D { Name = "ShelfShowcaseLabel", Position = at + new Vector3(0, 0.3f, size.Z / 2 - 0.12f), RotationDegrees = new Vector3(-30, 0, 0) };
            holder.AddChild(label);
            ShelfBox(label, "ShelfShowcaseCard", new Vector3(ShelfCaseSlot.X * 0.92f, 0.36f, 0.02f), Vector3.Zero, card);
            label.AddChild(new Label3D
            {
                Name = "ShelfShowcaseText", Text = second.Length > 0 ? $"{first}\n{second}" : first, FontSize = 30, PixelSize = 0.0045f,
                Modulate = new Color("2a2118"), OutlineSize = 0, Position = new Vector3(0, 0, 0.012f), Width = ShelfCaseSlot.X * 0.86f / 0.0045f,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }
    }

    /// <summary>
    /// A time played counter with the Grid's face in its window; the face is read again every 15 seconds while in view,
    /// and when the time grows its digits turn (at once with reduced motion).
    /// </summary>
    private Vector2 AddShelfPlayTime(Node3D holder, LauncherProfile profile, ShelfWidgetLook look, float scale, bool reduceMotion,
        bool highContrast, Color frameColour, Func<bool> inView)
    {
        var options = look.Face;
        var size = ShelfObjectSize(GridWidgetKind.PlayTime, null, look);
        var game = options.Specific && options.GameId is long id ? _database.Library.ListAll(profile.Id).FirstOrDefault(entry => entry.Id == id) : null;
        bool newspaper = look.PlayTime == ShelfPlayTimeModel.Newspaper;
        var face = PlayTimeFace(options, newspaper ? (2, 2) : (2, 1), game?.Title);
        face.Read = () => _database.Sessions.ObservedPlayTime(profile.Id, options, DateTimeOffset.Now, TimeZoneInfo.Local);
        face.Update();
        var window = look.PlayTime switch
        {
            ShelfPlayTimeModel.Counter => new Vector2(2.2f, 1.1f),
            ShelfPlayTimeModel.Scoreboard => new Vector2(2.56f, 1.28f),
            ShelfPlayTimeModel.Screen => new Vector2(1.96f, 0.98f),
            _ => new Vector2(1.04f, 1.04f)
        };
        var pixels = new Vector2I(512, Mathf.RoundToInt(512 * window.Y / window.X));
        var dial = new ShelfPlayTimeDial(face, GetThemeDefaultFont() ?? ThemeDB.FallbackFont) { Name = "ShelfPlayTimeFace", Size = pixels };
        var viewport = new SubViewport
        {
            Name = "ShelfPlayTimeViewport", Size = pixels, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            RenderTargetClearMode = SubViewport.ClearMode.Always
        };
        viewport.AddChild(dial);
        holder.AddChild(viewport);
        bool luminous = look.PlayTime is ShelfPlayTimeModel.Scoreboard or ShelfPlayTimeModel.Screen;
        var screen = new StandardMaterial3D
        {
            AlbedoTexture = luminous && !highContrast ? null : viewport.GetTexture(), AlbedoColor = luminous && !highContrast ? Colors.Black : Colors.White,
            Roughness = 0.4f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
            ShadingMode = highContrast ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
            EmissionEnabled = luminous && !highContrast, EmissionTexture = luminous ? viewport.GetTexture() : null, Emission = Colors.Black,
            EmissionEnergyMultiplier = 1.2f
        };
        var caseMaterial = PlainMaterial(highContrast ? Colors.Black : new Color("1d1f24"), 0.45f);
        float windowY;
        float windowZ;
        switch (look.PlayTime)
        {
            case ShelfPlayTimeModel.Counter:
                var steel = PlainMaterial(highContrast ? Colors.Black : new Color("3b3f45"), 0.35f, 0.6f);
                ShelfBox(holder, "ShelfCounterCase", new Vector3(size.X, 1.3f, size.Z), new Vector3(0, 0.1f + 0.65f, 0), steel);
                ShelfBox(holder, "ShelfCounterWindow", new Vector3(window.X + 0.12f, window.Y + 0.12f, 0.02f), new Vector3(0, 0.75f, size.Z / 2 + 0.005f),
                    PlainMaterial(Colors.Black, 0.3f));
                foreach (float x in new[] { -1.05f, 1.05f })
                    ShelfBox(holder, "ShelfCounterFoot", new Vector3(0.3f, 0.1f, 0.7f), new Vector3(x, 0.05f, 0), PlainMaterial(new Color("15171a"), 0.8f));
                // The reset knob on its side, as on a real tally counter.
                Disc(holder, "ShelfCounterKnob", 0.16f, 0.12f, new Vector3(size.X / 2 + 0.06f, 0.75f, 0), ShelfBrass(highContrast));
                holder.GetNode<MeshInstance3D>("ShelfCounterKnob").RotationDegrees = new Vector3(0, 0, 90);
                (windowY, windowZ) = (0.75f, size.Z / 2 + 0.02f);
                break;
            case ShelfPlayTimeModel.Scoreboard:
                foreach (float x in new[] { -1.1f, 1.1f })
                    ShelfBox(holder, "ShelfScoreboardLeg", new Vector3(0.12f, 0.36f, 0.3f), new Vector3(x, 0.18f, 0), caseMaterial);
                ShelfBox(holder, "ShelfScoreboardCase", new Vector3(size.X, 1.3f, size.Z), new Vector3(0, 0.35f + 0.65f, 0), caseMaterial);
                (windowY, windowZ) = (1.0f, size.Z / 2 + 0.01f);
                break;
            case ShelfPlayTimeModel.Screen:
                ShelfBox(holder, "ShelfCounterStand", new Vector3(0.9f, 0.12f, 0.7f), new Vector3(0, 0.06f, 0), caseMaterial);
                ShelfBox(holder, "ShelfCounterNeck", new Vector3(0.22f, 0.3f, 0.12f), new Vector3(0, 0.27f, -0.1f), caseMaterial);
                ShelfBox(holder, "ShelfCounterCase", new Vector3(size.X, 1.2f, 0.14f), new Vector3(0, 1.0f, 0), caseMaterial);
                (windowY, windowZ) = (1.0f, 0.08f);
                break;
            default:
                ShelfBox(holder, "ShelfNewspaperFrame", new Vector3(size.X, size.Y, 0.08f), Vector3.Zero, PlainMaterial(highContrast ? Colors.White : frameColour, 0.45f));
                (windowY, windowZ) = (0, 0.045f);
                break;
        }
        MeshInstance3D quad;
        using (var mesh = new QuadMesh { Size = window })
        {
            quad = new MeshInstance3D { Name = "ShelfPlayTimeWindow", Mesh = mesh, MaterialOverride = screen, Position = new Vector3(0, windowY, windowZ) };
            holder.AddChild(quad);
        }
        if (newspaper && !highContrast)
            using (var glass = new QuadMesh { Size = window })
                holder.AddChild(new MeshInstance3D
                {
                    Name = "ShelfNewspaperGlass", Mesh = glass, Position = new Vector3(0, 0, 0.05f),
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = new Color(1, 1, 1, 0.07f), Roughness = 0.05f, Metallic = 0.2f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha
                    }
                });
        if (luminous && !highContrast)
            holder.AddChild(new OmniLight3D
            {
                Name = "ShelfPlayTimeGlow", Position = new Vector3(0, 0.12f, size.Z / 2 + 0.35f), OmniRange = 2f * scale, ShadowEnabled = false,
                LightEnergy = 0.18f, LightColor = options.Style == PlayTimeStyle.Led ? new Color("ff6a5e") : new Color("cfe3ff")
            });
        void Redraw()
        {
            if (!IsInstanceValid(dial))
                return;
            dial.QueueRedraw();
            viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        // The game's picture and logo, as in the Grid.
        if (game is not null && options.ShowImage)
            RequestGameArt(profile, game.Id, newspaper ? PlayTimeCoverArt : PlayTimeWideArt, 512, (texture, _) =>
            {
                face.SetPicture(texture);
                Redraw();
            });
        if (game is not null && options.ShowName && options.UseLogo)
            RequestGameArt(profile, game.Id, [ResourceKind.Logo], 512, (texture, _) =>
            {
                face.Logo = texture;
                Redraw();
            });
        var timer = new Godot.Timer { Name = "ShelfPlayTimeTimer", WaitTime = 15, Autostart = true };
        timer.Timeout += () =>
        {
            if (!inView() || !face.Update())
                return;
            if (reduceMotion)
            {
                Redraw();
                return;
            }
            // The digits turn: the window closes on its middle, shows the new time and opens again.
            var turn = quad.CreateTween();
            turn.TweenProperty(quad, "scale:y", 0.05f, 0.14).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
            turn.TweenCallback(Callable.From(Redraw));
            turn.TweenProperty(quad, "scale:y", 1f, 0.18).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        };
        holder.AddChild(timer);
        return new Vector2(size.X, size.Y);
    }

    /// <summary>The selection behind a standing or hanging piece, as an outline of its case.</summary>
    private static void AddShelfObjectFocus(Node3D holder, Vector3 size, bool standing, Color colour)
    {
        var material = new StandardMaterial3D { AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        ShelfBox(holder, "ShelfDecorationFocus", new Vector3(size.X + 0.24f, size.Y + 0.24f, 0.02f),
            new Vector3(0, standing ? size.Y / 2 : 0, -size.Z / 2 - 0.03f), material);
    }
}
