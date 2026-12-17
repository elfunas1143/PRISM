using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The record cabinet of the Shelf: two compartments (soundtracks above, albums below) with the sleeves standing spine
/// out at their real 314 mm size, and the turntable on top (one of three models, R9). The selected sleeve comes all
/// the way out and floats in front of the cabinet, cover forward. Playing an album starts the music at once (R9-05.1)
/// while its sleeve leaves the compartment, the record slides onto the platter and the arm lowers its needle; the
/// platter turns while the music plays and the current sleeve stands beside the turntable. A new album swaps the
/// records with the same animation; a new song changes nothing (R9-05.2). The turntable follows the global player,
/// whichever screen started the music. 1 unit = 100 mm.
/// </summary>
public partial class ProfilesScreen
{
    private sealed class ShelfRecords
    {
        public const int Turntable = 0, Soundtracks = 1, Albums = 2;
        private const float CabinetWidth = 8f, CabinetHeight = 9f, CabinetDepth = 4f, Board = 0.1f;
        private const float SleeveThickness = 0.05f, FloatOut = 1.1f, FloatLift = 0.35f, SleeveTurn = -90f;
        private const float PlatterSpin = 1.8f;
        /// <summary>
        /// Where the turntable stands on the cabinet top, from its centre (2026-12-12): left enough to leave room for the
        /// sleeve on its stand at the right, and a little forward so its back (and the retro lid) keeps clear of the wall.
        /// </summary>
        private const float DeckX = -1.55f, DeckZ = 0.12f, StandX = 2.45f;

        private readonly ProfilesScreen _owner;
        private readonly bool _contrast, _reduceMotion;
        private Node3D? _cabinet, _sleeves, _platter, _arm, _lift, _current;
        private TurntableStyle _style;
        private int _lastRow = Soundtracks;
        private float _armTarget = float.NaN;
        private Tween? _armMove;
        private Vector3 _center;
        private IReadOnlyList<MusicAlbum>[] _albums = [[], []];
        private long _shownAlbum;
        private bool _shownPlaying;
        private Tween? _spin, _move;

        public ShelfRecords(ProfilesScreen owner, bool contrast, bool reduceMotion)
        {
            _owner = owner;
            _contrast = contrast;
            _reduceMotion = reduceMotion;
        }

        public int Row { get; set; } = Soundtracks;
        public int Column { get; set; }
        public Vector3 Center => _center;
        /// <summary>The centre of the turntable on the cabinet top.</summary>
        public Vector3 Deck => new(_center.X + DeckX, Top, _center.Z + DeckZ);
        public float Top => _center.Y + CabinetHeight / 2;
        public float Front => _center.Z + CabinetDepth / 2;

        public IReadOnlyList<MusicAlbum> Compartment(int row) => row is Soundtracks or Albums ? _albums[row - 1] : [];

        public MusicAlbum? Selected => Row is Soundtracks or Albums && Column >= 0 && Column < Compartment(Row).Count ? Compartment(Row)[Column] : null;

        public float CompartmentBottom(int row) => row == Soundtracks ? _center.Y + Board / 2 : _center.Y - CabinetHeight / 2 + Board;

