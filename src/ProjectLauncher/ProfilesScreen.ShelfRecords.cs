using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The record cabinet of the Shelf: two compartments (soundtracks above, albums below) with the sleeves standing spine
/// out at their real 314 mm size, and the turntable on top. Playing an album takes its sleeve out, slides the record
/// onto the platter and lowers the arm; the platter turns while the music plays and the current sleeve stands behind
/// the turntable. The turntable follows the global player, whichever screen started the music. 1 unit = 100 mm.
/// </summary>
public partial class ProfilesScreen
{
    private sealed class ShelfRecords
    {
        public const int Turntable = 0, Soundtracks = 1, Albums = 2;
        private const float CabinetWidth = 8f, CabinetHeight = 9f, CabinetDepth = 4f, Board = 0.1f;
        private const float SleeveThickness = 0.05f, SleeveOutset = 2.2f, SleeveTurn = -62f;
        private const float PlatterRadius = 1.55f, PlatterSpin = 1.8f;

        private readonly ProfilesScreen _owner;
        private readonly bool _contrast, _reduceMotion;
        private Node3D? _cabinet, _sleeves, _platter, _arm, _current;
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
        public float Top => _center.Y + CabinetHeight / 2;
        public float Front => _center.Z + CabinetDepth / 2;

        public IReadOnlyList<MusicAlbum> Compartment(int row) => row is Soundtracks or Albums ? _albums[row - 1] : [];

        public MusicAlbum? Selected => Row is Soundtracks or Albums && Column >= 0 && Column < Compartment(Row).Count ? Compartment(Row)[Column] : null;

        public float CompartmentBottom(int row) => row == Soundtracks ? _center.Y + Board / 2 : _center.Y - CabinetHeight / 2 + Board;

        /// <summary>Builds the cabinet at <paramref name="center"/> with its compartments, labels and turntable.</summary>
        public void Build(Node3D room, Vector3 center, Material body)
        {
            _center = center;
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
            var dark = PhysicalMaterial(new Color("15161a"), _contrast, 0.35f);
            var metal = PhysicalMaterial(new Color("b8bcc4"), _contrast, 0.2f);
            metal.Metallic = 0.8f;
            // A 450 × 350 mm deck; the platter takes a 12-inch record.
            var deck = ShelfBox(room, "ShelfTurntable", new Vector3(4.5f, 0.35f, 3.5f), new Vector3(_center.X - 1.2f, Top + 0.175f, _center.Z), dark);
            _platter = new Node3D { Name = "ShelfPlatter", Position = new Vector3(-0.45f, 0.2f, 0) };
            deck.AddChild(_platter);
            using (var mesh = new CylinderMesh { TopRadius = PlatterRadius, BottomRadius = PlatterRadius, Height = 0.06f, RadialSegments = 64 })
                _platter.AddChild(new MeshInstance3D { Name = "ShelfPlatterDisc", Mesh = mesh, MaterialOverride = metal });
            using (var spindle = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 0.2f })
                _platter.AddChild(new MeshInstance3D { Name = "ShelfSpindle", Mesh = spindle, MaterialOverride = metal, Position = new Vector3(0, 0.1f, 0) });
            // The arm pivots at the back right corner and rests beside the platter.
            _arm = new Node3D { Name = "ShelfTonearm", Position = new Vector3(1.75f, 0.3f, -1.25f) };
            deck.AddChild(_arm);
            ShelfBox(_arm, "ShelfTonearmTube", new Vector3(0.06f, 0.06f, 2.6f), new Vector3(0, 0, 1.3f), metal);
            ShelfBox(_arm, "ShelfTonearmHead", new Vector3(0.18f, 0.08f, 0.3f), new Vector3(0, -0.04f, 2.6f), dark);
            ShelfBox(deck, "ShelfTonearmBase", new Vector3(0.35f, 0.25f, 0.35f), new Vector3(1.75f, 0.25f, -1.25f), metal);
        }

