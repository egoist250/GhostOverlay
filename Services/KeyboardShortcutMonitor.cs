using GhostOverlay.Interop;
using GhostOverlay.Models;

namespace GhostOverlay.Services;

internal enum ShortcutAction
{
    MapPanel = 0,
    NextFloor = 1,
    PauseResume = 2,
    ManualMapSelect = 3,
    GhostQuery = 4,
    ManualEndRound = 5,
}

internal static class ShortcutResolver
{
    public static IReadOnlyDictionary<ShortcutAction, HotkeyGesture> Resolve(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var defaults = new UserSettings();
        return new Dictionary<ShortcutAction, HotkeyGesture>
        {
            [ShortcutAction.MapPanel] = ParseOrFallback(settings.Shortcuts?.MapPanel, defaults.Shortcuts.MapPanel),
            [ShortcutAction.GhostQuery] = ParseOrFallback(settings.Shortcuts?.GhostQuery, defaults.Shortcuts.GhostQuery),
            [ShortcutAction.NextFloor] = ParseOrFallback(settings.Shortcuts?.NextFloor, defaults.Shortcuts.NextFloor),
            [ShortcutAction.PauseResume] = ParseOrFallback(settings.Shortcuts?.PauseResume, defaults.Shortcuts.PauseResume),
            [ShortcutAction.ManualMapSelect] = ParseOrFallback(settings.Shortcuts?.ManualMapSelect, defaults.Shortcuts.ManualMapSelect),
            [ShortcutAction.ManualEndRound] = ParseOrFallback(settings.Shortcuts?.ManualEndRound, defaults.Shortcuts.ManualEndRound),
        };
    }

    private static HotkeyGesture ParseOrFallback(string? configured, string fallback)
    {
        if (HotkeyParser.TryParse(configured, out HotkeyGesture gesture, out _))
        {
            return gesture;
        }

        HotkeyParser.TryParse(fallback, out HotkeyGesture defaultGesture, out _);
        return defaultGesture;
    }
}

/// <summary>
/// 观察式快捷键监视器：仅在满足条件时用 GetAsyncKeyState 读取按键状态并自行检测按下沿，
/// 从不注册全局热键、不挂钩键盘、不拦截或模拟任何输入。游戏仍会正常收到这些按键。
/// 主按键必须与配置的修饰键状态完全一致，避免 Ctrl+F6 误触发普通 F6。
/// </summary>
internal sealed class KeyboardShortcutMonitor
{
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLeftWindows = 0x5B;
    private const int VkRightWindows = 0x5C;

    private readonly Func<int, bool> _isKeyDown;
    private readonly Dictionary<ShortcutAction, bool> _previous = new();

    public KeyboardShortcutMonitor(Func<int, bool>? keyStateProvider = null)
    {
        _isKeyDown = keyStateProvider ?? (vk => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0);
    }

    /// <summary>把当前各绑定状态写入“上一帧”而不产生触发；用于游戏重新获得焦点或本局刚激活时。</summary>
    public void SyncStates(IReadOnlyDictionary<ShortcutAction, HotkeyGesture> bindings)
    {
        foreach ((ShortcutAction action, HotkeyGesture gesture) in bindings)
        {
            _previous[action] = IsDown(gesture);
        }
    }

    public void Reset()
    {
        _previous.Clear();
    }

    /// <summary>
    /// 更新全部绑定的上一帧状态；仅当 down 从未按下变为按下且 action 被允许时返回触发。
    /// onlyAllowedAction 非空时（例如暂停中只允许 PauseResume），其他动作只更新状态不触发。
    /// </summary>
    public IReadOnlyList<ShortcutAction> Poll(
        IReadOnlyDictionary<ShortcutAction, HotkeyGesture> bindings,
        ShortcutAction? onlyAllowedAction,
        out bool mapPanelKeyDown)
    {
        List<ShortcutAction>? triggered = null;
        mapPanelKeyDown = false;

        foreach ((ShortcutAction action, HotkeyGesture gesture) in bindings)
        {
            bool down = IsDown(gesture);
            bool wasDown = _previous.TryGetValue(action, out bool previous) && previous;
            _previous[action] = down;

            if (action == ShortcutAction.MapPanel)
            {
                mapPanelKeyDown = down;
            }

            if (down && !wasDown && (onlyAllowedAction == null || onlyAllowedAction == action))
            {
                (triggered ??= new List<ShortcutAction>()).Add(action);
            }
        }

        return triggered ?? (IReadOnlyList<ShortcutAction>)Array.Empty<ShortcutAction>();
    }

    public bool IsDown(HotkeyGesture gesture)
    {
        bool ctrl = _isKeyDown(VkControl);
        bool alt = _isKeyDown(VkMenu);
        bool shift = _isKeyDown(VkShift);
        bool win = _isKeyDown(VkLeftWindows) || _isKeyDown(VkRightWindows);

        bool wantCtrl = (gesture.Modifiers & HotkeyParser.ModControl) != 0;
        bool wantAlt = (gesture.Modifiers & HotkeyParser.ModAlt) != 0;
        bool wantShift = (gesture.Modifiers & HotkeyParser.ModShift) != 0;
        bool wantWin = (gesture.Modifiers & HotkeyParser.ModWin) != 0;

        if (ctrl != wantCtrl || alt != wantAlt || shift != wantShift || win != wantWin)
        {
            return false;
        }

        return _isKeyDown((int)gesture.VirtualKey);
    }
}