        /// <summary>Builds the cabinet at <paramref name="center"/> with its compartments, labels and turntable.</summary>
        public void Build(Node3D room, Vector3 center, Material body, TurntableStyle style)
        {
            _center = center;
            _style = style;
            _albums = [_owner._database.Music.Albums(MusicSection.Soundtracks), _owner._database.Music.Albums(MusicSection.Albums)];
            Column = Math.Clamp(Column, 0, Math.Max(0, Compartment(Row).Count - 1));
            // The back panel carries the rest of the cabinet as its children.
            var cabinet = ShelfBox(room, "ShelfMusicCabinet", new Vector3(CabinetWidth, CabinetHeight, 0.08f), center - new Vector3(0, 0, CabinetDepth / 2 - 0.04f), body);
            _cabinet = cabinet;
            float z = CabinetDepth / 2 - 0.04f;
            foreach (var (name, x) in new[] { ("ShelfMusicLeft", -CabinetWidth / 2 + Board / 2), ("ShelfMusicRight", CabinetWidth / 2 - Board / 2) })
                ShelfBox(cabinet, name, new Vector3(Board, CabinetHeight, CabinetDepth), new Vector3(x, 0, z), body);
            ShelfBox(cabinet, "ShelfMusicTop", new Vector3(CabinetWidth, Board, CabinetDepth), new Vector3(0, CabinetHeight / 2 - Board / 2, z), body);
            ShelfBox(cabinet, "ShelfMusicBottom", new Vector3(CabinetWidth, Board, CabinetDepth), new Vector3(0, -CabinetHeight / 2 + Board / 2, z), body);
            ShelfBox(cabinet, "ShelfMusicMiddle", new Vector3(CabinetWidth, Board, CabinetDepth), new Vector3(0, 0, z), body);
            var engraving = _contrast ? Colors.White : new Color("e9dcc8");
            foreach (var (name, text, y) in new[]
            {
                ("ShelfMusicSoundtracksName", _owner.T("Bandas sonoras", "Soundtracks"), Board / 2),
                ("ShelfMusicAlbumsName", _owner.T("Álbumes", "Albums"), -CabinetHeight / 2 + Board / 2)
            })
                cabinet.AddChild(new Label3D
                {
                    Name = name, Text = text, FontSize = 30, PixelSize = 0.006f, OutlineSize = 0, Modulate = engraving,
                    Position = new Vector3(-CabinetWidth / 2 + 0.3f, y, CabinetDepth - 0.04f + 0.003f), HorizontalAlignment = HorizontalAlignment.Left
                });
            _sleeves = new Node3D { Name = "ShelfMusicSleeves" };
            room.AddChild(_sleeves);
            BuildTurntable(room);
            RenderSleeves(selected: false);
            Follow(force: true);
        }

        private void BuildTurntable(Node3D room)
        {
            if (_owner.LoadPackageModel("turntable") is { } model && BuildModelTurntable(room, model))
                return;
            // One of the three built-in models, chosen in the cabinet's look (R9-04.1).
            var parts = BuildTurntableStyle(room, _style, new Vector3(_center.X + DeckX, Top, _center.Z + DeckZ), _contrast);
            _platter = parts.Platter;
            _arm = parts.Arm;
            _lift = parts.Lift;
        }

        /// <summary>
        /// A turntable from a community package (contract in docs/ARCHITECTURE.md): scaled to the 450 mm deck, with a
        /// <c>Platter</c> that turns and carries the record and a <c>Tonearm</c> that swings over it.
        /// </summary>
        private bool BuildModelTurntable(Node3D room, Node3D model)
        {
            var platter = FindNode<Node3D>(model, "Platter");
            var arm = FindNode<Node3D>(model, "Tonearm");
            if (platter is null || arm is null || ModelBounds(model) is not { } bounds || bounds.Size.X <= 0.0001f)
            {
                GD.Print("Package turntable ignored: it needs Platter and Tonearm nodes and some meshes.");
                model.Free();
                return false;
            }
            float scale = 4.5f / bounds.Size.X;
            var deck = new Node3D { Name = "ShelfTurntable", Position = new Vector3(_center.X + DeckX, Top - bounds.Position.Y * scale, _center.Z + DeckZ) };
            room.AddChild(deck);
            model.Name = "ShelfTurntableModel";
            model.Scale = Vector3.One * scale;
            model.Position = new Vector3(-(bounds.Position.X + bounds.Size.X / 2) * scale, 0, -(bounds.Position.Z + bounds.Size.Z / 2) * scale);
            deck.AddChild(model);
            // The moving parts hang from unscaled pivots, so the record keeps its real size on the platter.
            _platter = Pivot(platter, "ShelfPlatter");
            _arm = Pivot(arm, "ShelfTonearm");
            return true;

            Node3D Pivot(Node3D part, string name)
            {
                var transform = LocalTransform(deck, part);
                var pivot = new Node3D { Name = name, Position = transform.Origin };
                deck.AddChild(pivot);
                part.GetParent().RemoveChild(part);
                pivot.AddChild(part);
                part.Transform = new Transform3D(transform.Basis, Vector3.Zero);
                return pivot;
            }
        }

