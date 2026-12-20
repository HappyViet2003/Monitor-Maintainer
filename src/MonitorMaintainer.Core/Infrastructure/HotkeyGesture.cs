namespace MonitorMaintainer.Core.Infrastructure;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
}

/// <summary>A global hotkey such as <c>Ctrl+Alt+Shift+R</c>; <see cref="VirtualKey"/> is the Windows key code.</summary>
public sealed record HotkeyGesture(HotkeyModifiers Modifiers, int VirtualKey)
{
    public static bool TryParse(string? text, out HotkeyGesture? gesture)
    {
        gesture = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        int? key = null;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var part = raw.ToUpperInvariant();
            switch (part)
            {
                case "CTRL" or "STRG" or "CONTROL":
                    modifiers |= HotkeyModifiers.Control;
                    break;
                case "ALT":
                    modifiers |= HotkeyModifiers.Alt;
                    break;
                case "SHIFT" or "UMSCHALT":
                    modifiers |= HotkeyModifiers.Shift;
                    break;
                case "WIN" or "WINDOWS":
                    modifiers |= HotkeyModifiers.Windows;
                    break;
                default:
                    if (key is not null || ToVirtualKey(part) is not { } vk)
                    {
                        return false;
                    }

                    key = vk;
                    break;
            }
        }

        if (key is null || modifiers == HotkeyModifiers.None)
        {
            return false;
        }

        gesture = new HotkeyGesture(modifiers, key.Value);
        return true;
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) { parts.Add("Strg"); }
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) { parts.Add("Alt"); }
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) { parts.Add("Umschalt"); }
        if (Modifiers.HasFlag(HotkeyModifiers.Windows)) { parts.Add("Win"); }
        parts.Add(KeyName(VirtualKey));
        return string.Join('+', parts);
    }

    private static int? ToVirtualKey(string key) => key switch
    {
        { Length: 1 } when char.IsAsciiLetterUpper(key[0]) || char.IsAsciiDigit(key[0]) => key[0],
        ['F', .. var n] when int.TryParse(n, out var f) && f is >= 1 and <= 24 => 0x70 + f - 1,
        "PAUSE" => 0x13,
        "HOME" or "POS1" => 0x24,
        "END" or "ENDE" => 0x23,
        _ => null,
    };

    private static string KeyName(int vk) => vk switch
    {
        >= 0x70 and <= 0x87 => $"F{vk - 0x70 + 1}",
        0x13 => "Pause",
        0x24 => "Pos1",
        0x23 => "Ende",
        _ => ((char)vk).ToString(),
    };
}
