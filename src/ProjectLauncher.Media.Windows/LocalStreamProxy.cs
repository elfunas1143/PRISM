using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ProjectLauncher.Vlc;

/// <summary>
/// Serves YouTube links to LibVLC from 127.0.0.1. A video plays two links at once (picture and sound), which LibVLC
/// can only take as addresses; this local server reads the real links in bounded ranges with retries
/// (<see cref="RangedHttpStream"/>), since YouTube refuses the open-ended requests LibVLC makes itself and refuses a
/// freshly resolved link for a moment. It also measures the connection for the automatic quality.
/// </summary>
public sealed class LocalStreamProxy : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Dictionary<string, string> _links = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _closing = new();
    private readonly HttpClient? _client;
    private readonly Dictionary<string, double> _delivered = new(StringComparer.Ordinal);
    private double _bitsPerSecond;

    public LocalStreamProxy(HttpClient? client = null)
    {
        _client = client;
        _listener.Start();
        _ = Task.Run(AcceptAsync);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>The smoothed download speed of the links served, in bits per second; 0 before the first measure.</summary>
    public double BitsPerSecond { get { lock (_gate) return _bitsPerSecond; } }

    /// <summary>Makes a link reachable from LibVLC; returns the local address that serves it.</summary>
    public string Register(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Only HTTPS links are served.", nameof(url));
        string token = Guid.NewGuid().ToString("N");
        lock (_gate)
            _links[token] = url;
        return $"http://127.0.0.1:{Port}/s/{token}";
    }

    /// <summary>How far into a served link the player has already read, from 0 to 1.</summary>
    public double Delivered(string address)
    {
        lock (_gate)
            return _delivered.GetValueOrDefault(address[(address.LastIndexOf('/') + 1)..]);
    }

    /// <summary>Forgets every link served so far.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _links.Clear();
            _delivered.Clear();
        }
    }

    private void Measure(long bytes, TimeSpan elapsed)
    {
        // Only full chunks say something about the connection; the last small one mostly measures the round trip.
        if (bytes < RangedHttpStream.ChunkSize / 4 || elapsed <= TimeSpan.Zero)
            return;
        double sample = bytes * 8 / elapsed.TotalSeconds;
        lock (_gate)
            _bitsPerSecond = _bitsPerSecond <= 0 ? sample : _bitsPerSecond * 0.7 + sample * 0.3;
    }

    private async Task AcceptAsync()
    {
        while (!_closing.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_closing.Token).ConfigureAwait(false); }
            catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException or SocketException) { return; }
            _ = Task.Run(() => Serve(client));
        }
    }

    private void Serve(TcpClient client)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                using var network = client.GetStream();
                var request = ReadHeader(network);
                if (request is null)
                    return;
                var (method, path, range) = request.Value;
                string? url = null;
                if (path.StartsWith("/s/", StringComparison.Ordinal))
                    lock (_gate)
                        url = _links.GetValueOrDefault(path[3..]);
                if (url is null || method is not ("GET" or "HEAD"))
                {
                    Write(network, "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    return;
                }
                using var upstream = new RangedHttpStream(url, _client) { Measured = Measure };
                long length = upstream.Length;
                long start = Math.Max(0, range?.Start ?? 0);
                long end = Math.Min(length - 1, range?.End ?? length - 1);
                if (length <= 0 || start > end)
                {
                    Write(network, $"HTTP/1.1 416 Range Not Satisfiable\r\nContent-Range: bytes */{Math.Max(0, length)}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    return;
                }
                string type = MimeOf(url);
                var header = new StringBuilder();
                header.Append(range is null ? "HTTP/1.1 200 OK\r\n" : "HTTP/1.1 206 Partial Content\r\n");
                header.Append(CultureInfo.InvariantCulture, $"Content-Type: {type}\r\nAccept-Ranges: bytes\r\nContent-Length: {end - start + 1}\r\n");
                if (range is not null)
                    header.Append(CultureInfo.InvariantCulture, $"Content-Range: bytes {start}-{end}/{length}\r\n");
                header.Append("Connection: close\r\n\r\n");
                Write(network, header.ToString());
                if (method == "HEAD")
                    return;
                upstream.Position = start;
                var buffer = new byte[64 * 1024];
                long left = end - start + 1;
                while (left > 0 && !_closing.IsCancellationRequested)
                {
                    int read = upstream.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                    if (read <= 0)
                        break;
                    network.Write(buffer, 0, read);
                    left -= read;
                    lock (_gate)
                        _delivered[path[3..]] = (end + 1 - left) / (double)length;
                }
            }
            catch (Exception error) when (error is IOException or SocketException or HttpRequestException or ObjectDisposedException
                or InvalidOperationException or OperationCanceledException)
            {
                // LibVLC closes connections when it seeks; a failed link shows as an error in the player.
            }
        }
    }

    private static (string Method, string Path, (long Start, long? End)? Range)? ReadHeader(NetworkStream network)
    {
        var bytes = new List<byte>(1024);
        int previous = 0;
        while (bytes.Count < 16 * 1024)
        {
            int value = network.ReadByte();
            if (value < 0)
                return null;
            bytes.Add((byte)value);
            if (value == '\n' && previous == '\n')
                break;
            if (value != '\r')
                previous = value;
        }
        var lines = Encoding.ASCII.GetString(bytes.ToArray()).Split('\n', StringSplitOptions.TrimEntries);
        var first = lines[0].Split(' ');
        if (first.Length < 2)
            return null;
        (long, long?)? range = null;
        foreach (string line in lines.Skip(1))
            if (line.StartsWith("Range:", StringComparison.OrdinalIgnoreCase))
                range = ParseRange(line[6..].Trim());
        return (first[0], first[1], range);
    }

    /// <summary>Reads "bytes=start-" or "bytes=start-end"; other forms are served whole.</summary>
    public static (long Start, long? End)? ParseRange(string value)
    {
        if (!value.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
            return null;
        var parts = value[6..].Split(',')[0].Split('-');
        if (parts.Length != 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long start))
            return null;
        return (start, long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long end) && end >= start ? end : null);
    }

    private static string MimeOf(string url)
    {
        foreach (string part in new Uri(url).Query.TrimStart('?').Split('&'))
            if (part.StartsWith("mime=", StringComparison.Ordinal))
                return Uri.UnescapeDataString(part[5..]);
        return "application/octet-stream";
    }

    private static void Write(NetworkStream network, string text)
    {
        var bytes = Encoding.ASCII.GetBytes(text);
        network.Write(bytes, 0, bytes.Length);
    }

    public void Dispose()
    {
        _closing.Cancel();
        _listener.Stop();
    }
}
