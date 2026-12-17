using Godot;

/// <summary>
/// The random game widget (2026-12-16): the tile flicks through the artwork of several games, slowing down until it
/// stops on the chosen one, and confetti bursts out of both sides when it lands.
/// </summary>
public partial class GridTile
{
    private const double ShuffleFirstStep = 0.055;
    private const double ShuffleLastStep = 0.42;
    private const double ConfettiLife = 1.7;
    private static readonly Color[] ConfettiColours =
        [new("ff5c8a"), new("ffd23f"), new("3ec1d3"), new("7c6cf0"), new("2fbf71"), new("ff8a3d"), Colors.White];

    private sealed class Confetto
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public Vector2 Size;
        public Color Colour;
        public float Angle;
        public float Spin;
        public double Age;
    }

    private Texture2D?[] _shufflePictures = [];
    private string[] _shuffleTitles = [];
    private double[] _shuffleSteps = [];
    private string _shuffleLabel = "";
    private int _shuffleIndex = -1;
    private double _shuffleClock;
    private Action? _shuffleDone;
    private readonly List<Confetto> _confetti = [];
    private Control? _confettiLayer;

    /// <summary>True while the artwork is still changing: the widget ignores another confirmation meanwhile.</summary>
    public bool Shuffling => _shuffleIndex >= 0;

    /// <summary>The confetti still in the air (the controller regression waits for it).</summary>
    public int ConfettiCount => _confetti.Count;

    /// <summary>
    /// Shows each title in turn, the last one being the pick, each step a little longer than the one before.
    /// The artwork arrives through <see cref="SetShufflePicture"/> as the loader finds it.
    /// </summary>
    public void Shuffle(string[] titles, string label, bool reduceMotion, Action done)
    {
        if (titles.Length == 0)
            return;
        _shuffleTitles = titles;
        _shufflePictures = new Texture2D?[titles.Length];
        _shuffleLabel = label;
        _shuffleDone = done;
        _shuffleClock = 0;
        // Reduced motion goes straight to the pick, without the flicker or the confetti.
        int steps = reduceMotion ? 1 : titles.Length;
        _shuffleSteps = new double[steps];
        double growth = steps > 1 ? Math.Pow(ShuffleLastStep / ShuffleFirstStep, 1.0 / (steps - 1)) : 1;
        for (int index = 0; index < steps; index++)
            _shuffleSteps[index] = ShuffleFirstStep * Math.Pow(growth, index);
        _shuffleIndex = reduceMotion ? titles.Length - 1 : 0;
        if (reduceMotion)
        {
            ShowShuffleStep();
            FinishShuffle(burst: false);
            return;
        }
        ShowShuffleStep();
        SetProcess(true);
    }

    public void SetShufflePicture(int index, Texture2D? texture)
    {
        if (index < 0 || index >= _shufflePictures.Length || texture is null)
            return;
        _shufflePictures[index] = texture;
        if (index == _shuffleIndex || (!Shuffling && index == _shufflePictures.Length - 1))
        {
            Picture = texture;
            _face.QueueRedraw();
        }
    }

    private void ShowShuffleStep()
    {
        Picture = _shufflePictures[_shuffleIndex] ?? (_shuffleIndex == _shufflePictures.Length - 1 ? Picture : null);
        Lines = [_shuffleLabel, _shuffleTitles[_shuffleIndex]];
        _face.QueueRedraw();
    }

    /// <summary>Advances the flicker and the confetti; true while either still needs frames.</summary>
    private bool StepShuffle(double delta)
    {
        if (_shuffleIndex >= 0)
        {
            _shuffleClock += delta;
            while (_shuffleIndex >= 0 && _shuffleClock >= _shuffleSteps[Math.Min(_shuffleIndex, _shuffleSteps.Length - 1)])
            {
                _shuffleClock -= _shuffleSteps[Math.Min(_shuffleIndex, _shuffleSteps.Length - 1)];
                if (_shuffleIndex == _shuffleTitles.Length - 1)
                {
                    FinishShuffle(burst: true);
                    break;
                }
                _shuffleIndex++;
                ShowShuffleStep();
            }
        }
        if (_confetti.Count > 0)
        {
            float gravity = Mathf.Max(Size.Y, 120) * 3.4f;
            foreach (var piece in _confetti)
            {
                piece.Age += delta;
                piece.Velocity += new Vector2(-piece.Velocity.X * 1.4f, gravity) * (float)delta;
                piece.Position += piece.Velocity * (float)delta;
                piece.Angle += piece.Spin * (float)delta;
            }
            _confetti.RemoveAll(piece => piece.Age >= ConfettiLife);
            _confettiLayer?.QueueRedraw();
        }
        return _shuffleIndex >= 0 || _confetti.Count > 0;
    }

    private void FinishShuffle(bool burst)
    {
        _shuffleIndex = -1;
        if (burst)
            Burst();
        var done = _shuffleDone;
        _shuffleDone = null;
        done?.Invoke();
        _face.QueueRedraw();
    }

    /// <summary>Two sprays of confetti, one out of each side of the widget, rising and then falling.</summary>
    private void Burst()
    {
        if (_confettiLayer is null)
        {
            // Above the neighbouring tiles, so the confetti flies over them.
            _confettiLayer = new Control { Name = "Confetti", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 50 };
            _confettiLayer.Draw += DrawConfetti;
            AddChild(_confettiLayer);
        }
        _confettiLayer.Size = Size;
        float unit = Mathf.Max(Mathf.Min(Size.X, Size.Y), 80);
        foreach (int side in new[] { -1, 1 })
        {
            for (int index = 0; index < 36; index++)
            {
                float height = Size.Y * (float)GD.RandRange(0.2, 0.8);
                float speed = unit * (float)GD.RandRange(1.6, 3.6);
                float angle = Mathf.DegToRad((float)GD.RandRange(20, 75));
                _confetti.Add(new Confetto
                {
                    Position = new Vector2(side < 0 ? 0 : Size.X, height),
                    Velocity = new Vector2(side * Mathf.Cos(angle), -Mathf.Sin(angle)) * speed,
                    Size = new Vector2(unit * 0.05f, unit * 0.028f) * (float)GD.RandRange(0.8, 1.4),
                    Colour = ConfettiColours[GD.RandRange(0, ConfettiColours.Length - 1)],
                    Angle = (float)GD.RandRange(0, Mathf.Tau),
                    Spin = (float)GD.RandRange(-12, 12)
                });
            }
        }
        SetProcess(true);
    }

    private void DrawConfetti()
    {
        foreach (var piece in _confetti)
        {
            float fade = (float)Math.Clamp((ConfettiLife - piece.Age) / 0.45, 0, 1);
            _confettiLayer!.DrawSetTransform(piece.Position, piece.Angle, Vector2.One);
            _confettiLayer.DrawRect(new Rect2(-piece.Size / 2, piece.Size), new Color(piece.Colour, fade));
        }
        _confettiLayer?.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>A reused tile forgets the flicker and the confetti of the widget it showed before.</summary>
    private void ResetShuffle()
    {
        _shuffleIndex = -1;
        _shuffleDone = null;
        _shufflePictures = [];
        _shuffleTitles = [];
        _confetti.Clear();
        _confettiLayer?.QueueRedraw();
    }
}
