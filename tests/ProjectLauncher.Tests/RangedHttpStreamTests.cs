using Xunit;
using System.Net;
using System.Net.Http.Headers;
using ProjectLauncher.Vlc;

namespace ProjectLauncher.Tests;

public sealed class RangedHttpStreamTests
{
    /// <summary>Answers like YouTube's audio servers for some clients: bounded ranges only, open-ended ones get 403.</summary>
    private sealed class BoundedRangeServer(byte[] content, int refusals = 0) : HttpMessageHandler
    {
        private int _refusals = refusals;
        public List<(long From, long To)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Send(request, cancellationToken));

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var range = request.Headers.Range?.Ranges.Single();
            if (range?.From is not { } from || range.To is not { } to || _refusals-- > 0)
                return new HttpResponseMessage(HttpStatusCode.Forbidden);
            Requests.Add((from, to));
            if (from >= content.Length)
                return new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable);
            long last = Math.Min(to, content.Length - 1);
            var body = new ByteArrayContent(content, (int)from, (int)(last - from + 1));
            body.Headers.ContentRange = new ContentRangeHeaderValue(from, last, content.Length);
            return new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = body };
        }
    }

    [Fact]
    public void StreamsAreReadAndSoughtInBoundedRanges()
    {
        var content = new byte[RangedHttpStream.ChunkSize * 2 + 1234];
        new Random(7).NextBytes(content);
        var server = new BoundedRangeServer(content);
        using var client = new HttpClient(server);
        using var stream = new RangedHttpStream($"https://media.example.test/audio?itag=251&clen={content.Length}", client);

        Assert.Equal(content.Length, stream.Length);
        Assert.Empty(server.Requests);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        Assert.Equal(content, copy.ToArray());
        Assert.All(server.Requests, request => Assert.True(request.To - request.From < RangedHttpStream.ChunkSize));
        Assert.Equal(3, server.Requests.Count);

        stream.Seek(RangedHttpStream.ChunkSize + 10, SeekOrigin.Begin);
        var part = new byte[16];
        Assert.Equal(16, stream.Read(part));
        Assert.Equal(content.AsSpan(RangedHttpStream.ChunkSize + 10, 16).ToArray(), part);
        Assert.Equal(0, stream.Read(new byte[8], 0, 0));
        stream.Seek(0, SeekOrigin.End);
        Assert.Equal(0, stream.Read(part));
    }

    [Fact]
    public void AFreshLinkRefusedForAMomentIsRetried()
    {
        var content = new byte[3000];
        new Random(5).NextBytes(content);
        using (var client = new HttpClient(new BoundedRangeServer(content, refusals: 2)))
        using (var stream = new RangedHttpStream($"https://media.example.test/audio?clen={content.Length}", client, retryDelay: TimeSpan.FromMilliseconds(1)))
        {
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            Assert.Equal(content, copy.ToArray());
        }
        using (var client = new HttpClient(new BoundedRangeServer(content, refusals: RangedHttpStream.Attempts)))
        using (var stream = new RangedHttpStream($"https://media.example.test/audio?clen={content.Length}", client, retryDelay: TimeSpan.FromMilliseconds(1)))
            Assert.Throws<HttpRequestException>(() => stream.Read(new byte[10], 0, 10));
    }

    [Theory]
    [InlineData("https://rr1.googlevideo.com/videoplayback?expire=1&ip=2806%3A2f0%3Aaba1%3A%3A5b1&itag=251", System.Net.Sockets.AddressFamily.InterNetworkV6)]
    [InlineData("https://rr1.googlevideo.com/videoplayback?ip=189.203.10.4&itag=140", System.Net.Sockets.AddressFamily.InterNetwork)]
    [InlineData("https://rr1.googlevideo.com/videoplayback?itag=140", null)]
    public void TheConnectionUsesTheLinksAddressFamily(string url, System.Net.Sockets.AddressFamily? family) =>
        Assert.Equal(family, RangedHttpStream.FamilyOf(new Uri(url)));

    [Fact]
    public void TheLengthComesFromTheFirstAnswerWhenTheLinkDoesNotSayIt()
    {
        var content = new byte[5000];
        new Random(3).NextBytes(content);
        using var client = new HttpClient(new BoundedRangeServer(content));
        using var stream = new RangedHttpStream("https://media.example.test/audio", client);
        Assert.Equal(5000, stream.Length);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        Assert.Equal(content, copy.ToArray());
    }
}
