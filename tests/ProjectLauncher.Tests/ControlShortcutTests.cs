using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class ControlShortcutTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("project-launcher-shortcuts-");

    public void Dispose() => _temp.Delete(recursive: true);

    private static readonly Dictionary<ShortcutAction, ShortcutBinding> None = [];

    [Fact]
    public void TheAutomaticAssignmentAvoidsTheConfirmAndBackButtons()
    {
        var western = ControlShortcuts.Resolve(new ControlPreferences(), None);
        // The assignment approved for the redesign (R1): A plays, X inspects, Y opens the game options, View searches,
        // Menu opens the universal menu; I, O, Ctrl+F and Tab on the keyboard, in every interface.
        Assert.Equal(new ShortcutInput(ControlShortcuts.ButtonX, ControlShortcuts.KeyI), western[ShortcutAction.Inspect]);
        Assert.Equal(new ShortcutInput(ControlShortcuts.ButtonY, ControlShortcuts.KeyO), western[ShortcutAction.ViewOptions]);
        Assert.Equal(new ShortcutInput(ControlShortcuts.ButtonBack, ControlShortcuts.KeyMaskCtrl | ControlShortcuts.KeyF), western[ShortcutAction.Search]);
        Assert.Equal(new ShortcutInput(ControlShortcuts.ButtonStart, ControlShortcuts.KeyTab), western[ShortcutAction.Universal]);
        Assert.Equal(new ShortcutInput(ControlShortcuts.Paddle1, ControlShortcuts.KeyF1), western[ShortcutAction.Menu]);
        Assert.Equal(new ShortcutInput(ControlShortcuts.Paddle2, ControlShortcuts.KeyF1 + 1), western[ShortcutAction.Interfaces]);
        Assert.Equal(ControlShortcuts.RightStick, western[ShortcutAction.Music].Button);
        Assert.Empty(ControlShortcuts.Conflicts(new ControlPreferences(), None));
        Assert.True(ControlShortcuts.GuideOpensUniversal(western));
        Assert.False(ControlShortcuts.GuideOpensUniversal(ControlShortcuts.Resolve(new ControlPreferences(),
            new Dictionary<ShortcutAction, ShortcutBinding> { [ShortcutAction.Music] = new(Button: ControlShortcuts.ButtonGuide) })));
        // Every face-button convention keeps the seven shortcuts free of conflicts.
        foreach (var confirm in Enum.GetValues<FaceButton>())
            foreach (var back in Enum.GetValues<FaceButton>().Where(back => back != confirm))
                Assert.Empty(ControlShortcuts.Conflicts(new ControlPreferences(Confirm: confirm, Back: back), None));

        // Confirming with the left button and going back with the top one moves inspect, options and music.
        var moved = new ControlPreferences(Confirm: FaceButton.Left, Back: FaceButton.Top);
        var inputs = ControlShortcuts.Resolve(moved, None);
        Assert.Equal(ControlShortcuts.RightStick, inputs[ShortcutAction.Inspect].Button);
        Assert.Equal(ControlShortcuts.LeftStick, inputs[ShortcutAction.ViewOptions].Button);
        Assert.Equal(ControlShortcuts.Misc1, inputs[ShortcutAction.Music].Button);
        Assert.Empty(ControlShortcuts.Conflicts(moved, None));
    }

    [Fact]
    public void ConflictsAreFoundForSharedReservedAndConfirmInputs()
    {
        var settings = new ControlPreferences();
        var shared = new Dictionary<ShortcutAction, ShortcutBinding>
        {
            [ShortcutAction.Inspect] = new(Button: ControlShortcuts.ButtonStart),
            [ShortcutAction.Music] = new(Key: ControlShortcuts.KeyF1)
        };
        var conflicts = ControlShortcuts.Conflicts(settings, shared);
        Assert.Contains(new ShortcutConflict(ShortcutAction.Universal, ShortcutConflictKind.SameButton, ShortcutAction.Inspect), conflicts);
        Assert.Contains(new ShortcutConflict(ShortcutAction.Music, ShortcutConflictKind.SameKey, ShortcutAction.Menu), conflicts);

        var reserved = new Dictionary<ShortcutAction, ShortcutBinding>
        {
            [ShortcutAction.Menu] = new(ControlShortcuts.ButtonA, ControlShortcuts.KeyEnter),
            [ShortcutAction.Universal] = new(Button: ControlShortcuts.LeftShoulder, Key: ControlShortcuts.KeyShift)
        };
        conflicts = ControlShortcuts.Conflicts(settings, reserved);
        Assert.Contains(new ShortcutConflict(ShortcutAction.Menu, ShortcutConflictKind.ConfirmOrBack), conflicts);
        Assert.Contains(new ShortcutConflict(ShortcutAction.Menu, ShortcutConflictKind.KeyReserved), conflicts);
        Assert.Contains(new ShortcutConflict(ShortcutAction.Universal, ShortcutConflictKind.ButtonNotAllowed), conflicts);
        Assert.Contains(new ShortcutConflict(ShortcutAction.Universal, ShortcutConflictKind.KeyReserved), conflicts);
        Assert.True(ControlShortcuts.KeyReserved(ControlShortcuts.KeyDown));
        Assert.False(ControlShortcuts.KeyReserved(ControlShortcuts.KeyF1 + 8));
        // Tab and keys with modifiers are free; Shift+Tab, reserved keys with modifiers and modifiers alone are not.
        Assert.False(ControlShortcuts.KeyReserved(ControlShortcuts.KeyTab));
        Assert.False(ControlShortcuts.KeyReserved(ControlShortcuts.KeyMaskCtrl | ControlShortcuts.KeyF));
        Assert.True(ControlShortcuts.KeyReserved(ControlShortcuts.KeyMaskShift | ControlShortcuts.KeyTab));
        Assert.True(ControlShortcuts.KeyReserved(ControlShortcuts.KeyMaskCtrl | ControlShortcuts.KeyEnter));
        Assert.True(ControlShortcuts.KeyReserved(ControlShortcuts.KeyMaskCtrl | ControlShortcuts.KeyShift + 1));
        Assert.True(ControlShortcuts.ButtonAllowed(ControlShortcuts.Touchpad));
        Assert.False(ControlShortcuts.ButtonAllowed(12));
    }

    [Fact]
    public void ShortcutsArePersistedResetAndRefusedWhenConflicting()
    {
        string path = Path.Combine(_temp.FullName, "data.sqlite");
        var database = new LauncherDatabase(path);
        var settings = new ControlPreferences(ControllerSymbols.PlayStation);
        var custom = new Dictionary<ShortcutAction, ShortcutBinding>
        {
            [ShortcutAction.Menu] = new(ControlShortcuts.Misc1, ControlShortcuts.KeyF1 + 8),
            [ShortcutAction.Universal] = new(Key: 'G')
        };
        database.Shortcuts.Save(settings, custom);
        var reopened = new LauncherDatabase(path);
        Assert.Equal(settings, reopened.Preferences.GetControls());
        Assert.Equal(custom, reopened.Shortcuts.Get());
        Assert.Equal(new ShortcutInput(ControlShortcuts.ButtonStart, 'G'),
            ControlShortcuts.Resolve(settings, reopened.Shortcuts.Get())[ShortcutAction.Universal]);

        // A conflicting assignment changes nothing.
        var clash = new Dictionary<ShortcutAction, ShortcutBinding> { [ShortcutAction.Inspect] = new(Button: ControlShortcuts.Misc1) };
        Assert.Throws<ArgumentException>(() => reopened.Shortcuts.Save(settings, custom.Concat(clash).ToDictionary()));
        Assert.Equal(custom, reopened.Shortcuts.Get());

        reopened.Shortcuts.Save(new ControlPreferences(), None);
        Assert.Empty(reopened.Shortcuts.Get());
    }
}
