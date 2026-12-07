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

    private readonly TimeSpan _retryDelay;

    /// <param name="retryDelay">The wait before the first retry, growing with each one; half a second by default.</param>
    public RangedHttpStream(string url, HttpClient? client = null, long length = 0, TimeSpan? retryDelay = null)
    {
        _uri = new Uri(url);
        _client = client ?? SharedClient;
        _length = length > 0 ? length : LengthFromLink(_uri);
        _retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(500);
    }

    /// <summary>Reports each range fetched: its bytes and how long the request took, to measure the connection.</summary>
    public Action<long, TimeSpan>? Measured { get; set; }

    /// <summary>Attempts per range: a freshly resolved YouTube link answers 403 for about a second before it works.</summary>
    public const int Attempts = 6;

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.None,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectCallback = ConnectAsync
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        return client;
    }

    /// <summary>
    /// YouTube binds an audio link to the address that asked for it ("ip=" parameter): reaching the server over the
    /// other address family (IPv4 for an IPv6 link) is redirected or refused. The connection uses the link's family.
    /// </summary>
    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellation)
    {
        var family = FamilyOf(context.InitialRequestMessage.RequestUri);
        var addresses = await System.Net.Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellation).ConfigureAwait(false);
        var preferred = addresses.Where(address => family is null || address.AddressFamily == family).ToArray();
        if (preferred.Length == 0)
            preferred = addresses;
        Exception? last = null;
        foreach (var address in preferred)
        {
            var socket = new System.Net.Sockets.Socket(address.AddressFamily, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellation).ConfigureAwait(false);
                return new System.Net.Sockets.NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception error) when (error is System.Net.Sockets.SocketException or OperationCanceledException)
            {
                socket.Dispose();
                last = error;
                if (error is OperationCanceledException)
                    throw;
            }
        }
        throw last ?? new HttpRequestException($"No address for {context.DnsEndPoint.Host}.");
    }

    /// <summary>The address family of a YouTube link's "ip" parameter, or null when it has none.</summary>
    public static System.Net.Sockets.AddressFamily? FamilyOf(Uri? uri)
    {
        if (uri is null)
            return null;
        foreach (string part in uri.Query.TrimStart('?').Split('&'))
            if (part.StartsWith("ip=", StringComparison.Ordinal) && IPAddress.TryParse(Uri.UnescapeDataString(part[3..]), out var address))
                return address.AddressFamily;
        return null;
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

    /// <summary>
    /// Fetches the bounded range starting at <paramref name="start"/>. Failures are retried with a growing wait
    /// (about 7 seconds in all by default): YouTube refuses a link for a moment right after yt-dlp resolves it.
    /// </summary>
    private void Fill(long start)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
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
                Measured?.Invoke(_chunk.Length, clock.Elapsed);
                // A server that ignores the range sends everything from the start.
                _chunkStart = response.StatusCode == HttpStatusCode.PartialContent ? start : 0;
                if (_chunkStart == 0 && response.StatusCode == HttpStatusCode.OK && _length == 0)
                    _length = _chunk.Length;
                return;
            }
            catch (Exception) when (attempt < Attempts - 1 && !_closing.IsCancellationRequested)
            {
                _closing.Token.WaitHandle.WaitOne(_retryDelay * (attempt + 1));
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

/// <summary>
/// Hands a <see cref="RangedHttpStream"/> to LibVLC. Unlike LibVLCSharp's StreamMediaInput it starts from the first
/// byte on every open: LibVLC opens a custom input more than once while probing, and continuing where the previous
/// probe stopped made it read a WebM from the middle and take it for MPEG-PS.
/// </summary>
public sealed class RangedMediaInput(RangedHttpStream stream) : LibVLCSharp.Shared.MediaInput
{
    private readonly byte[] _buffer = new byte[64 * 1024];

    public override bool Open(out ulong size)
    {
        try
        {
            stream.Position = 0;
            long length = stream.Length;
            size = length > 0 ? (ulong)length : ulong.MaxValue;
            return true;
        }
        catch (Exception)
        {
            size = 0;
            return false;
        }
    }

    public override int Read(IntPtr buf, uint len)
    {
        try
        {
            int read = stream.Read(_buffer, 0, (int)Math.Min(len, (uint)_buffer.Length));
            System.Runtime.InteropServices.Marshal.Copy(_buffer, 0, buf, read);
            return read;
        }
        catch (Exception)
        {
            return -1;
        }
    }

    public override bool Seek(ulong offset)
    {
        try
        {
            stream.Position = (long)offset;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public override void Close() { }
}
