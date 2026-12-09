using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Pdf.Windows;

/// <summary>
/// The procedural or imported model of a game's physical format, shared by the inspection, the XMB presentation and
/// any interface that shows the object (R4). Cases are hollow shells that open on their hinge, with a tray, a hub or
/// a cartridge slot, clips for the manual and a clear film over the printed insert; discs have a hole, a clear hub, a
/// printed label and a data side; cartridges keep their shape and label.
/// </summary>
public partial class ProfilesScreen
{
    private sealed record PhysicalModel(Node3D Root, Vector3 Size, Node3D? Hinge, float HingeOpen, Vector3 HingeAxis,
        IReadOnlyList<(Node3D Node, Vector3 Home)> Media, Vector3 MediaOut, Vector3 OpenShift, string? File,
        AnimationPlayer? OpenAnimation, IReadOnlyDictionary<Node3D, AnimationPlayer> MediumAnimations, Node3D? Manual = null);

    /// <summary>Plastic wall of a case, in units of 100 mm.</summary>
    private const float CaseWall = 1.4f * Millimetre;

    /// <summary>
    /// Builds the closed model of <paramref name="game"/> under <paramref name="parent"/>, centred on the origin, front on +Z
    /// and spine on -X, at 1 unit = 100 mm. Without front artwork the cover gets a provisional print with the name;
    /// the other surfaces without artwork stay empty. With <paramref name="manual"/> the game's manual sits inside.
    /// </summary>
    private PhysicalModel BuildPhysicalModel(Node3D parent, string name, LauncherProfile profile, GameEntry game,
        PhysicalAssignment assignment, GameDetails details, bool manual = false)
    {
        var model = new Node3D { Name = name };
        parent.AddChild(model);
        Node3D? hinge = null, manualNode = null;
        float hingeOpen = 0;
        Vector3 hingeAxis = Vector3.Up;
        var media = new List<(Node3D Node, Vector3 Home)>();
        Vector3 mediaOut = Vector3.Zero, openShift = Vector3.Zero;
        AnimationPlayer? openAnimation = null;
        var mediumAnimations = new Dictionary<Node3D, AnimationPlayer>();
        string? modelFile = null;
        var format = assignment.Format;
        var size = new Vector3(format.Width, format.Height, format.Depth) * Millimetre;
        bool contrast = profile.Settings.Display.HighContrast;
        var look = PhysicalLooks.For(format, game.Platform, details.Region);
        if (format.Template is PhysicalTemplate.HingedCase or PhysicalTemplate.CardboardBox && LoadPhysicalModel(format, size) is var (loaded, path))
        {
            UseModel(loaded, format, size);
            modelFile = path;
        }
        else switch (format.Template)
        {
            case PhysicalTemplate.HingedCase:
            case PhysicalTemplate.VirtualCase:
                if (IsJewel(format))
                    BuildJewel(format, size);
                else
                    BuildCase(format, size);
                break;
            case PhysicalTemplate.CardboardBox:
                BuildCardboard(format, size);
                break;
            default:
                BuildCard(size);
                break;
        }
        return new PhysicalModel(model, size, hinge, hingeOpen, hingeAxis, media, mediaOut, openShift, modelFile, openAnimation, mediumAnimations, manualNode);

        // ---- Keep cases: DVD, Blu-ray, GameCube, DS, 3DS, Switch, PSP, Vita, SteelBook and the virtual case ----
        void BuildCase(PhysicalFormat format, Vector3 size)
        {
            bool virtualCase = format.Template == PhysicalTemplate.VirtualCase;
            // A virtual case may use a template from a community package: its colours and a background for the back.
            var template = virtualCase ? PackageTemplate("virtual-case") : null;
            var shellColour = template?.Main ?? new Color("#" + look.Shell);
            var shell = ShellMaterial(shellColour, look.Kind, contrast);
            var tray = ShellMaterial(new Color("#" + look.Tray), look.Kind == ShellKind.Clear ? ShellKind.Clear : ShellKind.Opaque, contrast);
            float half = size.Z / 2;
            float radius = Math.Min(size.X, size.Y) * 0.045f;
            var face = new Vector2(size.X, size.Y);

            // The back half: a plate on the outside and a rim around the tray, open towards the cover.
            AddPart(model, "CaseBack", RoundedSlab(new Vector3(size.X, size.Y, CaseWall), radius), shell, new Vector3(0, 0, -half + CaseWall / 2));
            AddPart(model, "CaseBackRim", RoundedFrame(face, radius, CaseWall, half - CaseWall), shell, new Vector3(0, 0, (-half + CaseWall) / 2));
            Face(model, "BackCover", ResourceKind.BackCover, face * 0.985f, new Vector3(0, 0, -half - 0.0004f), new Vector3(0, 180, 0));
            Face(model, "Spine", ResourceKind.Spine, new Vector2(size.Z * 0.9f, size.Y * 0.985f), new Vector3(-size.X / 2 - 0.0004f, 0, 0), new Vector3(0, -90, 0));
            if (FindArt(ResourceKind.Spine) is null)
                SpinePlaceholder(size);
            Sleeve(model, "BackSleeve", face * 0.985f, new Vector3(0, 0, -half - 0.0008f), new Vector3(0, 180, 0));
            if (virtualCase && FindArt(ResourceKind.BackCover) is null)
            {
                if (template?.Background is { } backdrop)
                    Quad(model, "TemplateBackground", backdrop, face, new Vector3(0, 0, -half - 0.0006f), new Vector3(0, 180, 0), false);
                BackText(model, size, new Vector3(0, 0, -half - 0.0012f), template?.Text ?? Colors.Black);
            }
            float floor = -half + CaseWall;
            using (var inner = new QuadMesh { Size = face - new Vector2(CaseWall, CaseWall) * 2.4f })
                AddPart(model, "CaseTray", inner, tray, new Vector3(0, 0, floor + 0.0003f));

            hinge = new Node3D { Name = "CaseHinge", Position = new Vector3(-size.X / 2, 0, 0) };
            model.AddChild(hinge);
            hingeAxis = Vector3.Up;
            hingeOpen = -165;
            AddPart(hinge, "CaseCover", RoundedSlab(new Vector3(size.X, size.Y, CaseWall), radius), shell, new Vector3(size.X / 2, 0, half - CaseWall / 2));
            AddPart(hinge, "CaseCoverRim", RoundedFrame(face, radius, CaseWall, half - CaseWall), shell, new Vector3(size.X / 2, 0, (half - CaseWall) / 2));
            if (!Face(hinge, "FrontCover", ResourceKind.FrontCover, face * 0.985f, new Vector3(size.X / 2, 0, half + 0.0004f), Vector3.Zero))
                FrontPlaceholder(hinge, face * 0.985f, new Vector3(size.X / 2, 0, half + 0.0004f));
            Sleeve(hinge, "FrontSleeve", face * 0.985f, new Vector3(size.X / 2, 0, half + 0.0008f), Vector3.Zero);
            Face(hinge, "Interior", ResourceKind.Interior, face * 0.92f, new Vector3(size.X / 2, 0, half - CaseWall - 0.0004f), new Vector3(0, 180, 0));
            // Two clips on the inside of the cover hold the manual.
            var clip = PlainMaterial(new Color("#" + look.Tray).Darkened(0.15f), 0.4f);
            foreach (float y in new[] { -0.36f, 0.36f })
            {
                using var mesh = new BoxMesh { Size = new Vector3(0.035f, 0.07f, 0.03f) };
                AddPart(hinge, "ManualClip", mesh, clip, new Vector3(size.X * 0.86f, size.Y * y, half - CaseWall - 0.015f));
            }
            if (manual && format.Media != PhysicalMedia.None)
                AddManual(hinge, new Vector2(size.X * 0.84f, size.Y * 0.86f), new Vector3(size.X / 2, 0, half - CaseWall - 0.0012f - 0.0075f), cover: true);

            int count = assignment.MediaCount;
            for (int index = 0; index < count; index++)
            {
                float step = count == 1 ? 0 : (index - (count - 1) / 2f) * Math.Min(0.16f, size.X * 0.5f / count);
                float lift = format.Media == PhysicalMedia.Disc ? format.MediaDepth * Millimetre / 2 + 0.006f : format.MediaDepth * Millimetre / 2 + 0.004f;
                var centre = format.Media switch
                {
                    // A cartridge sits in a slot in the upper half of the tray; a UMD in the middle.
                    PhysicalMedia.Cartridge => new Vector3(0, size.Y * 0.18f, 0),
                    _ => Vector3.Zero
                };
                var rest = centre + new Vector3(step, -step * 0.4f, floor + lift + index * (format.MediaDepth * Millimetre + 0.004f));
                if (count == 1 && format.Media == PhysicalMedia.Disc)
                    DiscHub(model, new Vector3(rest.X, rest.Y, floor), tray);
                if (format.Media is PhysicalMedia.Cartridge or PhysicalMedia.Umd && index == 0)
                {
                    var slot = new Vector3(format.MediaWidth + 3, format.MediaHeight + 3, 0) * Millimetre;
                    using var hole = new QuadMesh { Size = new Vector2(slot.X, slot.Y) };
                    AddPart(model, "CartridgeSlot", hole, PlainMaterial(new Color("#" + look.Tray).Darkened(0.35f), 0.7f),
                        new Vector3(rest.X, rest.Y, floor + 0.0006f));
                }
                AddMedium(format, index, rest);
            }
            // Opened, the case is centred with both halves in view and a medium comes forward towards the camera.
            openShift = new Vector3(size.X / 2, 0, 0);
            mediaOut = new Vector3(-size.X * 0.1f, 0, half + 0.55f);
        }

        // ---- Jewel cases (PlayStation): a clear lid and base, a black tray, the booklet under the lid ----
        void BuildJewel(PhysicalFormat format, Vector3 size)
        {
            var clear = ShellMaterial(new Color("#" + look.Shell), ShellKind.Clear, contrast);
            var tray = ShellMaterial(new Color("#" + look.Tray), ShellKind.Opaque, contrast);
            float half = size.Z / 2;
            float radius = 0.8f * Millimetre;
            var face = new Vector2(size.X, size.Y);
            AddPart(model, "CaseBack", RoundedSlab(new Vector3(size.X, size.Y, CaseWall), radius), clear, new Vector3(0, 0, -half + CaseWall / 2));
            AddPart(model, "CaseBackRim", RoundedFrame(face, radius, CaseWall, half - CaseWall), clear, new Vector3(0, 0, (-half + CaseWall) / 2));
            // The back inlay sits inside the clear base and is read through it; the spine is part of the inlay.
            Face(model, "BackCover", ResourceKind.BackCover, face * 0.96f, new Vector3(0, 0, -half + CaseWall + 0.0004f), new Vector3(0, 180, 0));
            Face(model, "Spine", ResourceKind.Spine, new Vector2(size.Z * 0.8f, size.Y * 0.96f), new Vector3(-size.X / 2 + CaseWall + 0.0004f, 0, 0), new Vector3(0, -90, 0));
            if (FindArt(ResourceKind.Spine) is null)
                SpinePlaceholder(size);
            float floor = -half + CaseWall + 0.004f;
            using (var insert = new BoxMesh { Size = new Vector3(size.X - CaseWall * 2.4f, size.Y - CaseWall * 2.4f, 0.03f) })
                AddPart(model, "CaseTray", insert, tray, new Vector3(0, 0, floor - 0.015f));

            hinge = new Node3D { Name = "CaseHinge", Position = new Vector3(-size.X / 2, 0, 0) };
            model.AddChild(hinge);
            hingeAxis = Vector3.Up;
            hingeOpen = -165;
            AddPart(hinge, "CaseCover", RoundedSlab(new Vector3(size.X, size.Y, CaseWall), radius), clear, new Vector3(size.X / 2, 0, half - CaseWall / 2));
            AddPart(hinge, "CaseCoverRim", RoundedFrame(face, radius, CaseWall, half * 0.3f), clear, new Vector3(size.X / 2, 0, half - CaseWall - half * 0.15f));
            // The booklet lies under the clear lid: its cover is the front artwork.
            var booklet = new Vector3(size.X / 2, 0, half - CaseWall - 0.0008f);
            if (!Face(hinge, "FrontCover", ResourceKind.FrontCover, face * 0.94f, booklet, Vector3.Zero))
                FrontPlaceholder(hinge, face * 0.94f, booklet);
            // Seen from inside the open lid, the booklet shows its inner page, or plain paper without that artwork.
            if (!Face(hinge, "Interior", ResourceKind.Interior, face * 0.94f, booklet - new Vector3(0, 0, 0.0016f), new Vector3(0, 180, 0)))
            {
                using var paper = new QuadMesh { Size = face * 0.94f };
                AddPart(hinge, "BookletPaper", paper, ShellMaterial(new Color("f2f0ea"), ShellKind.Paper, contrast), booklet - new Vector3(0, 0, 0.0016f), new Vector3(0, 180, 0));
            }
            if (manual)
                AddManual(hinge, new Vector2(size.X * 0.92f, size.Y * 0.94f), booklet - new Vector3(0, 0, 0.012f), cover: false);

            int count = assignment.MediaCount;
            for (int index = 0; index < count; index++)
            {
                float step = count == 1 ? 0 : (index - (count - 1) / 2f) * Math.Min(0.16f, size.X * 0.5f / count);
                var rest = new Vector3(step, -step * 0.4f, floor + 0.006f + index * (format.MediaDepth * Millimetre + 0.004f));
                if (count == 1)
                    DiscHub(model, new Vector3(rest.X, rest.Y, floor), tray);
                AddMedium(format, index, rest);
            }
            openShift = new Vector3(size.X / 2, 0, 0);
            mediaOut = new Vector3(-size.X * 0.1f, 0, half + 0.55f);
        }

        // A GLB/glTF model that met the contract: its surfaces take the game's artwork or hide, and its pivots animate.
        void UseModel(Node3D loaded, PhysicalFormat format, Vector3 size)
        {
            model.AddChild(loaded);
            hinge = FindNode<Node3D>(loaded, "CaseHinge") ?? FindNode<Node3D>(loaded, "BoxFlap");
            bool flap = hinge?.Name == "BoxFlap";
            hingeAxis = flap ? Vector3.Right : Vector3.Up;
            hingeOpen = flap ? -115 : -165;
            foreach (var kind in new[] { ResourceKind.FrontCover, ResourceKind.BackCover, ResourceKind.Spine, ResourceKind.Interior })
            {
                if (FindNode<MeshInstance3D>(loaded, kind.ToString()) is not { } surface)
                    continue;
                var art = FindArt(kind);
                surface.Visible = art is not null;
                if (art is not null)
                    surface.MaterialOverride = PrintMaterial(art);
            }
            // Each animation of the file gets its own player, so opening and extracting can run independently.
            var included = FindNodes<AnimationPlayer>(loaded).FirstOrDefault();
            included?.Stop();
            AnimationPlayer? FileAnimation(string name)
            {
                if (included is null || !included.HasAnimation(name) || included.GetParent() is not { } parent)
                    return null;
                var library = new AnimationLibrary();
                library.AddAnimation(name, included.GetAnimation(name));
                var player = new AnimationPlayer { Name = name + "Animation", RootNode = included.RootNode };
                parent.AddChild(player);
                player.AddAnimationLibrary("", library);
                return player;
            }
            openAnimation = FileAnimation("Open");
            var discArt = FindArt(ResourceKind.Disc);
            for (int index = 1; FindNode<Node3D>(loaded, $"Medium{index}") is { } medium; index++)
            {
                medium.Visible = index <= assignment.MediaCount;
                if (!medium.Visible)
                    continue;
                foreach (var label in new[] { "DiscLabel", "CartridgeLabel" })
                {
                    if (FindNode<MeshInstance3D>(medium, label) is not { } surface)
                        continue;
                    var art = discArt is null ? null : label == "DiscLabel" ? CircularLabel(discArt) : discArt;
                    surface.Visible = art is not null;
                    if (art is not null)
                        surface.MaterialOverride = PrintMaterial(art, transparent: true);
                }
                media.Add((medium, medium.Position));
                if (FileAnimation($"Medium{index}Extract") is { } extract)
                    mediumAnimations[medium] = extract;
            }
            openShift = flap ? Vector3.Zero : new Vector3(size.X / 2, 0, 0);
            mediaOut = flap ? new Vector3(0, size.Y / 2 + format.MediaHeight * Millimetre * 0.7f, 0.2f) : new Vector3(-size.X * 0.1f, 0, size.Z / 2 + 0.55f);
        }

        // ---- Cardboard boxes (N64, PC big box): hollow, the top flap opens on the back edge ----
        void BuildCardboard(PhysicalFormat format, Vector3 size)
        {
            var card = ShellMaterial(new Color("#" + look.Shell), ShellKind.Cardboard, contrast);
            float wall = 0.8f * Millimetre;
            // The walls are a frame stood upright: the frame's Z becomes the box's height.
            var walls = new Node3D { Name = "BoxWalls", RotationDegrees = new Vector3(-90, 0, 0) };
            model.AddChild(walls);
            AddPart(walls, "BoxBody", RoundedFrame(new Vector2(size.X, size.Z), 0.6f * Millimetre, wall, size.Y - wall), card, new Vector3(0, 0, -wall / 2));
            using (var bottom = new BoxMesh { Size = new Vector3(size.X, wall, size.Z) })
                AddPart(model, "BoxBottom", bottom, card, new Vector3(0, -size.Y / 2 + wall / 2, 0));
            var face = new Vector2(size.X, size.Y);
            if (!Face(model, "FrontCover", ResourceKind.FrontCover, face, new Vector3(0, 0, size.Z / 2 + 0.0004f), Vector3.Zero))
                FrontPlaceholder(model, face, new Vector3(0, 0, size.Z / 2 + 0.0004f));
            Face(model, "BackCover", ResourceKind.BackCover, face, new Vector3(0, 0, -size.Z / 2 - 0.0004f), new Vector3(0, 180, 0));
            Face(model, "Spine", ResourceKind.Spine, new Vector2(size.Z, size.Y), new Vector3(-size.X / 2 - 0.0004f, 0, 0), new Vector3(0, -90, 0));
            if (FindArt(ResourceKind.Spine) is null)
                SpinePlaceholder(size);
            // A cardboard insert holds the cartridge upright.
            using (var insert = new BoxMesh { Size = new Vector3(size.X - wall * 3, size.Y * 0.45f, size.Z - wall * 3) })
                AddPart(model, "BoxInsert", insert, PlainMaterial(new Color("#" + look.Tray), 0.9f), new Vector3(0, -size.Y * 0.27f, 0));
            hinge = new Node3D { Name = "BoxFlap", Position = new Vector3(0, size.Y / 2, -size.Z / 2) };
            model.AddChild(hinge);
            hingeAxis = Vector3.Right;
            hingeOpen = -115;
            using (var lid = new BoxMesh { Size = new Vector3(size.X, wall, size.Z) })
                AddPart(hinge, "BoxLid", lid, card, new Vector3(0, -wall / 2, size.Z / 2));
            for (int index = 0; index < assignment.MediaCount; index++)
                AddMedium(format, index, new Vector3(0, size.Y / 2 - format.MediaHeight * Millimetre / 2 - 0.04f, 0), upright: true);
            if (manual)
                AddManual(model, new Vector2(size.X * 0.9f, size.Y * 0.9f), new Vector3(0, -0.005f, -size.Z / 2 + wall + 0.012f), cover: true);
            openShift = Vector3.Zero;
            mediaOut = new Vector3(0, size.Y / 2 + format.MediaHeight * Millimetre * 0.7f, 0.2f);
        }

        // ---- The digital booklet: a thin printed card, cover in front, metadata and a decorative code behind ----
        void BuildCard(Vector3 size)
        {
            var template = PackageTemplate("booklet");
            var paper = ShellMaterial(template?.Main ?? new Color("#" + look.Shell), ShellKind.Paper, contrast);
            AddPart(model, "CardBody", RoundedSlab(size, 2.5f * Millimetre), paper, Vector3.Zero);
            var face = new Vector2(size.X, size.Y) * 0.995f;
            if (!Face(model, "FrontCover", ResourceKind.FrontCover, face, new Vector3(0, 0, size.Z / 2 + 0.0004f), Vector3.Zero))
                FrontPlaceholder(model, face, new Vector3(0, 0, size.Z / 2 + 0.0004f));
            if (template?.Background is { } backdrop)
                Quad(model, "TemplateBackground", backdrop, new Vector2(size.X, size.Y), new Vector3(0, 0, -size.Z / 2 - 0.0004f), new Vector3(0, 180, 0), false);
            BackText(model, size, new Vector3(0, 0, -size.Z / 2 - 0.0008f), template?.Text ?? new Color("1f232b"));
        }

        void AddMedium(PhysicalFormat format, int index, Vector3 rest, bool upright = false)
        {
            var holder = new Node3D { Name = $"Medium{index + 1}", Position = rest, RotationDegrees = upright ? new Vector3(0, 0, 0) : Vector3.Zero };
            model.AddChild(holder);
            var art = FindArt(ResourceKind.Disc);
            switch (format.Media)
            {
                case PhysicalMedia.Disc:
                    BuildDisc(holder, format.MediaWidth * Millimetre / 2, format.MediaDepth * Millimetre, art);
                    break;
                case PhysicalMedia.Umd:
                    BuildUmd(holder, format, art);
                    break;
                default:
                    BuildCartridge(holder, format, art);
                    break;
            }
            media.Add((holder, rest));
        }

        // An optical disc: centre hole, clear hub, printed label on top, the rainbow of the data side below.
        void BuildDisc(Node3D holder, float radius, float thickness, Texture2D? art)
        {
            float hole = 7.5f * Millimetre, hub = 17 * Millimetre, top = thickness / 2;
            var silver = PlainMaterial(contrast ? Colors.White : new Color("cfd3d9"), 0.22f, 0.9f);
            using (var edge = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = thickness, RadialSegments = 96, CapTop = false, CapBottom = false })
                AddPart(holder, "Disc", edge, silver, Vector3.Zero, new Vector3(90, 0, 0));
            var clear = ShellMaterial(new Color("e8eef4"), ShellKind.Clear, contrast);
            AddPart(holder, "DiscHubTop", Ring(hole, hub, radius * 2, true), clear, new Vector3(0, 0, top));
            AddPart(holder, "DiscHubBottom", Ring(hole, hub, radius * 2, false), clear, new Vector3(0, 0, -top));
            AddPart(holder, "DiscTop", Ring(hub, radius, radius * 2, true), silver, new Vector3(0, 0, top));
            var data = new StandardMaterial3D { AlbedoTexture = DiscDataTexture(), Metallic = 0.95f, Roughness = 0.1f };
            if (contrast)
                data = PlainMaterial(Colors.White, 0.4f);
            AddPart(holder, "DiscData", Ring(hub, radius, radius * 2, false), data, new Vector3(0, 0, -top));
            if (art is not null && CircularLabel(art) is { } label)
                AddPart(holder, "DiscLabel", Ring(hub + 1 * Millimetre, radius - 1 * Millimetre, radius * 2, true), PrintMaterial(label, transparent: true),
                    new Vector3(0, 0, top + 0.0003f));
            else
            {
                // Without a scanned label, a plain print with the name: never someone else's design.
                AddPart(holder, "DiscPrint", Ring(hub + 1 * Millimetre, radius - 1 * Millimetre, radius * 2, true), PlainMaterial(new Color("f1f2f4"), 0.6f),
                    new Vector3(0, 0, top + 0.0003f));
                PrintedText(holder, "DiscTitle", game.Title, radius * 1.1f, new Vector3(0, radius * 0.52f, top + 0.0006f), Vector3.Zero, new Color("1f232b"), 120, bold: true);
            }
        }

