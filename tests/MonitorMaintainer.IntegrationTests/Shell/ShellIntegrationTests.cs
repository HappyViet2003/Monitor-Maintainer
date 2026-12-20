using Microsoft.Win32;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Native.Shell;

namespace MonitorMaintainer.IntegrationTests.Shell;

/// <summary>Autostart and hotkey against the real Windows APIs; both clean up after themselves.</summary>
[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public sealed class ShellIntegrationTests : IDisposable
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Never the real "Monitor-Maintainer" value: the user's own autostart entry stays untouched.
    private readonly string _valueName = $"Monitor-Maintainer-Test-{Guid.NewGuid():N}";

    [Fact]
    public void Autostart_writes_and_removes_its_run_entry()
    {
        var autostart = new RegistryAutostart(@"C:\Programme\Monitor-Maintainer\Monitor-Maintainer.exe", _valueName);
        autostart.IsEnabled.ShouldBeFalse();

        autostart.SetEnabled(true);

        autostart.IsEnabled.ShouldBeTrue();
        RunValue().ShouldBe("\"C:\\Programme\\Monitor-Maintainer\\Monitor-Maintainer.exe\" --autostart");

        autostart.SetEnabled(false);
        autostart.IsEnabled.ShouldBeFalse();
        RunValue().ShouldBeNull();
        autostart.SetEnabled(false); // Removing twice is fine.
    }

    [Fact]
    public void Autostart_of_another_exe_is_not_reported_as_ours()
    {
        new RegistryAutostart(@"C:\alt\Monitor-Maintainer.exe", _valueName).SetEnabled(true);

        new RegistryAutostart(@"C:\neu\Monitor-Maintainer.exe", _valueName).IsEnabled.ShouldBeFalse();
        RegistryAutostart.ValueName.ShouldBe("Monitor-Maintainer");
    }

    [Fact]
    public void Hotkey_is_exclusive_until_it_is_released()
    {
        HotkeyGesture.TryParse("Ctrl+Alt+Shift+Win+F24", out var gesture).ShouldBeTrue();

        using (var first = GlobalHotkey.TryRegister(IntPtr.Zero, 0x4D4D, gesture!, out var firstError))
        {
            first.ShouldNotBeNull($"Fehlercode {firstError}");
            first.Id.ShouldBe(0x4D4D);

            GlobalHotkey.TryRegister(IntPtr.Zero, 0x4D4E, gesture!, out var secondError).ShouldBeNull();
            secondError.ShouldBe(1409); // ERROR_HOTKEY_ALREADY_REGISTERED
        }

        using var again = GlobalHotkey.TryRegister(IntPtr.Zero, 0x4D4F, gesture!, out _);
        again.ShouldNotBeNull();
        again.Dispose();
        again.Dispose(); // Releasing twice is fine.
        GlobalHotkey.WmHotkey.ShouldBe(0x0312);
        Should.Throw<ArgumentNullException>(() => GlobalHotkey.TryRegister(IntPtr.Zero, 1, null!, out _));
    }

    public void Dispose()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(_valueName, throwOnMissingValue: false);
    }

    private string? RunValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(_valueName) as string;
    }
}
