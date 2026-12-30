using GhostOverlay.Models;

namespace GhostOverlay.Services;

internal sealed record SettingsValidationResult(
    bool IsValid,
    UserSettings? Settings,
    IReadOnlyList<string> Errors);

/// <summary>
/// 校验快捷键、地图显示模式与界面大小。快捷键只做观察式轮询，不占用或拦截游戏输入。
/// </summary>
internal static class SettingsValidator
{
    private const uint ModifierMask = HotkeyParser.ModAlt | HotkeyParser.ModControl | HotkeyParser.ModShift | HotkeyParser.ModWin;

    private static readonly HashSet<uint> LikelyGameDefaultKeys = BuildLikelyGameDefaultKeys();

    public static SettingsValidationResult Validate(UserSettings? candidate)
    {
        var errors = new List<string>();
        if (candidate == null)
        {
            return new SettingsValidationResult(false, null, new[] { "设置对象为空。" });
        }

        if (candidate.Shortcuts == null)
        {
            return new SettingsValidationResult(false, null, new[] { "快捷键设置为空。" });
        }

        UserSettings normalized = candidate.Clone();

        var parsed = new List<(string Label, HotkeyGesture Gesture)>();
        HotkeyGesture? mapPanel = ValidateShortcut("打开/关闭地图快捷键", normalized.Shortcuts.MapPanel, errors, parsed);
        HotkeyGesture? ghostQuery = ValidateShortcut("打开/关闭鬼魂查询快捷键", normalized.Shortcuts.GhostQuery, errors, parsed);
        HotkeyGesture? nextFloor = ValidateShortcut("切换楼层快捷键", normalized.Shortcuts.NextFloor, errors, parsed);
        HotkeyGesture? pause = ValidateShortcut("暂停/恢复快捷键", normalized.Shortcuts.PauseResume, errors, parsed);
        HotkeyGesture? manualMap = ValidateShortcut("选择/更换地图快捷键", normalized.Shortcuts.ManualMapSelect, errors, parsed);
        HotkeyGesture? manualEnd = ValidateShortcut("手动结束调查快捷键", normalized.Shortcuts.ManualEndRound, errors, parsed);

        if (mapPanel is not null) normalized.Shortcuts.MapPanel = mapPanel.Value.DisplayText;
        if (ghostQuery is not null) normalized.Shortcuts.GhostQuery = ghostQuery.Value.DisplayText;
        if (nextFloor is not null) normalized.Shortcuts.NextFloor = nextFloor.Value.DisplayText;
        if (pause is not null) normalized.Shortcuts.PauseResume = pause.Value.DisplayText;
        if (manualMap is not null) normalized.Shortcuts.ManualMapSelect = manualMap.Value.DisplayText;
        if (manualEnd is not null) normalized.Shortcuts.ManualEndRound = manualEnd.Value.DisplayText;

        for (int i = 0; i < parsed.Count; i++)
        {
            for (int j = i + 1; j < parsed.Count; j++)
            {
                if (AreSameCombination(parsed[i].Gesture, parsed[j].Gesture))
                {
                    errors.Add($"快捷键重复绑定：{parsed[i].Label}与{parsed[j].Label}都使用 {parsed[i].Gesture.DisplayText}。");
                }
            }
        }

        if (!Enum.IsDefined(normalized.MapPanelMode))
        {
            errors.Add("地图显示模式无效。");
        }

        ValidateScale("界面大小", normalized.UiScalePercent, errors);
        ValidateScale("地图面板大小", normalized.MapPanelScalePercent, errors);
        ValidateScale("鬼魂面板大小", normalized.GhostPanelScalePercent, errors);

        if (normalized.LinkPanelScale)
        {
            normalized.MapPanelScalePercent = normalized.UiScalePercent;
            normalized.GhostPanelScalePercent = normalized.UiScalePercent;
        }

        return new SettingsValidationResult(errors.Count == 0, errors.Count == 0 ? normalized : null, errors);
    }

    public static bool AreSameCombination(HotkeyGesture left, HotkeyGesture right) =>
        left.VirtualKey == right.VirtualKey &&
        (left.Modifiers & ModifierMask) == (right.Modifiers & ModifierMask);

    public static bool TryParseShortcut(string? text, out HotkeyGesture gesture)
    {
        gesture = default;
        return !string.IsNullOrWhiteSpace(text) &&
               HotkeyParser.TryParse(text.Trim(), out gesture, out _);
    }

    private static HotkeyGesture? ValidateShortcut(
        string label,
        string? text,
        List<string> errors,
        List<(string Label, HotkeyGesture Gesture)> parsed)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            errors.Add($"{label}不能为空。");
            return null;
        }

        string trimmed = text.Trim();
        if (!HotkeyParser.TryParse(trimmed, out HotkeyGesture gesture, out string error))
        {
            errors.Add($"{label}“{trimmed}”无效：{error}。");
            return null;
        }

        if (IsLikelyGameDefaultConflict(gesture))
        {
            errors.Add($"{label}“{gesture.DisplayText}”可能与游戏默认键位冲突，请改用功能键或带 Ctrl/Alt 的组合。");
            return null;
        }

        parsed.Add((label, gesture));
        return gesture;
    }

    private static bool IsLikelyGameDefaultConflict(HotkeyGesture gesture)
    {
        if ((gesture.Modifiers & (HotkeyParser.ModControl | HotkeyParser.ModAlt | HotkeyParser.ModWin)) != 0)
        {
            return false;
        }

        return LikelyGameDefaultKeys.Contains(gesture.VirtualKey);
    }

    private static void ValidateScale(string label, double value, List<string> errors)
    {
        if (!double.IsFinite(value) || value < UiScale.MinPercent - 0.0001 || value > UiScale.MaxPercent + 0.0001)
        {
            errors.Add($"{label}必须在 40% 到 120% 之间。");
            return;
        }

        double steps = (value - UiScale.MinPercent) / UiScale.StepPercent;
        if (Math.Abs(steps - Math.Round(steps)) > 0.01)
        {
            errors.Add($"{label}必须按 5% 步进。");
        }
    }

    private static HashSet<uint> BuildLikelyGameDefaultKeys()
    {
        var keys = new HashSet<uint>();
        foreach (char c in "WASDEFGJVBTYUCXZ")
        {
            keys.Add(c);
        }

        keys.Add(0x20);
        keys.Add(0x09);
        keys.Add(0x0D);
        keys.Add(0x1B);
        for (uint vk = 0x30; vk <= 0x39; vk++)
        {
            keys.Add(vk);
        }

        return keys;
    }
}