        /// <summary>
        /// A turntable from a community package (contract in docs/PHASE_11.md): scaled to the 450 mm deck, with a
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
            var deck = new Node3D { Name = "ShelfTurntable", Position = new Vector3(_center.X - 1.2f, Top - bounds.Position.Y * scale, _center.Z) };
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
                    float z = Front - 0.12f - SleeveSize / 2 + (chosen ? SleeveOutset : 0);
                    var sleeve = ShelfBox(_sleeves, $"ShelfSleeve{album.Id}", new Vector3(SleeveThickness * 0.9f, SleeveSize, SleeveSize),
                        new Vector3(x, bottom + SleeveSize / 2, z), PhysicalMaterial(SpineColor(album), _contrast, 0.8f));
                    sleeve.SetMeta("album", album.Id);
                    if (chosen)
                    {
                        // The chosen sleeve comes out and turns to show its cover, as when flipping through records.
                        sleeve.RotationDegrees = new Vector3(0, SleeveTurn, 0);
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
            if (Row == Turntable)
            {
                if (step < 0)
                    _owner._music.Previous();
                else
                    _owner._music.Next();
                return true;
            }
            int count = Compartment(Row).Count;
            int target = Column + step;
            if (target < 0)
                return false;
            Column = Math.Clamp(target, 0, Math.Max(0, count - 1));
            return true;
        }