        // A UMD: a clear shell with the disc seen through it and a label on the front.
        void BuildUmd(Node3D holder, PhysicalFormat format, Texture2D? art)
        {
            var size = new Vector3(format.MediaWidth, format.MediaHeight, format.MediaDepth) * Millimetre;
            AddPart(holder, "UmdShell", RoundedSlab(size, 4 * Millimetre), ShellMaterial(new Color("#" + look.Medium), ShellKind.Clear, contrast), Vector3.Zero);
            var disc = new Node3D { Name = "UmdDisc", Position = new Vector3(0, -size.Y * 0.05f, 0) };
            holder.AddChild(disc);
            BuildDisc(disc, 30 * Millimetre, 0.6f * Millimetre, null);
            foreach (var printed in disc.GetChildren().OfType<Node3D>().Where(node => node.Name.ToString() is "DiscPrint" or "DiscTitle").ToArray())
                printed.Free();
            if (art is not null)
                Quad(holder, "CartridgeLabel", art, new Vector2(size.X * 0.84f, size.Y * 0.34f), new Vector3(0, size.Y * 0.28f, size.Z / 2 + 0.0004f), Vector3.Zero, false);
            else
                MediumPlaceholder(holder, new Vector2(size.X * 0.84f, size.Y * 0.3f), new Vector3(0, size.Y * 0.28f, size.Z / 2 + 0.0004f));
        }

