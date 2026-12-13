namespace ProjectLauncher.Core;

/// <summary>How the shell of a physical object is made, which decides its material.</summary>
public enum ShellKind
{
    /// <summary>Coloured plastic that lets no light through.</summary>
    Opaque,
    /// <summary>Tinted plastic that lets the tray and the insert show faintly.</summary>
    Translucent,
    /// <summary>Clear plastic: the insert and the tray are seen through it.</summary>
    Clear,
    /// <summary>Painted steel (SteelBook).</summary>
    Metal,
    Cardboard,
    Paper
}

/// <summary>
/// The look of a case: the colour of its plastic and how it is made. The same physical format is shared by several
/// consoles (a DVD case for PS2, Xbox 360 and Wii), but each console sells it in its own colour.
/// </summary>
/// <param name="Shell">Shell colour, hexadecimal without #.</param>
/// <param name="Tray">Colour of the inner tray that holds the media.</param>
/// <param name="Medium">Colour of a cartridge or of a UMD shell.</param>
/// <param name="Disc">The data side of its optical discs: silver, or the black of PlayStation discs.</param>
public sealed record PhysicalLook(string Shell, ShellKind Kind, string Tray, string Medium, DiscFinish Disc = DiscFinish.Silver);

/// <summary>The data side of an optical disc.</summary>
public enum DiscFinish
{
    /// <summary>Aluminium seen through clear polycarbonate, with the rainbow of the pits.</summary>
    Silver,
    /// <summary>Black-tinted polycarbonate (PlayStation): very dark, glossy, with a faint purple sheen.</summary>
    Black
}

public static class PhysicalLooks
{
    // Colours follow Wikipedia, Keep case (https://en.wikipedia.org/wiki/Keep_case), except where noted: the article
    // gives "lime green" for the original Xbox, whose retail cases were black; Switch cases are grey and Switch 2
    // cases red at the user's decision (2026-12-13). Tints are approximate: there is no published colour value. In tinted cases the inner tray is the same
    // plastic, a little deeper in colour (R4.1, references in docs/archive/redesign/R4.1.md).
    private static readonly PhysicalLook Black = new("17181b", ShellKind.Opaque, "121316", "3a3c42");

    public static PhysicalLook For(PhysicalFormat format, string platform, string region)
    {
        string console = PhysicalFormats.Fold(platform);
        string place = PhysicalFormats.Fold(region);
        bool pal = place is "europe" or "europa" or "eu" or "pal";
        return format.Key switch
        {
            // The jewel case serves PlayStation and PC; only PlayStation discs are black.
            // Saturn discs are black on the data side too; Dreamcast jewel cases have a light tray.
            "cd-jewel" or "cd-jewel-multi" => new("e4eaf0", ShellKind.Clear, Dreamcast(console) ? "d9dadc" : "1a1b1e", "c9cdd3",
                PlayStation(console) || console is "segasaturn" or "saturn" ? DiscFinish.Black : DiscFinish.Silver),
            "dvd-case" => console switch
            {
                "playstation2" or "ps2" => pal ? new("1d2d63", ShellKind.Opaque, "17224b", "c9cdd3") : Black,
                "xbox360" => new("5aa63a", ShellKind.Translucent, "4f9333", "c9cdd3"),
                "wii" => new("f3f3f1", ShellKind.Opaque, "f3f3f1", "c9cdd3"),
                "wiiu" => new("2a93c9", ShellKind.Opaque, "2a93c9", "c9cdd3"),
                _ => Black
            },
            "gamecube-case" => Black with { Medium = "c9cdd3" },
            "ps3-case" => new("eef1f4", ShellKind.Translucent, "eef1f4", "c9cdd3"),
            "bluray-game" => console switch
            {
                "xboxone" or "xboxseriesx" or "xboxseriess" or "xboxseries" or "xboxseriesxs" => new("2a8a3a", ShellKind.Translucent, "257a33", "c9cdd3"),
                _ => new("2453a0", ShellKind.Translucent, "1f4a90", "c9cdd3")
            },
            "ds-case" => Black with { Medium = "5b5e66" },
            "3ds-case" => new("eeeeec", ShellKind.Opaque, "eeeeec", "e3e5e8"),
            // User's decision (2026-12-13): Switch cases are grey and Switch 2 cases red, on the same model.
            "switch-case" => console is "nintendoswitch2" or "switch2" or "ns2"
                ? new("b8242b", ShellKind.Translucent, "a52027", "8e1c22")
                : new("8d9096", ShellKind.Translucent, "7c7f85", "2c2d31"),
            // Clear outside; inside, a grey tray and lid lining instead of seeing through (user's decision, 2026-12-13).
            "psp-case" => new("e4eaf0", ShellKind.Clear, "8f939a", "eceef0"),
            "vita-case" => new("2453a0", ShellKind.Opaque, "1f4a90", "2c2d31"),
            "n64-box" => new("d9d2c3", ShellKind.Cardboard, "e6e0d2", "8c8f96"),
            "nes-box" => new("d9d2c3", ShellKind.Cardboard, "e6e0d2", "8f9196"),
            "snes-box" => new("d9d2c3", ShellKind.Cardboard, "e6e0d2", "9a9ca3"),
            "neogeo-box" => new("d9d2c3", ShellKind.Cardboard, "e6e0d2", "2a2b2f"),
            "gameboy-box" => new("d9d2c3", ShellKind.Cardboard, "e6e0d2", console is "gameboycolor" or "gbc" or "nintendogameboycolor" ? "2c2d31" : "a9abae"),
            "gba-box" => new("d9d2c3", ShellKind.Cardboard, "e6e0d2", "4a4c52"),
            "gamegear-box" => new("d9d2c3", ShellKind.Cardboard, "e6e0d2", "2a2b2f"),
            "sms-case" or "genesis-case" => Black with { Medium = "2a2b2f" },
            "pc-bigbox" => new("d9d2c3", ShellKind.Cardboard, "e6e0d2", "c9cdd3"),
            PhysicalFormats.CodeCardKey => new("f2f0ea", ShellKind.Paper, "f2f0ea", "c9cdd3"),
            PhysicalFormats.VirtualCaseKey => new("27486b", ShellKind.Opaque, "1f3a57", "c9cdd3"),
            _ => Black
        };
    }

    private static bool Dreamcast(string console) => console is "dreamcast" or "segadreamcast" or "dc";

    private static bool PlayStation(string console) => console is "playstation" or "ps1" or "psx" or "psone" or "playstation1" or "sonyplaystation";
}
