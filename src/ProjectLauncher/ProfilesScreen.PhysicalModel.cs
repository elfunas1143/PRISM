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
    /// <param name="Exits">
    /// Where each medium or the manual goes when it leaves its place, as an offset from its home in its parent's space:
    /// straight off its hub, up out of a box, or sideways out of the clips. From there the universal extraction takes it
    /// to the centre while the case slides away (R4.2). Items without an entry rise along their own +Z.
    /// </param>
    /// <param name="LeafPoses">The angle the leaves of a multi-disc case take before an item leaves, when it differs from the open angle.</param>
    /// <param name="Outer">A box around the case (the PlayStation long box), opened and set aside before the case inside.</param>
    private sealed record PhysicalModel(Node3D Root, Vector3 Size, Node3D? Hinge, float HingeOpen, Vector3 HingeAxis,
        IReadOnlyList<(Node3D Node, Vector3 Home)> Media, Vector3 OpenShift, string? File,
        AnimationPlayer? OpenAnimation, IReadOnlyDictionary<Node3D, AnimationPlayer> MediumAnimations, Node3D? Manual = null,
        IReadOnlyList<(Node3D Pivot, float Open)>? Leaves = null, IReadOnlyDictionary<Node3D, Vector3>? Exits = null,
        IReadOnlyDictionary<Node3D, float>? LeafPoses = null, OuterBox? Outer = null);

    /// <summary>
    /// The outer box of a case that ships inside another package: its shell (walls, faces and insert), the flap that
    /// opens it, the case inside and the height that case rises to before it leaves the box.
    /// </summary>
    private sealed record OuterBox(Node3D Shell, Node3D Flap, float FlapOpen, Node3D Inner, Vector3 InnerHome, Vector3 Lift);

    /// <summary>
    /// The universal optical disc (R4.2): every 120 mm CD, DVD and Blu-ray, and the 80 mm GameCube disc, share this one
    /// model. Only its dimensions, the finish of the data side and how much it reflects change; the label is the game's
    /// disc artwork cut to the printable ring. Reference: ECMA-130 and IEC 60908 (120 mm, 1.2 mm, 15 mm hole, clamping
    /// area to about 33 mm).
    /// </summary>
    private sealed record OpticalDisc(float Diameter, float Thickness, DiscFinish Finish, float Reflectivity = 1, float Hole = 15, float Clamp = 34)
    {
        public static OpticalDisc For(PhysicalFormat format, PhysicalLook look) => new(format.MediaWidth, format.MediaDepth, look.Disc);
    }

    /// <summary>The two universal manual models (R4.2): square booklets (CD jewel cases) and rectangular ones (every other case).</summary>
    private enum ManualShape { Square, Rectangular }

    /// <summary>A manual's shape, its page size and its thickness, all adjustable per format.</summary>
    private sealed record ManualSpec(ManualShape Shape, Vector2 Size, float Thickness)
    {
        /// <summary>The booklet that fills <paramref name="room"/>: square when the room is nearly square.</summary>
        public static ManualSpec Fit(Vector2 room, float thickness = ManualThickness) =>
            new(Math.Abs(room.X / room.Y - 1) < 0.12f ? ManualShape.Square : ManualShape.Rectangular, room, thickness);
    }

    /// <summary>How far a medium leaves its place before it goes to the centre, in units of 100 mm.</summary>
    private const float ExitDistance = 0.3f;

    /// <summary>Plastic wall of a case, in units of 100 mm.</summary>
    private const float CaseWall = 1.4f * Millimetre;

    /// <summary>The rounded edge of a moulded case.</summary>
    private const float CaseBevel = 0.5f * Millimetre;

    /// <summary>Thickness of a game's manual.</summary>
    private const float ManualThickness = 1.2f * Millimetre;

    /// <summary>The ring a disc rests on, and how far the teeth of a hub stand above the tray.</summary>
    private const float DiscSeat = 1 * Millimetre, HubHeight = 3.2f * Millimetre;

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
        Vector3 openShift = Vector3.Zero;
        AnimationPlayer? openAnimation = null;
        var mediumAnimations = new Dictionary<Node3D, AnimationPlayer>();
        // Pivots that turn with the hinge, such as the leaf of a multi-disc case, and their open angle.
        var leaves = new List<(Node3D Pivot, float Open)>();
        var exits = new Dictionary<Node3D, Vector3>();
        var leafPoses = new Dictionary<Node3D, float>();
        var discArts = new Dictionary<int, Texture2D?>();
        OuterBox? outer = null;
        string? modelFile = null;
        var format = assignment.Format;
        var size = new Vector3(format.Width, format.Height, format.Depth) * Millimetre;
        bool contrast = profile.Settings.Display.HighContrast;
        var look = PhysicalLooks.For(format, assignment.DisplayPlatform ?? game.Platform, details.Region);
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
                    BuildJewel(model, format, size);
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
        return new PhysicalModel(model, size, hinge, hingeOpen, hingeAxis, media, openShift, modelFile, openAnimation, mediumAnimations, manualNode, leaves,
            exits, leafPoses, outer);

        // ---- Keep cases: DVD, Blu-ray, GameCube, DS, 3DS, Switch, PSP, Vita, SteelBook and the virtual case ----
        // The back half is a deep tray with its rim; the cover is a flat plate with a low lip, as the moulded case is.
        void BuildCase(PhysicalFormat format, Vector3 size)
        {
            bool virtualCase = format.Template == PhysicalTemplate.VirtualCase;
            // A virtual case may use a template from a community package: its colours and a background for the back.
            var template = virtualCase ? PackageTemplate("virtual-case") : null;
            var shellColour = template?.Main ?? new Color("#" + look.Shell);
            var shell = ShellMaterial(shellColour, look.Kind, contrast);
            // The tray is always solid plastic: a clear case (PSP) shows a grey inside, not the room behind it (2026-12-13).
            var tray = ShellMaterial(new Color("#" + look.Tray), ShellKind.Opaque, contrast);
            var moulding = ShellMaterial(new Color("#" + look.Tray).Darkened(0.12f), ShellKind.Opaque, contrast);
            float half = size.Z / 2;
            // Square corners (user's decision, 2026-12-12): the prints are rectangles and must sit flush with the shell, with
            // only the small bevel of the moulding at the edges.
            float radius = CaseBevel + 0.1f * Millimetre;
            float lip = Math.Min(2.5f * Millimetre, size.Z * 0.2f);
            float backRim = size.Z - CaseWall * 2 - lip;
            var face = new Vector2(size.X, size.Y);
            var printed = face - new Vector2(1, 1) * (CaseBevel + 0.1f * Millimetre);
            bool metal = look.Kind == ShellKind.Metal;

            AddPart(model, "CaseBack", RoundedSlab(new Vector3(size.X, size.Y, CaseWall), radius, CaseBevel), shell, new Vector3(0, 0, -half + CaseWall / 2));
            AddPart(model, "CaseBackRim", RoundedFrame(face, radius, CaseWall, backRim), shell, new Vector3(0, 0, -half + CaseWall + backRim / 2));
            Face(model, "BackCover", ResourceKind.BackCover, printed, new Vector3(0, 0, -half - 0.0004f), new Vector3(0, 180, 0));
            // The spine is the strip that bends when the case opens: it turns on the back edge and lies flat behind the
            // case, as the real one does, instead of standing between the lid and the tray (user's report, 2026-12-12).
            var spineFold = new Node3D { Name = "SpineFold", Position = new Vector3(-size.X / 2, 0, -half) };
            model.AddChild(spineFold);
            var spineHolder = new Node3D { Name = "SpineHolder", Position = -spineFold.Position };
            spineFold.AddChild(spineHolder);
            Face(spineHolder, "Spine", ResourceKind.Spine, new Vector2(size.Z - CaseBevel * 2, size.Y - CaseBevel - 0.1f * Millimetre), new Vector3(-size.X / 2 - 0.0004f, 0, 0), new Vector3(0, -90, 0));
            if (FindArt(ResourceKind.Spine) is null)
                SpinePlaceholder(spineHolder, size, 0);
            leaves.Add((spineFold, -90));
            if (!metal)
                Sleeve(model, "BackSleeve", printed, new Vector3(0, 0, -half - 0.0008f), new Vector3(0, 180, 0));
            if (virtualCase && FindArt(ResourceKind.BackCover) is null)
            {
                if (template?.Background is { } backdrop)
                    Quad(model, "TemplateBackground", backdrop, face, new Vector3(0, 0, -half - 0.0006f), new Vector3(0, 180, 0), false);
                BackText(model, size, new Vector3(0, 0, -half - 0.0012f), template?.Text ?? Colors.Black);
            }
            float floor = -half + CaseWall;
            using (var inner = new QuadMesh { Size = face - new Vector2(CaseWall, CaseWall) * 2.4f })
                AddPart(model, "CaseTray", inner, tray, new Vector3(0, 0, floor + 0.0003f));
            // Two latches on the open edge hold the cover closed.
            foreach (float y in new[] { -0.3f, 0.3f })
            {
                using var latch = new BoxMesh { Size = new Vector3(1.6f * Millimetre, 9 * Millimetre, 2.2f * Millimetre) };
                AddPart(model, "CaseLatch", latch, moulding, new Vector3(size.X / 2 - CaseWall - 0.8f * Millimetre, size.Y * y, half - CaseWall - lip - 1.1f * Millimetre));
            }

            hinge = new Node3D { Name = "CaseHinge", Position = new Vector3(-size.X / 2, 0, 0) };
            model.AddChild(hinge);
            hingeAxis = Vector3.Up;
            hingeOpen = -165;
            AddPart(hinge, "CaseCover", RoundedSlab(new Vector3(size.X, size.Y, CaseWall), radius, CaseBevel), shell, new Vector3(size.X / 2, 0, half - CaseWall / 2));
            AddPart(hinge, "CaseCoverRim", RoundedFrame(face, radius, CaseWall, lip), shell, new Vector3(size.X / 2, 0, half - CaseWall - lip / 2));
            if (!Face(hinge, "FrontCover", ResourceKind.FrontCover, printed, new Vector3(size.X / 2, 0, half + 0.0004f), Vector3.Zero))
                FrontPlaceholder(hinge, printed, new Vector3(size.X / 2, 0, half + 0.0004f));
            if (!metal)
                Sleeve(hinge, "FrontSleeve", printed, new Vector3(size.X / 2, 0, half + 0.0008f), Vector3.Zero);
            Face(hinge, "Interior", ResourceKind.Interior, face * 0.92f, new Vector3(size.X / 2, 0, half - CaseWall - 0.0004f), new Vector3(0, 180, 0));
            if (look.Kind == ShellKind.Clear)
            {
                // The inside of a clear lid is lined in the tray's grey, so the open case does not show through.
                using var lining = new QuadMesh { Size = face - new Vector2(CaseWall, CaseWall) * 2 };
                AddPart(hinge, "CaseCoverLining", lining, tray, new Vector3(size.X / 2, 0, half - CaseWall - 0.0002f), new Vector3(0, 180, 0));
            }
            // Two clips at the outer corners of the cover hold the manual by its edge.
            float lidInner = half - CaseWall;
            foreach (float sign in new[] { -1f, 1f })
                ManualClip(hinge, new Vector3(size.X - CaseWall - 4 * Millimetre, sign * (size.Y / 2 - CaseWall - 9 * Millimetre), lidInner), moulding);
            // The manual lies on the inside of the cover with its front towards the disc, so it shows when the case opens.
            if (manual && format.Media != PhysicalMedia.None)
            {
                var booklet = AddManual(hinge, ManualSpec.Fit(new Vector2(size.X * 0.84f, size.Y * 0.86f)),
                    new Vector3(size.X / 2, 0, lidInner - ManualThickness / 2 - 0.1f * Millimetre), new Vector3(0, 180, 0));
                exits[booklet] = new Vector3(0, 0, -ExitDistance);
            }

            if (format.Media == PhysicalMedia.Disc)
            {
                // A PS2 case keeps a memory card holder above the disc; a GameCube case, the slot for a memory card.
                string console = PhysicalFormats.Fold(game.Platform);
                bool cube = format.Key.StartsWith("gamecube", StringComparison.Ordinal);
                bool cardHolder = cube || format.Key == "dvd-case" && console is "playstation2" or "ps2";
                var centre = Vector2.Zero;
                if (cardHolder)
                {
                    var holder = cube ? new Vector2(40, 46) * Millimetre : new Vector2(60, 42) * Millimetre;
                    float top = size.Y / 2 - CaseWall - 5 * Millimetre;
                    MemoryCardHolder(holder, new Vector3(0, top - holder.Y / 2, floor), moulding);
                    float discRadius = format.MediaWidth * Millimetre / 2 + 2.4f * Millimetre;
                    centre.Y = Math.Min(-size.Y * 0.08f, top - holder.Y - 2 * Millimetre - discRadius);
                }
                PlaceDiscs(model, format, size, floor, centre, tray, well: true, leafOpen: -140);
            }
            else if (format.Media != PhysicalMedia.None)
            {
                // Cartridges, cards and UMDs sit in a moulded pocket, where the real case keeps them.
                float spot = format.Key switch
                {
                    "ds-case" => -0.12f,
                    "3ds-case" => 0.08f,
                    "switch-case" => 0.16f,
                    "vita-case" => 0.18f,
                    _ => 0.03f
                };
                var centre = new Vector3(0, size.Y * spot, floor);
                var footprint = new Vector2(format.MediaWidth, format.MediaHeight) * Millimetre + new Vector2(CaseWall + 0.8f * Millimetre, CaseWall + 0.8f * Millimetre) * 2;
                float depth = format.MediaDepth * Millimetre;
                using (var pocketFloor = new QuadMesh { Size = footprint })
                    AddPart(model, "PocketFloor", pocketFloor, PlainMaterial(new Color("#" + look.Tray).Darkened(0.25f), 0.75f), centre + new Vector3(0, 0, 0.0005f));
                AddPart(model, "MediumPocket", RoundedFrame(footprint, format.Media == PhysicalMedia.Umd ? 9 * Millimetre : 1.5f * Millimetre, CaseWall, depth * 0.7f),
                    moulding, centre + new Vector3(0, 0, depth * 0.35f));
                // A thumb recess beside the pocket, moulded into the tray.
                AddPart(model, "PocketNotch", Ring(0, 4.5f * Millimetre, 9 * Millimetre, true, 32), PlainMaterial(new Color("#" + look.Tray).Darkened(0.3f), 0.8f),
                    centre + new Vector3(footprint.X / 2, 0, 0.0005f));
                if (format.Key == "ds-case")
                {
                    // North American DS cases also hold a Game Boy Advance cartridge above the card.
                    var slot = new Vector2(62, 38) * Millimetre;
                    AddPart(model, "GbaSlot", RoundedFrame(slot, 1.5f * Millimetre, CaseWall, 2 * Millimetre), moulding,
                        new Vector3(0, size.Y * 0.2f, floor + 1 * Millimetre));
                }
                AddMedium(format, 0, centre + new Vector3(0, 0, depth / 2 + 0.2f * Millimetre));
            }
            // Opened, the case is centred with both halves in view.
            openShift = new Vector3(size.X / 2, 0, 0);
        }

        // ---- Jewel cases (PlayStation and PC CDs): a clear lid and base, a black tray, the booklet under the lid ----
        // References: https://commons.wikimedia.org/wiki/File:Cd_jewel_case.jpg and, for the multi-disc case,
        // https://commons.wikimedia.org/wiki/File:Multiple_CD_case_1.jpg. One model serves every region (R4.2).
        void BuildJewel(Node3D root, PhysicalFormat format, Vector3 size)
        {
            var clear = ShellMaterial(new Color("#" + look.Shell), ShellKind.Clear, contrast);
            var tray = ShellMaterial(new Color("#" + look.Tray), ShellKind.Opaque, contrast);
            float half = size.Z / 2;
            float radius = 0.8f * Millimetre;
            var face = new Vector2(size.X, size.Y);
            AddPart(root, "CaseBack", RoundedSlab(new Vector3(size.X, size.Y, CaseWall), radius, 0.3f * Millimetre), clear, new Vector3(0, 0, -half + CaseWall / 2));
            AddPart(root, "CaseBackRim", RoundedFrame(face, radius, CaseWall, half - CaseWall), clear, new Vector3(0, 0, (-half + CaseWall) / 2));
            // The back inlay sits inside the clear base and is read through it; the spine is part of the inlay.
            Face(root, "BackCover", ResourceKind.BackCover, face * 0.96f, new Vector3(0, 0, -half + CaseWall + 0.0004f), new Vector3(0, 180, 0));
            Face(root, "Spine", ResourceKind.Spine, new Vector2(size.Z * 0.8f, size.Y * 0.96f), new Vector3(-size.X / 2 + CaseWall + 0.0004f, 0, 0), new Vector3(0, -90, 0));
            if (FindArt(ResourceKind.Spine) is null)
                SpinePlaceholder(root, size, CaseWall + 0.0002f);
            // The black tray rests on the inlay, a little narrower than the base, with cut-outs at its corners.
            const float trayThickness = 2.4f * Millimetre;
            float floor = -half + CaseWall + 0.2f * Millimetre + trayThickness;
            var trayFace = face - new Vector2(CaseWall, CaseWall) * 2.6f;
            AddPart(root, "CaseTray", RoundedSlab(new Vector3(trayFace.X, trayFace.Y, trayThickness), 0.6f * Millimetre, 0.3f * Millimetre), tray,
                new Vector3(CaseWall * 0.4f, 0, floor - trayThickness / 2));
            // Through the cut-outs the paper of the inlay shows: rounded triangles at the corners of the tray.
            var window = ShellMaterial(new Color("d6d3cb"), ShellKind.Paper, contrast);
            const float round = 2.5f * Millimetre, leg = 15 * Millimetre;
            var triangle = Arc(new Vector2(-round, -round), new Vector2(round, round), 0, Mathf.Pi / 2, 6)
                .Concat(Arc(new Vector2(-leg + round * 2.41f, -round), new Vector2(round, round), Mathf.Pi / 2, Mathf.Pi * 1.25f, 6))
                .Concat(Arc(new Vector2(-round, -leg + round * 2.41f), new Vector2(round, round), Mathf.Pi * 1.25f, Mathf.Pi * 2, 6)).ToArray();
            foreach (var (sx, sy) in new[] { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) })
            {
                var corner = new Vector2(trayFace.X / 2 - 5 * Millimetre, trayFace.Y / 2 - 5 * Millimetre);
                var cut = triangle.Select(point => new Vector2((corner.X + point.X) * sx, (corner.Y + point.Y) * sy)).ToArray();
                if (sx * sy < 0)
                    Array.Reverse(cut);
                AddPart(root, "TrayCutout", Prism(cut, 0.2f * Millimetre), window, new Vector3(CaseWall * 0.4f, 0, floor + 0.0002f));
            }
            // Two thumb recesses at the sides of the disc, moulded into the tray, where the fingers lift it by its edge.
            var recess = PlainMaterial(new Color("#" + look.Tray).Darkened(0.35f), 0.7f);
            float discRadius = format.MediaWidth * Millimetre / 2;
            foreach (float sign in new[] { -1f, 1f })
                AddPart(root, "TrayThumbRecess", Ring(0, 7 * Millimetre, 14 * Millimetre, true, 32), recess,
                    new Vector3(CaseWall * 0.4f + sign * (discRadius + 1.2f * Millimetre), 0, floor + 0.0003f));
            // The lid turns on two pins at the ends of the spine.
            foreach (float sign in new[] { -1f, 1f })
            {
                using var knuckle = new CylinderMesh { TopRadius = 2.2f * Millimetre, BottomRadius = 2.2f * Millimetre, Height = 7 * Millimetre, RadialSegments = 20 };
                AddPart(root, "HingeKnuckle", knuckle, clear, new Vector3(-size.X / 2 + 2.2f * Millimetre, sign * (size.Y / 2 - 4.5f * Millimetre), half - 2.4f * Millimetre));
            }

            hinge = new Node3D { Name = "CaseHinge", Position = new Vector3(-size.X / 2, 0, 0) };
            root.AddChild(hinge);
            hingeAxis = Vector3.Up;
            hingeOpen = -165;
            AddPart(hinge, "CaseCover", RoundedSlab(new Vector3(size.X, size.Y, CaseWall), radius, 0.3f * Millimetre), clear, new Vector3(size.X / 2, 0, half - CaseWall / 2));
            AddPart(hinge, "CaseCoverRim", RoundedFrame(face, radius, CaseWall, 3 * Millimetre), clear, new Vector3(size.X / 2, 0, half - CaseWall - 1.5f * Millimetre));
            // The manual is 120.6 mm square and sits right of the hinge strip, under the clear lid.
            float strip = Math.Max(4 * Millimetre, size.X - 120.6f * Millimetre - CaseWall * 2 - 1 * Millimetre);
            var bookletSize = new Vector2(Math.Min(120.6f * Millimetre, size.X - strip - CaseWall * 2), Math.Min(120.6f * Millimetre, size.Y - CaseWall * 2 - 1 * Millimetre));
            float bookletX = size.X - CaseWall - 0.6f * Millimetre - bookletSize.X / 2;
            // The front insert is the case's own: a printed sheet under the clear lid, with its inner page or plain paper
            // behind. It stays in place whether the game has a manual or not (R4.2). At the user's request (2026-12-12) it
            // covers the whole lid, the hinge strip included, without its moulded ribs: the inside no longer shows there.
            float bookletTop = half - CaseWall - 0.0003f;
            var coverSize = new Vector2(size.X - CaseWall * 2 - 0.6f * Millimetre, size.Y - CaseWall * 2 - 1 * Millimetre);
            var sheet = new Vector3(size.X / 2, 0, bookletTop);
            // A square insert scan stays whole against the open edge; its spine-side edge carries over the hinge strip.
            if (!Face(hinge, "FrontCover", ResourceKind.FrontCover, coverSize, sheet, Vector3.Zero, extendLeft: true))
                FrontPlaceholder(hinge, coverSize, sheet);
            else if (FindArt(ResourceKind.FrontCover)?.GetSize() is { X: > 0, Y: > 0 } pixels && pixels.X / pixels.Y < coverSize.X / coverSize.Y / 1.02f)
            {
                // The carried-over edge reads as the shade of the hinge strip, not as part of the print.
                float shadeWidth = coverSize.X - coverSize.Y * pixels.X / pixels.Y;
                using var shade = new QuadMesh { Size = new Vector2(shadeWidth, coverSize.Y) };
                AddPart(hinge, "HingeStripShade", shade, new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.03f, 0.03f, 0.04f, contrast ? 1 : 0.55f), Roughness = 0.35f,
                    Transparency = contrast ? BaseMaterial3D.TransparencyEnum.Disabled : BaseMaterial3D.TransparencyEnum.Alpha
                }, sheet + new Vector3(-coverSize.X / 2 + shadeWidth / 2, 0, 0.0002f));
            }
            if (!Face(hinge, "Interior", ResourceKind.Interior, coverSize, sheet - new Vector3(0, 0, 0.0016f), new Vector3(0, 180, 0)))
            {
                using var paper = new QuadMesh { Size = coverSize };
                AddPart(hinge, "BookletPaper", paper, ShellMaterial(new Color("f2f0ea"), ShellKind.Paper, contrast), sheet - new Vector3(0, 0, 0.0016f), new Vector3(0, 180, 0));
            }
            // The game's manual, when it has one, is a separate booklet behind the insert with its own covers from the
            // manual resource; it leaves the lid sideways, out from under the tabs, and the insert stays.
            float inner = bookletTop - 0.0022f;
            if (manual)
            {
                var room = bookletSize - new Vector2(1, 1) * Millimetre;
                var booklet = AddManual(hinge, ManualSpec.Fit(room), new Vector3(bookletX, 0, inner - 0.0003f - ManualThickness / 2), Vector3.Zero);
                exits[booklet] = new Vector3(size.X - bookletX + bookletSize.X / 2 + 0.04f, 0, -0.6f * Millimetre);
                inner -= ManualThickness + 0.0006f;
            }
            // Two tabs inside the lid, at its open edge, hold the insert and the manual.
            foreach (float sign in new[] { -1f, 1f })
            {
                using var tab = new BoxMesh { Size = new Vector3(3 * Millimetre, 14 * Millimetre, 1.2f * Millimetre) };
                AddPart(hinge, "BookletTab", tab, clear, new Vector3(size.X - CaseWall - 1.5f * Millimetre, sign * size.Y * 0.26f, inner - 0.6f * Millimetre - 0.0002f));
            }

            PlaceDiscs(root, format, size, floor, new Vector2(CaseWall * 0.4f, 0), tray, well: false, leafOpen: -140,
                lidTray: inner - 1.4f * Millimetre);
            openShift = new Vector3(size.X / 2, 0, 0);
        }

        // Discs of a case: the first on the base; with more, a leaf hinged on the spine holds one on each side, as the
        // multi-disc cases do (https://commons.wikimedia.org/wiki/File:Multiple_CD_case_1.jpg), and a fourth goes in the lid.
        // The disc under the leaf faces the first and shows when the case opens; the one on top of the leaf and the one in
        // the lid show when the leaf is laid back down on the base, which the extraction does before taking them out.
        void PlaceDiscs(Node3D root, PhysicalFormat format, Vector3 size, float floor, Vector2 centre, StandardMaterial3D material, bool well, float leafOpen,
            float? lidTray = null)
        {
            int count = assignment.MediaCount;
            float half = size.Z / 2;
            float radius = format.MediaWidth * Millimetre / 2;
            float rest = DiscSeat + format.MediaDepth * Millimetre / 2;
            DiscHub(root, new Vector3(centre.X, centre.Y, floor), material, flipped: false);
            if (well)
                AddPart(root, "DiscWell", Tube(radius + 0.8f * Millimetre, radius + 2.2f * Millimetre, 1.8f * Millimetre), material,
                    new Vector3(centre.X, centre.Y, floor + 0.9f * Millimetre));
            AddMedium(format, 0, new Vector3(centre.X, centre.Y, floor + rest), root);
            if (count < 2)
                return;
            // The leaf sits above the first disc with room for the hubs on both sides.
            const float leafThickness = 1.2f * Millimetre;
            const float leafDown = -6;
            float leafBottom = floor + HubHeight * 2 + 0.2f * Millimetre;
            var leaf = new Node3D { Name = "CaseLeaf", Position = new Vector3(-size.X / 2, 0, leafBottom + leafThickness / 2) };
            root.AddChild(leaf);
            leaves.Add((leaf, leafOpen));
            var leafFace = new Vector2(size.X, size.Y) - new Vector2(CaseWall + 0.6f * Millimetre, CaseWall + 0.6f * Millimetre) * 2;
            AddPart(leaf, "CaseLeafPlate", RoundedSlab(new Vector3(leafFace.X, leafFace.Y, leafThickness), 1 * Millimetre, 0.3f * Millimetre), material,
                new Vector3(size.X / 2, 0, 0));
            var onLeaf = new Vector2(size.X / 2 + centre.X, centre.Y);
            DiscHub(leaf, new Vector3(onLeaf.X, onLeaf.Y, -leafThickness / 2), material, flipped: true);
            AddMedium(format, 1, new Vector3(onLeaf.X, onLeaf.Y, -leafThickness / 2 - rest), leaf, flipped: true);
            if (count >= 3)
            {
                DiscHub(leaf, new Vector3(onLeaf.X, onLeaf.Y, leafThickness / 2), material, flipped: false);
                leafPoses[AddMedium(format, 2, new Vector3(onLeaf.X, onLeaf.Y, leafThickness / 2 + rest), leaf)] = leafDown;
            }
            if (count >= 4 && hinge is not null)
            {
                // The fourth disc sits on a thin tray fixed in the lid, in front of the booklet.
                float trayTop = lidTray ?? half - CaseWall - 0.0016f - ManualThickness - 0.4f * Millimetre;
                AddPart(hinge, "LidTray", RoundedSlab(new Vector3(leafFace.X, leafFace.Y, leafThickness), 1 * Millimetre, 0.3f * Millimetre), material,
                    new Vector3(size.X / 2, 0, trayTop - leafThickness / 2));
                DiscHub(hinge, new Vector3(onLeaf.X, onLeaf.Y, trayTop - leafThickness), material, flipped: true);
                leafPoses[AddMedium(format, 3, new Vector3(onLeaf.X, onLeaf.Y, trayTop - leafThickness - rest), hinge, flipped: true)] = leafDown;
            }
        }

        // The clip that holds the manual at a corner of the cover: a post with a tab over the paper.
        void ManualClip(Node3D parent, Vector3 innerPoint, StandardMaterial3D material)
        {
            float height = ManualThickness + 1 * Millimetre;
            using (var post = new BoxMesh { Size = new Vector3(2 * Millimetre, 9 * Millimetre, height) })
                AddPart(parent, "ManualClip", post, material, innerPoint + new Vector3(2 * Millimetre, 0, -height / 2));
            using (var tab = new BoxMesh { Size = new Vector3(6 * Millimetre, 9 * Millimetre, 0.8f * Millimetre) })
                AddPart(parent, "ManualClipTab", tab, material, innerPoint + new Vector3(-1 * Millimetre, 0, -height + 0.4f * Millimetre));
        }

        // The frame for a memory card above the disc, with a clip on each long side.
        void MemoryCardHolder(Vector2 holder, Vector3 floorPoint, StandardMaterial3D material)
        {
            AddPart(model, "MemoryCardHolder", RoundedFrame(holder, 1.5f * Millimetre, 1.6f * Millimetre, 3 * Millimetre), material,
                floorPoint + new Vector3(0, 0, 1.5f * Millimetre));
            foreach (float sign in new[] { -1f, 1f })
            {
                using var clip = new BoxMesh { Size = new Vector3(8 * Millimetre, 2.4f * Millimetre, 1 * Millimetre) };
                AddPart(model, "MemoryCardClip", clip, material, floorPoint + new Vector3(holder.X * 0.25f * sign, holder.Y / 2 - 1.6f * Millimetre, 3.2f * Millimetre));
            }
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
            for (int index = 1; FindNode<Node3D>(loaded, $"Medium{index}") is { } medium; index++)
            {
                medium.Visible = index <= assignment.MediaCount;
                if (!medium.Visible)
                    continue;
                // R7: each disc shows its own label.
                var discArt = DiscArt(index - 1);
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
            // Media of a box rise out of it; those of a case leave along the side they show.
            foreach (var (medium, home) in media)
                exits[medium] = flap ? new Vector3(0, size.Y / 2 + format.MediaHeight * Millimetre * 0.7f - home.Y, 0) : medium.Basis.Z * ExitDistance;
        }

        // ---- Cardboard boxes (N64, PC big box): hollow, the top flap opens on the back edge and tucks in at the front ----
        void BuildCardboard(PhysicalFormat format, Vector3 size)
        {
            var card = ShellMaterial(new Color("#" + look.Shell), ShellKind.Cardboard, contrast);
            var inner = ShellMaterial(new Color("#" + look.Tray), ShellKind.Cardboard, contrast);
            const float wall = 0.8f * Millimetre;
            hinge = CardboardShell(model, size, card, inner, wall);
            hingeAxis = Vector3.Right;
            hingeOpen = -115;

            // A folded cardboard insert holds the media upright in a slot: a block in front, one behind, the manual at the back.
            int count = Math.Max(1, assignment.MediaCount);
            float mediumDepth = format.MediaDepth * Millimetre;
            float gap = format.Media == PhysicalMedia.Disc ? 3 * Millimetre : 1 * Millimetre;
            float slot = count * mediumDepth + (count - 1) * gap + 2 * Millimetre;
            float frontInner = size.Z / 2 - wall, backInner = -size.Z / 2 + wall + ManualThickness + 1 * Millimetre;
            float slotFront = frontInner - 4 * Millimetre;
            float slotBack = Math.Max(backInner + 2 * Millimetre, slotFront - slot);
            slotFront = slotBack + slot;
            float insertHeight = format.Media == PhysicalMedia.Disc ? size.Y * 0.4f : size.Y * 0.45f;
            float insertY = -size.Y / 2 + wall + insertHeight / 2;
            var insertWidth = size.X - wall * 2.4f;
            using (var front = new BoxMesh { Size = new Vector3(insertWidth, insertHeight, frontInner - slotFront) })
                AddPart(model, "BoxInsert", front, inner, new Vector3(0, insertY, (frontInner + slotFront) / 2));
            using (var behind = new BoxMesh { Size = new Vector3(insertWidth, insertHeight, slotBack - backInner) })
                AddPart(model, "BoxInsertBack", behind, inner, new Vector3(0, insertY, (slotBack + backInner) / 2));
            using (var under = new BoxMesh { Size = new Vector3(insertWidth, 1 * Millimetre, slotFront - slotBack) })
                AddPart(model, "BoxInsertFloor", under, inner, new Vector3(0, insertY + insertHeight / 2 - 0.5f * Millimetre - (format.Media == PhysicalMedia.Disc ? 0 : insertHeight * 0.4f), (slotFront + slotBack) / 2));

            float mediumHeight = format.MediaHeight * Millimetre;
            // The media stand on the floor of the slot: deep for a cartridge, level with the insert for discs. Each rises
            // straight up out of its slot, clear of the open flap, before it goes to the centre.
            float slotFloor = insertY + insertHeight / 2 - (format.Media == PhysicalMedia.Disc ? 0 : insertHeight * 0.4f);
            // A tall cartridge (NES) sinks deeper so that it never rises above the closed box (2026-12-13).
            slotFloor = Math.Max(-size.Y / 2 + wall, Math.Min(slotFloor, size.Y / 2 - wall * 2 - mediumHeight - 1.5f * Millimetre));
            float lift = size.Y / 2 + mediumHeight / 2 + 0.2f;
            for (int index = 0; index < assignment.MediaCount; index++)
            {
                float z = slotBack + 1 * Millimetre + mediumDepth / 2 + index * (mediumDepth + gap);
                var rest = new Vector3(0, slotFloor + mediumHeight / 2 + 0.2f * Millimetre, z);
                exits[AddMedium(format, index, rest, upright: true)] = new Vector3(0, lift - rest.Y, 0);
            }
            if (manual)
            {
                var face = new Vector2(size.X * 0.9f, size.Y * 0.86f);
                var at = new Vector3(0, -size.Y * 0.04f, -size.Z / 2 + wall + ManualThickness / 2 + 0.3f * Millimetre);
                exits[AddManual(model, ManualSpec.Fit(face), at, Vector3.Zero)] = new Vector3(0, size.Y / 2 - at.Y + face.Y / 2 + 0.03f, 0);
            }
            openShift = Vector3.Zero;
        }

        // The cardboard of a box under <paramref name="parent"/>: walls, bottom, printed faces and the top flap with its tuck,
        // returned as the pivot that opens it (on the back edge, around +X).
        Node3D CardboardShell(Node3D parent, Vector3 size, StandardMaterial3D card, StandardMaterial3D inner, float wall)
        {
            // The walls are a frame stood upright: the frame's Z becomes the box's height.
            var walls = new Node3D { Name = "BoxWalls", RotationDegrees = new Vector3(-90, 0, 0) };
            parent.AddChild(walls);
            AddPart(walls, "BoxBody", RoundedFrame(new Vector2(size.X, size.Z), 0.6f * Millimetre, wall, size.Y - wall), card, new Vector3(0, 0, -wall / 2));
            using (var bottom = new BoxMesh { Size = new Vector3(size.X, wall, size.Z) })
                AddPart(parent, "BoxBottom", bottom, card, new Vector3(0, -size.Y / 2 + wall / 2, 0));
            var face = new Vector2(size.X, size.Y);
            if (!Face(parent, "FrontCover", ResourceKind.FrontCover, face, new Vector3(0, 0, size.Z / 2 + 0.0004f), Vector3.Zero))
                FrontPlaceholder(parent, face, new Vector3(0, 0, size.Z / 2 + 0.0004f));
            Face(parent, "BackCover", ResourceKind.BackCover, face, new Vector3(0, 0, -size.Z / 2 - 0.0004f), new Vector3(0, 180, 0));
            Face(parent, "Spine", ResourceKind.Spine, new Vector2(size.Z, size.Y), new Vector3(-size.X / 2 - 0.0004f, 0, 0), new Vector3(0, -90, 0));
            if (FindArt(ResourceKind.Spine) is null)
                SpinePlaceholder(parent, size, 0);
            var flap = new Node3D { Name = "BoxFlap", Position = new Vector3(0, size.Y / 2, -size.Z / 2) };
            parent.AddChild(flap);
            using (var lid = new BoxMesh { Size = new Vector3(size.X, wall, size.Z) })
                AddPart(flap, "BoxLid", lid, card, new Vector3(0, -wall / 2, size.Z / 2));
            // The tuck flap folds down inside the front wall.
            float tuck = Math.Min(18 * Millimetre, size.Y * 0.14f);
            using (var fold = new BoxMesh { Size = new Vector3(size.X - wall * 3, tuck, wall * 0.8f) })
                AddPart(flap, "BoxTuck", fold, inner, new Vector3(0, -wall - tuck / 2, size.Z - wall * 1.6f));
            return flap;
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

        Node3D AddMedium(PhysicalFormat format, int index, Vector3 rest, Node3D? parent = null, bool flipped = false, bool upright = false)
        {
            // An upright medium stands in its slot facing the front, as it lies flat facing the lid: both are its home pose.
            var holder = new Node3D { Name = $"Medium{index + 1}", Position = rest, RotationDegrees = flipped ? new Vector3(0, 180, 0) : Vector3.Zero };
            (parent ?? model).AddChild(holder);
            // R7: each disc of a multi-disc game shows its own label (disc 1's when it has none).
            var art = DiscArt(index);
            switch (format.Media)
            {
                case PhysicalMedia.Disc:
                    BuildDisc(holder, OpticalDisc.For(format, look), art);
                    break;
                case PhysicalMedia.Umd:
                    BuildUmd(holder, format, art);
                    break;
                default:
                    BuildCartridge(holder, format, art);
                    break;
            }
            media.Add((holder, rest));
            // By default a medium leaves its place off its hub or out of its pocket, along the side it shows.
            exits[holder] = holder.Basis.Z * ExitDistance;
            return holder;
        }

        // The universal optical disc: centre hole, clear hub with its stacking ring, printed label on top, the data side
        // below in the disc's finish (silver, or PlayStation black).
        void BuildDisc(Node3D holder, OpticalDisc disc, Texture2D? art)
        {
            float radius = disc.Diameter * Millimetre / 2, thickness = disc.Thickness * Millimetre;
            float hole = disc.Hole * Millimetre / 2, hub = disc.Clamp * Millimetre / 2, top = thickness / 2;
            bool black = disc.Finish == DiscFinish.Black;
            var data = DiscDataMaterial(disc.Finish, disc.Reflectivity, contrast);
            // A black disc is black polycarbonate right through: its edge and hub are dark too.
            var rim = black ? PlainMaterial(contrast ? Colors.White : new Color("141318"), 0.15f, 0.2f) : PlainMaterial(contrast ? Colors.White : new Color("cfd3d9"), 0.3f, 0.85f);
            using (var edge = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = thickness, RadialSegments = 96, CapTop = false, CapBottom = false })
                AddPart(holder, "Disc", edge, rim, Vector3.Zero, new Vector3(90, 0, 0));
            using (var bore = new CylinderMesh { TopRadius = hole, BottomRadius = hole, Height = thickness, RadialSegments = 32, CapTop = false, CapBottom = false })
                AddPart(holder, "DiscBore", bore, black ? rim : PlainMaterial(new Color("b9c0c8"), 0.3f), Vector3.Zero, new Vector3(90, 0, 0));
            var clear = black ? ShellMaterial(new Color("3a3640"), ShellKind.Translucent, contrast) : ShellMaterial(new Color("e8eef4"), ShellKind.Clear, contrast);
            AddPart(holder, "DiscHubTop", Ring(hole, hub, radius * 2, true), clear, new Vector3(0, 0, top));
            AddPart(holder, "DiscHubBottom", Ring(hole, hub, radius * 2, false), clear, new Vector3(0, 0, -top));
            // The stacking ring moulded around the hub, on the data side.
            AddPart(holder, "DiscStackRing", Tube(hub * 0.78f, hub * 0.84f, 0.25f * Millimetre, 48), clear, new Vector3(0, 0, -top - 0.12f * Millimetre));
            AddPart(holder, "DiscTop", Ring(hub, radius, radius * 2, true), black ? data : rim, new Vector3(0, 0, top));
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

        // A UMD (https://commons.wikimedia.org/wiki/File:UMD_front.JPG): a white shell with a round top and a flat base,
        // the label disc seen through the front window, the data side and a reading window at the back.
        void BuildUmd(Node3D holder, PhysicalFormat format, Texture2D? art)
        {
            var size = new Vector3(format.MediaWidth, format.MediaHeight, format.MediaDepth) * Millimetre;
            float corner = 4 * Millimetre, crown = size.X / 2;
            var arcCentre = new Vector2(0, size.Y / 2 - crown);
            var outline = Arc(new Vector2(size.X / 2 - corner, -size.Y / 2 + corner), new Vector2(corner, corner), -Mathf.Pi / 2, 0, 4)
                .Concat(Arc(arcCentre, new Vector2(crown, crown), 0, Mathf.Pi, 40).Skip(1))
                .Concat(Arc(new Vector2(-size.X / 2 + corner, -size.Y / 2 + corner), new Vector2(corner, corner), Mathf.Pi, Mathf.Pi * 1.5f, 4)).ToList();
            AddPart(holder, "UmdShell", Prism(outline, size.Z), ShellMaterial(new Color("#" + look.Medium), ShellKind.Opaque, contrast), Vector3.Zero);
            float window = 29.5f * Millimetre;
            var discAt = new Vector3(0, arcCentre.Y - 1 * Millimetre, 0);
            var silver = PlainMaterial(contrast ? Colors.White : new Color("c4cad2"), 0.25f, 0.8f);
            AddPart(holder, "UmdRim", Ring(window - 1.2f * Millimetre, window, window * 2, true, 72), silver, discAt + new Vector3(0, 0, size.Z / 2 + 0.0002f));
            if (art is not null && CircularLabel(art) is { } label)
                AddPart(holder, "CartridgeLabel", Ring(6 * Millimetre, window - 1.2f * Millimetre, window * 2, true, 72), PrintMaterial(label, transparent: true),
                    discAt + new Vector3(0, 0, size.Z / 2 + 0.0003f));
            else
            {
                AddPart(holder, "CartridgePrint", Ring(6 * Millimetre, window - 1.2f * Millimetre, window * 2, true, 72), PlainMaterial(new Color("eef0f2"), 0.55f),
                    discAt + new Vector3(0, 0, size.Z / 2 + 0.0003f));
                PrintedText(holder, "CartridgeTitle", game.Title, window * 1.3f, discAt + new Vector3(0, -window * 0.45f, size.Z / 2 + 0.0005f), Vector3.Zero,
                    new Color("1f232b"), 110, bold: true);
            }
            var data = contrast ? PlainMaterial(Colors.White, 0.4f) : new StandardMaterial3D { AlbedoTexture = DiscDataTexture(), Metallic = 0.9f, Roughness = 0.16f };
            AddPart(holder, "UmdDisc", Ring(6 * Millimetre, window, window * 2, false, 72), data, discAt + new Vector3(0, 0, -size.Z / 2 - 0.0002f));
            var dark = PlainMaterial(new Color("2a2d33"), 0.6f);
            using (var reader = new QuadMesh { Size = new Vector2(19, 20) * Millimetre })
                AddPart(holder, "UmdReadWindow", reader, PlainMaterial(new Color("8a9099", 0.85f), 0.2f, 0.4f),
                    discAt + new Vector3(size.X * 0.29f, 0, -size.Z / 2 - 0.0004f), new Vector3(0, 180, 0));
            foreach (float sign in new[] { -1f, 1f })
                AddPart(holder, "UmdHole", Ring(0, 1.6f * Millimetre, 3.2f * Millimetre, false, 20), dark,
                    new Vector3(sign * size.X * 0.27f, -size.Y / 2 + 5 * Millimetre, -size.Z / 2 - 0.0003f));
        }

        // A cartridge or game card in the outline of the real one: the N64's curved roof
        // (https://commons.wikimedia.org/wiki/File:N64-Game-Cartridge.jpg), the DS and 3DS cards with their cut corner and the
        // 3DS tab, the upright Switch card with its top ridge, the small Vita card. The retro cartridges (2026-12-13): the NES
        // block with its open connector end and ribbed back, the Super Nintendo with its narrower foot, the Neo Geo slab, the
        // Master System and Game Gear with their angled foot, the Genesis with its sloped shoulders and top grip, and the Game Boy
        // and Game Boy Advance carts with their grip ridges (the Advance one with its rounded top).
        void BuildCartridge(Node3D holder, PhysicalFormat format, Texture2D? art)
        {
            var size = new Vector3(format.MediaWidth, format.MediaHeight, format.MediaDepth) * Millimetre;
            float w = size.X / 2, h = size.Y / 2;
            string key = format.Key;
            bool n64 = key == "n64-box", ds = key is "ds-case" or "3ds-case", nx = key.StartsWith("switch", StringComparison.Ordinal);
            bool console = key is "nes-box" or "snes-box" or "neogeo-box" or "sms-case" or "genesis-case";
            bool handheld = key is "gameboy-box" or "gba-box" or "gamegear-box";
            // An outline from its four corners, counter-clockwise from the bottom left: a positive size rounds the corner,
            // a negative one cuts it straight.
            List<Vector2> Corners(float bottomLeft, float bottomRight, float topRight, float topLeft)
            {
                var points = new List<Vector2>();
                void Corner(Vector2 at, float size, float from)
                {
                    float r = Math.Abs(size) * Millimetre;
                    var inward = new Vector2(at.X > 0 ? -r : r, at.Y > 0 ? -r : r);
                    if (size > 0)
                        points.AddRange(Arc(at + inward, new Vector2(r, r), from, from + Mathf.Pi / 2, 6));
                    else if (size < 0)
                        points.AddRange(at.X * at.Y > 0 ? [at + new Vector2(0, inward.Y), at + new Vector2(inward.X, 0)] : [at + new Vector2(inward.X, 0), at + new Vector2(0, inward.Y)]);
                    else
                        points.Add(at);
                }
                Corner(new Vector2(-w, -h), bottomLeft, Mathf.Pi);
                Corner(new Vector2(w, -h), bottomRight, -Mathf.Pi / 2);
                Corner(new Vector2(w, h), topRight, 0);
                Corner(new Vector2(-w, h), topLeft, Mathf.Pi / 2);
                return points;
            }
            List<Vector2> outline;
            if (key == "snes-box")
            {
                // The foot that goes into the console is narrower than the body, with a step on each side.
                float foot = w - 5 * Millimetre, step = -h + size.Y * 0.3f, r = 1.5f * Millimetre;
                outline = [new(-foot, -h), new(foot, -h), new(foot, step), new(w, step + r)];
                outline.AddRange(Arc(new Vector2(w - 6 * Millimetre, h - 6 * Millimetre), new Vector2(6, 6) * Millimetre, 0, Mathf.Pi / 2, 8));
                outline.AddRange(Arc(new Vector2(-w + 6 * Millimetre, h - 6 * Millimetre), new Vector2(6, 6) * Millimetre, Mathf.Pi / 2, Mathf.Pi, 8));
                outline.AddRange([new(-w, step + r), new(-foot, step)]);
            }
            else if (console || handheld)
                outline = key switch
                {
                    "nes-box" => Corners(-2, -2, 1, 1),
                    "neogeo-box" => Corners(2, 2, 3, 3),
                    "sms-case" => Corners(-6, -6, 1.5f, 1.5f),
                    "genesis-case" => Corners(-3, -3, -9, -9),
                    "gba-box" => Corners(1, 1, 5, 5),
                    "gamegear-box" => Corners(-4, -4, 2, 2),
                    _ => Corners(1, 1, 1, 1)
                };
            else if (n64)
            {
                float chamfer = 3 * Millimetre, shoulder = -h + size.Y * 0.55f;
                outline = [new(w - chamfer, -h), new(w, -h + chamfer)];
                outline.AddRange(Arc(new Vector2(0, shoulder), new Vector2(w, h - shoulder), 0, Mathf.Pi, 32));
                outline.AddRange([new(-w, -h + chamfer), new(-w + chamfer, -h)]);
            }
            else if (ds || key == "vita-case")
            {
                float cut = (ds ? 3 : 2.2f) * Millimetre;
                outline = [new(-w, -h), new(w, -h), new(w, h - cut), new(w - cut, h), new(-w, h)];
            }
            else
                outline = [.. RoundedOutline(new Vector2(size.X, size.Y), (nx ? 2 : 1.2f) * Millimetre).Select(point => point.Point)];
            var body = ShellMaterial(new Color("#" + look.Medium), ShellKind.Opaque, contrast);
            AddPart(holder, "Cartridge", Prism(outline, size.Z), body, Vector3.Zero);
            float front = size.Z / 2;
            var recess = PlainMaterial(new Color("#" + look.Medium).Darkened(0.18f), 0.6f);

            var (labelSize, labelY) = key switch
            {
                _ when n64 => (new Vector2(size.X * 0.74f, size.Y * 0.5f), -size.Y * 0.04f),
                _ when nx => (new Vector2(size.X * 0.86f, size.Y * 0.62f), -size.Y * 0.08f),
                "nes-box" => (new Vector2(size.X * 0.82f, size.Y * 0.5f), size.Y * 0.2f),
                "snes-box" => (new Vector2(size.X * 0.76f, size.Y * 0.5f), size.Y * 0.12f),
                "neogeo-box" => (new Vector2(size.X * 0.86f, size.Y * 0.62f), size.Y * 0.1f),
                "sms-case" => (new Vector2(size.X * 0.8f, size.Y * 0.56f), size.Y * 0.12f),
                "genesis-case" => (new Vector2(size.X * 0.8f, size.Y * 0.5f), size.Y * 0.02f),
                "gameboy-box" => (new Vector2(size.X * 0.8f, size.Y * 0.56f), -size.Y * 0.06f),
                "gba-box" => (new Vector2(size.X * 0.8f, size.Y * 0.56f), size.Y * 0.02f),
                "gamegear-box" => (new Vector2(size.X * 0.8f, size.Y * 0.56f), -size.Y * 0.02f),
                _ => (new Vector2(size.X * 0.8f, size.Y * 0.64f), size.Y * 0.06f)
            };
            var labelAt = new Vector3(0, labelY, front + 0.0004f);
            // The label sits in a moulded recess slightly larger than itself.
            using (var bed = new QuadMesh { Size = labelSize + new Vector2(1.6f, 1.6f) * Millimetre })
                AddPart(holder, "CartridgeLabelRecess", bed, recess, labelAt - new Vector3(0, 0, 0.0002f));
            if (art is not null)
                Quad(holder, "CartridgeLabel", art, labelSize, labelAt, Vector3.Zero, false);
            else
                MediumPlaceholder(holder, labelSize, labelAt);

            var gold = PlainMaterial(new Color("c9a24a"), 0.3f, 0.9f);
            if (n64)
            {
                // The step across the top of the front, the grip lines on the back and the edge connector at the bottom.
                using (var step = new BoxMesh { Size = new Vector3(size.X * 0.78f, 0.8f * Millimetre, 0.6f * Millimetre) })
                    AddPart(holder, "CartridgeStep", step, recess, new Vector3(0, size.Y * 0.3f, front));
                for (int index = 0; index < 7; index++)
                {
                    using var mesh = new BoxMesh { Size = new Vector3(size.X * 0.6f, 1.2f * Millimetre, 0.8f * Millimetre) };
                    AddPart(holder, "CartridgeRidge", mesh, recess, new Vector3(0, -size.Y * 0.28f - index * 2.4f * Millimetre, -front));
                }
                using (var connector = new BoxMesh { Size = new Vector3(size.X * 0.8f, 0.6f * Millimetre, size.Z * 0.5f) })
                    AddPart(holder, "CartridgeConnector", connector, PlainMaterial(new Color("1d1f23"), 0.7f), new Vector3(0, -h + 0.2f * Millimetre, 0));
                using (var pins = new QuadMesh { Size = new Vector2(size.X * 0.74f, size.Z * 0.36f) })
                    AddPart(holder, "CartridgeContacts", pins, gold, new Vector3(0, -h - 0.15f * Millimetre, 0), new Vector3(90, 0, 0));
                return;
            }
            // Grip ridges moulded across a face: <paramref name="count"/> lines from <paramref name="top"/> downwards.
            void Ridges(string name, int count, float width, float top, float pitch, float z)
            {
                for (int index = 0; index < count; index++)
                {
                    using var mesh = new BoxMesh { Size = new Vector3(width, Math.Min(1.2f * Millimetre, pitch * 0.5f), 0.6f * Millimetre) };
                    AddPart(holder, name, mesh, recess, new Vector3(0, top - index * pitch, z));
                }
            }
            if (console)
            {
                switch (key)
                {
                    case "nes-box":
                        // The ribbed lower back and the step across the front under the label.
                        Ridges("CartridgeRidge", 9, size.X * 0.7f, -h + size.Y * 0.4f, 3 * Millimetre, -front);
                        using (var step = new BoxMesh { Size = new Vector3(size.X * 0.92f, 1 * Millimetre, 0.6f * Millimetre) })
                            AddPart(holder, "CartridgeStep", step, recess, new Vector3(0, -h + size.Y * 0.38f, front));
                        break;
                    case "genesis-case":
                    case "neogeo-box":
                        Ridges("CartridgeRidge", 6, size.X * 0.5f, h - 3 * Millimetre, 2.4f * Millimetre, front + 0.3f * Millimetre);
                        break;
                    case "snes-box":
                        Ridges("CartridgeRidge", 5, size.X * 0.6f, h - 4 * Millimetre, 2.2f * Millimetre, -front);
                        break;
                    default:
                        Ridges("CartridgeRidge", 4, size.X * 0.6f, -h + size.Y * 0.2f, 2.4f * Millimetre, front + 0.3f * Millimetre);
                        break;
                }
                // The connector end at the bottom: a dark opening with the board's gold edge inside.
                using (var mouth = new BoxMesh { Size = new Vector3(size.X * (key == "snes-box" ? 0.62f : 0.82f), 0.6f * Millimetre, size.Z * 0.56f) })
                    AddPart(holder, "CartridgeConnector", mouth, PlainMaterial(new Color("1d1f23"), 0.7f), new Vector3(0, -h + 0.2f * Millimetre, 0));
                using (var pins = new QuadMesh { Size = new Vector2(size.X * (key == "snes-box" ? 0.56f : 0.74f), size.Z * 0.2f) })
                    AddPart(holder, "CartridgeContacts", pins, gold, new Vector3(0, -h - 0.15f * Millimetre, 0), new Vector3(90, 0, 0));
                return;
            }
            if (handheld)
            {
                // The grip ridges across the top of the front and the arrow that shows which way it goes in.
                Ridges("CartridgeRidge", key == "gba-box" ? 2 : 4, size.X * 0.7f, h - 2 * Millimetre, 1.4f * Millimetre, front + 0.3f * Millimetre);
                var arrow = new[] { new Vector2(-1.4f, 0.7f), new Vector2(0, -0.7f), new Vector2(1.4f, 0.7f) }.Select(point => point * Millimetre).Reverse().ToArray();
                AddPart(holder, "CartridgeArrow", Prism(arrow, 0.2f * Millimetre), recess, new Vector3(0, -h + 2.4f * Millimetre, front + 0.0002f));
            }
            if (nx)
            {
                // The ridge across the top that a finger pulls on.
                using var lip = new BoxMesh { Size = new Vector3(size.X * 0.84f, 2.4f * Millimetre, 0.5f * Millimetre) };
                AddPart(holder, "CartridgeLip", lip, recess, new Vector3(0, h - 2.2f * Millimetre, front + 0.25f * Millimetre));
            }
            if (key == "3ds-case")
            {
                using var tab = new BoxMesh { Size = new Vector3(1.6f * Millimetre, 5 * Millimetre, size.Z * 0.6f) };
                AddPart(holder, "CartridgeTab", tab, body, new Vector3(w + 0.8f * Millimetre, h - 7 * Millimetre, 0));
            }
            if (ds)
            {
                // The arrow that shows which way the card goes in.
                var arrow = new[] { new Vector2(-1.6f, 0.8f), new Vector2(0, -0.8f), new Vector2(1.6f, 0.8f) }.Select(point => point * Millimetre).Reverse().ToArray();
                AddPart(holder, "CartridgeArrow", Prism(arrow, 0.2f * Millimetre), recess, new Vector3(0, -h + 2.6f * Millimetre, front + 0.0002f));
            }
            // The contacts on the back: at the bottom of DS and Vita cards, at the top of a Switch card.
            using var contacts = new QuadMesh { Size = new Vector2(size.X * 0.76f, size.Y * 0.12f) };
            AddPart(holder, "CartridgeContacts", contacts, gold, new Vector3(0, nx ? size.Y * 0.38f : -size.Y * 0.4f, -front - 0.0004f), new Vector3(0, 180, 0));
        }

        // The hub of a tray (https://commons.wikimedia.org/wiki/File:PlayStation_2_Game_Case_-_Inside.jpg): a ring the disc
        // rests on, the teeth that pass through its hole and the button in the middle that releases it.
        void DiscHub(Node3D parent, Vector3 surfacePoint, StandardMaterial3D material, bool flipped)
        {
            var hub = new Node3D { Name = "TrayHub", Position = surfacePoint, RotationDegrees = flipped ? new Vector3(0, 180, 0) : Vector3.Zero };
            parent.AddChild(hub);
            AddPart(hub, "TrayHubBase", Tube(7.8f * Millimetre, 14 * Millimetre, DiscSeat, 48), material, new Vector3(0, 0, DiscSeat / 2));
            for (int tooth = 0; tooth < 8; tooth++)
            {
                float angle = Mathf.Tau * tooth / 8;
                using var mesh = new BoxMesh { Size = new Vector3(1.6f * Millimetre, 2.6f * Millimetre, HubHeight) };
                AddPart(hub, "TrayHubTooth", mesh, material, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * 6 * Millimetre + new Vector3(0, 0, HubHeight / 2),
                    new Vector3(0, 0, Mathf.RadToDeg(angle) + 90));
            }
            using var button = new CylinderMesh { TopRadius = 3.6f * Millimetre, BottomRadius = 4 * Millimetre, Height = HubHeight * 0.8f, RadialSegments = 32 };
            AddPart(hub, "TrayHubButton", button, material, new Vector3(0, 0, HubHeight * 0.4f), new Vector3(90, 0, 0));
        }

        // The universal manual (square or rectangular, R4.2): a stapled booklet with card covers around a block of pages,
        // a rounded fold on its left edge (-X) with two staples, the front cover on +Z and the back cover on -Z. The front
        // is the manual's first page, or <paramref name="cover"/> until it loads; the back is its last page, or
        // <paramref name="back"/>. Without either, the front shows the provisional print and the back plain paper.
        Node3D AddManual(Node3D parent, ManualSpec spec, Vector3 position, Vector3 rotation, Texture2D? cover = null, Texture2D? back = null)
        {
            var node = manualNode = new Node3D { Name = "Manual", Position = position, RotationDegrees = rotation };
            parent.AddChild(node);
            var face = spec.Size;
            const float sheet = 0.22f * Millimetre;
            float pages = Math.Max(0.2f * Millimetre, spec.Thickness - sheet * 2);
            var paper = ShellMaterial(new Color("f4f2ee"), ShellKind.Paper, contrast);
            var edges = contrast ? paper : PageEdgeMaterial();
            // The pages stand back a little from the fore-edge of the covers, as a trimmed booklet's do.
            AddPart(node, "ManualBody", RoundedSlab(new Vector3(face.X - 0.8f * Millimetre, face.Y - 0.8f * Millimetre, pages), 0.4f * Millimetre), edges,
                new Vector3(-0.2f * Millimetre, 0, 0));
            var stock = ShellMaterial(new Color("f7f6f3"), ShellKind.Paper, contrast);
            foreach (float sign in new[] { -1f, 1f })
                AddPart(node, sign > 0 ? "ManualFrontSheet" : "ManualBackSheet", RoundedSlab(new Vector3(face.X, face.Y, sheet), 0.6f * Millimetre), stock,
                    new Vector3(0, 0, sign * (pages + sheet) / 2));
            // The fold: the cover wraps round the pages on the left edge.
            using (var fold = new CylinderMesh { TopRadius = spec.Thickness / 2, BottomRadius = spec.Thickness / 2, Height = face.Y, RadialSegments = 12 })
                AddPart(node, "ManualFold", fold, stock, new Vector3(-face.X / 2, 0, 0));
            var steel = PlainMaterial(contrast ? Colors.White : new Color("b8bdc4"), 0.3f, 0.9f);
            float staples = spec.Shape == ManualShape.Square ? 0.3f : 0.27f;
            foreach (float sign in new[] { -1f, 1f })
            {
                using var staple = new BoxMesh { Size = new Vector3(0.25f * Millimetre, 9 * Millimetre, spec.Thickness * 0.7f) };
                AddPart(node, "ManualStaple", staple, steel, new Vector3(-face.X / 2 - spec.Thickness / 2 - 0.05f * Millimetre, sign * face.Y * staples, 0));
            }
            var print = face - new Vector2(0.4f, 0.4f) * Millimetre;
            var front = new MeshInstance3D { Name = "ManualCover", Position = new Vector3(0, 0, spec.Thickness / 2 + 0.0003f), Visible = false };
            var rear = new MeshInstance3D { Name = "ManualBack", Position = new Vector3(0, 0, -spec.Thickness / 2 - 0.0003f), RotationDegrees = new Vector3(0, 180, 0), Visible = false };
            foreach (var surface in new[] { front, rear })
            {
                using var quad = new QuadMesh { Size = print };
                surface.Mesh = quad;
                node.AddChild(surface);
            }
            var placeholder = new Node3D { Name = "ManualPlaceholder" };
            node.AddChild(placeholder);
            void Show(MeshInstance3D surface, Texture2D texture)
            {
                surface.MaterialOverride = PrintMaterial(texture, fit: print);
                surface.Visible = true;
                if (surface == front)
                    placeholder.Visible = false;
            }
            if (cover is not null)
                Show(front, cover);
            else
                FrontPlaceholder(placeholder, print, new Vector3(0, 0, spec.Thickness / 2 + 0.0003f));
            if (back is not null)
                Show(rear, back);
            LoadManualPages(game.Id, (first, last) =>
            {
                if (!IsInstanceValid(node))
                    return;
                Show(front, first);
                if (last is not null)
                    Show(rear, last);
            });
            return node;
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

        // The name on the spine, sized to fit its depth and length so it never stands out of the case.
        void SpinePlaceholder(Node3D parent, Vector3 size, float inset)
        {
            float length = size.Y * 0.8f;
            float pixel = length / 1000;
            int fontSize = (int)Math.Clamp(size.Z * 0.5f / pixel, 16, 120);
            int fits = Math.Max(4, (int)(length / (fontSize * pixel * 0.56f)));
            string title = game.Title.Length > fits ? game.Title[..(fits - 1)].TrimEnd() + "…" : game.Title;
            var label = PrintedText(parent, "SpinePlaceholder", title, length, new Vector3(-size.X / 2 - 0.0003f + inset, 0, 0), new Vector3(0, -90, 90),
                contrast ? Colors.White : new Color("#" + look.Shell).Luminance > 0.5f && look.Kind != ShellKind.Clear ? new Color("1f232b") : new Color("f1f2f4"),
                fontSize);
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            label.VerticalAlignment = VerticalAlignment.Center;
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

        Texture2D? DiscArt(int disc)
        {
            if (!profile.Settings.Resources.Allows(LauncherInterface.Shelf, ResourceKind.Disc) && !profile.Settings.Resources.Allows(LauncherInterface.Xmb, ResourceKind.Disc))
                return null;
            if (!discArts.TryGetValue(disc, out var texture))
                discArts[disc] = texture = LoadPresentationArt(game.Id, ResourceKind.Disc, disc);
            return texture;
        }

        // Surfaces without artwork stay empty, as the physical object would without its insert.
        bool Face(Node3D parent, string name, ResourceKind kind, Vector2 faceSize, Vector3 position, Vector3 rotation, bool extendLeft = false)
        {
            if (FindArt(kind) is not { } texture)
                return false;
            using var mesh = new QuadMesh { Size = faceSize };
            // The artwork keeps its proportions: it is cropped to the surface, never stretched (R4.2).
            AddPart(parent, name, mesh, PrintMaterial(texture, fit: faceSize, extendLeft: extendLeft), position, rotation);
            return true;
        }
    }

    private static bool IsJewel(PhysicalFormat format) => format.Key is "cd-jewel" or "cd-jewel-multi";

    /// <summary>
    /// The first and last pages of a game's manual, read and decoded away from the main thread, for the covers of the
    /// booklet inside the case. The last page is null for a manual of one page.
    /// </summary>
    private void LoadManualPages(long gameId, Action<Texture2D, Texture2D?> loaded)
    {
        if (!_database.Resources.List(gameId).Any(resource => resource.Kind == ResourceKind.Manual && resource.Present))
            return;
        var database = _database;
        _ = Task.Run(() =>
        {
            try
            {
                using var manual = database.Resources.OpenManual(gameId, new WindowsPdfRenderer());
                if (manual?.ReadPage(0, 1024) is not { } page || DecodePresentationImage(page) is not { } first)
                    return;
                var last = manual.PageCount > 1 && manual.ReadPage(manual.PageCount - 1, 1024) is { } end ? DecodePresentationImage(end) : null;
                Callable.From(() =>
                {
                    using (first)
                    using (last)
                        loaded(ImageTexture.CreateFromImage(first), last is null ? null : ImageTexture.CreateFromImage(last));
                }).CallDeferred();
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                GD.Print($"Manual cover unavailable ({error.GetType().Name}).");
            }
        });
    }
}