        // A cartridge: its own shape and colour, the label on the front, the contacts at the bottom of the back.
        void BuildCartridge(Node3D holder, PhysicalFormat format, Texture2D? art)
        {
            var size = new Vector3(format.MediaWidth, format.MediaHeight, format.MediaDepth) * Millimetre;
            bool big = size.X > 0.6f;
            var body = ShellMaterial(new Color("#" + look.Medium), ShellKind.Opaque, contrast);
            AddPart(holder, "Cartridge", RoundedSlab(size, (big ? 5 : 1.6f) * Millimetre), body, Vector3.Zero);
            var labelSize = big ? new Vector2(size.X * 0.78f, size.Y * 0.56f) : new Vector2(size.X * 0.84f, size.Y * 0.62f);
            var labelAt = new Vector3(0, big ? size.Y * 0.12f : size.Y * 0.1f, size.Z / 2 + 0.0004f);
            if (art is not null)
                Quad(holder, "CartridgeLabel", art, labelSize, labelAt, Vector3.Zero, false);
            else
                MediumPlaceholder(holder, labelSize, labelAt);
            if (big)
            {
                // The grip ridges along the bottom of an N64 cartridge.
                var ridge = PlainMaterial(new Color("#" + look.Medium).Darkened(0.12f), 0.5f);
                for (int index = 0; index < 7; index++)
                {
                    using var mesh = new BoxMesh { Size = new Vector3(size.X * 0.7f, 1.2f * Millimetre, 1.2f * Millimetre) };
                    AddPart(holder, "CartridgeRidge", mesh, ridge, new Vector3(0, -size.Y * 0.3f - index * 2.4f * Millimetre, size.Z / 2));
                }
            }
            else
            {
                var gold = PlainMaterial(new Color("c9a24a"), 0.3f, 0.9f);
                using var contacts = new QuadMesh { Size = new Vector2(size.X * 0.76f, size.Y * 0.14f) };
                AddPart(holder, "CartridgeContacts", contacts, gold, new Vector3(0, -size.Y * 0.38f, -size.Z / 2 - 0.0004f), new Vector3(0, 180, 0));
            }
        }

