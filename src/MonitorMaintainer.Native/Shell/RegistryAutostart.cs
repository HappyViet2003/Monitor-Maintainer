using Microsoft.Win32;

namespace MonitorMaintainer.Native.Shell;

/// <summary>
/// Start with Windows via HKCU\...\Run. The default value name matches build/install.ps1 -Uninstall;
/// tests pass their own name so they never touch the real entry.
/// </summary>
public sealed class RegistryAutostart(string executablePath, string valueName = RegistryAutostart.ValueName)
{
    public const string ValueName = "Monitor-Maintainer";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private string Command => $"\"{executablePath}\" --autostart";

    /// <summary>True when the app starts with Windows from exactly this executable.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return string.Equals(key?.GetValue(valueName) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            key.SetValue(valueName, Command);
        }
        else if (key.GetValue(valueName) is not null)
        {
            key.DeleteValue(valueName);
        }
    }
}
