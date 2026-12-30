using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GhostOverlay.Interop;
using GhostOverlay.Models;
using GhostOverlay.Services;
using GhostOverlay.Views;

namespace GhostOverlay.SmokeTests;

internal static partial class Program
{
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkF6 = 0x75;
    private const int VkF7 = 0x76;
    private const int VkF8 = 0x77;
    private const int VkF9 = 0x78;
    private const int VkF10 = 0x79;
    private const int VkF11 = 0x7A;

    private static readonly string[] ForbiddenUiTokens =
    {
        "6_tanglewood_drive", "42_edgefield_road", "10_ridgeview_court", "13_willow_street", "nell_diner", "nells_diner",
        "brownstone_high_school", "brownstone_high_school_restricted", "sunny_meadows", "prison_restricted", "point_hope",
        "Tanglewood", "Edgefield", "Ridgeview", "Willow Street", "Nell's", "Nells", "Brownstone", "Sunny Meadows",
        "Point Hope", "Grafton", "Bleasdale", "Maple Lodge", "Camp Woodwind", "Restricted",
        "Spirit", "Wraith", "Phantom", "Poltergeist", "Banshee", "Jinn", "Mare", "Moroi", "Myling", "Obake",
        "Obambo", "Onryo", "Raiju", "Revenant", "Shade", "Thaye", "Mimic", "Twins", "Yurei", "Aswang", "Dayan",
        "Deildegast", "Gallu", "Kormos", "Demon", "Deogen", "Goryo", "Hantu", "Yokai",
        "spirit", "wraith", "phantom", "poltergeist", "banshee", "raiju", "the_mimic", "the_twins", "yurei",
    };

    private static int _passed;
    private static int _failed;
    private static int _skipped;
    private static string _repoRoot = string.Empty;
    private static string _projectRoot = string.Empty;
    private static string _previewDir = string.Empty;
    private static readonly List<string> RenderedPreviews = new();

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        _repoRoot = Fixtures.FindRepoRoot();
        _projectRoot = Fixtures.FindProjectRoot();
        string? previewOverride = Environment.GetEnvironmentVariable("GHOSTOVERLAY_PREVIEW_DIR");
        _previewDir = string.IsNullOrWhiteSpace(previewOverride)
            ? Path.Combine(_repoRoot, "samples", "previews-20261218")
            : Path.GetFullPath(previewOverride);
        Console.WriteLine("GhostOverlay V1.2.3 手动查询内部冒烟/验收测试（不访问游戏、不截图、不联网）");
        Console.WriteLine("============================================================");

        Run("热键解析", TestHotkeyParser);
        Run("设置校验与界面大小范围/步进/联动", TestSettingsValidator);
        Run("观察式快捷键监视器（单次触发/长按不连跳/暂停只允许恢复）", TestKeyboardShortcutMonitor);
        Run("正式数据库、Atlas 2 资源、50 底图哈希与 119+14 点位", TestDataRepository);
        Run("atlas-adjusted 兼容核对、忽略旧坐标与安全回退", TestAdjustedAtlasHandling);
        Run("三态证据筛选（确认/排除/未处理）与拟魂提示一致性", TestEvidenceFilter);
        Run("查询会话状态（地图/鬼魂独立、暂停、结束调查）", TestQuerySession);
        Run("前台焦点策略（游戏/本应用窗口/其他软件/最小化）", TestFocusPolicy);
        Run("地图选择窗口：中文显示/搜索/结束调查入口", TestMapSelectorWindow);
        Run("设置窗口滑块/联动/独立微调/最小尺寸与便携配置", TestSettingsAndPortableStore);
        Run("V2 PanelDock/Anchor/整体缩放/1080p/1440p/4K/超宽屏/混合DPI副屏负坐标", TestPanelDockV2);
        Run("V2 Atlas 50 图层/19 套布局×7 物/119+14 点位/灯塔同桌/监狱/枫林/高中三路线", TestAtlasV2Content);
        Run("V2 纸面面板：Casebook 样式、图例/圈号联动、整行详情、状态保留与 10 次重开", TestPaperPanelsV2);
        Run("V2.1 窗口复用：F6/F7 各 100 次、交替 100 次、图片不重复解码、状态/位置保留与真正释放", TestWindowReuseV21);
        Run("V2.2 窗口稳定性：关闭 F7 地图 100 次不闪烁/过期快照/关闭 F6 保留 F7/关闭 F7 保留 F10", TestWindowStabilityV22);
        Run("V2.2 Alt+Tab 状态保留：地图/鬼魂/F10 选图/搜索文本/布局步骤/详情滚动/缩放拖动", TestAltTabStatePreservationV22);
        Run("V2.2 F7 延迟激活安全：关闭/Alt+Tab/设置窗口/结束调查/游戏退出/新打开替代旧任务", TestDelayedActivationSafetyV22);
        Run("V2.2 交互压力：交替 100 次、F10/F7 交替、Alt+Tab 反复、拖动后关闭另一侧、最小化恢复、游戏退出重启", TestInteractionStressV22);
        Run("V2 交互回归：F6/F7 各 20 次、F7 每次前台、F6 穿透、F10 选图、焦点不抢回、Anchor 重排", TestInteractionAndLayoutV2);
        Run("V2 截图与合成验收图输出", TestPreviewsV2);
        Run("审计回归：安全与 Atlas 健壮性（SEC-01/02/03/04/07）", TestAuditSecurityRegressions);
        Run("审计回归：核心交互（F-01/F-02/F-03/F-04）", TestAuditCorrectnessRegressions);
        Run("审计回归：数据来源/旧称/拟魂提示", TestAuditDataRegressions);

        Console.WriteLine("============================================================");
        Console.WriteLine($"通过 {_passed} 项，失败 {_failed} 项，跳过 {_skipped} 项。");
        string? only = Environment.GetEnvironmentVariable("GHOSTOVERLAY_ONLY");
        if (!string.IsNullOrEmpty(only))
        {
            Console.WriteLine($"过滤模式（GHOSTOVERLAY_ONLY={only}），非全量结果；跳过 {_skipped} 项。");
        }
        if (RenderedPreviews.Count > 0)
        {
            Console.WriteLine($"预览图 {RenderedPreviews.Count} 张：{_previewDir}");
        }

        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        if (Environment.GetEnvironmentVariable("GHOSTOVERLAY_ONLY") is string only &&
            only.Length > 0 && !name.Contains(only, StringComparison.OrdinalIgnoreCase))
        {
            _skipped++;
            Console.WriteLine($"[跳过] {name}（GHOSTOVERLAY_ONLY={only}）");
            return;
        }

