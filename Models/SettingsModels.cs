using System.Globalization;

namespace GhostOverlay.Models;

internal enum MapPanelActivationMode
{
    /// <summary>按一次开启、再按一次关闭（默认；F6/F7 均按此语义）。</summary>
    Toggle = 0,

    /// <summary>按住查看：按住地图快捷键时显示，松开隐藏（旧版可选模式保留）。</summary>
    Hold = 1,
}

internal static class UiScale
{
    public const double MinPercent = 0.40;
    public const double MaxPercent = 1.20;
    public const double StepPercent = 0.05;
    public const double DefaultPercent = 0.50;

    public static double Clamp(double percent) =>
        Math.Clamp(double.IsFinite(percent) ? percent : DefaultPercent, MinPercent, MaxPercent);

    public static double Snap(double percent)
    {
        double clamped = Clamp(percent);
        double steps = Math.Round((clamped - MinPercent) / StepPercent, MidpointRounding.AwayFromZero);
        double snapped = MinPercent + steps * StepPercent;
        return Math.Round(Math.Clamp(snapped, MinPercent, MaxPercent), 2);
    }

    public static string Format(double percent) =>
        (Math.Round(percent * 100.0, 0)).ToString("0", CultureInfo.InvariantCulture) + "%";
}

internal sealed class ShortcutSettings
{
    public string MapPanel { get; set; } = "F6";

    /// <summary>打开/关闭右侧交互式鬼魂查询与证据筛选面板。</summary>
    public string GhostQuery { get; set; } = "F7";

    /// <summary>在当前方案内切换地图楼层。</summary>
    public string NextFloor { get; set; } = "F8";

    public string PauseResume { get; set; } = "F9";

    /// <summary>选择/更换地图（打开地图选择窗口）。</summary>
    public string ManualMapSelect { get; set; } = "F10";

    /// <summary>手动结束调查并清空本局地图/楼层/查询状态。</summary>
    public string ManualEndRound { get; set; } = "Ctrl+F12";

    public ShortcutSettings Clone() => new()
    {
        MapPanel = MapPanel,
        GhostQuery = GhostQuery,
        NextFloor = NextFloor,
        PauseResume = PauseResume,
        ManualMapSelect = ManualMapSelect,
        ManualEndRound = ManualEndRound,
    };
}

/// <summary>
/// 用户设置：默认仅保存在内存。仅当 RememberSettings 为 true 且用户点击保存时，
/// 才写入程序旁的便携配置文件（不写注册表、AppData 或系统目录）；写入失败仍回退为内存生效。
/// </summary>
internal sealed class UserSettings
{
    public ShortcutSettings Shortcuts { get; set; } = new();

    public MapPanelActivationMode MapPanelMode { get; set; } = MapPanelActivationMode.Toggle;

    /// <summary>界面大小（旧版 100% 为基准；范围 40%–120%，步进 5%，默认 50%）。</summary>
    public double UiScalePercent { get; set; } = UiScale.DefaultPercent;

    /// <summary>地图与鬼魂面板默认联动；关闭后可分别微调。</summary>
    public bool LinkPanelScale { get; set; } = true;

    public double MapPanelScalePercent { get; set; } = UiScale.DefaultPercent;

    public double GhostPanelScalePercent { get; set; } = UiScale.DefaultPercent;

    /// <summary>仅在勾选并保存时写入程序旁便携配置。</summary>
    public bool RememberSettings { get; set; }

    public static UserSettings CreateDefault() => new();

    /// <summary>旧版 100% 基准的界面物理 DIP 尺寸按比例换算：50% 时鬼魂窗 570×420，地图窗 560×640。</summary>
    public double EffectiveMapScalePercent => LinkPanelScale ? UiScalePercent : MapPanelScalePercent;

    public double EffectiveGhostScalePercent => LinkPanelScale ? UiScalePercent : GhostPanelScalePercent;

    public UserSettings Clone() => new()
    {
        Shortcuts = Shortcuts.Clone(),
        MapPanelMode = MapPanelMode,
        UiScalePercent = UiScalePercent,
        LinkPanelScale = LinkPanelScale,
        MapPanelScalePercent = MapPanelScalePercent,
        GhostPanelScalePercent = GhostPanelScalePercent,
        RememberSettings = RememberSettings,
    };
}
