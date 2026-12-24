using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The sample games of the tutorial (instrucción del usuario, 2026-12-24): with an empty library there was nothing to move
/// through, inspect or open. While a tutorial runs over an empty library, a few made-up games stand in it, with their own
/// drawn covers; they go away when it is finished or skipped. They are real entries of the library, so every step works as
/// it will with the user's games, recognized by their files, which live in a folder of their own in the launcher's data.
/// </summary>
public partial class ProfilesScreen
{
    private string TutorialFolder => Path.Combine(_dataDirectory, "tutorial-games");

    private bool IsTutorialSample(GameEntry game) => game.Location.StartsWith(TutorialFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private List<GameEntry> TutorialSamples(long profile) => [.. _library.ListAll(profile).Where(IsTutorialSample)];

    /// <summary>Before an interface is built: puts the samples when its tutorial is about to start with no games, or clears the ones left.</summary>
    private void PrepareTutorial(LauncherProfile active, LauncherInterface type)
    {
        bool running = _tutorial is { } run && run.Type == type;
        if (running || _tutorialRequest == type || !_store.HasCompletedTutorial(active.Id, type))
        {
            if (_library.CountByPlatform().Count == 0)
                AddTutorialSamples(active);
        }
        else
            RemoveTutorialSamples(active.Id);
    }

    private void AddTutorialSamples(LauncherProfile active)
    {
        (string Title, string Platform, GameSource Source, string Colour)[] samples =
        [
            (T("Aventura de ejemplo", "Sample adventure"), "Windows", GameSource.Windows, "#7b61ff"),
            (T("Carreras de ejemplo", "Sample racing"), "Windows", GameSource.Windows, "#ff7a59"),
            (T("Puzles de ejemplo", "Sample puzzles"), "Windows", GameSource.Windows, "#22b8a6"),
            (T("Rol de ejemplo", "Sample role-playing"), "PlayStation 2", GameSource.Rom, "#3d7bff"),
            (T("Plataformas de ejemplo", "Sample platformer"), "PlayStation 2", GameSource.Rom, "#f0b429"),
            (T("Lucha de ejemplo", "Sample fighting"), "PlayStation 2", GameSource.Rom, "#e5486f"),
            (T("Deportes de ejemplo", "Sample sports"), "GameCube", GameSource.Rom, "#5bbd4b"),
            (T("Misterio de ejemplo", "Sample mystery"), "GameCube", GameSource.Rom, "#9a4fd0")
        ];
        try
        {
            Directory.CreateDirectory(TutorialFolder);
            var files = samples.Select((sample, index) => Path.Combine(TutorialFolder, $"ejemplo-{index + 1}{(sample.Source == GameSource.Windows ? ".exe" : ".iso")}")).ToArray();
            foreach (string file in files.Where(file => !File.Exists(file)))
                File.WriteAllBytes(file, [0]);
            _library.ImportMany(samples.Select((sample, index) => new GameImport(sample.Source, files[index], sample.Platform, "", sample.Title)), searchDetails: false);
            using var emblem = PrismBrand.Emblem?.GetImage();
            if (emblem?.IsCompressed() == true)
                emblem.Decompress();
            emblem?.Convert(Image.Format.Rgba8);
            foreach (var game in TutorialSamples(active.Id))
            {
                var tint = new Color(samples[Array.FindIndex(files, file => file.Equals(game.Location, StringComparison.OrdinalIgnoreCase))].Colour);
                foreach (var (kind, size) in new[] { (ResourceKind.FrontCover, new Vector2I(400, 600)), (ResourceKind.Background, new Vector2I(960, 540)) })
                {
                    string picture = Path.Combine(TutorialFolder, $"{game.Id}-{kind}.png");
                    using (var drawn = TutorialPicture(size, tint, emblem))
                        drawn.SavePng(picture);
                    _database.Resources.Import(game.Id, kind, picture);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            // Without them the tutorial still explains every step.
            GD.PrintErr($"Tutorial samples: {error.Message}");
        }
    }

    /// <summary>A slanted wash of the game's colour with the emblem of PRISM in the middle.</summary>
    private static Image TutorialPicture(Vector2I size, Color tint, Image? emblem)
    {
        var picture = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgba8);
        Color light = tint.Lightened(0.18f), dark = tint.Darkened(0.62f);
        for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                float across = (x * 0.35f + y) / (size.X * 0.35f + size.Y);
                bool facet = (x + size.Y - y) % (size.X / 2) < size.X / 4;
                picture.SetPixel(x, y, light.Lerp(dark, across).Lightened(facet ? 0.05f : 0));
            }
        if (emblem is not null)
        {
            int side = Math.Min(size.X, size.Y) / 2;
            using var mark = (Image)emblem.Duplicate();
            mark.Resize(side, side * emblem.GetHeight() / emblem.GetWidth());
            picture.BlendRect(mark, new Rect2I(Vector2I.Zero, mark.GetSize()), (size - mark.GetSize()) / 2);
        }
        return picture;
    }

    /// <summary>Takes the samples out of the library; true when there were any.</summary>
    private bool RemoveTutorialSamples(long profile)
    {
        if (!Directory.Exists(TutorialFolder))
            return false;
        var samples = TutorialSamples(profile);
        foreach (var game in samples)
            _library.Remove(game.Id);
        try { Directory.Delete(TutorialFolder, recursive: true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { GD.PrintErr($"Tutorial samples: {error.Message}"); }
        return samples.Count > 0;
    }
}
