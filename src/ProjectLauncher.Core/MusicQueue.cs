namespace ProjectLauncher.Core;

/// <summary>
/// The songs waiting to play. The order the user sees stays as added; shuffle keeps its own random order over the
/// same songs, so turning it off returns to the original order from the current song.
/// </summary>
public sealed class MusicQueue
{
    private readonly List<long> _tracks = [];
    private List<int> _order = [];
    private int _position = -1;
    private readonly Random _random;

    public MusicQueue(int? seed = null) => _random = seed is null ? new Random() : new Random(seed.Value);

    public IReadOnlyList<long> Tracks => _tracks;
    public bool Shuffle { get; private set; }
    public MusicRepeat Repeat { get; set; } = MusicRepeat.All;

    /// <summary>The index in <see cref="Tracks"/> of the current song, or -1.</summary>
    public int Current => _position < 0 || _position >= _order.Count ? -1 : _order[_position];
    public long? CurrentTrack => Current < 0 ? null : _tracks[Current];

    /// <summary>The songs in the order they will play, from the current one.</summary>
    public IReadOnlyList<long> Upcoming => _position < 0 ? [] : _order.Skip(_position).Select(index => _tracks[index]).ToArray();

    /// <summary>Replaces the queue and starts at <paramref name="start"/>.</summary>
    public void Play(IEnumerable<long> tracks, int start = 0)
    {
        _tracks.Clear();
        _tracks.AddRange(tracks);
        if (_tracks.Count == 0)
        {
            _order = [];
            _position = -1;
            return;
        }
        start = Math.Clamp(start, 0, _tracks.Count - 1);
        _order = Enumerable.Range(0, _tracks.Count).ToList();
        _position = start;
        if (Shuffle)
            Reshuffle(start);
    }

    public void SetShuffle(bool shuffle)
    {
        if (Shuffle == shuffle)
            return;
        Shuffle = shuffle;
        int current = Current;
        if (shuffle)
        {
            Reshuffle(current);
            return;
        }
        _order = Enumerable.Range(0, _tracks.Count).ToList();
        _position = current;
    }

    /// <summary>Adds songs at the end of the queue; with shuffle they join the remaining random order.</summary>
    public void Enqueue(IEnumerable<long> tracks)
    {
        foreach (long track in tracks)
        {
            _tracks.Add(track);
            int index = _tracks.Count - 1;
            if (Shuffle && _position >= 0)
                _order.Insert(_random.Next(_position + 1, _order.Count + 1), index);
            else
                _order.Add(index);
        }
        if (_position < 0 && _tracks.Count > 0)
            _position = 0;
    }

    /// <summary>Adds a song right after the current one.</summary>
    public void PlayNext(long track)
    {
        _tracks.Add(track);
        int index = _tracks.Count - 1;
        _order.Insert(_position < 0 ? 0 : _position + 1, index);
        if (_position < 0)
            _position = 0;
    }

    /// <summary>Moves to a song of <see cref="Tracks"/>.</summary>
    public void JumpTo(int index)
    {
        if (index < 0 || index >= _tracks.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        _position = _order.IndexOf(index);
    }

    /// <summary>Moves forward in the order of play, as <see cref="Upcoming"/> lists it (also when shuffled).</summary>
    public void JumpAhead(int songs)
    {
        if (_position < 0 || songs < 0 || _position + songs >= _order.Count)
            throw new ArgumentOutOfRangeException(nameof(songs));
        _position += songs;
    }

    /// <summary>
    /// The song after the current one. <paramref name="automatic"/> is true when a song ended by itself: repeat-one
    /// then plays it again, while a skip always moves on. Returns false at the end without repeat.
    /// </summary>
    public bool Next(bool automatic = false)
    {
        if (_position < 0)
            return false;
        if (automatic && Repeat == MusicRepeat.One)
            return true;
        if (_position + 1 < _order.Count)
        {
            _position++;
            return true;
        }
        if (Repeat == MusicRepeat.Off)
            return false;
        if (Shuffle)
            Reshuffle(-1);
        _position = 0;
        return true;
    }

    public bool Previous()
    {
        if (_position < 0)
            return false;
        if (_position > 0)
        {
            _position--;
            return true;
        }
        if (Repeat == MusicRepeat.Off)
            return false;
        _position = _order.Count - 1;
        return true;
    }

    /// <summary>Removes a song of <see cref="Tracks"/>; removing the current one moves to the next.</summary>
    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _tracks.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        int place = _order.IndexOf(index);
        _tracks.RemoveAt(index);
        _order.RemoveAt(place);
        for (int item = 0; item < _order.Count; item++)
            if (_order[item] > index)
                _order[item]--;
        if (_order.Count == 0)
            _position = -1;
        else if (place < _position || (place == _position && _position >= _order.Count))
            _position = Math.Max(0, Math.Min(_position - (place < _position ? 1 : 0), _order.Count - 1));
    }

    /// <summary>Removes a song that is still to come, counted in the order of play: 1 is the next one.</summary>
    public void RemoveAhead(int songs)
    {
        if (_position < 0 || songs < 1 || _position + songs >= _order.Count)
            throw new ArgumentOutOfRangeException(nameof(songs));
        RemoveAt(_order[_position + songs]);
    }

    public void Clear() => Play([]);

    private void Reshuffle(int first)
    {
        var rest = Enumerable.Range(0, _tracks.Count).Where(index => index != first).ToList();
        for (int index = rest.Count - 1; index > 0; index--)
        {
            int swap = _random.Next(index + 1);
            (rest[index], rest[swap]) = (rest[swap], rest[index]);
        }
        _order = first >= 0 ? [first, .. rest] : rest;
        _position = 0;
    }
}
