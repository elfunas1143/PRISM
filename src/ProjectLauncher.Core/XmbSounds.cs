namespace ProjectLauncher.Core;

/// <summary>The moments the XMB has a sound for (R6-09).</summary>
public enum XmbSoundCue { Cursor, Category, Confirm, Back, Options, Launch, Error }

/// <summary>
/// The user's own copies of the original PS3 system sounds (D-PLAN-02): imported from a folder the user chooses into
/// <c>sounds/xmb</c> in the data folder, one file per cue, never versioned or distributed. Without them the XMB uses
/// its own synthesised sounds.
/// </summary>
public static class XmbSoundFiles
{
    public const long MaxBytes = 10 * 1024 * 1024;
    public static readonly string[] Extensions = [".wav", ".ogg", ".mp3"];

    /// <summary>The folder of the imported sounds inside the data folder.</summary>
    public static string Folder(string dataDirectory) => Path.Combine(dataDirectory, "sounds", "xmb");

    /// <summary>
    /// The cue a file name stands for, from the words in it: the PS3 names (snd_cursor, snd_decide, snd_cancel,
    /// snd_option, snd_system_ok, snd_system_ng, snd_category…) and plain ones (move, confirm, back, launch, error).
    /// </summary>
    public static XmbSoundCue? CueOf(string file)
    {
        string extension = Path.GetExtension(file).ToLowerInvariant();
        if (!Extensions.Contains(extension))
            return null;
        var words = Path.GetFileNameWithoutExtension(file).ToLowerInvariant()
            .Split(['_', '-', ' ', '.'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        string stem = Path.GetFileNameWithoutExtension(file);
        if (stem.All(char.IsLetter) && Enum.TryParse<XmbSoundCue>(stem, ignoreCase: true, out var named))
            return named;
        if (words.Overlaps(["ng", "error", "buzzer"]))
            return XmbSoundCue.Error;
        if (words.Overlaps(["launch", "start", "boot"]) || (words.Contains("system") && words.Contains("ok")))
            return XmbSoundCue.Launch;
        if (words.Overlaps(["category", "column"]))
            return XmbSoundCue.Category;
        if (words.Overlaps(["option", "options", "triangle"]))
            return XmbSoundCue.Options;
        if (words.Overlaps(["cancel", "back"]))
            return XmbSoundCue.Back;
        if (words.Overlaps(["decide", "confirm", "ok", "enter", "accept"]))
            return XmbSoundCue.Confirm;
        if (words.Overlaps(["cursor", "move", "select", "navigate"]))
            return XmbSoundCue.Cursor;
        return null;
    }

    /// <summary>The imported sound of each cue.</summary>
    public static IReadOnlyDictionary<XmbSoundCue, string> Installed(string folder)
    {
        var found = new Dictionary<XmbSoundCue, string>();
        if (!Directory.Exists(folder))
            return found;
        foreach (var cue in Enum.GetValues<XmbSoundCue>())
            foreach (string extension in Extensions)
            {
                string file = Path.Combine(folder, cue.ToString().ToLowerInvariant() + extension);
                if (File.Exists(file))
                {
                    found[cue] = file;
                    break;
                }
            }
        return found;
    }

    /// <summary>
    /// Copies the recognised sounds of <paramref name="source"/> (not its subfolders) into <paramref name="folder"/>,
    /// replacing the cue's previous file, and returns the cues imported. The first file of each cue wins.
    /// </summary>
    public static IReadOnlyList<XmbSoundCue> Import(string source, string folder)
    {
        if (!Directory.Exists(source))
            throw new DirectoryNotFoundException("The sound folder does not exist.");
        var chosen = new Dictionary<XmbSoundCue, string>();
        foreach (string file in Directory.EnumerateFiles(source).Order(StringComparer.OrdinalIgnoreCase))
        {
            if (CueOf(file) is not { } cue || chosen.ContainsKey(cue))
                continue;
            long length = new FileInfo(file).Length;
            if (length is > 0 and <= MaxBytes)
                chosen[cue] = file;
        }
        if (chosen.Count == 0)
            return [];
        Directory.CreateDirectory(folder);
        foreach (var (cue, file) in chosen)
        {
            foreach (string extension in Extensions)
                File.Delete(Path.Combine(folder, cue.ToString().ToLowerInvariant() + extension));
            File.Copy(file, Path.Combine(folder, cue.ToString().ToLowerInvariant() + Path.GetExtension(file).ToLowerInvariant()));
        }
        return [.. chosen.Keys.Order()];
    }

    /// <summary>Removes every imported sound; the XMB goes back to its own.</summary>
    public static void Clear(string folder)
    {
        foreach (var file in Installed(folder).Values)
            File.Delete(file);
    }
}