        /// <summary>The sleeves in view: a window of the compartment around the selection when it holds more than fit.</summary>
        public void RenderSleeves(bool selected)
        {
            if (_sleeves is null)
                return;
            foreach (var node in _sleeves.GetChildren())
            {
                _sleeves.RemoveChild(node);
                node.QueueFree();
            }
            int capacity = (int)((CabinetWidth - 2 * Board - 0.2f) / SleeveThickness);
            foreach (int row in new[] { Soundtracks, Albums })
            {
                var albums = Compartment(row);
                float bottom = CompartmentBottom(row);
                if (albums.Count == 0)
                {
                    _sleeves.AddChild(new Label3D
                    {
                        Name = $"ShelfMusicEmpty{row}", FontSize = 30, PixelSize = 0.004f, Modulate = _contrast ? Colors.White : new Color("d9d2c5"),
                        Text = _owner.T("Vacío · importa música desde Música", "Empty · import music from Music"),
                        Position = new Vector3(_center.X, bottom + 1.6f, Front - 0.3f)
                    });
                    continue;
                }
                int start = albums.Count <= capacity || row != Row ? 0 : Math.Clamp(Column - capacity / 2, 0, albums.Count - capacity);
                for (int index = start; index < Math.Min(albums.Count, start + capacity); index++)
                {
                    var album = albums[index];
                    bool chosen = selected && row == Row && index == Column;
                    float x = _center.X - CabinetWidth / 2 + Board + 0.1f + (index - start + 0.5f) * SleeveThickness;
                    // The chosen sleeve comes all the way out and floats in front of the cabinet, its cover forward.
                    float z = chosen ? Front + FloatOut : Front - 0.12f - SleeveSize / 2;
                    float y = bottom + SleeveSize / 2 + (chosen ? FloatLift : 0);
                    var sleeve = ShelfBox(_sleeves, $"ShelfSleeve{album.Id}", new Vector3(SleeveThickness * 0.9f, SleeveSize, SleeveSize),
                        new Vector3(x, y, z), PhysicalMaterial(SpineColor(album), _contrast, 0.8f));
                    sleeve.SetMeta("album", album.Id);
                    if (chosen)
                    {
                        sleeve.RotationDegrees = new Vector3(0, SleeveTurn, 0);
                        if (!_reduceMotion)
                        {
                            var hover = sleeve.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                            hover.TweenProperty(sleeve, "position:y", y + 0.05f, 1.4);
                            hover.TweenProperty(sleeve, "position:y", y - 0.05f, 1.4);
                        }
                        if (_owner.LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0] is { } cover)
                            Quad(sleeve, "ShelfSleeveCover", cover, new Vector2(SleeveSize, SleeveSize), new Vector3(SleeveThickness / 2 + 0.003f, 0, 0), new Vector3(0, 90, 0), false);
                        else
                            sleeve.AddChild(new Label3D
                            {
                                Name = "ShelfSleeveTitle", Text = album.Title, FontSize = 48, PixelSize = 0.004f, Modulate = _contrast ? Colors.Black : Colors.White,
                                OutlineSize = 0, Width = SleeveSize * 0.85f / 0.004f, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                                Position = new Vector3(SleeveThickness / 2 + 0.004f, 0, 0), RotationDegrees = new Vector3(0, 90, 0)
                            });
                        ShelfBox(sleeve, "ShelfSleeveSelection", new Vector3(SleeveThickness + 0.04f, 0.05f, SleeveSize), new Vector3(0, -SleeveSize / 2 - 0.05f, 0),
                            PhysicalMaterial(_contrast ? new Color("ffff38") : new Color("f3ae65"), false, 0.6f));
                    }
                }
            }
        }

