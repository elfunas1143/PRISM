using System.Net;
using System.Net.Http.Headers;

namespace ProjectLauncher.Vlc;

/// <summary>
/// A seekable read-only view of an HTTPS resource fetched in bounded byte ranges, the way yt-dlp downloads.
/// YouTube's audio links refuse open-ended requests ("Range: bytes=0-") for some of its clients with HTTP 403, which is
/// how LibVLC's own HTTP access asks; LibVLC reads through this stream instead.
/// </summary>
public sealed class RangedHttpStream : Stream
{
    public const int ChunkSize = 1 << 20;
    private static readonly HttpClient SharedClient = CreateClient();
    private readonly HttpClient _client;
    private readonly Uri _uri;
    private readonly CancellationTokenSource _closing = new();
    private byte[] _chunk = [];
    private long _chunkStart = -1;
    private long _position;
    private long _length;

    public RangedHttpStream(string url, HttpClient? client = null, long length = 0)
    {
        _uri = new Uri(url);
        _client = client ?? SharedClient;
        _length = length > 0 ? length : LengthFromLink(_uri);
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.None, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        return client;
    }

    /// <summary>YouTube audio links carry their size in the "clen" parameter.</summary>
    private static long LengthFromLink(Uri uri)
    {
        foreach (string part in uri.Query.TrimStart('?').Split('&'))
            if (part.StartsWith("clen=", StringComparison.Ordinal) && long.TryParse(part[5..], out long size) && size > 0)
                return size;
        return 0;
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    /// <summary>The size of the resource; found with the first request when the link does not say it.</summary>
    public override long Length
    {
        get
        {
            if (_length == 0)
                Fill(0);
            return _length;
        }
    }

    public override long Position
    {
        get => _position;
        set => _position = Math.Max(0, value);
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (buffer.Length == 0 || (_length > 0 && _position >= _length))
            return 0;
        if (_chunkStart < 0 || _position < _chunkStart || _position >= _chunkStart + _chunk.Length)
            Fill(_position);
        int inside = (int)(_position - _chunkStart);
        int copied = Math.Min(buffer.Length, _chunk.Length - inside);
        if (copied <= 0)
            return 0;
        _chunk.AsSpan(inside, copied).CopyTo(buffer);
        _position += copied;
        return copied;
    }

    /// <summary>Fetches the bounded range starting at <paramref name="start"/>; retries once, as links can hiccup.</summary>
    private void Fill(long start)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, _uri);
                long end = start + ChunkSize - 1;
                if (_length > 0)
                    end = Math.Min(end, _length - 1);
                request.Headers.Range = new RangeHeaderValue(start, end);
                using var response = _client.Send(request, HttpCompletionOption.ResponseContentRead, _closing.Token);
                if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
                {
                    _chunk = [];
                    _chunkStart = start;
                    return;
                }
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentRange is { Length: { } total })
                    _length = total;
                using var body = response.Content.ReadAsStream(_closing.Token);
                using var copy = new MemoryStream();
                body.CopyTo(copy);
                _chunk = copy.ToArray();
                // A server that ignores the range sends everything from the start.
                _chunkStart = response.StatusCode == HttpStatusCode.PartialContent ? start : 0;
                if (_chunkStart == 0 && response.StatusCode == HttpStatusCode.OK && _length == 0)
                    _length = _chunk.Length;
                return;
            }
            catch (Exception) when (attempt == 0 && !_closing.IsCancellationRequested)
            {
            }
        }
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            _ => Length + offset
        };
        return _position;
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <summary>Stops a request in flight, so closing the media never waits for the network.</summary>
    public void Cancel() => _closing.Cancel();

    protected override void Dispose(bool disposing)
    {
        // Only cancelled, not disposed: LibVLC's reading thread may still ask once while the media closes.
        if (disposing)
            _closing.Cancel();
        base.Dispose(disposing);
    }
}
