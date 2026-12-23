using Godot;
using ProjectLauncher.Core;

/// <summary>The captures of the XMB's redesign (2026-12-23), one per screen of its canvas, with test art and a generated trailer.</summary>
public partial class ProfilesScreen
{
    private async Task XmbRedesignGallery(LauncherProfile profile, Dictionary<string, long> ids, string folder, string generated, Image hero,
        Func<string, double, Task> shot, Func<double, Task> wait)
    {
        async Task Send(InputEvent pressed, InputEvent released)
        {
            Input.ParseInputEvent(pressed);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Input.ParseInputEvent(released);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await wait(0.15);
        }
        Task Act(string action) => Send(new InputEventAction { Action = action, Pressed = true }, new InputEventAction { Action = action, Pressed = false });
        Task Button(JoyButton button) => Send(new InputEventJoypadButton { ButtonIndex = button, Pressed = true }, new InputEventJoypadButton { ButtonIndex = button, Pressed = false });

        foreach (var (key, id) in ids.Where(item => item.Key.StartsWith("ps2-") || item.Key.StartsWith("switch-") || item.Key.StartsWith("gamecube-")))
        {
            _database.Resources.Import(id, ResourceKind.Icon, Path.Combine(folder, "header.jpg"));
            _database.Resources.Import(id, ResourceKind.Logo, Path.Combine(folder, "logo.png"));
            _database.Resources.Import(id, ResourceKind.Background, Path.Combine(folder, "hero.jpg"));
        }
        long chosen = ids["ps2-05"];
        var games = _library.ListAll(profile.Id).Where(game => ids.Where(item => item.Key.StartsWith("ps2-")).Any(item => item.Value == game.Id)).Take(4).ToList();
        // A slow pan over the test art stands for the trailers.
        const int width = 640, height = 360, fps = 12, frames = 240;
        using var strip = (Image)hero.Duplicate();
        strip.Resize(Math.Max(width + 64, strip.GetWidth() * height / Math.Max(1, strip.GetHeight())), height, Image.Interpolation.Lanczos);
        strip.Convert(Image.Format.Rgb8);
        byte[] pixels = strip.GetData();
        int across = strip.GetWidth();
        long lastVideo = 0;
        foreach (var game in games.Append(_library.ListAll(profile.Id).Single(item => item.Id == chosen)).DistinctBy(game => game.Id))
        {
            string trailer = Path.Combine(generated, $"trailer-{game.Id}.avi");
            SyntheticVideo.WriteAvi(trailer, width, height, fps, frames / (double)fps, audio: true, paint: (frame, x, y) =>
            {
                int at = (y * across + x + frame * (across - width) / frames) * 3;
                return pixels[at] << 16 | pixels[at + 1] << 8 | pixels[at + 2];
            });
            lastVideo = _database.Videos.AddLocal(game.Id, trailer, VideoKind.Trailer);
        }
        _library.SavePersonalDetails(profile.Id, chosen, new PersonalGameDetails(true, 4));
        long session = _database.Sessions.Begin(profile.Id, chosen, DateTimeOffset.Now.AddDays(-1).AddHours(-1));
        var began = DateTimeOffset.Now.AddDays(-1).AddHours(-1);
        _database.Sessions.Observe(session, new SessionObservation(began, began.AddMinutes(140)));
        _database.Sessions.Close(session);
        _xmbLogos.Clear();
        _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default with { Theme = XmbTheme.Custom, WaveColor = "e8b0b5", BackgroundColor = "7a1722" });
        _database.Music.SavePreferences(profile.Id, _database.Music.GetPreferences(profile.Id) with { Visualizer = MusicVisualizer.Waves, AutoVisualizer = false });
        _music.SetRepeat(MusicRepeat.All);
        CloseAllWindows();
        _lastInput = InputKind.Controller;

        ShowXmb(profile, ShelfStore.PlatformKey("PlayStation 2"), chosen);
        await shot("juegos", 1.4);
        await shot("juegos-presentacion", 3.4);
        _viewOptions?.Invoke(null);
        await shot("opciones-1", 0.8);
        for (int step = 0; step < 2; step++)
            await Act("ui_down");
        await Act("ui_accept");
        await shot("opciones-2", 0.7);
        for (int step = 0; step < 5; step++)
            await Act("ui_down");
        await Act("ui_accept");
        for (int step = 0; step < 3; step++)
            await Act("ui_down");
        await shot("opciones-3", 0.7);
        await Act("ui_accept");
        await shot("opciones-valores", 0.6);
        for (int step = 0; step < 4; step++)
            _back?.Invoke();
        ShowXmb(profile, XmbMusicKey);
        await wait(0.4);
        await Act("ui_down");
        await shot("musica-carpetas", 1.0);
        await Act("ui_accept");
        await shot("musica-albumes", 1.0);
        await Act("ui_down");
        await Act("ui_accept");
        await wait(0.3);
        _back?.Invoke();
        await Act("ui_down");
        await Act("ui_accept");
        await Act("ui_down");
        await shot("musica-canciones", 1.0);
        await Act("ui_accept");
        await wait(0.6);
        _music.Seek(2_500);
        await shot("reproductor", 1.0);
        await Button(JoyButton.X);
        await shot("reproductor-cola", 0.6);
        await Button(JoyButton.X);
        await Button(JoyButton.Y);
        await shot("reproductor-visualizadores", 0.8);
        await Act("ui_right");
        await Act("ui_accept");
        await wait(9.8);
        await shot("reproductor-ambiente", 1.0);
        _back?.Invoke();
        _back?.Invoke();
        await shot("musica-sonando", 1.0);
        _back?.Invoke();
        _back?.Invoke();
        await shot("musica-sonando-carpetas", 1.0);
        for (int step = 0; step < 2; step++)
            await Act("ui_down");
        await shot("musica-sonando-ahora", 1.0);
        _music.Stop();
        ShowXmb(profile, XmbVideosKey);
        await wait(0.5);
        await Act("ui_down");
        await shot("videos", 1.0);
        await shot("videos-vista-previa", 5.0);
        await Act("ui_accept");
        await shot("trailer", 1.6);
        await Button(JoyButton.Y);
        await Act("ui_right");
        await Act("ui_accept");
        await shot("trailer-panel", 0.6);
        _back?.Invoke();
        await Button(JoyButton.Y);
        _video.Seek(Math.Max(0, _video.LengthMs - 1200));
        await shot("trailer-final", 3.2);
        _back?.Invoke();
        await wait(0.3);
    }
}
