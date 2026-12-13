using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The three built-in turntables of the record cabinet (R9): a wooden hi-fi deck, a metal DJ deck and a suitcase
/// player with its lid open. They share one layout so the record, the arm and the camera work the same on each: a
/// 12-inch platter on the left, the arm pivoting at the back right, swinging 30° onto the record and dipping its
/// needle. Real proportions (about 450 × 350 mm); 1 unit = 100 mm.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The moving parts of a turntable: the platter turns, the arm swings (yaw) and its lift dips the needle.</summary>
    private sealed record TurntableParts(Node3D Deck, Node3D Platter, Node3D Arm, Node3D Lift, float Height);

    /// <summary>The arm's swing onto the record and the needle's dip, shared by every model.</summary>
    public const float TonearmPlay = -30f, TonearmDip = 1.2f;

    private static string TurntableName(TurntableStyle style, Func<string, string, string> t) => style switch
    {
        TurntableStyle.Dj => t("Tornamesa DJ metálica", "Metal DJ turntable"),
        TurntableStyle.Retro => t("Tocadiscos retro de maleta", "Retro suitcase player"),
        _ => t("Tornamesa clásica de madera", "Classic wooden turntable")
    };

    /// <summary>Builds a model with its base on <paramref name="baseCentre"/> (the cabinet top).</summary>
    private static TurntableParts BuildTurntableStyle(Node3D room, TurntableStyle style, Vector3 baseCentre, bool contrast)
    {
        var deck = new Node3D { Name = "ShelfTurntable", Position = baseCentre };
        deck.SetMeta("style", (int)style);
        room.AddChild(deck);
        StandardMaterial3D Matte(string color, float roughness = 0.6f) => PhysicalMaterial(new Color(color), contrast, roughness);
        StandardMaterial3D Metal(string color, float roughness = 0.25f)
        {
            var material = PhysicalMaterial(new Color(color), contrast, roughness);
            material.Metallic = contrast ? 0 : 0.85f;
            return material;
        }
        var silver = Metal("c4c8cf");
        var black = Matte("141518", 0.45f);
        float height;
        switch (style)
        {
            case TurntableStyle.Dj:
            {
                // A heavy metal deck: dark plinth, strobe dots on the platter's edge, pitch fader and start button.
                height = 0.48f;
                ShelfBox(deck, "TurntablePlinth", new Vector3(4.5f, height, 3.5f), new Vector3(0, height / 2, 0), Metal("2b2c31", 0.45f));
                foreach (var (x, z) in new[] { (-1.95f, -1.45f), (1.95f, -1.45f), (-1.95f, 1.45f), (1.95f, 1.45f) })
                    Cylinder(deck, "TurntableFoot", 0.22f, 0.12f, new Vector3(x, -0.06f, z), black);
                ShelfBox(deck, "TurntablePitchSlot", new Vector3(0.14f, 0.02f, 1.3f), new Vector3(1.95f, height + 0.01f, 0.75f), black);
                ShelfBox(deck, "TurntablePitchFader", new Vector3(0.3f, 0.08f, 0.16f), new Vector3(1.95f, height + 0.04f, 0.75f), silver);
                ShelfBox(deck, "TurntableStart", new Vector3(0.48f, 0.06f, 0.34f), new Vector3(-1.85f, height + 0.03f, 1.38f), Matte("3a3b40", 0.4f));
                var light = new StandardMaterial3D { AlbedoColor = new Color("ff4636"), EmissionEnabled = !contrast, Emission = new Color("ff4636"), EmissionEnergyMultiplier = 1.6f };
                Cylinder(deck, "TurntableTargetLight", 0.07f, 0.05f, new Vector3(-2.05f, height + 0.03f, -1.45f), light);
                break;
            }
            case TurntableStyle.Retro:
            {
                // A suitcase in red leatherette: speaker grille in front, handle, and the lid hinged open at the back.
                height = 0.9f;
                var leather = Matte("8a2f27", 0.85f);
                var lining = Matte("eadfc6", 0.9f);
                ShelfBox(deck, "TurntableCase", new Vector3(4.7f, height, 3.8f), new Vector3(0, height / 2, 0), leather);
                ShelfBox(deck, "TurntableTray", new Vector3(4.5f, 0.02f, 3.6f), new Vector3(0, height + 0.01f, 0), lining);
                ShelfBox(deck, "TurntableGrille", new Vector3(3.2f, 0.5f, 0.02f), new Vector3(0, height / 2, 1.91f), Matte("2a2523", 0.95f));
                ShelfBox(deck, "TurntableHandle", new Vector3(1.2f, 0.12f, 0.16f), new Vector3(0, height * 0.72f, 1.98f), Matte("3a2a20", 0.7f));
                foreach (float x in new[] { -2.3f, 2.3f })
                    ShelfBox(deck, "TurntableLatch", new Vector3(0.16f, 0.2f, 0.06f), new Vector3(x * 0.8f, height - 0.12f, 1.92f), silver);
                // Opened just past upright, so the lid stands against the wall without going into it.
                var hinge = new Node3D { Name = "TurntableLid", Position = new Vector3(0, height, -1.9f), RotationDegrees = new Vector3(-91, 0, 0) };
                deck.AddChild(hinge);
                ShelfBox(hinge, "TurntableLidShell", new Vector3(4.7f, 0.28f, 3.8f), new Vector3(0, 0.14f, 1.9f), leather);
                ShelfBox(hinge, "TurntableLidLining", new Vector3(4.5f, 0.02f, 3.6f), new Vector3(0, -0.01f, 1.9f), lining);
                break;
            }
            default:
            {
                // A hi-fi deck: walnut plinth, dark top plate, aluminium platter with a black mat, speed knob.
                height = 0.42f;
                ShelfBox(deck, "TurntablePlinth", new Vector3(4.5f, height - 0.04f, 3.5f), new Vector3(0, (height - 0.04f) / 2, 0), Matte("5b3a22", 0.5f));
                ShelfBox(deck, "TurntableTopPlate", new Vector3(4.42f, 0.04f, 3.42f), new Vector3(0, height - 0.02f, 0), Matte("1c1c1f", 0.35f));
                foreach (var (x, z) in new[] { (-1.95f, -1.45f), (1.95f, -1.45f), (-1.95f, 1.45f), (1.95f, 1.45f) })
                    Cylinder(deck, "TurntableFoot", 0.2f, 0.1f, new Vector3(x, -0.05f, z), silver);
                Cylinder(deck, "TurntableSpeedKnob", 0.16f, 0.1f, new Vector3(-1.9f, height + 0.05f, 1.35f), silver);
                break;
            }
        }
        // The platter and the record on it.
        float platterRadius = style == TurntableStyle.Retro ? 1.52f : 1.55f;
        var platter = new Node3D { Name = "ShelfPlatter", Position = new Vector3(-0.45f, height + 0.03f, style == TurntableStyle.Retro ? 0.1f : 0) };
        deck.AddChild(platter);
        Cylinder(platter, "ShelfPlatterDisc", platterRadius, 0.06f, Vector3.Zero, silver);
        Cylinder(platter, "ShelfPlatterMat", platterRadius - 0.04f, 0.012f, new Vector3(0, 0.036f, 0), style == TurntableStyle.Retro ? Matte("2b2b2b", 0.95f) : black);
        Cylinder(platter, "ShelfSpindle", 0.04f, 0.2f, new Vector3(0, 0.1f, 0), silver);
        if (style == TurntableStyle.Dj)
        {
            // Strobe dots along the edge turn with the platter.
            for (int dot = 0; dot < 36; dot++)
            {
                float angle = dot * Mathf.Tau / 36;
                ShelfBox(platter, "ShelfStrobe", new Vector3(0.05f, 0.03f, 0.05f), new Vector3(Mathf.Cos(angle) * (platterRadius + 0.005f), 0.015f, Mathf.Sin(angle) * (platterRadius + 0.005f)), silver);
            }
        }
        // The arm: base at the back right, a yaw pivot, a lift that dips the head, the head and its needle.
        float recordTop = height + 0.03f + 0.06f;
        var armBase = new Vector3(1.75f, recordTop + 0.18f, -1.25f);
        Cylinder(deck, "ShelfTonearmBase", 0.2f, armBase.Y - height, new Vector3(armBase.X, (armBase.Y + height) / 2, armBase.Z), silver);
        var arm = new Node3D { Name = "ShelfTonearm", Position = armBase };
        deck.AddChild(arm);
        var lift = new Node3D { Name = "ShelfTonearmLift" };
        arm.AddChild(lift);
        var tube = style == TurntableStyle.Dj ? Metal("8e939b", 0.3f) : silver;
        ShelfBox(lift, "ShelfTonearmTube", new Vector3(0.06f, 0.06f, 2.6f), new Vector3(0, 0, 1.3f), tube);
        ShelfBox(lift, "ShelfTonearmCounterweight", new Vector3(0.2f, 0.2f, 0.3f), new Vector3(0, 0, -0.25f), black);
        ShelfBox(lift, "ShelfTonearmHead", new Vector3(0.18f, 0.08f, 0.3f), new Vector3(0, -0.06f, 2.6f), style == TurntableStyle.Retro ? Matte("eadfc6") : black);
        Cylinder(lift, "ShelfNeedle", 0.015f, 0.06f, new Vector3(0, -0.12f, 2.68f), silver);
        ShelfBox(deck, "ShelfTonearmRest", new Vector3(0.12f, 0.14f, 0.12f), new Vector3(armBase.X, recordTop + 0.07f, armBase.Z + 2.1f), black);
        return new TurntableParts(deck, platter, arm, lift, height);
    }

    private static MeshInstance3D Cylinder(Node3D parent, string name, float radius, float height, Vector3 position, Material material)
    {
        using var mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 48 };
        var instance = new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, Position = position };
        parent.AddChild(instance);
        return instance;
    }
}