        // The hub of the tray: a rosette that passes through the hole of the disc.
        void DiscHub(Node3D parent, Vector3 floorPoint, StandardMaterial3D material)
        {
            using (var ring = new CylinderMesh { TopRadius = 14 * Millimetre, BottomRadius = 15 * Millimetre, Height = 1.2f * Millimetre, RadialSegments = 48 })
                AddPart(parent, "TrayHubBase", ring, material, floorPoint + new Vector3(0, 0, 0.6f * Millimetre), new Vector3(90, 0, 0));
            using (var rosette = new CylinderMesh { TopRadius = 6.2f * Millimetre, BottomRadius = 7.2f * Millimetre, Height = 4 * Millimetre, RadialSegments = 12 })
                AddPart(parent, "TrayHub", rosette, material, floorPoint + new Vector3(0, 0, 2 * Millimetre), new Vector3(90, 0, 0));
        }

        // The game's manual as a stapled booklet: the first page as its cover, or the box art until it loads.
        void AddManual(Node3D parent, Vector2 face, Vector3 position, bool cover)
        {
            manualNode = new Node3D { Name = "Manual", Position = position };
            parent.AddChild(manualNode);
            float thickness = 1.5f * Millimetre;
            AddPart(manualNode, "ManualBody", RoundedSlab(new Vector3(face.X, face.Y, thickness), 0.6f * Millimetre),
                ShellMaterial(new Color("f4f2ee"), ShellKind.Paper, contrast), Vector3.Zero, new Vector3(0, 180, 0));
            var printed = new MeshInstance3D { Name = "ManualCover", Position = new Vector3(0, 0, -thickness / 2 - 0.0003f), RotationDegrees = new Vector3(0, 180, 0) };
            using (var quad = new QuadMesh { Size = face * 0.995f })
                printed.Mesh = quad;
            printed.Visible = false;
            manualNode.AddChild(printed);
            if (cover && FindArt(ResourceKind.FrontCover) is { } front)
            {
                printed.MaterialOverride = PrintMaterial(front);
                printed.Visible = true;
            }
            LoadManualCover(game.Id, texture =>
            {
                if (!IsInstanceValid(printed))
                    return;
                printed.MaterialOverride = PrintMaterial(texture);
                printed.Visible = true;
            });
        }