        try
        {
            test();
            _passed++;
            Console.WriteLine($"[通过] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[失败] {name}");
            Console.WriteLine("       " + ex.Message.Replace("\n", "\n       "));
            if (ex.StackTrace != null && Environment.GetEnvironmentVariable("GHOSTOVERLAY_TEST_TRACE") == "1")
            {
                Console.WriteLine(ex.StackTrace);
            }
        }
    }

    // =====================================================================
    // 1. 热键解析 / 设置校验 / 监视器
    // =====================================================================
    private static void TestHotkeyParser()
    {
        Check.True(HotkeyParser.TryParse("F6", out HotkeyGesture f6, out _), "F6 应可解析");
        Check.Equal(0x75u, f6.VirtualKey, "F6 虚拟键码");
        Check.Equal("F6", f6.DisplayText, "F6 规范化文本");
        Check.Equal(HotkeyParser.ModNoRepeat, f6.Modifiers, "F6 仅带 NOREPEAT 标志");
        Check.True(HotkeyParser.TryParse("ctrl + alt + f6", out HotkeyGesture combo, out _), "带空格组合键应可解析");
        Check.Equal("Ctrl+Alt+F6", combo.DisplayText, "组合键规范化顺序");
        Check.True(HotkeyParser.TryParse("Ctrl+F12", out HotkeyGesture end, out _), "Ctrl+F12 应可解析");
        Check.Equal(0x7Bu, end.VirtualKey, "F12 虚拟键码");
        foreach (string invalid in new[] { "", "   ", "Ctrl+", "Ctrl+Shift", "+F6", "F25", "F01", "NotAKey", "Ctrl+A+B" })
        {
            Check.False(HotkeyParser.TryParse(invalid, out _, out _), $"无效快捷键应被拒绝：{invalid}");
        }
    }

    private static void TestSettingsValidator()
    {
        SettingsValidationResult defaults = SettingsValidator.Validate(UserSettings.CreateDefault());
        Check.True(defaults.IsValid && defaults.Settings != null, "默认设置应有效：" + string.Join("；", defaults.Errors));
        UserSettings s = defaults.Settings!;
        Check.Equal("F6", s.Shortcuts.MapPanel, "默认地图键");
        Check.Equal("F7", s.Shortcuts.GhostQuery, "默认鬼魂查询键");
        Check.Equal("F8", s.Shortcuts.NextFloor, "默认切层键");
        Check.Equal("F9", s.Shortcuts.PauseResume, "默认暂停键");
        Check.Equal("F10", s.Shortcuts.ManualMapSelect, "默认选图键");
        Check.Equal("Ctrl+F12", s.Shortcuts.ManualEndRound, "默认结束调查键");
        Check.Equal(MapPanelActivationMode.Toggle, s.MapPanelMode, "默认切换模式");
        Check.Equal(UiScale.DefaultPercent, s.UiScalePercent, "默认界面大小 50%");
        Check.Equal(0.40, UiScale.MinPercent, "界面大小下限 40%");
        Check.Equal(1.20, UiScale.MaxPercent, "界面大小上限 120%");
        Check.Equal(0.05, UiScale.StepPercent, "界面大小步进 5%");
        Check.True(s.LinkPanelScale, "地图/鬼魂界面大小默认联动");
        Check.Equal(0.50, s.MapPanelScalePercent, "地图面板默认 50%");
        Check.Equal(0.50, s.GhostPanelScalePercent, "鬼魂面板默认 50%");
        Check.False(s.RememberSettings, "默认不记住设置");

        double[] expectedSnaps = { 0.40, 0.45, 0.50, 0.75, 1.00, 1.20 };
        foreach (double snap in expectedSnaps)
        {
            Check.Equal(snap, UiScale.Snap(snap), $"合法步进 {snap:0%} 应保持");
        }

        Check.Equal(0.40, UiScale.Snap(0.33), "低于下限夹到 40%");
        Check.Equal(1.20, UiScale.Snap(1.60), "高于上限夹到 120%");

        var invalidRange = UserSettings.CreateDefault();
        invalidRange.UiScalePercent = 1.25;
        Check.False(SettingsValidator.Validate(invalidRange).IsValid, "超出 120% 应无效");
        var invalidStep = UserSettings.CreateDefault();
        invalidStep.UiScalePercent = 0.53;
        Check.False(SettingsValidator.Validate(invalidStep).IsValid, "非 5% 步进应无效");

        var linked = UserSettings.CreateDefault();
        linked.UiScalePercent = 0.75;
        linked.MapPanelScalePercent = 0.40;
        linked.GhostPanelScalePercent = 1.20;
        linked.LinkPanelScale = true;
        SettingsValidationResult linkedResult = SettingsValidator.Validate(linked);
        Check.True(linkedResult.IsValid && linkedResult.Settings != null, "联动设置应有效");
        Check.Equal(0.75, linkedResult.Settings!.MapPanelScalePercent, "联动时地图同步主滑块");
        Check.Equal(0.75, linkedResult.Settings.GhostPanelScalePercent, "联动时鬼魂同步主滑块");

        var independent = UserSettings.CreateDefault();
        independent.LinkPanelScale = false;
        independent.UiScalePercent = 0.50;
        independent.MapPanelScalePercent = 0.65;
        independent.GhostPanelScalePercent = 1.10;
        SettingsValidationResult indResult = SettingsValidator.Validate(independent);
        Check.True(indResult.IsValid && indResult.Settings != null, "独立微调设置应有效");
        Check.Equal(0.65, indResult.Settings!.EffectiveMapScalePercent, "地图独立 65%");
        Check.Equal(1.10, indResult.Settings.EffectiveGhostScalePercent, "鬼魂独立 110%");

        var duplicate = UserSettings.CreateDefault();
        duplicate.Shortcuts.GhostQuery = "f6";
        SettingsValidationResult dupResult = SettingsValidator.Validate(duplicate);
        Check.False(dupResult.IsValid, "F7 与 F6 重复绑定应无效");
        Check.True(dupResult.Errors.Any(e => e.Contains("重复绑定", StringComparison.Ordinal)), "重复绑定应明确报错");

        var conflict = UserSettings.CreateDefault();
        conflict.Shortcuts.MapPanel = "J";
        Check.False(SettingsValidator.Validate(conflict).IsValid, "与游戏常用键冲突应无效");
    }

    private static void TestKeyboardShortcutMonitor()
    {
        IReadOnlyDictionary<ShortcutAction, HotkeyGesture> bindings = ShortcutResolver.Resolve(UserSettings.CreateDefault());
        var pressed = new HashSet<int> { VkF6 };
        var monitor = new KeyboardShortcutMonitor(vk => pressed.Contains(vk));
        IReadOnlyList<ShortcutAction> first = monitor.Poll(bindings, null, out bool mapDown);
        Check.SequenceEqual(new[] { ShortcutAction.MapPanel }, first, "首次按下 F6 只触发地图面板");
        Check.True(mapDown, "F6 按住状态应为 true");
        for (int i = 0; i < 20; i++)
        {
            Check.Equal(0, monitor.Poll(bindings, null, out mapDown).Count, $"持续按住第 {i + 1} 帧不重复触发");
        }

        Check.True(mapDown, "长按期间仍为按下状态");
        pressed.Remove(VkF6);
        Check.Equal(0, monitor.Poll(bindings, null, out mapDown).Count, "松开不触发");
        Check.False(mapDown, "松开后状态为 false");
        pressed.Add(VkF6);
        Check.SequenceEqual(new[] { ShortcutAction.MapPanel }, monitor.Poll(bindings, null, out _), "再次按下应再次触发");

        // F6 与 F7 独立切换、并存。
        pressed.Clear();
        pressed.Add(VkF6);
        var combo = new KeyboardShortcutMonitor(vk => pressed.Contains(vk));
        combo.SyncStates(bindings);
        pressed.Add(VkF7);
        IReadOnlyList<ShortcutAction> both = combo.Poll(bindings, null, out _);
        Check.SequenceEqual(new[] { ShortcutAction.GhostQuery }, both, "F6 按住时 F7 独立触发");
        pressed.Remove(VkF6);
        pressed.Remove(VkF7);
        combo.Poll(bindings, null, out _);

        pressed.Clear();
        pressed.Add(VkControl);
        pressed.Add(VkF6);
        var ctrlMonitor = new KeyboardShortcutMonitor(vk => pressed.Contains(vk));
        Check.Equal(0, ctrlMonitor.Poll(bindings, null, out _).Count, "Ctrl+F6 不应误触普通 F6");

        // 暂停时只允许 PauseResume 动作触发，且按住不连跳。
        pressed.Clear();
        pressed.Add(VkF9);
        var pauseMonitor = new KeyboardShortcutMonitor(vk => pressed.Contains(vk));
        IReadOnlyList<ShortcutAction> pause = pauseMonitor.Poll(bindings, ShortcutAction.PauseResume, out _);
        Check.SequenceEqual(new[] { ShortcutAction.PauseResume }, pause, "暂停中 F9 可恢复");
        for (int i = 0; i < 10; i++)
        {
            Check.Equal(0, pauseMonitor.Poll(bindings, ShortcutAction.PauseResume, out _).Count, "按住 F9 不连跳");
        }

        pressed.Clear();
        pressed.Add(VkF6);
        pressed.Add(VkF7);
        Check.Equal(0, pauseMonitor.Poll(bindings, ShortcutAction.PauseResume, out _).Count, "暂停中 F6/F7 不触发");
    }

    // =====================================================================
    // 2. 数据与 Atlas
    // =====================================================================
    private static void TestDataRepository()
    {
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        Check.Equal(0, repo.DataIssues.Count, "正式数据不应有错误：" + string.Join("；", repo.DataIssues));
        Check.Equal(0, repo.DataWarnings.Count, "正式数据不应有警告：" + string.Join("；", repo.DataWarnings));
        Check.True(repo.AtlasLoaded, "Atlas 应已加载");

        Check.Equal(30, repo.Ghosts.Count, "应保留 30 只鬼魂");
        Check.Equal(30, repo.Ghosts.Count(g => g.CardZh != null), "中文速查卡应保留 30/30");
        Check.Equal(30, repo.Ghosts.Select(g => g.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "鬼魂 ID 唯一");
        Check.Equal("雷兽", repo.FindGhost("raiju")?.CardZh?.Name, "旧速查卡名称雷兽保留");
        Check.Equal("雷魂", repo.FindGhost("raiju")?.NameZh, "原数据库名称雷魂保留");
        Check.Equal("达彦", repo.FindGhost("dayan")?.CardZh?.Name, "旧速查卡名称达彦保留");
        Check.Equal("达魇", repo.FindGhost("dayan")?.NameZh, "原数据库名称达魇保留");
        Check.Equal(7, repo.Evidence.Count, "保留 7 种标准证据");
        Check.Equal(7, repo.Items.Count, "保留 7 种诅咒物品");

        Check.Equal(17, repo.Maps.Count, "应保留 17 张地图");
        Check.Equal(13, repo.Maps.Count(m => !m.Id.EndsWith("_restricted", StringComparison.OrdinalIgnoreCase)), "13 张普通地图");
        Check.Equal(4, repo.Maps.Count(m => m.Id.EndsWith("_restricted", StringComparison.OrdinalIgnoreCase)), "4 张限制区域变体");
        Check.True(repo.FindMap("nell_diner") != null, "餐厅保留 Data 主键 nell_diner");
        Check.True(repo.FindMap("sunny_meadows_restricted") != null, "受限精神病院保留 Data 主键 sunny_meadows_restricted");
        Check.True(repo.FindMap("nells_diner") == null, "不得按 Atlas/英文名重建餐厅主键");
        Check.True(repo.FindMap("sunny_meadows_mental_institution_restricted") == null, "不得按 Atlas key 重建受限精神病院主键");

        var noteFloors = repo.Maps.SelectMany(m => m.Floors.Concat(m.AlternateLayouts.SelectMany(l => l.Floors)));
        var notes = noteFloors.SelectMany(f => FieldNotes.For(f)).ToList();
        Check.Equal(22, notes.Count, "额外地图标记");
        Check.Equal(7, notes.Count(n => n.glyph == "钥"), "钥匙区域");
        Check.Equal(15, notes.Count(n => n.glyph is "A" or "B" or "C" or "D"), "待验证区域");
        Check.Equal(50, repo.FloorCount, "50 个 Atlas 图层/方案步骤");
        Check.Equal(119, repo.CursedPossessionCount, "119 条主点位");
        Check.Equal(14, repo.AlternateCursedPossessionCount, "14 条备用点位（仅褐石高中受限版）");
        Check.Equal(46, repo.Maps.Sum(m => m.Floors.Count), "主方案应为 46 个图层");
        Check.Equal(4, repo.Maps.Sum(m => m.AlternateLayouts.Sum(l => l.Floors.Count)), "褐石高中受限备用方案应为 4 个图层");
        Check.Equal(0, repo.MissingMapImageCount, "50 张底图应全部存在");
        Check.Equal(119, repo.SchematicCursedCount, "主点位坐标全部标记为 schematic");
        Check.Equal(0, repo.GameVerifiedCursedCount, "主点位 gameVerified 应为 0（未实机实测）");

        foreach (SpawnPointDefinition point in repo.Maps.SelectMany(m => m.Floors).SelectMany(f => f.SpawnPoints)
                     .Concat(repo.Maps.SelectMany(m => m.AlternateLayouts).SelectMany(l => l.Floors).SelectMany(f => f.SpawnPoints)))
        {
            Check.Equal("schematic", point.Accuracy, $"点位 {point.Id} accuracy 应为 schematic");
            Check.False(point.GameVerified, $"点位 {point.Id} gameVerified 应为 false");
            Check.True(point.X.HasValue && point.Y.HasValue, $"点位 {point.Id} 应有归一化坐标");
        }

        Check.True(repo.Checks.All(c => c.Passed), "校验清单应全部通过：" + string.Join("；", repo.Checks.Where(c => !c.Passed).Select(c => c.Name + ":" + c.Detail)));
        Check.Equal("1.1.0", repo.VersionInfo?.DatabaseVersion, "数据库版本应为 1.1.0");
        Check.Equal(151, repo.Sources.Count, "来源记录应为 151 条（含新增中文百科地图来源与 29 条被引用来源）");
        Check.True(repo.Sources.Any(s => s.Id == "kgznmsl_maps_zh" && s.Url.Contains("kgznmsl.icu/maps.html", StringComparison.Ordinal)), "应保留 kgznmsl 地图来源");

        MapDefinition road42 = repo.FindMap("42_edgefield_road")!;
        Check.True(road42.Reworked, "42 号应沿用重制资料标记");
        Check.Contains("重制", road42.ReworkStatus, "42 号重制状态应保留");
        Check.True(road42.Floors.Count == 3 && road42.Floors[0].SpawnPoints.Count > 0, "42 号应使用重制后的 Atlas 楼层与点位");

        // 50 张 PNG 与 atlas.json 哈希逐一核对。
        string atlasDir = Path.Combine(_projectRoot, "Assets", "Atlas");
        using JsonDocument atlasDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(atlasDir, "atlas.json"), Encoding.UTF8));
        int checkedFloors = 0;
        foreach (JsonElement map in atlasDoc.RootElement.GetProperty("maps").EnumerateArray())
        {
            foreach (JsonElement floor in map.GetProperty("floors").EnumerateArray())
            {
                VerifyAtlasFloorHash(atlasDir, floor);
                checkedFloors++;
            }

            if (map.TryGetProperty("alternateLayouts", out JsonElement alts) && alts.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement alt in alts.EnumerateArray())
                {
                    foreach (JsonElement floor in alt.GetProperty("floors").EnumerateArray())
                    {
                        VerifyAtlasFloorHash(atlasDir, floor);
                        checkedFloors++;
                    }
                }
            }
        }

        Check.Equal(50, checkedFloors, "Atlas.json 应声明并核对 50 个图层底图");
        Check.Equal(50, Directory.GetFiles(Path.Combine(atlasDir, "base"), "*.png", SearchOption.AllDirectories).Length, "底图目录应恰好 50 张 PNG");
        Check.False(File.Exists(Path.Combine(atlasDir, "atlas-adjusted.json")), "源码目录不应遗留 atlas-adjusted.json");
        Check.False(File.Exists(Path.Combine(atlasDir, "preview.html")), "过期预览页应已清理");

        // 运行时代码不得包含视觉/OCR/日志模板配置文件。
        foreach (string forbidden in new[] { "visual_profile.json", "journal_profile.json", "ghost_grid.json", "log_profile.json" })
        {
            Check.False(File.Exists(Path.Combine(_projectRoot, "Data", forbidden)), $"运行时不应存在 {forbidden}");
        }

        Check.False(Directory.Exists(Path.Combine(_projectRoot, "Assets", "Templates")), "运行时不包含视觉模板目录");
    }

    private static void VerifyAtlasFloorHash(string atlasDir, JsonElement floor)
    {
        string image = floor.GetProperty("image").GetString() ?? string.Empty;
        string sha = floor.GetProperty("sha256").GetString() ?? string.Empty;
        string path = Path.Combine(atlasDir, image.Replace('/', Path.DirectorySeparatorChar));
        Check.True(File.Exists(path), $"底图应存在：{image}");
        string actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        Check.Equal(sha.ToLowerInvariant(), actual, $"底图 SHA-256 应匹配 atlas.json：{image}");
        Check.Equal(1200, floor.GetProperty("width").GetInt32(), "底图逻辑宽度 1200");
        Check.Equal(1200, floor.GetProperty("height").GetInt32(), "底图逻辑高度 1200");
    }

    private static void TestAdjustedAtlasHandling()
    {
        string temp = Path.Combine(Path.GetTempPath(), "GhostOverlayTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            string dataDir = Path.Combine(_projectRoot, "Data");
            string atlasDir = Path.Combine(_projectRoot, "Assets", "Atlas");

            string compatibleRoot = Path.Combine(temp, "compatible");
            CopyDirectory(dataDir, Path.Combine(compatibleRoot, "Data"));
            CopyDirectory(atlasDir, Path.Combine(compatibleRoot, "Assets", "Atlas"));
            string canonicalPath = Path.Combine(compatibleRoot, "Assets", "Atlas", "atlas.json");
            string adjustedPath = Path.Combine(compatibleRoot, "Assets", "Atlas", "atlas-adjusted.json");
            JsonNode adjustedNode = JsonNode.Parse(File.ReadAllText(canonicalPath, Encoding.UTF8))!;
            JsonNode targetMap = adjustedNode["maps"]!.AsArray().First(m => (string?)m!["key"] == "6_tanglewood_drive")!;
            JsonNode firstSpawn = targetMap["spawns"]!.AsArray().First(s => (string?)s!["itemKey"] == "haunted_mirror")!;
            double oldX = (double)firstSpawn["x"]!;
            double newX = oldX < 0.95 ? oldX + 0.01 : oldX - 0.01;
            firstSpawn["x"] = newX;
            File.WriteAllText(adjustedPath, adjustedNode.ToJsonString(), new UTF8Encoding(false));

            GameDataRepository adjustedRepo = GameDataRepository.Load(compatibleRoot, new AppLogger());
            Check.Equal(0, adjustedRepo.DataIssues.Count, "兼容 atlas-adjusted 不应产生错误：" + string.Join("；", adjustedRepo.DataIssues));
            Check.True(adjustedRepo.DataWarnings.Any(w => w.Contains("已载入 Assets/Atlas/atlas-adjusted.json", StringComparison.Ordinal)), "兼容修订应记录载入与哈希核对");
            SpawnPointDefinition adjustedPoint = adjustedRepo.FindMap("6_tanglewood_drive")!.Floors[0].SpawnPoints.First(p => p.ItemId == "haunted_mirror");
            Check.Equal(Math.Round(newX, 6), Math.Round(adjustedPoint.X!.Value, 6), "底图哈希一致时可采用用户校准坐标");
            Check.Equal(50, adjustedRepo.FloorCount, "采用校准后图层数仍为 50");
            Check.Equal(119, adjustedRepo.CursedPossessionCount, "采用校准后主点位仍为 119");

            // 不兼容：修订包 floor sha 与当前真实底图/主资源包不一致 → 必须忽略旧修订，回退主资源包。
            string incompatibleRoot = Path.Combine(temp, "incompatible");
            CopyDirectory(dataDir, Path.Combine(incompatibleRoot, "Data"));
            CopyDirectory(atlasDir, Path.Combine(incompatibleRoot, "Assets", "Atlas"));
            string incCanonicalPath = Path.Combine(incompatibleRoot, "Assets", "Atlas", "atlas.json");
            string incAdjustedPath = Path.Combine(incompatibleRoot, "Assets", "Atlas", "atlas-adjusted.json");
            JsonNode incNode = JsonNode.Parse(File.ReadAllText(incCanonicalPath, Encoding.UTF8))!;
            JsonNode incMap = incNode["maps"]!.AsArray().First(m => (string?)m!["key"] == "6_tanglewood_drive")!;
            JsonNode incSpawn = incMap["spawns"]!.AsArray().First(s => (string?)s!["itemKey"] == "haunted_mirror")!;
            double canonicalX = (double)incSpawn["x"]!;
            incSpawn["x"] = canonicalX < 0.95 ? canonicalX + 0.02 : canonicalX - 0.02;
            incMap["floors"]![0]!["sha256"] = new string('0', 64);
            File.WriteAllText(incAdjustedPath, incNode.ToJsonString(), new UTF8Encoding(false));

            GameDataRepository fallbackRepo = GameDataRepository.Load(incompatibleRoot, new AppLogger());
            Check.Equal(0, fallbackRepo.DataIssues.Count, "不兼容修订应被忽略而不是导致数据错误：" + string.Join("；", fallbackRepo.DataIssues));
            Check.True(fallbackRepo.DataWarnings.Any(w => w.Contains("核对未通过", StringComparison.Ordinal) && w.Contains("已忽略", StringComparison.Ordinal)), "不兼容修订应给出忽略警告");
            SpawnPointDefinition fallbackPoint = fallbackRepo.FindMap("6_tanglewood_drive")!.Floors[0].SpawnPoints.First(p => p.ItemId == "haunted_mirror");
            Check.Equal(Math.Round(canonicalX, 6), Math.Round(fallbackPoint.X!.Value, 6), "旧修订坐标不得覆盖新库，应使用 atlas.json 坐标");
            Check.Equal(50, fallbackRepo.FloorCount, "回退后图层数仍为 50");
        }
        finally
        {
            TryDeleteDirectory(temp);
        }
    }

    // =====================================================================
    // 3. 证据筛选、会话、焦点
    // =====================================================================
    private static void TestEvidenceFilter()
    {
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        IReadOnlyList<GhostEntry> ghosts = repo.Ghosts;
        IReadOnlyList<EvidenceDefinition> defs = repo.Evidence;
        GhostEntry mimic = repo.FindGhost("the_mimic")!;

        var orb = new Dictionary<string, EvidenceMark> { ["orb"] = EvidenceMark.Confirmed };
        IReadOnlyList<GhostEntry> orbCandidates = EvidenceFilter.Filter(ghosts, defs, orb, new HashSet<string>());
        Check.True(orbCandidates.Any(g => g.Id == "the_mimic"), "确认灵球：拟魂作为额外灵球兼容应保留");
        Check.True(orbCandidates.Count > 0 && orbCandidates.Count < 30, "确认灵球应缩小候选范围");
        Check.False(orbCandidates.Any(g => g.Id == "spirit"), "确认灵球应排除无灵球可能的魂魄");

        var orbExcluded = new Dictionary<string, EvidenceMark> { ["orb"] = EvidenceMark.Excluded };
        IReadOnlyList<GhostEntry> excludedOrb = EvidenceFilter.Filter(ghosts, defs, orbExcluded, new HashSet<string>());
        Check.False(excludedOrb.Any(g => g.Id == "the_mimic"), "排除灵球时拟魂（会表现出额外灵球）不应留在候选");
        Check.True(excludedOrb.Any(g => g.Id == "spirit"), "排除灵球时无灵球的魂魄应保留");

        var emfConfirmed = new Dictionary<string, EvidenceMark> { ["emf5"] = EvidenceMark.Confirmed };
        IReadOnlyList<GhostEntry> emfCandidates = EvidenceFilter.Filter(ghosts, defs, emfConfirmed, new HashSet<string>());
        Check.False(emfCandidates.Any(g => g.Id == "the_mimic"), "确认 EMF5 应排除拟魂");
        Check.True(emfCandidates.Any(g => g.Id == "spirit"), "确认 EMF5 应保留魂魄");

        var emfExcluded = new Dictionary<string, EvidenceMark> { ["emf5"] = EvidenceMark.Excluded };
        Check.True(EvidenceFilter.MatchesEvidence(mimic, defs, emfExcluded), "排除 EMF5 时，本就不产生 EMF5 的拟魂仍应匹配");
        IReadOnlyList<GhostEntry> excludedEmf = EvidenceFilter.Filter(ghosts, defs, emfExcluded, new HashSet<string>());
        Check.True(excludedEmf.Any(g => g.Id == "the_mimic"), "排除 EMF5 时本就不产生 EMF5 的拟魂应保留");

        var allConfirmed = defs.ToDictionary(d => d.Id, _ => EvidenceMark.Confirmed);
        Check.Equal(0, EvidenceFilter.Filter(ghosts, defs, allConfirmed, new HashSet<string>()).Count, "同时确认 7 项证据应无候选");
        var allExcluded = defs.ToDictionary(d => d.Id, _ => EvidenceMark.Excluded);
        Check.Equal(0, EvidenceFilter.Filter(ghosts, defs, allExcluded, new HashSet<string>()).Count, "同时排除 7 项证据应无候选");

        var none = new Dictionary<string, EvidenceMark>();
        Check.Equal(30, EvidenceFilter.Filter(ghosts, defs, none, new HashSet<string>()).Count, "未处理任何证据应保留 30 只");
        Check.Equal(28, EvidenceFilter.Filter(ghosts, defs, none, new HashSet<string> { "spirit", "demon" }).Count, "手动排除 2 只后保留 28 只");

        // 拟魂提示与当前候选一致。
        string hintConfirmed = EvidenceFilter.BuildMimicHint(ghosts, defs, orb, orbCandidates.Select(g => g.Id).ToList());
        Check.Contains("仍保留在候选中", hintConfirmed, "拟魂在候选且确认灵球时应提示仍保留");
        var orbAndEmf = new Dictionary<string, EvidenceMark> { ["orb"] = EvidenceMark.Confirmed, ["emf5"] = EvidenceMark.Confirmed };
        IReadOnlyList<GhostEntry> orbEmfCandidates = EvidenceFilter.Filter(ghosts, defs, orbAndEmf, new HashSet<string>());
        Check.False(orbEmfCandidates.Any(g => g.Id == "the_mimic"), "确认灵球+EMF5 时拟魂不在候选");
        string hintNotCandidate = EvidenceFilter.BuildMimicHint(ghosts, defs, orbAndEmf, orbEmfCandidates.Select(g => g.Id).ToList());
        Check.Contains("不在当前候选中", hintNotCandidate, "拟魂不在候选时提示必须一致");
        Check.False(hintNotCandidate.Contains("仍保留在候选中", StringComparison.Ordinal), "拟魂不在候选时不得声称仍保留");
        string hintExcluded = EvidenceFilter.BuildMimicHint(ghosts, defs, orbExcluded, excludedOrb.Select(g => g.Id).ToList());
        Check.Contains("不在候选中", hintExcluded, "排除灵球后拟魂不在候选，提示应一致");
        Check.Equal(string.Empty, EvidenceFilter.BuildMimicHint(ghosts, defs, none, ghosts.Select(g => g.Id).ToList()), "灵球未处理时不显示拟魂提示");
    }

    private static void TestQuerySession()
    {
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        var session = new QuerySession();
        Check.False(session.IsSurveyActive, "默认静默");
        Check.False(session.IsMapWindowRequested(MapPanelActivationMode.Toggle), "默认不显示地图窗口");
        Check.False(session.IsGhostWindowRequested, "默认不显示鬼魂窗口");

        MapDefinition normal = repo.FindMap("brownstone_high_school")!;
        Check.True(session.StartOrUpdateMap(normal), "选择普通高中开始调查");
        Check.True(session.MapPanelOpen && session.Map.IsLayoutChosen, "普通地图默认显示并已选方案");
        Check.Equal(0, session.Map.FloorIndex, "默认第一层");
        Check.Equal(1.0, session.Map.Zoom, "地图默认 100%（完整显示）");

        // 地图状态修改不影响鬼魂查询。
        session.Map.Zoom = 2.0;
        session.Map.PanX = 10;
        session.Map.FloorIndex = 1;
        session.Map.SelectedPointId = "selected-point";
        session.Map.ExpandedPointId = "selected-point";
        session.Ghost.SetMark("orb", EvidenceMark.Confirmed);
        session.Ghost.SearchText = "拟";
        session.Ghost.OnlyCandidates = true;
        session.Ghost.ExcludedGhostIds.Add("spirit");
        session.Ghost.SelectedGhostId = "the_mimic";

        // 关闭地图窗口（F6 切换）保留地图状态，鬼魂状态不变。
        session.SetMapPanelOpen(false);
        Check.False(session.IsMapWindowRequested(MapPanelActivationMode.Toggle), "F6 关闭地图窗口");
        Check.Equal(2.0, session.Map.Zoom, "关闭窗口保留地图缩放");
        Check.Equal(1, session.Map.FloorIndex, "关闭窗口保留楼层");

        // 切换到另一张地图只重置地图视图，不清空鬼魂查询。
        MapDefinition tanglewood = repo.FindMap("6_tanglewood_drive")!;
        session.StartOrUpdateMap(tanglewood);
        Check.Equal("6_tanglewood_drive", session.MapId, "切换地图");
        session.SetGhostPanelOpen(true);
        Check.True(session.GhostPanelOpen, "F7 打开鬼魂窗口标志独立于地图");
        Check.Equal(1.0, session.Map.Zoom, "切换地图重置地图缩放");
        Check.Equal(0, session.Map.FloorIndex, "切换地图重置楼层");
        Check.True(session.Ghost.GetMark("orb") == EvidenceMark.Confirmed, "切换地图不得清空证据标记");
        Check.Equal("拟", session.Ghost.SearchText, "切换地图不得清空搜索");
        Check.Equal("the_mimic", session.Ghost.SelectedGhostId, "切换地图不得清空已选鬼魂");
        Check.True(session.Ghost.ExcludedGhostIds.Contains("spirit"), "切换地图不得清空手动排除");

        // 暂停保留全部状态，恢复后标志不变；暂停时 F6/F7 不显示。
        session.TogglePause();
        Check.True(session.IsPaused, "F9 暂停");
        Check.False(session.IsMapWindowRequested(MapPanelActivationMode.Toggle), "暂停时地图窗口不显示");
        Check.False(session.IsGhostWindowRequested, "暂停时鬼魂窗口不显示");
        Check.True(session.MapPanelOpen && session.GhostPanelOpen, "暂停不改变窗口期望开关");
        Check.Equal(1, session.Ghost.ExcludedGhostIds.Count, "暂停保留手动排除状态");
        Check.True(session.Ghost.OnlyCandidates, "暂停保留仅看候选");
        session.TogglePause();
        Check.False(session.IsPaused, "F9 恢复");
        Check.True(session.IsMapWindowRequested(MapPanelActivationMode.Toggle), "恢复后地图窗口恢复");
        Check.True(session.IsGhostWindowRequested, "恢复后鬼魂窗口恢复");

        // 褐石高中受限版：入口方案未选前无点；入口与楼层分开。
        MapDefinition restricted = repo.FindMap("brownstone_high_school_restricted")!;
        session.StartOrUpdateMap(restricted);
        Check.False(session.Map.IsLayoutChosen, "受限高中首次选图后等待选择入口方案");
        Check.True(session.Map.LayoutId == null, "未选方案时 layoutId 为空");
        Check.False(session.CycleFloor(1), "未选方案时不得切层");
        Check.True(session.SelectLayout("left", 2), "选择左侧楼梯");
        Check.True(session.Map.IsLayoutChosen, "方案已选");
        Check.Equal("left", session.Map.LayoutId, "方案 ID 为 left");
        Check.Equal(0, session.Map.FloorIndex, "选方案后回到第一层");
        session.Map.Zoom = 3;
        session.Map.PanX = 124;
        session.Map.SelectedPointId = "previous";
        Check.True(session.CycleFloor(2), "当前方案内 F8 切层");
        Check.Equal(1, session.Map.FloorIndex, "左侧楼梯第二层");
        Check.Equal(1.0, session.Map.Zoom, "换层显示全图");
        Check.Equal(0.0, session.Map.PanX, "换层清除平移");
        Check.True(session.Map.SelectedPointId == null, "清除旧层高亮");
        Check.True(session.SelectLayout("right", 2), "切换右侧楼梯");
        Check.Equal(0, session.Map.FloorIndex, "切换方案重置为该方案第一层");

        // 按住查看模式（旧版可选）。
        var hold = new QuerySession();
        hold.StartOrUpdateMap(normal);
        hold.SetHoldMapKeyDown(true);
        Check.True(hold.IsMapWindowRequested(MapPanelActivationMode.Hold), "按住模式按下显示");
        hold.SetHoldMapKeyDown(false);
        Check.False(hold.IsMapWindowRequested(MapPanelActivationMode.Hold), "按住模式松开隐藏");
        hold.SetHoldMapKeyDown(true);
        hold.TogglePause();
        Check.False(hold.HoldMapKeyDown, "暂停清掉按住状态");

        // 鬼魂状态仍保留；结束调查清空全部。
        Check.True(session.Ghost.GetMark("orb") == EvidenceMark.Confirmed, "暂停/切图/方案切换后鬼魂状态仍在");
        session.EndSurvey();
        Check.False(session.IsSurveyActive, "结束调查回到静默");
        Check.True(session.MapId == null && !session.Map.IsLayoutChosen && !session.MapPanelOpen && !session.GhostPanelOpen, "结束调查清空地图与窗口状态");
        Check.Equal(0, session.Ghost.ConfirmedCount, "结束调查清空确认证据");
        Check.Equal(0, session.Ghost.ExcludedEvidenceCount, "结束调查清空排除证据");
        Check.Equal(0, session.Ghost.ExcludedGhostIds.Count, "结束调查清空手动排除");
        Check.Equal(string.Empty, session.Ghost.SearchText, "结束调查清空搜索");
        Check.False(session.Ghost.OnlyCandidates, "结束调查关闭仅看候选");
        Check.True(session.Ghost.SelectedGhostId == null, "结束调查清空已选鬼魂");
        Check.False(session.IsPaused, "结束调查后恢复未暂停");
        Check.False(session.StartOrUpdateMap(""), "空地图 ID 不应开始");
    }

    private static void TestFocusPolicy()
    {
        IntPtr game = new(0x1001);
        IntPtr map = new(0x2002);
        IntPtr ghost = new(0x3003);
        IntPtr other = new(0x4004);

        Check.True(OverlayController.IsForegroundAllowed(game, map, ghost, gameForeground: true, gameMinimized: false, gameHasClientArea: true), "游戏前台应响应快捷键");
        Check.True(OverlayController.IsForegroundAllowed(map, map, ghost, gameForeground: false, gameMinimized: false, gameHasClientArea: true), "地图窗口（含搜索框）聚焦应响应");
        Check.True(OverlayController.IsForegroundAllowed(ghost, map, ghost, gameForeground: false, gameMinimized: false, gameHasClientArea: true), "鬼魂窗口（含搜索框）聚焦应响应");
        Check.True(OverlayController.IsForegroundAllowed(ghost, map, ghost, gameForeground: false, gameMinimized: true, gameHasClientArea: false), "独占全屏失焦导致游戏最小化时，已取得焦点的鬼魂窗口仍应允许交互");
        Check.True(OverlayController.IsForegroundAllowed(map, map, ghost, gameForeground: false, gameMinimized: true, gameHasClientArea: false), "游戏最小化但地图窗口在前台时仍应允许操作");
        Check.False(OverlayController.IsForegroundAllowed(other, map, ghost, gameForeground: false, gameMinimized: false, gameHasClientArea: true), "切到其他软件时应隐藏且不响应");
        Check.False(OverlayController.IsForegroundAllowed(IntPtr.Zero, map, ghost, gameForeground: false, gameMinimized: false, gameHasClientArea: true), "无前台句柄时不响应");
        Check.False(OverlayController.IsForegroundAllowed(game, map, ghost, gameForeground: true, gameMinimized: true, gameHasClientArea: true), "游戏最小化且本应用不在前台时不显示");
        Check.False(OverlayController.IsForegroundAllowed(other, map, ghost, gameForeground: false, gameMinimized: false, gameHasClientArea: false), "游戏无客户区且本应用不在前台时不显示");
        Check.True(OverlayController.IsForegroundAllowed(ghost, map, ghost, gameForeground: false, gameMinimized: false, gameHasClientArea: false), "游戏无客户区但鬼魂窗口在前台时仍应允许交互");
        Check.True(OverlayController.IsForegroundAllowed(game, IntPtr.Zero, IntPtr.Zero, gameForeground: true, gameMinimized: false, gameHasClientArea: true), "无面板句柄时游戏前台仍允许");
    }

    // =====================================================================
    // 4. 地图几何、学校点位、图钉
    // =====================================================================


    // =====================================================================
    // 5. 鬼魂查询窗口
    // =====================================================================

    // =====================================================================
    // 6. 地图选择窗口、设置与便携配置
    // =====================================================================
    private static void TestMapSelectorWindow()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        var window = new MapSelectorWindow(repo.Maps, "6_tanglewood_drive", canEndSurvey: true);
        var list = (ListBox)window.FindName("MapsList");
        var search = (TextBox)window.FindName("SearchBox");
        var endButton = (Button)window.FindName("EndSurveyButton");
        var okButton = (Button)window.FindName("OkButton");
        Check.Equal(17, list.Items.Count, "地图选择初始应列出 17 张地图");
        Check.True(okButton.IsEnabled, "有选中地图时确定按钮可用");
        Check.Equal(Visibility.Visible, endButton.Visibility, "已开始调查时显示结束调查入口");
        search.Text = "Tanglewood";
        Check.Equal(1, list.Items.Count, "隐藏英文别名可搜索 Tanglewood");
        search.Text = "坦格伍德";
        Check.Equal(1, list.Items.Count, "中文名搜索坦格伍德得到 1 条");
        search.Text = "Prison";
        Check.Equal(2, list.Items.Count, "搜索 Prison 应同时列出普通版与限制区域 2 张");
        search.Text = "监狱";
        Check.Equal(2, list.Items.Count, "中文搜索监狱得到 2 条");
        Check.True((list.Items[1]?.ToString() ?? string.Empty).Contains("监狱（限制区域）", StringComparison.Ordinal), "受限地图中文名不应重复追加限制区域标签");
        search.Text = "不存在的map";
        Check.Equal(0, list.Items.Count, "无匹配时列表为空");
        Check.False(okButton.IsEnabled, "无匹配时确定按钮禁用");
        search.Text = string.Empty;
        Check.Equal(17, list.Items.Count, "清空搜索恢复 17 张地图");
        string firstLabel = list.Items[0]?.ToString() ?? string.Empty;
        Check.True(firstLabel.Contains("号", StringComparison.Ordinal) || firstLabel.Contains("馆", StringComparison.Ordinal) || firstLabel.Contains("厅", StringComparison.Ordinal) || firstLabel.Contains("营地", StringComparison.Ordinal) || firstLabel.Contains("院", StringComparison.Ordinal) || firstLabel.Contains("狱", StringComparison.Ordinal),
            "地图选择界面应显示中文地图名与中文说明：" + firstLabel);
        ShowOffscreen(window);
        AssertVisibleTextClean(window, "地图选择窗口");
        AssertMinTextSize(window, "地图选择窗口");
        BitmapSource bitmap = CaptureWindow(window, 1.0);
        CheckDarkAndMint(bitmap, "地图选择窗口截图");
        SavePng(bitmap, "18-map-selector.png");
        window.Close();

        var noSurvey = new MapSelectorWindow(repo.Maps, currentMapId: null, canEndSurvey: false);
        Check.Equal(Visibility.Collapsed, ((Button)noSurvey.FindName("EndSurveyButton")).Visibility, "未开始调查时不显示结束调查按钮");
        noSurvey.Close();
    }

    private static void TestSettingsAndPortableStore()
    {
        EnsureApplication();
        var previews = new List<UserSettings>();
        var window = new SettingsWindow(UserSettings.CreateDefault(), settings => previews.Add(settings));
        Slider main = (Slider)window.FindName("UiScaleSlider");
        Slider map = (Slider)window.FindName("MapScaleSlider");
        Slider ghost = (Slider)window.FindName("GhostScaleSlider");
        CheckBox link = (CheckBox)window.FindName("LinkScaleCheckBox");
        TextBlock mainText = (TextBlock)window.FindName("UiScaleValueText");
        Check.Equal(40.0, main.Minimum, "滑块下限 40%");
        Check.Equal(120.0, main.Maximum, "滑块上限 120%");
        Check.Equal(5.0, main.TickFrequency, "滑块步进 5%");
        Check.True(main.IsSnapToTickEnabled, "滑块吸附 5% 刻度");
        Check.Equal(50.0, main.Value, "默认滑块 50%");
        Check.Equal("50%", mainText.Text, "默认显示当前百分比 50%");
        Check.True(link.IsChecked == true, "默认联动");
        Check.False(map.IsEnabled, "联动时地图独立微调禁用");
        Check.False(ghost.IsEnabled, "联动时鬼魂独立微调禁用");
        Check.False(((CheckBox)window.FindName("RememberSettingsCheckBox")).IsChecked == true, "默认不勾选记住设置");

        main.Value = 85;
        Check.Equal("85%", mainText.Text, "滑块变化后显示 85%");
        Check.True(previews.Count > 0, "滑块拖动应触发实时预览");
        Check.Equal(0.85, previews[^1].UiScalePercent, "实时预览界面大小 85%");
        Check.Equal(0.85, previews[^1].EffectiveMapScalePercent, "联动实时预览地图 85%");
        Check.Equal(0.85, previews[^1].EffectiveGhostScalePercent, "联动实时预览鬼魂 85%");
        Check.Equal(85.0, map.Value, "联动同步地图滑块");
        Check.Equal(85.0, ghost.Value, "联动同步鬼魂滑块");

        link.IsChecked = false;
        Check.True(map.IsEnabled && ghost.IsEnabled, "取消联动后两个独立滑块可操作");
        map.Value = 65;
        ghost.Value = 110;
        Check.Equal("65%", ((TextBlock)window.FindName("MapScaleValueText")).Text, "地图独立微调显示 65%");
        Check.Equal("110%", ((TextBlock)window.FindName("GhostScaleValueText")).Text, "鬼魂独立微调显示 110%");
        Check.Equal(0.65, previews[^1].EffectiveMapScalePercent, "独立预览地图 65%");
        Check.Equal(1.10, previews[^1].EffectiveGhostScalePercent, "独立预览鬼魂 110%");
        Check.False(previews[^1].LinkPanelScale, "独立模式联动关闭");

        Button resetUi = (Button)window.FindName("ResetUiDefaultsButton");
        Click(resetUi);
        Check.True(link.IsChecked == true, "恢复默认后联动打开");
        Check.Equal(50.0, main.Value, "恢复默认后 50%");
        Check.Equal("50%", mainText.Text, "恢复默认后显示 50%");
        Check.Equal(0.50, previews[^1].UiScalePercent, "恢复默认触发预览 50%");
        Check.True(previews[^1].LinkPanelScale, "恢复默认联动预览");

        // 最小尺寸下：滑块仍在视线内可操作，文字不裁切。
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        Check.Equal(520.0, window.MinWidth, "设置窗最小宽度 520");
        Check.Equal(460.0, window.MinHeight, "设置窗最小高度 460");
        ShowOffscreen(window);
        Check.True(main.IsVisible && main.IsEnabled && main.ActualWidth > 100, "最小尺寸下界面大小滑块可见、可操作且宽度充足");
        Point sliderTopLeft = main.TransformToAncestor(window).Transform(new Point(0, 0));
        Point sliderBottomRight = main.TransformToAncestor(window).Transform(new Point(main.ActualWidth, main.ActualHeight));
        Check.True(sliderTopLeft.X >= 0 && sliderTopLeft.Y >= 0 && sliderBottomRight.X <= window.ActualWidth + 0.5 && sliderBottomRight.Y <= window.ActualHeight + 0.5,
            "最小尺寸下滑块应完全位于窗口内");
        main.Value = 40;
        Check.Equal("40%", mainText.Text, "最小尺寸下仍可拖动到 40%");
        Check.Equal(0.40, previews[^1].UiScalePercent, "最小尺寸下实时预览 40%");
        Click(resetUi);
        AssertMinTextSize(window, "设置窗口最小尺寸");
        BitmapSource minSettings = CaptureWindow(window, 1.0);
        SavePng(minSettings, "04-settings-min.png");
        CheckDarkAndMint(minSettings, "设置窗口最小尺寸截图");

        window.Width = 720;
        window.Height = 740;
        ShowOffscreen(window);
        main.Value = 50;
        Click(resetUi);
        AssertVisibleTextClean(window, "设置窗口");
        AssertMinTextSize(window, "设置窗口默认");
        BitmapSource defaultSettings = CaptureWindow(window, 1.0);
        Check.Equal(720, defaultSettings.PixelWidth, "设置默认截图宽 720");
        SavePng(defaultSettings, "03-settings-default.png");
        window.Close();

        // 便携配置：不写盘为默认；只在校验通过且 RememberSettings=true 时写程序旁。
        string temp = Path.Combine(Path.GetTempPath(), "GhostOverlayPortable-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            Check.Equal(Path.Combine(temp, PortableSettingsStore.FileName), PortableSettingsStore.GetConfigPath(temp), "便携配置路径在程序旁");
            UserSettings defaults = PortableSettingsStore.LoadOrDefault(temp, new AppLogger());
            Check.False(File.Exists(Path.Combine(temp, PortableSettingsStore.FileName)), "读取默认设置不应创建配置文件");
            Check.False(defaults.RememberSettings, "无便携配置时默认不记住");

            PortableSettingsSaveResult notRemembered = PortableSettingsStore.ApplyPersistence(UserSettings.CreateDefault(), temp, new AppLogger());
            Check.False(notRemembered.Persisted, "未勾选记住设置不写盘");
            Check.False(File.Exists(Path.Combine(temp, PortableSettingsStore.FileName)), "未勾选记住设置不应出现配置文件");

            var toSave = UserSettings.CreateDefault();
            toSave.LinkPanelScale = false;
            toSave.UiScalePercent = 0.55;
            toSave.MapPanelScalePercent = 0.65;
            toSave.GhostPanelScalePercent = 0.70;
            toSave.Shortcuts.MapPanel = "Ctrl+F6";
            toSave.RememberSettings = true;
            PortableSettingsSaveResult saved = PortableSettingsStore.ApplyPersistence(toSave, temp, new AppLogger());
            Check.True(saved.Persisted && saved.Warning == null, "勾选记住设置且可写时应写入成功");
            string configPath = Path.Combine(temp, PortableSettingsStore.FileName);
            Check.True(File.Exists(configPath), "便携配置文件应位于程序旁");
            string json = File.ReadAllText(configPath, Encoding.UTF8);
            Check.Contains("Ctrl+F6", json, "便携配置包含自定义快捷键");
            Check.False(json.Contains("Registry", StringComparison.OrdinalIgnoreCase) || json.Contains("AppData", StringComparison.OrdinalIgnoreCase), "便携配置不含系统目录字段");
            UserSettings loaded = PortableSettingsStore.LoadOrDefault(temp, new AppLogger());
            Check.True(loaded.RememberSettings, "读取后记住设置标志保留");
            Check.False(loaded.LinkPanelScale, "独立微调开关已记住");
            Check.Equal(0.65, loaded.EffectiveMapScalePercent, "地图独立大小已记住");
            Check.Equal(0.70, loaded.EffectiveGhostScalePercent, "鬼魂独立大小已记住");
            Check.Equal("Ctrl+F6", loaded.Shortcuts.MapPanel, "快捷键已记住");

            // 取消记住并保存 → 删除便携配置，只保留内存设置。
            loaded.RememberSettings = false;
            PortableSettingsSaveResult removed = PortableSettingsStore.ApplyPersistence(loaded, temp, new AppLogger());
            Check.False(removed.Persisted, "取消记住不写盘");
            Check.False(File.Exists(configPath), "取消记住后删除旧便携配置");
            Check.Equal(0.65, loaded.EffectiveMapScalePercent, "调用方内存设置仍保留");

            // 写入失败（目标目录不存在）→ 返回警告而不抛异常，内存设置继续可用。
            string missingDir = Path.Combine(temp, "不存在的目录");
            var failSettings = UserSettings.CreateDefault();
            failSettings.RememberSettings = true;
            failSettings.UiScalePercent = 0.75;
            PortableSettingsSaveResult failed = PortableSettingsStore.ApplyPersistence(failSettings, missingDir, new AppLogger());
            Check.False(failed.Persisted, "目录不存在时写入失败");
            Check.True(!string.IsNullOrWhiteSpace(failed.Warning), "写入失败应返回警告供回退");
            Check.Equal(0.75, failSettings.UiScalePercent, "写入失败时设置仍在内存保留");

            // 损坏配置不崩溃，回退默认。
            File.WriteAllText(configPath, "{ invalid json", Encoding.UTF8);
            UserSettings fallback = PortableSettingsStore.LoadOrDefault(temp, new AppLogger());
            Check.Equal(0.50, fallback.UiScalePercent, "损坏便携配置回退默认 50%");
        }
        finally
        {
            TryDeleteDirectory(temp);
        }
    }

    // =====================================================================
    // 7. 界面缩放、工作区/DPI 布局与预览输出
    // =====================================================================

    // =====================================================================
    // 8. 实机反馈修复回归：F7 焦点/鼠标交互、详细介绍、状态与缩放
    // =====================================================================


    private static Point GetCenterInWindow(FrameworkElement element, Window window)
    {
        Point center = new(element.ActualWidth / 2.0, element.ActualHeight / 2.0);
        return element.TransformToAncestor(window).Transform(center);
    }

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        DependencyObject? current = node;
        while (current != null)
        {
            if (current is T match)
            {
                return match;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    // =====================================================================
    // 渲染/断言辅助
    // =====================================================================
    private static void EnsureApplication()
    {
        if (Application.Current == null)
        {
            _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        }

        // 正式程序由 App.xaml 全局合并 Casebook 资源字典；测试宿主使用普通 Application，这里加载同一资源字典，
        // 与正式程序共享同一份 Casebook.Paper 资源，而不是每个窗口各自解析一份。
        bool hasCasebook = Application.Current!.Resources.MergedDictionaries.Any(dictionary =>
            dictionary.Source != null &&
            dictionary.Source.OriginalString.Contains("Integration/Casebook.xaml", StringComparison.OrdinalIgnoreCase));
        if (!hasCasebook)
        {
            Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/GhostOverlay;component/Integration/Casebook.xaml", UriKind.Absolute),
            });
        }
    }

    private static void ShowOffscreen(Window window)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -14000;
        window.Top = -14000;
        window.ShowActivated = false;
        if (!window.IsVisible)
        {
            window.Show();
        }

        window.UpdateLayout();
        FlushDispatcher();
        window.UpdateLayout();
    }

    private static void FlushDispatcher()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.ApplicationIdle,
            new DispatcherOperationCallback(_ =>
            {
                frame.Continue = false;
                return null;
            }),
            null);
        Dispatcher.PushFrame(frame);
    }


    private static string ResolveFloorImage(GameDataRepository repo, MapFloorDefinition floor)
    {
        Check.True(repo.TryResolveAssetPath(floor.Image, out string fullPath), $"底图路径应可在根目录内解析：{floor.Image}");
        Check.True(File.Exists(fullPath), $"底图文件应存在：{fullPath}");
        return fullPath;
    }


    private static List<Button> EnumerateLegendButtons(MapPanelView panel)
    {
        StackPanel left = (StackPanel)panel.FindName("LegendColumnLeft");
        StackPanel right = (StackPanel)panel.FindName("LegendColumnRight");
        return left.Children.OfType<Button>().Concat(right.Children.OfType<Button>()).ToList();
    }

    private static Button FindLegendButton(MapPanelView panel, string itemId)
    {
        return EnumerateLegendButtons(panel).First(b => b.Tag is SpawnPointDefinition p && string.Equals(p.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
    }


    private static Button FindEvidenceButton(WrapPanel panel, string evidenceId)
    {
        return panel.Children.OfType<Button>().First(b => string.Equals(b.Tag as string, evidenceId, StringComparison.OrdinalIgnoreCase));
    }

    private static Button FindLogButton(UniformGrid grid, string ghostId)
    {
        return grid.Children.OfType<Button>().First(b => string.Equals(b.Tag as string, ghostId, StringComparison.OrdinalIgnoreCase));
    }

    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static List<string> CollectVisibleTexts(DependencyObject root)
    {
        var texts = new List<string>();
        Walk(root);
        return texts;

        void Walk(DependencyObject node)
        {
            if (node is UIElement element && element.Visibility != Visibility.Visible)
            {
                return;
            }

            if (node is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text))
            {
                texts.Add(tb.Text);
            }
            else if (node is AccessText at && !string.IsNullOrWhiteSpace(at.Text))
            {
                texts.Add(at.Text);
            }
            else if (node is ContentControl cc && cc.Content is string s && !string.IsNullOrWhiteSpace(s))
            {
                texts.Add(s);
            }

            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
            {
                Walk(VisualTreeHelper.GetChild(node, i));
            }
        }
    }

    private static void AssertVisibleTextClean(Window window, string label)
    {
        string combined = string.Join("\n", CollectVisibleTexts(window));
        foreach (string token in ForbiddenUiTokens)
        {
            bool found = token.Any(char.IsUpper)
                ? Regex.IsMatch(combined, $@"(?<![A-Za-z]){Regex.Escape(token)}(?![A-Za-z])")
                : Regex.IsMatch(combined, $@"(?<![A-Za-z0-9_]){Regex.Escape(token)}(?![A-Za-z0-9_])");
            Check.False(found, $"{label} 不应显示英文名/内部 ID：{token}");
        }

        Check.False(Regex.IsMatch(combined, @"(?<![A-Za-z0-9])(F1|F2|F3|F4|F5|B1|L1)(?![A-Za-z0-9])") && window is not SettingsWindow,
            $"{label} 不应显示内部楼层代码");
    }

    private static void AssertMinTextSize(Window window, string label)
    {
        Check.True(window.Content is DependencyObject, $"{label} 应有窗口内容");
        var sizes = new List<double>();
        Walk((DependencyObject)window.Content);
        Check.True(sizes.Count > 0, $"{label} 应有可见文字");
        Check.True(sizes.Min() >= 12.95, $"{label} 正文字号不应小于 13 DIP（实际最小 {sizes.Min():0.##}）");
        return;

        void Walk(DependencyObject node)
        {
            if (node is UIElement element && element.Visibility != Visibility.Visible)
            {
                return;
            }

            if (node is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text))
            {
                sizes.Add(tb.FontSize);
            }

            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
            {
                Walk(VisualTreeHelper.GetChild(node, i));
            }
        }
    }


    private static BitmapSource CaptureWindow(Window window, double dpiScale)
    {
        if (!window.IsVisible)
        {
            ShowOffscreen(window);
        }

        window.UpdateLayout();
        FlushDispatcher();
        window.UpdateLayout();
        double dipWidth = window.ActualWidth;
        double dipHeight = window.ActualHeight;
        int pxWidth = (int)Math.Round(dipWidth * dpiScale);
        int pxHeight = (int)Math.Round(dipHeight * dpiScale);
        var dpi = 96.0 * dpiScale;
        var raw = new RenderTargetBitmap(pxWidth, pxHeight, dpi, dpi, PixelFormats.Pbgra32);
        raw.Render(window);
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x15, 0x1D, 0x20)), null, new Rect(0, 0, dipWidth, dipHeight));
            dc.DrawImage(raw, new Rect(0, 0, dipWidth, dipHeight));
        }

        var final = new RenderTargetBitmap(pxWidth, pxHeight, dpi, dpi, PixelFormats.Pbgra32);
        final.Render(visual);
        final.Freeze();
        return final;
    }


    private static void CheckDarkAndMint(BitmapSource bitmap, string label)
    {
        int width = bitmap.PixelWidth;
        int height = bitmap.PixelHeight;
        int stride = width * 4;
        var pixels = new byte[stride * height];
        bitmap.CopyPixels(pixels, stride, 0);
        int dark = 0;
        int mint = 0;
        int total = width * height;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte b = pixels[i];
            byte g = pixels[i + 1];
            byte r = pixels[i + 2];
            if (r <= 0x2A && g <= 0x3E && b <= 0x44)
            {
                dark++;
            }

            if (g > 200 && r < 170 && b > 100 && b < 210 && g - r > 60)
            {
                mint++;
            }
        }

        Check.True(dark > total * 0.45, $"{label} 应以深黑灰仪器底色为主（深色占比 {dark * 100.0 / total:0.0}%）");
        Check.True(mint > 20, $"{label} 应包含薄荷绿选中/确认色（像素 {mint}）");
    }


    private static void SavePng(BitmapSource bitmap, string fileName)
    {
        Directory.CreateDirectory(_previewDir);
        string path = Path.Combine(_previewDir, fileName);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (FileStream stream = File.Create(path))
        {
            encoder.Save(stream);
        }

        RenderedPreviews.Add(fileName);
    }

    private static void SaveComposite(
        string fileName,
        int width,
        int height,
        bool centerCrosshair,
        params (BitmapSource Image, int X, int Y)[] parts)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x13, 0x1B, 0x1F)), null, new Rect(0, 0, width, height));
            if (centerCrosshair)
            {
                var crossPen = new Pen(new SolidColorBrush(Color.FromRgb(0x3A, 0x4C, 0x51)), 1);
                dc.DrawLine(crossPen, new Point(width / 2.0 - 18, height / 2.0), new Point(width / 2.0 + 18, height / 2.0));
                dc.DrawLine(crossPen, new Point(width / 2.0, height / 2.0 - 18), new Point(width / 2.0, height / 2.0 + 18));
                dc.DrawEllipse(null, crossPen, new Point(width / 2.0, height / 2.0), 8, 8);
            }

            foreach ((BitmapSource image, int x, int y) in parts)
            {
                dc.DrawImage(image, new Rect(x, y, image.PixelWidth, image.PixelHeight));
            }
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        SavePng(bitmap, fileName);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, dir)));
        }

        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
        }
    }
}