        /// <summary>A stable spine colour per album, so the compartments read as a collection without loading every cover.</summary>
        private Color SpineColor(MusicAlbum album)
        {
            if (_contrast)
                return Colors.White;
            float hue = (album.Title.Aggregate(17, (hash, character) => hash * 31 + character) & 0xffff) / 65535f;
            return Color.FromHsv(hue, 0.35f, album.Kind.Section() == MusicSection.Soundtracks ? 0.55f : 0.7f);
        }

        /// <summary>Moves the selection; returns false when it would leave the cabinet to the left.</summary>
        public bool Horizontal(int step)
        {
            // On the turntable the songs are chosen in their list (up and down); left and right change nothing.
            if (Row == Turntable)
                return true;
            int count = Compartment(Row).Count;
            int target = Column + step;
            if (target < 0)
                return false;
            Column = Math.Clamp(target, 0, Math.Max(0, count - 1));
            return true;
        }

        public void Vertical(int step)
        {
            // Down from the turntable returns to the compartment it was reached from.
            if (Row == Turntable && step > 0)
            {
                Row = _lastRow;
                Column = Math.Clamp(Column, 0, Math.Max(0, Compartment(Row).Count - 1));
                return;
            }
            int target = Math.Clamp(Row + step, Turntable, Albums);
            if (target == Row)
                return;
            if (target == Turntable)
            {
                _lastRow = Row;
                Row = Turntable;
                return;
            }
            if (Row != Turntable && target != Turntable)
            {
                // The nearest sleeve in the other compartment, by position.
                float ratio = Compartment(Row).Count <= 1 ? 0 : Column / (float)(Compartment(Row).Count - 1);
                Column = (int)Math.Round(ratio * Math.Max(0, Compartment(target).Count - 1));
            }
            else if (target != Turntable)
                Column = Math.Clamp(Column, 0, Math.Max(0, Compartment(target).Count - 1));
            Row = target;
        }

        /// <summary>
        /// The points the camera centres on while the cabinet is browsed (2026-12-17, for the wall's limits): both ends and
        /// the middle of each compartment, and the turntable, seen from above.
        /// </summary>
        public IEnumerable<(Vector2 Focus, bool Turntable)> Views()
        {
            foreach (int row in new[] { Soundtracks, Albums })
                foreach (float x in new[] { _center.X - CabinetWidth / 2 + Board, _center.X, _center.X + CabinetWidth / 2 - Board })
                    yield return (new Vector2(x, CompartmentBottom(row) + SleeveSize / 2), false);
            yield return (new Vector2(_center.X + DeckX, Top + 1.2f), true);
        }

        /// <summary>The point the camera centres on.</summary>
        public Vector2 Focus() => Row == Turntable
            ? new Vector2(_center.X + DeckX, Top + 1.2f)
            : new Vector2(Selected is { } ? SleeveX(Column) : _center.X, CompartmentBottom(Row) + SleeveSize / 2);

        private float SleeveX(int column)
        {
            int capacity = (int)((CabinetWidth - 2 * Board - 0.2f) / SleeveThickness);
            int count = Compartment(Row).Count;
            int start = count <= capacity ? 0 : Math.Clamp(Column - capacity / 2, 0, count - capacity);
            return _center.X - CabinetWidth / 2 + Board + 0.1f + (column - start + 0.5f) * SleeveThickness;
        }

        /// <summary>Where the floating player and the panel attach: just above the selection.</summary>
        public Vector3 Anchor() => Row == Turntable
            ? new Vector3(_center.X + 1.2f, Top + 0.6f, _center.Z)
            : new Vector3(SleeveX(Column) + SleeveSize / 2 + 0.1f, CompartmentBottom(Row) + SleeveSize + FloatLift, Front + FloatOut);