        void Sleeve(Node3D parent, string name, Vector2 face, Vector3 position, Vector3 rotation)
        {
            if (contrast)
                return;
            using var quad = new QuadMesh { Size = face };
            AddPart(parent, name, quad, SleeveMaterial(), position, rotation);
        }

        // A provisional cover with the game's name and console, in two colours from the name, until art is found.
        void FrontPlaceholder(Node3D parent, Vector2 face, Vector3 position)
        {
            var (first, second) = PlaceholderColors(game.Title);
            var gradient = new Gradient();
            gradient.SetColor(0, first);
            gradient.SetColor(1, second);
            var texture = new GradientTexture2D { Gradient = gradient, FillFrom = new Vector2(0, 0), FillTo = new Vector2(1, 1), Width = 64, Height = 64 };
            using (var quad = new QuadMesh { Size = face })
                AddPart(parent, "FrontPlaceholder", quad, new StandardMaterial3D { AlbedoTexture = texture, Roughness = 0.58f }, position);
            // The band at the top names the console, in text: no console logo is copied.
            using (var band = new QuadMesh { Size = new Vector2(face.X, face.Y * 0.11f) })
                AddPart(parent, "FrontPlaceholderBand", band, PlainMaterial(new Color(0.06f, 0.07f, 0.09f), 0.5f), position + new Vector3(0, face.Y * 0.445f, 0.0002f));
            PrintedText(parent, "FrontPlaceholderPlatform", game.Platform.Length > 0 ? game.Platform : T("Videojuego", "Video game"), face.X * 0.9f,
                position + new Vector3(0, face.Y * 0.445f, 0.0005f), Vector3.Zero, Colors.White, 64, bold: true).VerticalAlignment = VerticalAlignment.Center;
            PrintedText(parent, "FrontPlaceholderTitle", game.Title, face.X * 0.82f, position + new Vector3(0, face.Y * 0.08f, 0.0005f), Vector3.Zero,
                Colors.White, 120, bold: true);
        }

