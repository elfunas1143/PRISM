using System.Numerics;
using ProjectLauncher.Core;
using Xunit;
using static ProjectLauncher.Tests.SyntheticDiscs;

namespace ProjectLauncher.Tests;

/// <summary>The record detection and extraction on drawn photos (cases 1–15, 27 and 28 of the vinyl search).</summary>
public sealed class VinylDetectionTests
{
    private static readonly Vector3 White = new(0.96f, 0.96f, 0.95f);

    /// <summary>With PROJECT_LAUNCHER_VINYL_DUMP set, the inputs and textures are written there to look at.</summary>
    private static void Dump(string name, RgbaImage input, DiscAnalysis analysis)
    {
        if (Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_VINYL_DUMP") is not { Length: > 0 } folder)
            return;
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, name + "-input.png"), PngCodec.Encode(input));
        foreach (var item in analysis.Extracted)
            File.WriteAllBytes(Path.Combine(folder, $"{name}-disc{item.Disc.Index}.png"), item.Png());
        File.WriteAllText(Path.Combine(folder, name + ".txt"), string.Join("\n", analysis.Discs.Select(disc =>
            $"{disc.Index} {disc.Kind} p={disc.VinylProbability:0.00} cov={disc.Coverage:0.00} err={disc.FitError:0.000} e={disc.Ellipse} label={disc.LabelRatio:0.00} hole={disc.HoleRatio:0.000} grooves={disc.Grooves} incomplete={disc.Incomplete} :: "
            + string.Join(" | ", disc.Evidence.Select(item => $"{item.English} ({item.Weight})")))));
    }

    private static DiscAnalysis Run(string name, RgbaImage image, DiscHints? hints = null)
    {
        Noise(image);
        var analysis = DiscDetector.Analyse(image, hints);
        Dump(name, image, analysis);
        return analysis;
    }

    private static void AssertNear(DiscEllipse expected, DiscEllipse found, float tolerance = 0.04f)
    {
        Assert.InRange(found.X, expected.X - expected.Major * tolerance, expected.X + expected.Major * tolerance);
        Assert.InRange(found.Y, expected.Y - expected.Major * tolerance, expected.Y + expected.Major * tolerance);
        Assert.InRange(found.Major, expected.Major * (1 - tolerance), expected.Major * (1 + tolerance));
        Assert.InRange(found.Minor, expected.Minor * (1 - tolerance), expected.Minor * (1 + tolerance));
    }

    private static DetectedDisc Single(DiscAnalysis analysis, DiscEllipse expected)
    {
        var disc = Assert.Single(analysis.Discs);
        AssertNear(expected, disc.Ellipse);
        return disc;
    }

    [Fact]
    public void BlackVinylOnWhite()
    {
        var image = Canvas(900, 900, White);
        var disc = new DiscEllipse(450, 450, 400, 400, 0);
        Vinyl(image, disc);
        var analysis = Run("01-black-white", image);
        var found = Single(analysis, disc);
        Assert.Equal(DiscKind.Vinyl, found.Kind);

        Assert.InRange(found.LabelRatio, 0.28f, 0.38f);
        var texture = Assert.Single(analysis.Extracted).Texture;
        Assert.Equal(512, texture.Width);
        // Transparent outside the record and in its hole, opaque on the vinyl.
        Assert.Equal(0, texture.Get(2, 2).A);
        Assert.Equal(0, texture.Get(256, 256).A);
        Assert.Equal(255, texture.Get(256, 60).A);
        Assert.True(texture.Get(256, 60).R < 80);
    }

    [Fact]
    public void BlackVinylOnDarkBackground()
    {
        var image = Canvas(1000, 800, new Vector3(0.22f, 0.2f, 0.2f), texture: true);
        var disc = new DiscEllipse(520, 400, 360, 360, 0);
        Vinyl(image, disc);
        var found = Single(Run("02-black-dark", image), disc);
        Assert.Equal(DiscKind.Vinyl, found.Kind);
    }

    [Theory]
    [InlineData(Surface.Solid, "03-solid")]
    [InlineData(Surface.Marbled, "04-marbled")]
    [InlineData(Surface.Splatter, "05-splatter")]
    public void ColouredVinyls(Surface surface, string name)
    {
        var image = Canvas(900, 900, new Vector3(0.9f, 0.9f, 0.86f));
        var disc = new DiscEllipse(450, 450, 380, 380, 0);
        Vinyl(image, disc, surface, new Vector3(0.75f, 0.12f, 0.15f));
        var found = Single(Run(name, image, new DiscHints(MusicFormat.Vinyl)), disc);
        Assert.Contains(found.Kind, new[] { DiscKind.Vinyl, DiscKind.PictureDisc });
        Assert.NotEqual(DiscConfidence.Invalid, DiscEvaluator.Evaluate(found, 100, true).Confidence);
    }

    [Fact]
    public void TransparentVinylIsKeptAndMarked()
    {
        var image = Canvas(900, 900, new Vector3(0.85f, 0.85f, 0.88f));
        var disc = new DiscEllipse(450, 450, 380, 380, 0);
        Vinyl(image, disc, Surface.Transparent, grooves: false);
        var found = Single(Run("06-transparent", image, new DiscHints(MusicFormat.Vinyl)), disc);
        Assert.DoesNotContain(found.Kind, new[] { DiscKind.Cd, DiscKind.Dvd, DiscKind.BluRay });
        Assert.True(found.Translucent);
    }

    [Fact]
    public void PictureDisc()
    {
        var image = Canvas(900, 900, White);
        var disc = new DiscEllipse(450, 450, 400, 400, 0);
        Vinyl(image, disc, Surface.Picture, label: 0, grooves: false);
        var found = Single(Run("07-picture", image, new DiscHints(MusicFormat.Vinyl, "Picture disc LP")), disc);
        Assert.Contains(found.Kind, new[] { DiscKind.PictureDisc, DiscKind.Vinyl });
    }

    [Fact]
    public void AngledVinylIsCorrected()
    {
        var image = Canvas(1100, 900, White);
        var disc = new DiscEllipse(550, 450, 420, 300, 0.35f);
        Vinyl(image, disc);
        var analysis = Run("08-angled", image);
        var found = Single(analysis, disc);
        Assert.InRange(found.Ellipse.Ratio, 0.66f, 0.76f);
        Assert.Equal(DiscKind.Vinyl, found.Kind);
        var extracted = Assert.Single(analysis.Extracted);
        Assert.Contains(extracted.Transformations, step => step.English.StartsWith("Perspective corrected"));
        // The frontal view is round again: the label measured on the texture is centred.
        var texture = extracted.Texture;
        int side = texture.Width;
        int step = (int)(side * 0.06f);
        Assert.True(texture.Get(side / 2 + step, side / 2 - step).R > 150, "the label is at the centre of the texture");
        Assert.True(texture.Get(side / 2 - step, side / 2 + step).R > 150);
    }

    [Fact]
    public void VinylNextToItsSleeve()
    {
        var image = Canvas(1400, 800, White);
        Sleeve(image, 60, 80, 700, 720);
        var disc = new DiscEllipse(1020, 400, 330, 330, 0);
        Vinyl(image, disc);
        var analysis = Run("09-with-sleeve", image, new DiscHints(MusicFormat.Vinyl));
        var found = Single(analysis, disc);
        Assert.Equal(DiscKind.Vinyl, found.Kind);
        Assert.False(found.Incomplete);
        Assert.Single(analysis.Extracted);
    }

    [Fact]
    public void SeveralSeparateRecords()
    {
        var image = Canvas(1500, 600, White);
        var discs = new[] { new DiscEllipse(260, 300, 220, 220, 0), new DiscEllipse(750, 300, 220, 220, 0), new DiscEllipse(1240, 300, 220, 220, 0) };
        Vinyl(image, discs[0]);
        Vinyl(image, discs[1], Surface.Solid, new Vector3(0.1f, 0.3f, 0.8f), seed: 7);
        Vinyl(image, discs[2], Surface.Solid, new Vector3(0.9f, 0.7f, 0.1f), seed: 9);
        var analysis = Run("10-several", image);
        Assert.Equal(3, analysis.Discs.Count);
        Assert.Equal(3, analysis.Extracted.Count);
        // Numbered left to right as seen, each with its own texture.
        for (int index = 0; index < 3; index++)
            AssertNear(discs[index], analysis.Discs[index].Ellipse);
    }

    [Fact]
    public void OverlappingRecords()
    {
        var image = Canvas(1300, 800, White);
        var under = new DiscEllipse(420, 400, 300, 300, 0);
        var top = new DiscEllipse(860, 400, 300, 300, 0);
        Vinyl(image, under, Surface.Solid, new Vector3(0.1f, 0.5f, 0.2f));
        Vinyl(image, top, seed: 8);
        var analysis = Run("11-overlap", image);
        Assert.Equal(2, analysis.Discs.Count);
        var hidden = analysis.Discs.Single(disc => Math.Abs(disc.Ellipse.X - under.X) < 30);
        var shown = analysis.Discs.Single(disc => Math.Abs(disc.Ellipse.X - top.X) < 30);
        Assert.True(hidden.Incomplete);
        Assert.False(shown.Incomplete);
        // The hidden record's texture leaves out the record on top of it.
        var texture = analysis.Extracted.Single(item => item.Disc == hidden).Texture;
        Assert.Equal(0, texture.Get(texture.Width - 20, texture.Height / 2).A);
    }

    [Fact]
    public void PartlyHiddenRecordIsIncomplete()
    {
        var image = Canvas(1000, 900, White);
        var disc = new DiscEllipse(560, 450, 380, 380, 0);
        Vinyl(image, disc);
        // A sleeve in front of the record's left side.
        Sleeve(image, 40, 30, 330, 870);
        var analysis = Run("12-hidden", image);
        var found = Assert.Single(analysis.Discs);
        Assert.True(found.Incomplete);
        Assert.Equal(DiscConfidence.Incomplete, DiscEvaluator.Evaluate(found, 100, true).Confidence);
        // The sleeve over its left side is not part of the texture; the rest of the record is.
        var extracted = Assert.Single(analysis.Extracted);
        var texture = extracted.Texture;
        Assert.Equal(0, texture.Get(20, texture.Height / 2).A);
        Assert.Equal(255, texture.Get(texture.Width - 30, texture.Height / 2).A);
        Assert.Contains(extracted.Transformations, step => step.English.StartsWith("Objects covering"));
    }

    [Fact]
    public void CdIsNeverAVinyl()
    {
        var image = Canvas(900, 900, White);
        var disc = new DiscEllipse(450, 450, 400, 400, 0);
        OpticalDisc(image, disc);
        var found = Single(Run("13-cd", image), disc);
        Assert.Equal(DiscKind.Cd, found.Kind);
        Assert.Equal(DiscConfidence.Invalid, DiscEvaluator.Evaluate(found, 100, true).Confidence);
    }

    [Fact]
    public void DvdIsNeverAVinyl()
    {
        var image = Canvas(900, 900, new Vector3(0.3f, 0.3f, 0.32f));
        var disc = new DiscEllipse(450, 450, 380, 380, 0);
        OpticalDisc(image, disc, printed: true);
        var found = Single(Run("14-dvd", image, new DiscHints(MusicFormat.Unknown, "Collector's edition DVD")), disc);
        Assert.Equal(DiscKind.Dvd, found.Kind);
        Assert.Equal(DiscConfidence.Invalid, DiscEvaluator.Evaluate(found, 100, true).Confidence);
    }

    [Fact]
    public void LabelAloneIsNotARecord()
    {
        var image = Canvas(800, 800, White);
        var disc = new DiscEllipse(400, 400, 380, 380, 0);
        LabelAlone(image, disc);
        var found = Single(Run("15-label", image), disc);
        Assert.Equal(DiscKind.LabelOnly, found.Kind);
        Assert.Equal(DiscConfidence.Invalid, DiscEvaluator.Evaluate(found, 100, true).Confidence);
    }

    [Fact]
    public void WorksOnTheCpuWithoutSegmentationModel()
    {
        // Cases 27 and 28: no GPU is ever asked for and no SAM 2 is installed; the detection runs as it is.
        Assert.Null(DiscDetector.Segmenter);
        var image = Canvas(600, 600, White);
        Vinyl(image, new DiscEllipse(300, 300, 260, 260, 0));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var analysis = Run("27-cpu", image);
        Assert.Single(analysis.Extracted);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void CancellationStopsTheAnalysis()
    {
        var image = Canvas(600, 600, White);
        Vinyl(image, new DiscEllipse(300, 300, 260, 260, 0));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => DiscDetector.Analyse(image, null, cancelled.Token));
    }

    [Fact]
    public void PngRoundTripAndFingerprints()
    {
        var image = Canvas(64, 48, new Vector3(0.2f, 0.5f, 0.7f));
        image.Set(3, 4, 255, 0, 0, 128);
        var decoded = PngCodec.Decode(PngCodec.Encode(image));
        Assert.Equal(image.Pixels, decoded.Pixels);
        var copy = image.Downscaled(32, out _);
        Assert.True(ImageFingerprint.Similar(ImageFingerprint.Perceptual(image), ImageFingerprint.Perceptual(copy)));
        Assert.Throws<InvalidDataException>(() => PngCodec.Decode(new byte[] { 1, 2, 3 }));
        Assert.Throws<InvalidDataException>(() => new RgbaImage(20000, 20000));
    }

    [Fact]
    public void EllipseFitRecoversItsShape()
    {
        var truth = new DiscEllipse(200, 150, 120, 70, 0.6f);
        var points = Enumerable.Range(0, 60).Select(index => truth.Map(MathF.Cos(index * 0.1f), MathF.Sin(index * 0.1f)))
            .Append(new Vector2(10, 10)).Append(new Vector2(390, 20)).ToArray();
        var (fit, _, _) = EllipseFit.Robust(points)!.Value;
        AssertNear(truth, fit, 0.01f);
        Assert.InRange(MathF.Abs(MathF.Sin(fit.Angle - truth.Angle)), 0, 0.02f);
    }
}