        /// <summary>Finds the sleeve or the turntable under a ray; returns the row and column, or null.</summary>
        public (int Row, int Column)? Pick(Vector3 start, Vector3 direction)
        {
            if (Mathf.IsZeroApprox(direction.Z) || _sleeves is null)
                return null;
            foreach (var sleeve in _sleeves.GetChildren().OfType<MeshInstance3D>())
            {
                var box = (BoxMesh)sleeve.Mesh;
                bool floating = !Mathf.IsZeroApprox(sleeve.RotationDegrees.Y);
                float plane = floating ? sleeve.Position.Z : sleeve.Position.Z + box.Size.Z / 2;
                Vector3 point = start + direction * ((plane - start.Z) / direction.Z);
                float half = floating ? SleeveSize / 2 : SleeveThickness / 2;
                if (Math.Abs(point.X - sleeve.Position.X) <= half && Math.Abs(point.Y - sleeve.Position.Y) <= box.Size.Y / 2)
                {
                    long id = (long)sleeve.GetMeta("album");
                    foreach (int row in new[] { Soundtracks, Albums })
                        if (Compartment(row).ToList().FindIndex(album => album.Id == id) is int index and >= 0)
                            return (row, index);
                }
            }
            float deckFront = _center.Z + DeckZ + 1.75f;
            Vector3 hit = start + direction * ((deckFront - start.Z) / direction.Z);
            if (hit.X > _center.X + DeckX - 2.25f && hit.X < _center.X + DeckX + 2.25f && hit.Y > Top - 0.1f && hit.Y < Top + 2.2f)
                return (Turntable, 0);
            return null;
        }

        /// <summary>
        /// Plays the selected album. The music starts first and never waits for the animation (R9-05.1); the turntable
        /// then takes the record with the extraction animation, and the selection rises to the turntable, so the
        /// camera looks down on it from above (R9-04.4).
        /// </summary>
        public void Play(MusicAlbum album)
        {
            var tracks = _owner._database.Music.Tracks(album.Id).Select(track => track.Id).ToArray();
            if (tracks.Length == 0)
                return;
            // User's instruction (2026-12-13): the album already on the turntable is not started again; Confirm on its
            // sleeve only goes up to the turntable, where it keeps playing.
            if (_owner._music.Active && _owner._music.Album?.Id == album.Id)
            {
                if (Row != Turntable)
                {
                    _lastRow = Row;
                    Row = Turntable;
                }
                return;
            }
            _owner._music.Play(tracks);
            Follow(force: false);
            if (Row != Turntable)
            {
                _lastRow = Row;
                Row = Turntable;
            }
        }

        /// <summary>
        /// Keeps the turntable in step with the global player: record, sleeve, arm and spin. A new album swaps the
        /// records with the animation; a new song of the same album changes nothing.
        /// </summary>
        public void Follow(bool force)
        {
            if (_platter is null || !GodotObject.IsInstanceValid(_platter))
                return;
            var album = _owner._music.Album;
            if (album?.Id != _shownAlbum || force)
            {
                _shownAlbum = album?.Id ?? 0;
                if (album is null)
                    Clear();
                else
                    Place(album, animate: !force && !_reduceMotion);
            }
            bool playing = _owner._music.Playing && _current is not null;
            if (playing != _shownPlaying || force || _spin is null)
            {
                _shownPlaying = playing;
                _spin?.Kill();
                _spin = null;
                if (playing && !_reduceMotion)
                {
                    // 33⅓ rpm: one turn every 1.8 seconds.
                    _spin = _platter.CreateTween().SetLoops();
                    _spin.TweenProperty(_platter, "rotation:y", -Mathf.Tau, PlatterSpin).AsRelative();
                }
            }
            // While a record is being placed, the arm waits for it to settle.
            if (!Animating)
                SwingArm(onRecord: _current is not null && _owner._music.Active);
        }

