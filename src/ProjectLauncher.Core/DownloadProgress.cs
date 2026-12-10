namespace ProjectLauncher.Core;

/// <summary>
/// R14: the speed of a transfer over a short sliding window and the time it still needs. The amount is whatever the
/// transfer counts (bytes, or a fraction when only a percentage is known). Without enough samples it answers null:
/// a speed or a time left is never guessed.
/// </summary>
public sealed class TransferMeter
{
    private static readonly TimeSpan MinimumSpan = TimeSpan.FromSeconds(0.5);
    private readonly TimeSpan _window;
    private readonly Queue<(DateTimeOffset At, double Amount)> _samples = new();
    private readonly object _gate = new();

    public TransferMeter(TimeSpan? window = null) => _window = window ?? TimeSpan.FromSeconds(8);

    /// <summary>The amount transferred so far, measured at <paramref name="at"/>.</summary>
    public void Add(DateTimeOffset at, double amount)
    {
        lock (_gate)
        {
            // A transfer that starts over (the server sent the whole file again) measures afresh.
            if (_samples.Count > 0 && amount < _samples.Last().Amount)
                _samples.Clear();
            _samples.Enqueue((at, amount));
            while (_samples.Count > 2 && at - _samples.Peek().At > _window)
                _samples.Dequeue();
        }
    }

    public double Latest
    {
        get { lock (_gate) return _samples.Count == 0 ? 0 : _samples.Last().Amount; }
    }

    /// <summary>Amount per second over the window; null until half a second has been measured.</summary>
    public double? PerSecond
    {
        get
        {
            lock (_gate)
            {
                if (_samples.Count < 2)
                    return null;
                var (firstAt, first) = _samples.Peek();
                var (lastAt, last) = _samples.Last();
                TimeSpan span = lastAt - firstAt;
                return span < MinimumSpan ? null : Math.Max(0, last - first) / span.TotalSeconds;
            }
        }
    }

    /// <summary>Time left to reach <paramref name="total"/> at the measured speed; null when unknown or stalled.</summary>
    public TimeSpan? Remaining(double total)
    {
        double? rate = PerSecond;
        double latest = Latest;
        if (rate is not > 0 || total <= 0)
            return null;
        if (latest >= total)
            return TimeSpan.Zero;
        double seconds = (total - latest) / rate.Value;
        return seconds > TimeSpan.FromDays(7).TotalSeconds ? null : TimeSpan.FromSeconds(Math.Ceiling(seconds));
    }
}

public enum DownloadState { Active, Pending, Completed, Failed }

/// <summary>One download that is not a queued resource (songs and videos from YouTube), as the downloads screen shows it.</summary>
public sealed record DownloadActivityItem(string Id, string Kind, string Title, string Detail, DownloadState State, double? Fraction,
    TimeSpan? Remaining, string? Error, bool CanCancel, DateTimeOffset Updated, string? Picture = null);

/// <summary>
/// R14: the downloads that run outside the resource queue (YouTube songs, albums and videos) report here, so the
/// downloads screen lists them with the resource queue. Kept in memory: a finished download stays listed during the
/// session (the last <see cref="FinishedLimit"/>).
/// </summary>
public sealed class DownloadActivity(TimeProvider? clock = null)
{
    public const int FinishedLimit = 30;
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly List<Entry> _entries = [];
    private readonly object _gate = new();

    internal sealed class Entry(string id, string kind, string title, string? picture, CancellationTokenSource? cancel)
    {
        public readonly string Id = id;
        public readonly string Kind = kind;
        public readonly string Title = title;
        public readonly string? Picture = picture;
        public readonly CancellationTokenSource? Cancel = cancel;
        public readonly TransferMeter Meter = new();
        public string Detail = "";
        public DownloadState State = DownloadState.Active;
        public double? Fraction;
        public string? Error;
        public DateTimeOffset Updated;
    }

    public sealed class Handle
    {
        private readonly DownloadActivity _owner;
        private readonly Entry _entry;

        internal Handle(DownloadActivity owner, Entry entry)
        {
            _owner = owner;
            _entry = entry;
        }

        public string Id => _entry.Id;

        /// <summary>Progress from 0 to 1 and, optionally, what is being transferred now (for example the song of an album).</summary>
        public void Report(double fraction, string? detail = null) => _owner.Update(_entry, entry =>
        {
            if (entry.State != DownloadState.Active)
                return;
            entry.Fraction = Math.Clamp(fraction, 0, 1);
            entry.Meter.Add(_owner._clock.GetUtcNow(), entry.Fraction.Value);
            if (detail is not null)
                entry.Detail = detail;
        });

        public void Complete(string? detail = null) => _owner.Update(_entry, entry =>
        {
            entry.State = DownloadState.Completed;
            entry.Fraction = 1;
            if (detail is not null)
                entry.Detail = detail;
        });

        /// <summary>A cancelled download is dropped from the list; any other end is a failure with its message.</summary>
        public void Fail(string error, bool cancelled = false)
        {
            if (cancelled)
                _owner.Remove(_entry);
            else
                _owner.Update(_entry, entry =>
                {
                    entry.State = DownloadState.Failed;
                    entry.Error = error;
                });
        }
    }

    public Handle Start(string kind, string title, string detail = "", CancellationTokenSource? cancel = null, string? picture = null)
    {
        var entry = new Entry(Guid.NewGuid().ToString("N"), kind, title, picture, cancel) { Detail = detail, Updated = _clock.GetUtcNow() };
        lock (_gate)
            _entries.Add(entry);
        return new Handle(this, entry);
    }

    public IReadOnlyList<DownloadActivityItem> List()
    {
        lock (_gate)
            return _entries.Select(entry => new DownloadActivityItem(entry.Id, entry.Kind, entry.Title, entry.Detail, entry.State, entry.Fraction,
                entry.State == DownloadState.Active ? entry.Meter.Remaining(1) : null, entry.Error,
                entry.State == DownloadState.Active && entry.Cancel is { IsCancellationRequested: false }, entry.Updated, entry.Picture)).ToArray();
    }

    /// <summary>Cancels an active download (it then leaves the list) or forgets a finished one.</summary>
    public bool Cancel(string id)
    {
        Entry? entry;
        lock (_gate)
            entry = _entries.FirstOrDefault(item => item.Id == id);
        if (entry is null)
            return false;
        if (entry.State == DownloadState.Active)
        {
            if (entry.Cancel is null)
                return false;
            try { entry.Cancel.Cancel(); }
            catch (ObjectDisposedException) { }
        }
        Remove(entry);
        return true;
    }

    private void Remove(Entry entry)
    {
        lock (_gate)
            _entries.Remove(entry);
    }

    private void Update(Entry entry, Action<Entry> change)
    {
        lock (_gate)
        {
            change(entry);
            entry.Updated = _clock.GetUtcNow();
            var finished = _entries.Where(item => item.State is DownloadState.Completed or DownloadState.Failed).ToList();
            foreach (var old in finished.OrderBy(item => item.Updated).Take(Math.Max(0, finished.Count - FinishedLimit)))
                _entries.Remove(old);
        }
    }
}
