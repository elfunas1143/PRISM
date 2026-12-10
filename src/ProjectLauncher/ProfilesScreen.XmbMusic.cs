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
    private const long XmbFolderSoundtracks = -1, XmbFolderAlbums = -2, XmbFolderPlaylists = -3, XmbFavoriteSongs = -10, XmbDownloadedSongs = -11;
    private const int VisualizerBands = 32;
    private const double VisualizerAutoSeconds = 30, VisualizerIdleSeconds = 10;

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

        float level(float x) { return bands[clamp(int(x * 32.0), 0, 31)]; }
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

        void fragment() {
            vec2 uv = UV;
            float t = TIME * motion;
            float bass = (bands[0] + bands[1] + bands[2] + bands[3]) * 0.25;
            vec3 col = base_color.rgb * (1.0 - 0.5 * uv.y) + base_color.rgb * 0.4;
            if (mode == 0) {
                for (int k = 0; k < 4; k++) {
                    float f = float(k);
                    float y = 0.5 + (f - 1.5) * 0.05 + sin(uv.x * (5.0 + f) + t * (0.5 + f * 0.25) + f * 1.7) * (0.06 + bass * 0.18);
                    col += tint.rgb * smoothstep(0.012 + bass * 0.03, 0.0, abs(uv.y - y)) * (0.35 + f * 0.12);
                }
            } else if (mode == 1) {
                float l = level(uv.x);
                float h = 1.0 - uv.y;
                float bar = step(fract(uv.x * 32.0), 0.82);
                col += tint.rgb * bar * step(h, l * 0.85 + 0.01) * (0.35 + h);
                col += tint.rgb * bar * step(abs(h - l * 0.85 - 0.03), 0.006) * 0.8;
            } else if (mode == 2) {
                vec2 p = (uv - 0.5) * vec2(aspect, 1.0);
                float r = length(p);
                float a = atan(p.y, p.x);
                float rings = sin(9.0 / (r + 0.06) - t * 4.0) * 0.5 + 0.5;
                float spokes = sin(a * 8.0 + t * 0.7 + bass * 3.0) * 0.5 + 0.5;
                col += tint.rgb * rings * (0.4 + spokes * 0.6) * (0.25 + bass) * smoothstep(0.02, 0.35, r);
            } else if (mode == 3) {
                vec2 p = uv * vec2(aspect, 1.0) * 10.0;
                vec2 cell = floor(p);
                vec2 f = fract(p) - 0.5;
                float h = hash(cell);
                vec2 drift = vec2(sin(t * (0.5 + h) + h * 6.28), cos(t * (1.5 - h) + h * 3.1)) * 0.3;
                float size = 0.04 + level(h) * 0.22;
                col += mix(vec3(1.0), tint.rgb, h) * smoothstep(size, 0.0, length(f - drift)) * (0.4 + h * 0.6);
            } else if (mode == 4) {
                vec2 p = (uv - 0.5) * vec2(aspect, 1.0);
                float angle = t * 0.35;
                mat2 turn = mat2(vec2(cos(angle), -sin(angle)), vec2(sin(angle), cos(angle)));
                float lines = 0.0;
                for (int k = 0; k < 5; k++) {
                    p = turn * p;
                    float scale = 0.08 + float(k) * 0.07 + level(float(k) / 5.0) * 0.08;
                    vec2 q = abs(p);
                    lines += smoothstep(0.005, 0.0, abs(max(q.x, q.y) - scale));
                }
                col += tint.rgb * lines;
            } else if (mode == 6) {
                // A warping plasma, as the 2000s players drew: the picture folds on itself and the bass pushes it.
                vec2 p = (uv - 0.5) * vec2(aspect, 1.0) * 2.2;
                float r = length(p);
                float a = atan(p.y, p.x) + t * 0.25 + bass * 1.5 / (r + 0.35);
                vec2 q = vec2(cos(a), sin(a)) * r;
                float v = sin(q.x * 3.0 + t) + sin(q.y * 4.0 - t * 1.3) + sin((q.x + q.y) * 2.5 + t * 0.7) + sin(r * 6.0 - t * 2.0);
                vec3 hue = 0.5 + 0.5 * cos(vec3(0.0, 2.1, 4.2) + v * 1.2 + t * 0.3);
                col = mix(col, hue * mix(vec3(1.0), tint.rgb, 0.45), 0.55 + bass * 0.35) * smoothstep(1.9, 0.2, r);
            } else if (mode == 7) {
                // Orbits of light around the centre: faint rings, each band a few sparks that the music swells.
                vec2 p = (uv - 0.5) * vec2(aspect, 1.0);
                vec3 light = vec3(0.0);
                for (int k = 0; k < 16; k++) {
                    float f = float(k) / 16.0;
                    float radius = 0.08 + f * 0.36 + level(f) * 0.06;
                    vec2 e = p * vec2(1.0, 1.0 / 0.62);
                    light += tint.rgb * 0.18 * exp(-pow((length(e) - radius) / 0.004, 2.0));
                    float angle = t * (0.25 + f * 0.6) * (mod(float(k), 2.0) * 2.0 - 1.0) + f * 17.0;
                    float size = 0.006 + level(f) * 0.012;
                    for (int s = 0; s < 3; s++) {
                        float b = angle + float(s) * 2.094;
                        vec2 spark = vec2(cos(b), sin(b) * 0.62) * radius;
                        light += mix(tint.rgb, vec3(1.0, 0.9, 0.7), f) * 1.4 * exp(-dot(p - spark, p - spark) / (size * size));
                    }
                }
                light += tint.rgb * 0.35 * exp(-dot(p, p) / (0.012 + bass * 0.02));
                col = col * 0.55 + light;
            } else {
                vec2 p = (uv - 0.5) * vec2(aspect, 1.0);
                for (int k = 0; k < 3; k++) {
                    float depth = fract(float(k) / 3.0 + t * 0.04 * (1.0 + bass * 2.0));
                    vec2 q = p / (depth + 0.05) * 3.0 + float(k) * 13.0;
                    vec2 cell = floor(q);
                    float h = hash(cell);
                    float star = step(0.88, h) * smoothstep(0.09, 0.0, length(fract(q) - 0.5)) * depth;
                    col += mix(vec3(1.0), tint.rgb, h) * star * 1.6;
                }
                col += tint.rgb * 0.1 * bass;
            }
            COLOR = vec4(col, 1.0);
        }
        """;

    /// <summary>Visualizer, automatic change and the pause while playing a game; shared by the XMB and the music section.</summary>
    private void ShowMusicPreferences(long profileId, Control opener, Action? saved = null)
    {
        var current = _database.Music.GetPreferences(profileId);
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicPreferences", T("Preferencias de música", "Music preferences"), opener);
        var visualizer = ShelfChoice(body, "MusicVisualizerChoice", T("Visualizador de la XMB", "XMB visualizer"), (int)current.Visualizer,
            [.. Enum.GetValues<MusicVisualizer>().Select(VisualizerName)]);
        var auto = new CheckBox { Name = "MusicAutoVisualizer", Text = T("Cambiar de visualizador automáticamente", "Change the visualizer automatically"),
            ButtonPressed = current.AutoVisualizer };
        body.AddChild(auto);
        var pause = new CheckBox { Name = "MusicPauseForGames", Text = T("Pausar la música al jugar y reanudarla al volver", "Pause the music while playing and resume it on return"),
            ButtonPressed = current.PauseForGames };
        body.AddChild(pause);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("En la XMB, LB y RB (o Q y E) también cambian el visualizador mientras suena la música.",
                "In the XMB, LB and RB (or Q and E) also change the visualizer while music plays.")
        });
        apply.Pressed += () =>
        {
            _database.Music.SavePreferences(profileId, _database.Music.GetPreferences(profileId) with
            {
                Visualizer = (MusicVisualizer)visualizer.Selected, AutoVisualizer = auto.ButtonPressed, PauseForGames = pause.ButtonPressed
            });
            dialog.Hide();
            saved?.Invoke();
        };
        SetPreferencesFocus(apply, cancel, visualizer, auto, pause);
        OpenPreferencesDialog(dialog, new Vector2I(560, 400), visualizer);
    }
}
