using Godot;
using ProjectLauncher.Core;

/// <summary>The procedural or imported model of a game's physical format, shared by the inspection and the XMB presentation.</summary>
public partial class ProfilesScreen
{
    private sealed record PhysicalModel(Node3D Root, Vector3 Size, Node3D? Hinge, float HingeOpen, Vector3 HingeAxis,
        IReadOnlyList<(Node3D Node, Vector3 Home)> Media, Vector3 MediaOut, Vector3 OpenShift, string? File,
        AnimationPlayer? OpenAnimation, IReadOnlyDictionary<Node3D, AnimationPlayer> MediumAnimations);

    /// <summary>
    /// Builds the closed model of <paramref name="game"/> under <paramref name="parent"/>, centred on the origin, front on +Z
    /// and spine on -X, at 1 unit = 100 mm. Surfaces without artwork stay empty.
    /// </summary>
    private PhysicalModel BuildPhysicalModel(Node3D parent, string name, LauncherProfile profile, GameEntry game,
        PhysicalAssignment assignment, GameDetails details)
    {
        var model = new Node3D { Name = name };
        parent.AddChild(model);
        Node3D? hinge = null;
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
        if (format.Template is PhysicalTemplate.HingedCase or PhysicalTemplate.CardboardBox && LoadPhysicalModel(format, size) is var (loaded, path))
        {
            UseModel(loaded, format, size, contrast);
            modelFile = path;
        }
        else switch (format.Template)
        {
            case PhysicalTemplate.HingedCase:
            case PhysicalTemplate.VirtualCase:
                BuildCase(format, size, contrast);
                break;
            case PhysicalTemplate.CardboardBox:
                BuildCardboard(format, size, contrast);
                break;
            default:
                BuildCard(size, contrast);
                break;
        }
        return new PhysicalModel(model, size, hinge, hingeOpen, hingeAxis, media, mediaOut, openShift, modelFile, openAnimation, mediumAnimations);

        void BuildCase(PhysicalFormat format, Vector3 size, bool contrast)
        {
            bool jewel = format.Key.StartsWith("cd-jewel", StringComparison.Ordinal) || format.Key == "ps1-pal";
            bool virtualCase = format.Template == PhysicalTemplate.VirtualCase;
            // A virtual case may use a template from a community package: its colours and a background for the back.
            var template = virtualCase ? PackageTemplate("virtual-case") : null;
            var shell = PhysicalMaterial(virtualCase ? template?.Main ?? new Color("27486b") : jewel ? new Color(0.85f, 0.9f, 0.95f, 0.35f) : format.Key switch
            {
                "switch-case" => new Color("c8202a"),
                "3ds-case" => new Color("e8e8e6"),
                "steelbook" or "switch-steelbook" => new Color("a6abb3"),
                "bluray-game" or "ps3-case" => new Color("1f4fa8"),
                "gamecube-case" => new Color("1d1d1f"),
                _ => new Color("16171a")
            }, contrast, jewel ? 0.08f : 0.45f);
            if (format.Key is "steelbook" or "switch-steelbook") shell.Metallic = 0.85f;
            float half = size.Z / 2;
            var back = Box(model, "CaseBack", new Vector3(size.X, size.Y, half), new Vector3(0, 0, -half / 2), shell);
            Face(model, "BackCover", ResourceKind.BackCover, new Vector2(size.X, size.Y), new Vector3(0, 0, -half - 0.002f), new Vector3(0, 180, 0));
            Face(model, "Spine", ResourceKind.Spine, new Vector2(size.Z, size.Y), new Vector3(-size.X / 2 - 0.002f, 0, 0), new Vector3(0, -90, 0));
            if (virtualCase && FindArt(ResourceKind.BackCover) is null)
            {
                if (template?.Background is { } backdrop)
                    Quad(model, "TemplateBackground", backdrop, new Vector2(size.X, size.Y), new Vector3(0, 0, -half - 0.003f), new Vector3(0, 180, 0), false);
                BackText(model, size, new Vector3(0, 0, -half - 0.004f), template?.Text ?? Colors.Black);
            }
            _ = back;

            hinge = new Node3D { Name = "CaseHinge", Position = new Vector3(-size.X / 2, 0, 0) };
            model.AddChild(hinge);
            hingeAxis = Vector3.Up;
            hingeOpen = -165;
            Box(hinge, "CaseCover", new Vector3(size.X, size.Y, half), new Vector3(size.X / 2, 0, half / 2), shell);
            Face(hinge, "FrontCover", ResourceKind.FrontCover, new Vector2(size.X, size.Y), new Vector3(size.X / 2, 0, half + 0.002f), Vector3.Zero);
            Face(hinge, "Interior", ResourceKind.Interior, new Vector2(size.X * 0.94f, size.Y * 0.94f), new Vector3(size.X / 2, 0, -0.002f), new Vector3(0, 180, 0));

            int count = assignment.MediaCount;
            for (int index = 0; index < count; index++)
            {
                float step = count == 1 ? 0 : (index - (count - 1) / 2f) * Math.Min(0.16f, size.X * 0.5f / count);
                var rest = new Vector3(step, -step * 0.4f, 0.006f + index * (format.MediaDepth * Millimetre + 0.004f));
                AddMedium(format, index, rest, contrast);
            }
            // Opened, the case is centred with both halves in view and a disc comes forward towards the camera.
            openShift = new Vector3(size.X / 2, 0, 0);
            mediaOut = new Vector3(-size.X * 0.1f, 0, half + 0.55f);
        }

        // A GLB/glTF model that met the contract: its surfaces take the game's artwork or hide, and its pivots animate.
        void UseModel(Node3D loaded, PhysicalFormat format, Vector3 size, bool contrast)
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
                    surface.MaterialOverride = new StandardMaterial3D { AlbedoTexture = art, Roughness = 0.55f };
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
                        surface.MaterialOverride = new StandardMaterial3D
                        {
                            AlbedoTexture = art, Roughness = 0.55f, Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor
                        };
                }
                media.Add((medium, medium.Position));
                if (FileAnimation($"Medium{index}Extract") is { } extract)
                    mediumAnimations[medium] = extract;
            }
            openShift = flap ? Vector3.Zero : new Vector3(size.X / 2, 0, 0);
            mediaOut = flap ? new Vector3(0, size.Y / 2 + format.MediaHeight * Millimetre * 0.7f, 0.2f) : new Vector3(-size.X * 0.1f, 0, size.Z / 2 + 0.55f);
            _ = contrast;
        }

        void BuildCardboard(PhysicalFormat format, Vector3 size, bool contrast)
        {
            var card = PhysicalMaterial(new Color("d9d2c3"), contrast, 0.85f);
            Box(model, "BoxBody", new Vector3(size.X, size.Y - 0.01f, size.Z), new Vector3(0, -0.005f, 0), card);
            Face(model, "FrontCover", ResourceKind.FrontCover, new Vector2(size.X, size.Y), new Vector3(0, 0, size.Z / 2 + 0.002f), Vector3.Zero);
            Face(model, "BackCover", ResourceKind.BackCover, new Vector2(size.X, size.Y), new Vector3(0, 0, -size.Z / 2 - 0.002f), new Vector3(0, 180, 0));
            Face(model, "Spine", ResourceKind.Spine, new Vector2(size.Z, size.Y), new Vector3(-size.X / 2 - 0.002f, 0, 0), new Vector3(0, -90, 0));
            // The top flap turns on the back edge to show the cartridge standing inside.
            hinge = new Node3D { Name = "BoxFlap", Position = new Vector3(0, size.Y / 2, -size.Z / 2) };
            model.AddChild(hinge);
            hingeAxis = Vector3.Right;
            hingeOpen = -115;
            Box(hinge, "BoxLid", new Vector3(size.X, 0.01f, size.Z), new Vector3(0, 0, size.Z / 2), card);
            for (int index = 0; index < assignment.MediaCount; index++)
                AddMedium(format, index, new Vector3(0, size.Y / 2 - format.MediaHeight * Millimetre / 2 - 0.02f, 0), contrast);
            openShift = Vector3.Zero;
            mediaOut = new Vector3(0, size.Y / 2 + format.MediaHeight * Millimetre * 0.7f, 0.2f);
        }

        void BuildCard(Vector3 size, bool contrast)
        {
            var template = PackageTemplate("booklet");
            var paper = PhysicalMaterial(template?.Main ?? new Color("f2f0ea"), contrast, 0.7f);
            Box(model, "CardBody", size, Vector3.Zero, paper);
            Face(model, "FrontCover", ResourceKind.FrontCover, new Vector2(size.X, size.Y), new Vector3(0, 0, size.Z / 2 + 0.002f), Vector3.Zero);
            if (template?.Background is { } backdrop)
                Quad(model, "TemplateBackground", backdrop, new Vector2(size.X, size.Y), new Vector3(0, 0, -size.Z / 2 - 0.001f), new Vector3(0, 180, 0), false);
            BackText(model, size, new Vector3(0, 0, -size.Z / 2 - 0.002f), template?.Text ?? Colors.Black);
        }

        void AddMedium(PhysicalFormat format, int index, Vector3 rest, bool contrast)
        {
            var holder = new Node3D { Name = $"Medium{index + 1}", Position = rest };
            model.AddChild(holder);
            var art = FindArt(ResourceKind.Disc);
            if (format.Media == PhysicalMedia.Disc)
            {
                float radius = format.MediaWidth * Millimetre / 2;
                using var disc = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = format.MediaDepth * Millimetre, RadialSegments = 64 };
                using var silver = new StandardMaterial3D { AlbedoColor = contrast ? Colors.White : new Color("c9cdd3"), Metallic = 0.9f, Roughness = 0.18f };
                holder.AddChild(new MeshInstance3D { Name = "Disc", Mesh = disc, MaterialOverride = silver, RotationDegrees = new Vector3(90, 0, 0) });
                if (art is not null && CircularLabel(art) is { } label)
                    Quad(holder, "DiscLabel", label, new Vector2(radius * 2, radius * 2), new Vector3(0, 0, format.MediaDepth * Millimetre / 2 + 0.001f), Vector3.Zero, true);
            }
            else
            {
                var size = new Vector3(format.MediaWidth, format.MediaHeight, format.MediaDepth) * Millimetre;
                Box(holder, "Cartridge", size, Vector3.Zero, PhysicalMaterial(new Color("3a3c42"), contrast, 0.5f));
                if (art is not null)
                    Quad(holder, "CartridgeLabel", art, new Vector2(size.X * 0.82f, size.Y * 0.62f), new Vector3(0, size.Y * 0.1f, size.Z / 2 + 0.001f), Vector3.Zero, false);
            }
            media.Add((holder, rest));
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
        void Face(Node3D parent, string name, ResourceKind kind, Vector2 faceSize, Vector3 position, Vector3 rotation)
        {
            if (FindArt(kind) is { } texture)
                Quad(parent, name, texture, faceSize, position, rotation, false);
        }

    }
}