        /// <summary>The arm swings onto the record, then dips its needle; lifting goes the other way round.</summary>
        private void SwingArm(bool onRecord)
        {
            if (_arm is null || !GodotObject.IsInstanceValid(_arm))
                return;
            float angle = onRecord ? TonearmPlay : 0, dip = onRecord ? TonearmDip : 0;
            if (Mathf.IsEqualApprox(_armTarget, angle) && (_armMove?.IsRunning() == true || Mathf.IsEqualApprox(_arm.RotationDegrees.Y, angle)))
            {
                if (_armMove?.IsRunning() != true)
                    _owner._music.ReleaseNeedle();
                return;
            }
            _armTarget = angle;
            _armMove?.Kill();
            _armMove = null;
            if (_reduceMotion)
            {
                _arm.RotationDegrees = new Vector3(0, angle, 0);
                if (_lift is not null)
                    _lift.RotationDegrees = new Vector3(dip, 0, 0);
                _owner._music.ReleaseNeedle();
                return;
            }
            _armMove = _arm.CreateTween().SetTrans(Tween.TransitionType.Sine);
            if (onRecord)
            {
                _armMove.TweenProperty(_arm, "rotation_degrees:y", angle, 0.8).SetDelay(0.1);
                if (_lift is not null)
                    _armMove.TweenProperty(_lift, "rotation_degrees:x", dip, 0.3);
                // The needle is down: the song is heard.
                _armMove.TweenCallback(Callable.From(_owner._music.ReleaseNeedle));
            }
            else
            {
                if (_lift is not null)
                    _armMove.TweenProperty(_lift, "rotation_degrees:x", 0f, 0.25);
                _armMove.TweenProperty(_arm, "rotation_degrees:y", angle, 0.7);
                _owner._music.ReleaseNeedle();
            }
        }

        private void Clear() => _ = Retire(animate: false);