        void SpinePlaceholder(Vector3 size)
        {
            PrintedText(model, "SpinePlaceholder", game.Title, size.Y * 0.8f, new Vector3(-size.X / 2 - 0.0008f, 0, 0), new Vector3(0, -90, 90),
                contrast ? Colors.White : new Color("#" + look.Shell).Luminance > 0.5f ? new Color("1f232b") : new Color("f1f2f4"),
                (int)Math.Clamp(size.Z / Millimetre * 7, 50, 120)).VerticalAlignment = VerticalAlignment.Center;
        }

        void MediumPlaceholder(Node3D holder, Vector2 face, Vector3 position)
        {
            var (first, _) = PlaceholderColors(game.Title);
            using (var quad = new QuadMesh { Size = face })
                AddPart(holder, "CartridgePrint", quad, PlainMaterial(first, 0.55f), position);
            PrintedText(holder, "CartridgeTitle", game.Title, face.X * 0.9f, position + new Vector3(0, 0, 0.0003f), Vector3.Zero, Colors.White, 110, bold: true)
                .VerticalAlignment = VerticalAlignment.Center;
        }

        void BackText(Node3D parent, Vector3 size, Vector3 position, Color ink)
        {
            const float pixel = 0.0011f;
            var text = new Label3D
            {
                Name = "BackMetadata", Text = BackSummary(), PixelSize = pixel, FontSize = 30, OutlineSize = 0, Modulate = contrast ? Colors.Black : ink,
                AutowrapMode = TextServer.AutowrapMode.WordSmart, Width = size.X * 0.86f / pixel, VerticalAlignment = VerticalAlignment.Top,
                // Left-aligned text grows along the label's +X, which faces the model's -X once turned to the back.
                HorizontalAlignment = HorizontalAlignment.Left, Position = position + new Vector3(size.X * 0.43f, size.Y * 0.44f, 0),
                RotationDegrees = new Vector3(0, 180, 0), DoubleSided = false, Shaded = false
            };
            parent.AddChild(text);
            parent.AddChild(new Label3D
            {
                Name = "DecorativeCode", PixelSize = pixel, FontSize = 30, Modulate = contrast ? Colors.Black : ink, OutlineSize = 0, DoubleSided = false,
                Text = T("Código decorativo, no canjeable", "Decorative code, not redeemable") + "\n" + PhysicalFormats.DecorativeCode(game.Id),
                Position = position + new Vector3(0, -size.Y * 0.4f, 0), RotationDegrees = new Vector3(0, 180, 0), Shaded = false
            });
        }

