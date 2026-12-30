using System.Globalization;
using System.Text;

namespace GhostOverlay.Services;

/// <summary>解析后的热键组合，可直接传给 Win32 RegisterHotKey。</summary>
internal readonly record struct HotkeyGesture(uint Modifiers, uint VirtualKey, string DisplayText);

/// <summary>
/// 将配置文件中的热键文本（例如 "F6"、"Ctrl+Shift+F6"）解析为 Win32 虚拟键与修饰键。
/// 第一阶段仅支持单个切换热键，后续可在此基础上扩展完整自定义快捷键配置。
/// </summary>
internal static class HotkeyParser
{
    public const string DefaultHotkeyText = "F6";

    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;
    public const uint ModNoRepeat = 0x4000;

    private static readonly IReadOnlyDictionary<string, (uint VirtualKey, string Display)> NamedKeys =
        new Dictionary<string, (uint VirtualKey, string Display)>(StringComparer.OrdinalIgnoreCase)
        {
            ["SPACE"] = (0x20, "Space"),
            ["TAB"] = (0x09, "Tab"),
            ["ENTER"] = (0x0D, "Enter"),
            ["RETURN"] = (0x0D, "Enter"),
            ["ESC"] = (0x1B, "Esc"),
            ["ESCAPE"] = (0x1B, "Esc"),
            ["BACKSPACE"] = (0x08, "Backspace"),
            ["INSERT"] = (0x2D, "Insert"),
            ["DELETE"] = (0x2E, "Delete"),
            ["HOME"] = (0x24, "Home"),
            ["END"] = (0x23, "End"),
            ["PAGEUP"] = (0x21, "PageUp"),
            ["PGUP"] = (0x21, "PageUp"),
            ["PAGEDOWN"] = (0x22, "PageDown"),
            ["PGDN"] = (0x22, "PageDown"),
            ["UP"] = (0x26, "Up"),
            ["ARROWUP"] = (0x26, "Up"),
            ["DOWN"] = (0x28, "Down"),
            ["ARROWDOWN"] = (0x28, "Down"),
            ["LEFT"] = (0x25, "Left"),
            ["ARROWLEFT"] = (0x25, "Left"),
            ["RIGHT"] = (0x27, "Right"),
            ["ARROWRIGHT"] = (0x27, "Right"),
            ["PAUSE"] = (0x13, "Pause"),
            ["PRINTSCREEN"] = (0x2C, "PrintScreen"),
            ["PRTSC"] = (0x2C, "PrintScreen"),
            ["SCROLLLOCK"] = (0x91, "ScrollLock"),
            ["CAPSLOCK"] = (0x14, "CapsLock"),
            ["NUMLOCK"] = (0x90, "NumLock"),
            ["NUMPAD0"] = (0x60, "Numpad0"),
            ["NUMPAD1"] = (0x61, "Numpad1"),
            ["NUMPAD2"] = (0x62, "Numpad2"),
            ["NUMPAD3"] = (0x63, "Numpad3"),
            ["NUMPAD4"] = (0x64, "Numpad4"),
            ["NUMPAD5"] = (0x65, "Numpad5"),
            ["NUMPAD6"] = (0x66, "Numpad6"),
            ["NUMPAD7"] = (0x67, "Numpad7"),
            ["NUMPAD8"] = (0x68, "Numpad8"),
            ["NUMPAD9"] = (0x69, "Numpad9"),
            ["NUMPADMULTIPLY"] = (0x6A, "NumpadMultiply"),
            ["NUMPADADD"] = (0x6B, "NumpadAdd"),
            ["NUMPADSUBTRACT"] = (0x6D, "NumpadSubtract"),
            ["NUMPADDECIMAL"] = (0x6E, "NumpadDecimal"),
            ["NUMPADDIVIDE"] = (0x6F, "NumpadDivide"),
        };

    public static bool TryParse(string? text, out HotkeyGesture gesture, out string error)
    {
        gesture = default;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            error = "快捷键不能为空";
            return false;
        }

        string[] parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Any(string.IsNullOrEmpty))
        {
            error = "快捷键格式无效";
            return false;
        }

        uint modifiers = ModNoRepeat;
        string? keyToken = null;

        foreach (string part in parts)
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= ModControl;
                    break;
                case "ALT":
                    modifiers |= ModAlt;
                    break;
                case "SHIFT":
                    modifiers |= ModShift;
                    break;
                case "WIN":
                case "WINDOWS":
                    modifiers |= ModWin;
                    break;
                default:
                    if (keyToken != null)
                    {
                        error = "快捷键只能包含一个主按键";
                        return false;
                    }

                    keyToken = part;
                    break;
            }
        }

        if (keyToken == null)
        {
            error = "快捷键缺少主按键";
            return false;
        }

        if (!TryMapKey(keyToken, out uint virtualKey, out string keyDisplay))
        {
            error = $"不支持的按键：{keyToken}";
            return false;
        }

        var display = new StringBuilder();
        if ((modifiers & ModControl) != 0)
        {
            display.Append("Ctrl+");
        }

        if ((modifiers & ModAlt) != 0)
        {
            display.Append("Alt+");
        }

        if ((modifiers & ModShift) != 0)
        {
            display.Append("Shift+");
        }

        if ((modifiers & ModWin) != 0)
        {
            display.Append("Win+");
        }

        display.Append(keyDisplay);
        gesture = new HotkeyGesture(modifiers, virtualKey, display.ToString());
        return true;
    }

    private static bool TryMapKey(string token, out uint virtualKey, out string display)
    {
        virtualKey = 0;
        display = string.Empty;

        string upper = token.ToUpperInvariant();

        if (upper.Length == 1)
        {
            char c = upper[0];
            if (c is >= 'A' and <= 'Z')
            {
                virtualKey = c;
                display = c.ToString();
                return true;
            }

            if (c is >= '0' and <= '9')
            {
                virtualKey = c;
                display = c.ToString();
                return true;
            }
        }

        if (upper.Length is 2 or 3 && upper[0] == 'F' &&
            int.TryParse(upper.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int functionNumber) &&
            functionNumber is >= 1 and <= 24 &&
            upper == "F" + functionNumber.ToString(CultureInfo.InvariantCulture))
        {
            virtualKey = (uint)(0x70 + functionNumber - 1);
            display = "F" + functionNumber.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (NamedKeys.TryGetValue(upper, out (uint VirtualKey, string Display) named))
        {
            virtualKey = named.VirtualKey;
            display = named.Display;
            return true;
        }

        return false;
    }
}