        public void Vertical(int step)
        {
            int target = Math.Clamp(Row + step, Turntable, Albums);
            if (target == Row)
                return;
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

        /// <summary>The point the camera centres on.</summary>
        public Vector2 Focus() => Row == Turntable
            ? new Vector2(_center.X - 1.2f, Top + 1.2f)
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
            : new Vector3(SleeveX(Column) + 0.1f, CompartmentBottom(Row) + SleeveSize, Front + SleeveOutset);

        /// <summary>Finds the sleeve or the turntable under a ray; returns the row and column, or null.</summary>
        public (int Row, int Column)? Pick(Vector3 start, Vector3 direction)
        {
            if (Mathf.IsZeroApprox(direction.Z) || _sleeves is null)
                return null;
            foreach (var sleeve in _sleeves.GetChildren().OfType<MeshInstance3D>())
            {
                var box = (BoxMesh)sleeve.Mesh;
                float plane = sleeve.Position.Z + box.Size.Z / 2;
                Vector3 point = start + direction * ((plane - start.Z) / direction.Z);
                float half = Mathf.IsZeroApprox(sleeve.RotationDegrees.Y) ? SleeveThickness / 2 : SleeveSize / 2;
                if (Math.Abs(point.X - sleeve.Position.X) <= half && Math.Abs(point.Y - sleeve.Position.Y) <= box.Size.Y / 2)
                {
                    long id = (long)sleeve.GetMeta("album");
                    foreach (int row in new[] { Soundtracks, Albums })
                        if (Compartment(row).ToList().FindIndex(album => album.Id == id) is int index and >= 0)
                            return (row, index);
                }
            }
            float deckFront = _center.Z + 1.75f;
            Vector3 hit = start + direction * ((deckFront - start.Z) / direction.Z);
            if (hit.X > _center.X - 3.45f && hit.X < _center.X + 1.05f && hit.Y > Top - 0.1f && hit.Y < Top + 2.2f)
                return (Turntable, 0);
            return null;
        }

        /// <summary>Plays the selected album: the turntable takes its record with the extraction animation.</summary>
        public void Play(MusicAlbum album)
        {
            var tracks = _owner._database.Music.Tracks(album.Id).Select(track => track.Id).ToArray();
            if (tracks.Length == 0)
                return;
            // The animation starts from the sleeve's place in the cabinet; the player follows at once.
            _shownAlbum = album.Id;
            Place(album, animate: !_reduceMotion);
            _owner._music.Play(tracks);
            Follow(force: false);
        }

        /// <summary>Keeps the turntable in step with the global player: record, sleeve, arm and spin.</summary>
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
                    Place(album, animate: false);
            }
            bool playing = _owner._music.Playing && _current is not null;
            if (playing == _shownPlaying && !force && _spin is not null)
                return;
            _shownPlaying = playing;
            _spin?.Kill();
            _spin = null;
            if (playing && !_reduceMotion)
            {
                // 33⅓ rpm: one turn every 1.8 seconds.
                _spin = _platter.CreateTween().SetLoops();
                _spin.TweenProperty(_platter, "rotation:y", -Mathf.Tau, PlatterSpin).AsRelative();
            }
            SwingArm(onRecord: _current is not null && _owner._music.Active);
        }

        private void SwingArm(bool onRecord)
        {
            if (_arm is null)
                return;
            float angle = onRecord ? -30 : 0;
            if (_reduceMotion || Mathf.IsEqualApprox(_arm.RotationDegrees.Y, angle))
            {
                _arm.RotationDegrees = new Vector3(0, angle, 0);
                return;
            }
            _arm.CreateTween().TweenProperty(_arm, "rotation_degrees:y", angle, 0.8).SetTrans(Tween.TransitionType.Sine).SetDelay(onRecord ? 0.2 : 0);
        }

        private void Clear()
        {
            _move?.Kill();
            if (_current is not null && GodotObject.IsInstanceValid(_current))
                _current.QueueFree();
            _current = null;
            if (_platter?.GetNodeOrNull("VinylRecord") is Node record)
                record.QueueFree();
            SwingArm(onRecord: false);
        }

        /// <summary>
        /// Puts the album's record on the platter and its sleeve behind the turntable; with <paramref name="animate"/>
        /// the sleeve leaves its compartment, the record slides out and settles on the platter.
        /// </summary>
        private void Place(MusicAlbum album, bool animate)
        {
            Clear();
            if (_platter is null || _cabinet is null)
                return;
            var room = (Node3D)_cabinet.GetParent();
            var holder = new Node3D { Name = "ShelfNowPlaying" };
            room.AddChild(holder);
            _current = holder;
            var model = _owner.BuildVinyl(holder, album, _contrast, "ShelfNowPlayingVinyl");
            var stand = new Vector3(_center.X + 2.35f, Top + SleeveSize / 2 + 0.05f, _center.Z - 1.2f);
            var standRotation = new Vector3(-8, -12, 0);
            Vector3 platterTop = _platter.GlobalPosition + new Vector3(0, 0.05f, 0);
            if (!animate)
            {
                holder.Position = stand;
                holder.RotationDegrees = standRotation;
                SettleRecord(model.Record, platterTop);
                return;
            }
            // From the sleeve's slot, facing sideways like the others, out of the compartment and up beside the deck.
            var slot = Compartment(album.Kind.Section() == MusicSection.Soundtracks ? Soundtracks : Albums).ToList().FindIndex(item => item.Id == album.Id);
            int row = album.Kind.Section() == MusicSection.Soundtracks ? Soundtracks : Albums;
            float x = slot >= 0 ? _center.X - CabinetWidth / 2 + Board + 0.1f + (slot + 0.5f) * SleeveThickness : _center.X;
            holder.Position = new Vector3(x, CompartmentBottom(row) + SleeveSize / 2, Front - SleeveSize / 2);
            holder.RotationDegrees = new Vector3(0, 90, 0);
            var lift = new Vector3(_center.X + 0.6f, Top + SleeveSize / 2 + 0.6f, Front + 1.2f);
            _move = holder.CreateTween();
            _move.TweenProperty(holder, "position:z", Front + 1.2f, 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _move.Parallel().TweenProperty(holder, "rotation_degrees", Vector3.Zero, 0.45);
            _move.TweenProperty(holder, "position", lift, 0.6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
            _move.TweenProperty(model.Record, "position", model.RecordOut, 0.6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _move.TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(model.Record) && _platter is not null)
                {
                    model.Record.Reparent(_platter);
                    var settle = model.Record.CreateTween();
                    settle.TweenProperty(model.Record, "position", new Vector3(0, 0.05f, 0), 0.7).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
                    settle.Parallel().TweenProperty(model.Record, "rotation_degrees", new Vector3(-90, 0, 0), 0.7);
                }
            }));
            _move.TweenProperty(holder, "position", stand, 0.6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
            _move.Parallel().TweenProperty(holder, "rotation_degrees", standRotation, 0.6);
            _ = platterTop;
        }

        private void SettleRecord(Node3D record, Vector3 platterTop)
        {
            if (_platter is null)
                return;
            record.GetParent()?.RemoveChild(record);
            _platter.AddChild(record);
            record.Position = new Vector3(0, 0.05f, 0);
            record.RotationDegrees = new Vector3(-90, 0, 0);
            _ = platterTop;
        }

        public bool RecordOnPlatter => _platter?.GetNodeOrNull("VinylRecord") is not null;
        public bool Spinning => _spin is not null && _spin.IsRunning();
        public float ArmAngle => _arm?.RotationDegrees.Y ?? 0;
        public long ShownAlbum => _shownAlbum;
    }
}