        string BackSummary()
        {
            var lines = new List<string> { game.Title };
            string credits = string.Join(" · ", new[] { details.ReleaseYear, details.Developer, details.Publisher }.Where(value => value.Length > 0));
            if (credits.Length > 0)
                lines.Add(credits);
            if (details.Genre.Length > 0)
                lines.Add(details.Genre);
            if (details.Players.Length > 0)
                lines.Add(T("Jugadores: ", "Players: ") + details.Players);
            if (details.Description.Length > 0)
                lines.Add(details.Description.Length > 420 ? details.Description[..417].TrimEnd() + "…" : details.Description);
            return string.Join("\n\n", lines);
        }

        Texture2D? FindArt(ResourceKind kind) =>
            profile.Settings.Resources.Allows(LauncherInterface.Shelf, kind) || profile.Settings.Resources.Allows(LauncherInterface.Xmb, kind)
                ? LoadPresentationArt(game.Id, kind) : null;

        // Surfaces without artwork stay empty, as the physical object would without its insert.
        bool Face(Node3D parent, string name, ResourceKind kind, Vector2 faceSize, Vector3 position, Vector3 rotation)
        {
            if (FindArt(kind) is not { } texture)
                return false;
            using var mesh = new QuadMesh { Size = faceSize };
            AddPart(parent, name, mesh, PrintMaterial(texture), position, rotation);
            return true;
        }
    }

    private static bool IsJewel(PhysicalFormat format) => format.Key is "cd-jewel" or "cd-jewel-multi" or "ps1-pal";

    /// <summary>
    /// The first page of a game's manual, read and decoded away from the main thread, for the cover of the booklet
    /// inside the case.
    /// </summary>
    private void LoadManualCover(long gameId, Action<Texture2D> loaded)
    {
        if (!_database.Resources.List(gameId).Any(resource => resource.Kind == ResourceKind.Manual && resource.Present))
            return;
        var database = _database;
        _ = Task.Run(() =>
        {
            try
            {
                using var manual = database.Resources.OpenManual(gameId, new WindowsPdfRenderer());
                if (manual?.ReadPage(0, 1024) is not { } page || DecodePresentationImage(page) is not { } image)
                    return;
                Callable.From(() =>
                {
                    using (image)
                        loaded(ImageTexture.CreateFromImage(image));
                }).CallDeferred();
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                GD.Print($"Manual cover unavailable ({error.GetType().Name}).");
            }
        });
    }
}
