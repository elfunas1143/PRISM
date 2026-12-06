using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class CommonsArtworkTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-commons-test-");
    private const string Url = "https://upload.wikimedia.org/wikipedia/commons/a/a0/fixture.png";
    private static readonly byte[] Image = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aEe0AAAAASUVORK5CYII=");

    [Fact]
    public async Task SearchKeepsOnlyCc0CompatibleOriginalsOnTheExpectedHost()
    {
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Equal("commons.wikimedia.org", request.RequestUri!.Host);
            Assert.Contains("titles=File%3AFixture.png", request.RequestUri.Query);
            Assert.Contains("ProjectLauncher", request.Headers.UserAgent.ToString());
            return new StringContent(JsonSerializer.Serialize(new { query = new { pages = new[]
            {
                Page("Fixture.png", Url + "?utm_source=fixture"),
                Page("Other license.png", Url, license: "cc-by-sa-4.0"),
                Page("Wrong host.png", "https://example.test/fixture.png"),
                Page("Restricted.png", Url, restrictions: "trademark"),
                Page("SVG.svg", Url, mime: "image/svg+xml"),
                Page("Too large.png", Url, bytes: ResourceStore.MaxPresentationImageBytes + 1)
            } } }));
        }));
        var candidate = Assert.Single(await new CommonsArtwork(http).FindAsync("File:Fixture.png"));
        Assert.Equal("Fixture.png", candidate.Name);
        Assert.Equal(Url, candidate.Download.AbsoluteUri);
        Assert.Equal("https://commons.wikimedia.org/wiki/File:Fixture.png", candidate.Page.AbsoluteUri);
        Assert.Equal(Image.Length, candidate.Bytes);
    }

    [Fact]
    public async Task DownloadVerifiesTheSelectedRevisionAndKeepsItsSourceThroughBackup()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "data.sqlite"));
        var settings = new ProfileSettings(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid);
        long profile = database.Profiles.CreateAndActivate("Fixture", settings);
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/fixture", "Cloud", Title: "Fixture"));
        long game = Assert.Single(database.Library.ListPage().Entries).Id;
        var source = new Uri("https://commons.wikimedia.org/wiki/File:Fixture.png");
        var candidate = new CommonsArtworkCandidate("Fixture.png", ".png", new Uri(Url), source, Image.Length,
            Convert.ToHexString(SHA1.HashData(Image)));
        Assert.True(database.Downloads.EnqueueCommons(profile, game, ResourceKind.Icon, candidate, ready: false));
        using var wrong = new HttpClient(new Handler(_ => new ByteArrayContent(new byte[Image.Length])));
        await database.Downloads.RunBatchAsync(wrong);
        var queued = Assert.Single(database.Downloads.List(database.Profiles.GetActiveProfile()!));
        Assert.False(queued.Ready);
        Assert.False(queued.Failed);
        Assert.Equal(Image.Length, queued.TotalBytes);
        database.Downloads.RequestNow(profile, queued.Id);
        await database.Downloads.RunBatchAsync(wrong);
        Assert.True(Assert.Single(database.Downloads.List(database.Profiles.GetActiveProfile()!)).Failed);
        Assert.Empty(database.Resources.List(game));

        using var valid = new HttpClient(new Handler(request =>
        {
            Assert.Contains("ProjectLauncher", request.Headers.UserAgent.ToString());
            return new ByteArrayContent(Image);
        }));
        database.Downloads.RequestNow(profile, queued.Id);
        await database.Downloads.RunBatchAsync(valid);
        Assert.Empty(database.Downloads.List(database.Profiles.GetActiveProfile()!));
        Assert.Equal(source.AbsoluteUri, Assert.Single(database.Resources.List(game)).CommonsPage);
        Assert.Equal(Image, database.Resources.ReadPresentationImage(game, ResourceKind.Icon)!.Bytes);

        string backup = Path.Combine(_temp.FullName, "commons.plbackup");
        database.Backups.Export(backup);
        var restored = new LauncherDatabase(Path.Combine(_temp.FullName, "restored", "data.sqlite"));
        restored.Backups.Restore(backup);
        var restoredLink = Assert.Single(restored.Resources.List(game));
        Assert.False(restoredLink.Present);
        Assert.Equal(source.AbsoluteUri, restoredLink.CommonsPage);
    }

    private static object Page(string name, string url, string license = "cc0", string restrictions = "",
        string mime = "image/png", int? bytes = null) => new
    {
        title = "File:" + name,
        imageinfo = new[]
        {
            new
            {
                url, mime, size = bytes ?? Image.Length, sha1 = Convert.ToHexString(SHA1.HashData(Image)),
                extmetadata = new
                {
                    License = new { value = license }, Restrictions = new { value = restrictions },
                    LicenseUrl = new { value = "http://creativecommons.org/publicdomain/zero/1.0/deed.en" },
                    AttributionRequired = new { value = "false" }
                }
            }
        }
    };

    private sealed class Handler(Func<HttpRequestMessage, HttpContent> content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = content(request) });
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
