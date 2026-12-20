using System.IO.Abstractions.TestingHelpers;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.Core.Tests.Infrastructure;

public class SettingsAndHotkeyTests
{
    private static readonly AppPaths Paths = new(@"C:\mm");
    private readonly MockFileSystem _fs = new();

    [Fact]
    public void Settings_have_safe_defaults()
    {
        var settings = new SettingsStore(Paths, _fs).Load();

        settings.ShouldBe(new AppSettings());
        settings.CountdownSeconds.ShouldBe(15);
        settings.AudioTimeoutSeconds.ShouldBe(15);
        settings.EmergencyHotkey.ShouldBe("Ctrl+Alt+Shift+R");
    }

    [Fact]
    public void Settings_are_clamped_and_roundtripped()
    {
        var store = new SettingsStore(Paths, _fs);

        store.Save(new AppSettings { CountdownSeconds = 1, AudioTimeoutSeconds = 500, EmergencyHotkey = " " });

        store.Load().ShouldBe(new AppSettings { CountdownSeconds = 5, AudioTimeoutSeconds = 120 });
        new AppSettings { CountdownSeconds = 30, AudioTimeoutSeconds = -1 }.Normalized().ShouldBe(new AppSettings { CountdownSeconds = 30, AudioTimeoutSeconds = 0 });
        Should.Throw<ArgumentNullException>(() => store.Save(null!));
    }

    [Fact]
    public void Damaged_or_hand_edited_settings_fall_back_safely()
    {
        _fs.AddFile(Paths.SettingsFile, new MockFileData("{ kaputt"));
        new SettingsStore(Paths, _fs).Load().ShouldBe(new AppSettings());

        _fs.File.WriteAllText(Paths.SettingsFile, """{ "countdownSeconds": 999 }""");
        new SettingsStore(Paths, _fs).Load().CountdownSeconds.ShouldBe(120);
    }

    [Theory]
    [InlineData("Ctrl+Alt+Shift+R", HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, 'R', "Strg+Alt+Umschalt+R")]
    [InlineData("strg + umschalt + 7", HotkeyModifiers.Control | HotkeyModifiers.Shift, '7', "Strg+Umschalt+7")]
    [InlineData("Win+F12", HotkeyModifiers.Windows, 0x7B, "Win+F12")]
    [InlineData("Control+Windows+Pause", HotkeyModifiers.Control | HotkeyModifiers.Windows, 0x13, "Strg+Win+Pause")]
    [InlineData("Alt+Pos1", HotkeyModifiers.Alt, 0x24, "Alt+Pos1")]
    [InlineData("Alt+Home", HotkeyModifiers.Alt, 0x24, "Alt+Pos1")]
    [InlineData("Shift+Ende", HotkeyModifiers.Shift, 0x23, "Umschalt+Ende")]
    [InlineData("Shift+End", HotkeyModifiers.Shift, 0x23, "Umschalt+Ende")]
    [InlineData("Alt+F1", HotkeyModifiers.Alt, 0x70, "Alt+F1")]
    public void Parses_hotkeys_and_names_them_in_german(string text, HotkeyModifiers modifiers, int key, string german)
    {
        HotkeyGesture.TryParse(text, out var gesture).ShouldBeTrue();

        gesture.ShouldBe(new HotkeyGesture(modifiers, key));
        gesture!.ToString().ShouldBe(german);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("R")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+R+T")]
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+F0")]
    [InlineData("Ctrl+Fx")]
    [InlineData("Ctrl+Leertaste")]
    [InlineData("Ctrl+ä")]
    public void Rejects_invalid_hotkeys(string? text)
    {
        HotkeyGesture.TryParse(text, out var gesture).ShouldBeFalse();
        gesture.ShouldBeNull();
    }
}
