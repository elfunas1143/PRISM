using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The music side of the XMB: one Music category with the PS3's folders (soundtracks, albums, playlists), the
/// visualizers drawn behind the menu while music plays, and the music preferences dialog shared with the music
/// section. The visualizers react to the spectrum of the music bus and are exclusive to the XMB (R10).
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The Music category; the other keys open it straight on one of its folders.</summary>
    public const string XmbMusicKey = "music", XmbSoundtracksKey = "music:soundtracks", XmbAlbumsKey = "music:albums", XmbPlaylistsKey = "music:playlists";
    /// <summary>The folders of the Music category, and the automatic playlists inside Playlists.</summary>
    private const long XmbFolderSoundtracks = -1, XmbFolderAlbums = -2, XmbFolderPlaylists = -3, XmbFavoriteSongs = -10, XmbDownloadedSongs = -11, XmbNowPlayingItem = -4;
    private const int VisualizerBands = 32;
    private const double VisualizerIdleSeconds = 10;

    private string VisualizerName(MusicVisualizer visualizer) => visualizer switch
    {
        MusicVisualizer.Waves => T("Ondas", "Waves"),
        MusicVisualizer.Spectrum => T("Espectro", "Spectrum"),
        MusicVisualizer.Tunnel => T("Túnel", "Tunnel"),
        MusicVisualizer.Particles => T("Partículas", "Particles"),
        MusicVisualizer.Geometry => T("Geometría", "Geometry"),
        MusicVisualizer.Swirl => T("Remolino", "Swirl"),
        MusicVisualizer.Magnetosphere => T("Magnetosfera", "Magnetosphere"),
        _ => T("Espacio", "Space")
    };

    /// <summary>One shader draws every visualizer; <c>mode</c> picks it and <c>bands</c> carries the music, low to high.</summary>
    private const string XmbVisualizerShader = """
        shader_type canvas_item;
        uniform int mode = 0;
        uniform float motion = 1.0;
        uniform float aspect = 1.78;
        uniform float bands[32];
        uniform vec4 tint : source_color = vec4(0.37, 0.77, 0.91, 1.0);
        uniform vec4 base_color : source_color = vec4(0.04, 0.11, 0.18, 1.0);

        const float TAU_ = 6.2831853;

        float level(float x) { return bands[clamp(int(x * 32.0), 0, 31)]; }
        float hash(float n) { float h = fract(n * 0.1031 + 0.37); h *= h + 33.33; h *= h + h; return fract(h); }
        vec2 turned(vec2 p, float a) { float c = cos(a), s = sin(a); return vec2(c * p.x + s * p.y, c * p.y - s * p.x); }
        // A line of a given width whose edge is softened by a pixel and a little light.
        float line(float d, float width, float soft) { return 1.0 - smoothstep(width * 0.5 - soft, width * 0.5 + soft, abs(d)); }

        // The drawings of the canvas approved on 2026-12-23: sizes are fractions of the height, 138 units tall there.
        void fragment() {
            vec2 uv = UV;
            vec2 p = (uv - 0.5) * vec2(aspect, 1.0);
            float t = TIME * motion;
            float soft = max(fwidth(uv.y), 0.0025);
            float bass = (bands[0] + bands[1] + bands[2] + bands[3]) * 0.25;
            float fall = length((uv - vec2(0.5, 0.4)) / vec2(0.7071, 0.8485));
            vec3 col = base_color.rgb * mix(1.0, 0.34, clamp(fall / 0.75, 0.0, 1.0));
            float strongest = max(base_color.r, max(base_color.g, base_color.b));
            vec3 ink = strongest < 0.02 ? tint.rgb : mix(tint.rgb, base_color.rgb / strongest, 0.38);
            if (mode == 0) {
                for (int k = 0; k < 4; k++) {
                    float f = float(k);
                    float wide = 5.81 + f * 0.35;
                    float amp = 0.12 * (0.75 + bass * 0.7);
                    float phase = uv.x * wide + t * (0.35 + f * 0.09) - f * 0.96;
                    float y = 0.55 + f * 0.035 + sin(phase) * amp;
                    float slope = cos(phase) * amp * wide / aspect;
                    float d = (uv.y - y) / sqrt(1.0 + slope * slope);
                    col = mix(col, ink, line(d, 0.0112, soft + 0.0012) * (0.5 + f * 0.12));
                }
            } else if (mode == 1) {
                float x = (uv.x - 0.08) / 0.84;
                if (x >= 0.0 && x < 1.0) {
                    float slot = x * 32.0;
                    float bar = step(fract(slot), 0.7);
                    float high = 0.012 + level(x) * 0.54;
                    col = mix(col, ink, bar * step(uv.y, 0.8) * smoothstep(0.8 - high - soft, 0.8 - high + soft, uv.y) * 0.85);
                    col = mix(col, ink, bar * step(0.82, uv.y) * step(uv.y, 0.82 + high * 0.3) * 0.18);
                }
            } else if (mode == 2) {
                // Rounded frames that turn a little more the farther they are, and come towards the front.
                float forward = fract(t * (0.25 + bass * 0.2));
                for (int k = 9; k >= 0; k--) {
                    float f = float(k) + forward;
                    vec2 q = abs(turned(p, f * 0.0698));
                    vec2 half_ = vec2(0.065 * aspect, 0.05) * (f + 0.6 + bass * 0.5);
                    float corner = min(0.022 * (f + 1.3), half_.y);
                    vec2 e = q - half_ + corner;
                    float d = length(max(e, vec2(0.0))) + min(max(e.x, e.y), 0.0) - corner;
                    float show = min(1.0, f * 2.0) * max(0.0, 1.0 - 0.1 * f);
                    col = mix(col, ink, line(d, 0.0072 + 0.0029 * f, soft) * show);
                }
            } else if (mode == 3) {
                for (int k = 0; k < 56; k++) {
                    float n = float(k) + 1.0;
                    vec2 drift = vec2(sin(t * (0.2 + hash(n + 90.0) * 0.4) + n), cos(t * (0.15 + hash(n + 60.0) * 0.35) + n * 1.7)) * 0.03;
                    vec2 place = vec2((hash(n) - 0.5) * aspect, hash(n + 30.0) * 0.72 - 0.3) + drift;
                    float size = (0.004 + hash(n + 120.0) * 0.016) * (0.8 + level(hash(n + 7.0)) * 1.3);
                    float d = length(p - place);
                    col = mix(col, ink, (1.0 - smoothstep(size - soft, size + soft, d)) * (0.2 + 0.7 * hash(n + 150.0)));
                }
            } else if (mode == 4) {
                for (int k = 0; k < 6; k++) {
                    float f = float(k);
                    float r = 0.12 + f * 0.061 + level(f / 6.0) * 0.05;
                    vec2 q = turned(p, f * 0.244 + t * (0.12 + f * 0.03));
                    float a = atan(q.y, q.x);
                    float wedge = TAU_ / 6.0;
                    float d = cos(mod(a, wedge) - wedge * 0.5) * length(q) - r * 0.866;
                    col = mix(col, ink, line(d, 0.0123, soft) * (0.9 - f * 0.12));
                }
            } else if (mode == 6) {
                // Six arms wound from the centre; the bass opens them a little.
                float r = length(p);
                float gap = 0.0615 * (1.0 + bass * 0.25);
                float v = fract((atan(p.y, p.x) / TAU_) * 6.0 - r / gap - t * 0.35);
                float edge = 1.0 - smoothstep(0.41, 0.43, r);
                col = mix(col, ink, line((v - 0.5) * gap, 0.0138, soft) * 0.75 * edge * smoothstep(0.0, 0.02, r));
            } else if (mode == 7) {
                for (int k = 0; k < 9; k++) {
                    float f = float(k);
                    vec2 axes = vec2(0.177 + f * 0.088, 0.06 + f * 0.012) * (1.0 + level(f / 9.0) * 0.18);
                    vec2 q = turned(p, f * 0.384 + t * (0.08 + f * 0.012));
                    float reach = length(q / axes);
                    float d = reach * (reach - 1.0) / max(length(q / (axes * axes)), 0.001);
                    col = mix(col, ink, line(d, 0.0109, soft) * max(0.2, 0.85 - f * 0.08));
                }
            } else {
                // Rays that leave the centre, and the star they come from.
                float r = length(p);
                for (int k = 0; k < 52; k++) {
                    float n = float(k) + 1.0;
                    float away = fract(hash(n + 40.0) + t * (0.05 + hash(n + 80.0) * 0.06) * (1.0 + bass));
                    vec2 q = turned(p, hash(n) * TAU_);
                    float from = 0.06 + away * 0.56, to = from * 1.27;
                    float along = step(from, q.x) * step(q.x, to);
                    col = mix(col, vec3(1.0), along * line(q.y, 0.0065, soft) * (0.25 + 0.45 * hash(n + 20.0)) * min(1.0, away * 6.0) * min(1.0, (1.0 - away) * 4.0));
                }
                float star = 0.05 * (1.0 + bass * 0.5);
                col = mix(col, ink, (1.0 - smoothstep(star - soft, star + soft, r)) * 0.75);
            }
            COLOR = vec4(col, 1.0);
        }
        """;

    /// <summary>Visualizer, automatic change and the pause while playing a game; shared by the XMB and the music section.</summary>
    private void ShowMusicPreferences(long profileId, Control opener, Action? saved = null)
    {
        var current = _database.Music.GetPreferences(profileId);
        var (window, ui, column, close) = CreateMusicBox("MusicPreferences", T("Preferencias de música", "Music preferences"), opener, 1000);
        var pause = new PrismToggle(ui, "MusicPauseForGames", T("Pausar la música al jugar", "Pause the music while playing"), T("Se reanuda al volver del juego.", "It resumes on return from the game."), current.PauseForGames);
        column.AddChild(pause);
        var visualizer = new PrismChoice(ui, "MusicVisualizerChoice", T("Visualizador de la XMB", "XMB visualizer"));
        foreach (var value in Enum.GetValues<MusicVisualizer>())
            visualizer.AddItem(VisualizerName(value));
        visualizer.Select((int)current.Visualizer);
        column.AddChild(visualizer);
        var auto = new PrismToggle(ui, "MusicAutoVisualizer", T("Cambiar de visualizador en cada canción", "Change the visualizer at every song"),
            T("En la XMB también se cambia con LB y RB, o Q y E.", "In the XMB it also changes with LB and RB, or Q and E."), current.AutoVisualizer);
        column.AddChild(auto);
        var (_, apply) = MusicFoot(ui, column, "MusicPreferencesStatus", T("Guardar", "Save"), "check");
        apply.Pressed += () =>
        {
            _database.Music.SavePreferences(profileId, _database.Music.GetPreferences(profileId) with
            {
                Visualizer = (MusicVisualizer)visualizer.Selected, AutoVisualizer = auto.ButtonPressed, PauseForGames = pause.ButtonPressed
            });
            window.Dialog.Hide();
            saved?.Invoke();
        };
        SetFocusRows(null, [close], [pause], visualizer.First?.GetParent().GetChildren().OfType<Control>() ?? [], [auto], [apply]);
        OpenFullScreenWindow(window.Dialog, pause);
    }

}