        /// <summary>
        /// Takes the current record off the platter and its sleeve off the stand; with <paramref name="animate"/> the
        /// record rises back into its sleeve and the sleeve returns to its compartment before they disappear.
        /// </summary>
        private bool Retire(bool animate)
        {
            _move?.Kill();
            _move = null;
            var holder = _current;
            _current = null;
            var record = _platter?.GetNodeOrNull<Node3D>("VinylRecord");
            if (record is not null)
                record.Name = "ShelfRetiringRecord";
            if (holder is not null && !GodotObject.IsInstanceValid(holder))
                holder = null;
            if (!animate || holder is null || _cabinet is null)
            {
                holder?.QueueFree();
                record?.QueueFree();
                SwingArm(onRecord: false);
                return false;
            }
            SwingArm(onRecord: false);
            var room = (Node3D)_cabinet.GetParent();
            var away = holder.CreateTween();
            if (record is not null)
            {
                record.Reparent(room);
                away.TweenProperty(record, "global_position", record.GlobalPosition + new Vector3(0, 0.9f, 0), 0.35).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                away.TweenProperty(record, "global_position", holder.GlobalPosition, 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
                away.Parallel().TweenProperty(record, "global_rotation", holder.GlobalRotation, 0.45);
                away.TweenCallback(Callable.From(() => record.QueueFree()));
            }
            long id = (long)holder.GetMeta("album", 0L);
            away.TweenProperty(holder, "position", SlotOf(id) + new Vector3(0, 0, FloatOut + SleeveSize / 2), 0.5).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
            away.Parallel().TweenProperty(holder, "rotation_degrees", new Vector3(0, 90, 0), 0.5);
            away.TweenProperty(holder, "position", SlotOf(id), 0.35).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            away.TweenCallback(Callable.From(() => holder.QueueFree()));
            return true;
        }

        /// <summary>The centre of an album's sleeve in its compartment (or the cabinet's centre if it is not there).</summary>
        private Vector3 SlotOf(long albumId)
        {
            foreach (int row in new[] { Soundtracks, Albums })
            {
                int slot = Compartment(row).ToList().FindIndex(item => item.Id == albumId);
                if (slot >= 0)
                    return new Vector3(_center.X - CabinetWidth / 2 + Board + 0.1f + (slot + 0.5f) * SleeveThickness, CompartmentBottom(row) + SleeveSize / 2, Front - SleeveSize / 2);
            }
            return new Vector3(_center.X, _center.Y, Front - SleeveSize / 2);
        }

        /// <summary>True while a record is being taken out and placed.</summary>
        public bool Animating => _move is not null && _move.IsValid() && _move.IsRunning();

        /// <summary>
        /// Puts the album's record on the platter and its sleeve beside the turntable; with <paramref name="animate"/>
        /// the previous record goes back first, then the sleeve leaves its compartment, the record slides out and
        /// settles on the platter, and only then the arm lowers its needle.
        /// </summary>
        private void Place(MusicAlbum album, bool animate)
        {
            bool swapping = Retire(animate);
            if (_platter is null || _cabinet is null)
                return;
            var room = (Node3D)_cabinet.GetParent();
            var holder = new Node3D { Name = "ShelfNowPlaying" };
            holder.SetMeta("album", album.Id);
            room.AddChild(holder);
            _current = holder;
            var model = _owner.BuildVinyl(holder, album, _contrast, "ShelfNowPlayingVinyl");
            var stand = new Vector3(_center.X + StandX, Top + SleeveSize / 2 + 0.05f, _center.Z - 1.2f);
            var standRotation = new Vector3(-8, -12, 0);
            if (!animate)
            {
                holder.Position = stand;
                holder.RotationDegrees = standRotation;
                SettleRecord(model.Record);
                return;
            }
            // User's instruction (2026-12-13): the song is heard once the needle is on the new record, not while the
            // records are swapped; the hold ends when the arm lands (or after a while, whatever happens to the scene).
            _owner._music.HoldForNeedle(TimeSpan.FromSeconds(swapping ? 6 : 5));
            // From the sleeve's slot, facing sideways like the others, out of the compartment and up beside the deck.
            holder.Position = SlotOf(album.Id);
            holder.RotationDegrees = new Vector3(0, 90, 0);
            var lift = new Vector3(_center.X + 0.6f, Top + SleeveSize / 2 + 0.6f, Front + 1.2f);
            var platter = _platter;
            _move = holder.CreateTween();
            // When records are swapped, the previous one goes back to its sleeve before the new one comes out.
            if (swapping)
                _move.TweenInterval(0.85);
            _move.TweenProperty(holder, "position:z", Front + 1.2f, 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _move.Parallel().TweenProperty(holder, "rotation_degrees", Vector3.Zero, 0.45);
            _move.TweenProperty(holder, "position", lift, 0.6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
            _move.TweenProperty(model.Record, "position", model.RecordOut, 0.6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _move.TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(model.Record) && GodotObject.IsInstanceValid(platter))
                    model.Record.Reparent(platter);
            }));
            _move.TweenProperty(model.Record, "position", new Vector3(0, 0.05f, 0), 0.7).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
            _move.Parallel().TweenProperty(model.Record, "rotation_degrees", new Vector3(-90, 0, 0), 0.7);
            _move.Parallel().TweenProperty(holder, "position", stand, 0.6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
            _move.Parallel().TweenProperty(holder, "rotation_degrees", standRotation, 0.6);
            _move.TweenCallback(Callable.From(() =>
            {
                _move = null;
                SwingArm(onRecord: _current == holder && _owner._music.Active);
            }));
        }

        private void SettleRecord(Node3D record)
        {
            if (_platter is null)
                return;
            record.GetParent()?.RemoveChild(record);
            _platter.AddChild(record);
            record.Position = new Vector3(0, 0.05f, 0);
            record.RotationDegrees = new Vector3(-90, 0, 0);
            SwingArm(onRecord: _owner._music.Active);
        }

        public bool RecordOnPlatter => _platter?.GetNodeOrNull("VinylRecord") is not null;
        public bool Spinning => _spin is not null && _spin.IsRunning();
        public float ArmAngle => _arm?.RotationDegrees.Y ?? 0;
        public float NeedleDip => _lift?.RotationDegrees.X ?? 0;
        public TurntableStyle Style => _style;
        /// <summary>The compartment the turntable was reached from, where Down returns.</summary>
        public int LastRow => _lastRow;
        public long ShownAlbum => _shownAlbum;
    }
}
