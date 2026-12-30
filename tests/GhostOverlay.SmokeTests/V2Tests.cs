using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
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
    // =====================================================================
    // V2 测试 1：PanelDock / Anchor / 多分辨率与负坐标 / 缩放夹取
    // =====================================================================
    private static void TestPanelDockV2()
    {
        var hd = new PanelDock.Box(0, 0, 1920, 1080);
        var d = PanelDock.Arrange(hd, 50);
        Check.Equal(new PanelDock.Box(37, 359, 390, 362), d.Map, "1920×1080 默认 50% 地图框 (37,359,390,362)");
        Check.Equal(new PanelDock.Box(1493, 359, 390, 362), d.Query, "1920×1080 默认 50% 鬼魂框 (1493,359,390,362)");

        // 整体缩放 40%–120%：夹取边界、按比例计算、默认 50%。
        Check.Equal(PanelDock.Arrange(hd, 40).Map, PanelDock.Arrange(hd, 5).Map, "缩放低于 40% 夹到 40%");
        Check.Equal(PanelDock.Arrange(hd, 120).Query, PanelDock.Arrange(hd, 400).Query, "缩放高于 120% 夹到 120%");
        double reference = Math.Min(hd.Width / 1920.0, hd.Height / 1080.0);
        int gap = (int)Math.Round(37 * reference);
        foreach (double percent in new[] { 40.0, 50, 75, 100, 120 })
        {
            PanelDock.Box m = PanelDock.Arrange(hd, percent).Map;
            double scale = Math.Min(reference * Math.Clamp(percent, 40, 120) / 50.0,
                Math.Min((hd.Width - 3.0 * gap) / 780.0, (hd.Height - 2.0 * gap) / 362.0));
            int expectedW = (int)Math.Round(390 * scale);
            int expectedH = (int)Math.Round(362 * scale);
            Check.Equal(expectedW, m.Width, $"{percent:0}% 地图宽按 390 设计单位缩放并按可用空间钳制");
            Check.Equal(expectedH, m.Height, $"{percent:0}% 地图高按 362 设计单位缩放并按可用空间钳制");
            Check.True(m.Width <= expectedW && m.Height <= expectedH, $"{percent:0}% 不得超过可用空间钳制尺寸");
        }

        PanelDock.Box s40 = PanelDock.Arrange(hd, 40).Map;
        Check.Equal(312, s40.Width, "40% 地图宽 312（未触发空间钳制）");
        Check.Equal(290, s40.Height, "40% 地图高 290");
        PanelDock.Box s100 = PanelDock.Arrange(hd, 100).Map;
        Check.Equal(780, s100.Width, "100% 地图宽 780");
        Check.Equal(724, s100.Height, "100% 地图高 724");
        PanelDock.Box s120 = PanelDock.Arrange(hd, 120).Map;
        Check.Equal((int)Math.Round(390 * ((hd.Width - 3.0 * 37) / 780.0)), s120.Width, "120% 在 1920 宽客户区按可用空间钳制到 905");
        Check.True(s120.Width < 936, "120% 最大尺寸受客户区宽度钳制（不溢出）");

        // 可用空间钳制：小屏/窄屏不溢出客户区。
        foreach ((string name, PanelDock.Box client) in new (string, PanelDock.Box)[]
                 {
                     ("1080p", new PanelDock.Box(0, 0, 1920, 1080)),
                     ("1440p", new PanelDock.Box(0, 0, 2560, 1440)),
                     ("4K", new PanelDock.Box(0, 0, 3840, 2160)),
                     ("超宽 3440×1440", new PanelDock.Box(0, 0, 3440, 1440)),
                     ("左侧副屏负坐标（混合 DPI 物理像素）", new PanelDock.Box(-2560, -180, 2560, 1440)),
                     ("720p 窗口", new PanelDock.Box(120, 80, 1280, 720)),
                 })
        {
            foreach (double percent in new[] { 40.0, 50, 100, 120 })
            {
                (PanelDock.Box map, PanelDock.Box query) = PanelDock.Arrange(client, percent);
                foreach (PanelDock.Box box in new[] { map, query })
                {
                    Check.True(box.Width >= 1 && box.Height >= 1, $"{name} {percent:0}% 框尺寸应为正");
                    Check.True(box.X >= client.X && box.Y >= client.Y, $"{name} {percent:0}% 框左上不得越出客户区");
                    Check.True(box.X + box.Width <= client.X + client.Width && box.Y + box.Height <= client.Y + client.Height,
                        $"{name} {percent:0}% 框右下不得越出客户区");
                }
            }

            var fifty = PanelDock.Arrange(client, 50);
            Check.True(fifty.Map.X < fifty.Query.X, $"{name} 50% 默认地图靠左、鬼魂靠右");
            Check.True(fifty.Map.X + fifty.Map.Width < fifty.Query.X, $"{name} 50% 两框默认不重叠");
            Check.True(Math.Abs((fifty.Map.Y + fifty.Map.Height / 2.0) - (fifty.Query.Y + fifty.Query.Height / 2.0)) < 0.01,
                $"{name} 50% 两框垂直居中");
            Check.True(Math.Abs((fifty.Map.Y + fifty.Map.Height / 2.0) - (client.Y + client.Height / 2.0)) <= 0.5,
                $"{name} 50% 垂直中心与客户区中心一致");
        }

        // 4K 50% 按 reference=2 放大为 780×724；100% 为 1560×1448；超宽 50% 按高度基准缩放。
        var uhd50 = PanelDock.Arrange(new PanelDock.Box(0, 0, 3840, 2160), 50);
        Check.Equal(780, uhd50.Map.Width, "4K 50% 地图宽 780");
        Check.Equal(724, uhd50.Map.Height, "4K 50% 地图高 724");
        Check.Equal(74, uhd50.Map.X, "4K 50% 左边距 74");
        Check.Equal(3840 - 780 - 74, uhd50.Query.X, "4K 50% 鬼魂框靠右");
        PanelDock.Box uhd100Map = PanelDock.Arrange(new PanelDock.Box(0, 0, 3840, 2160), 100).Map;
        Check.Equal(1560, uhd100Map.Width, "4K 100% 地图宽 1560");
        Check.Equal(1448, uhd100Map.Height, "4K 100% 地图高 1448");
        var ultrawide = PanelDock.Arrange(new PanelDock.Box(0, 0, 3440, 1440), 50);
        Check.Equal((int)Math.Round(390 * (1440 / 1080.0)), ultrawide.Map.Width, "超宽屏 50% 按 min(W/1920,H/1080) 缩放");
        var small = PanelDock.Arrange(new PanelDock.Box(0, 0, 1024, 600), 120);
        Check.True(small.Map.Width + small.Query.Width <= 1024, "小屏高缩放时两框按可用空间钳制");
        Check.True(small.Map.Height <= 600 && small.Query.Height <= 600, "小屏高缩放时高度按可用空间钳制");

        // 两侧独立 Anchor：只影响本侧，另一侧保持默认公式。
        var mapAnchor = new PanelDock.Anchor(0.25, 0.30);
        var ghostAnchor = new PanelDock.Anchor(0.80, 0.15);
        var onlyMap = PanelDock.Arrange(hd, 50, mapAnchor, null);
        Check.Equal(d.Query, onlyMap.Query, "只有地图 Anchor 时鬼魂框仍为默认位置");
        Check.Equal((int)Math.Round(0.25 * (1920 - 390)), onlyMap.Map.X, "地图 Anchor U 公式（client.X + round(U*dx)）");
        Check.Equal((int)Math.Round(0.30 * (1080 - 362)), onlyMap.Map.Y, "地图 Anchor V 公式（client.Y + round(V*dy)）");
        var onlyGhost = PanelDock.Arrange(hd, 50, null, ghostAnchor);
        Check.Equal(d.Map, onlyGhost.Map, "只有鬼魂 Anchor 时地图框仍为默认位置");
        Check.Equal((int)Math.Round(0.80 * (1920 - 390)), onlyGhost.Query.X, "鬼魂 Anchor U 公式");
        Check.Equal((int)Math.Round(0.15 * (1080 - 362)), onlyGhost.Query.Y, "鬼魂 Anchor V 公式");
        var both = PanelDock.Arrange(hd, 50, mapAnchor, ghostAnchor);
        Check.Equal(onlyMap.Map, both.Map, "两侧都有 Anchor 时地图只按地图 Anchor");
        Check.Equal(onlyGhost.Query, both.Query, "两侧都有 Anchor 时鬼魂只按鬼魂 Anchor");

        // Capture 往返：真实拖动后保存 U,V，重开按同客户区/缩放恢复原框（误差 0）。
        foreach (PanelDock.Box original in new[]
                 {
                     new PanelDock.Box(0, 0, 390, 362),
                     new PanelDock.Box(37, 359, 390, 362),
                     new PanelDock.Box(1530, 718, 390, 362),
                     new PanelDock.Box(333, 201, 390, 362),
                 })
        {
            PanelDock.Anchor capMap = PanelDock.Capture(hd, original);
            PanelDock.Box restored = PanelDock.Arrange(hd, 50, capMap, null).Map;
            Check.Equal(original, restored, $"Capture→Arrange 往返恢复原框 {original}");
            Check.True(capMap.U >= 0 && capMap.U <= 1 && capMap.V >= 0 && capMap.V <= 1, "Capture U,V 夹取在 0..1");
        }

        // Capture 边界夹取；客户区不大于面板时抛异常。
        PanelDock.Anchor tl = PanelDock.Capture(hd, new PanelDock.Box(0, 0, 390, 362));
        Check.Equal(new PanelDock.Anchor(0, 0), tl, "左上角 Capture 为 (0,0)");
        PanelDock.Anchor br = PanelDock.Capture(hd, new PanelDock.Box(1530, 718, 390, 362));
        Check.Equal(new PanelDock.Anchor(1, 1), br, "右下角 Capture 为 (1,1)");
        PanelDock.Anchor beyond = PanelDock.Capture(hd, new PanelDock.Box(-500, 3000, 390, 362));
        Check.True(beyond.U == 0 && beyond.V == 1, "越界 Capture 夹取到 0..1");
        bool threw = false;
        try
        {
            PanelDock.Capture(new PanelDock.Box(0, 0, 390, 362), new PanelDock.Box(0, 0, 390, 362));
        }
        catch (ArgumentOutOfRangeException)
        {
            threw = true;
        }

        Check.True(threw, "client 不大于 panel 时 Capture 应抛异常");

        // 游戏客户区移动/缩放/换屏后，同一 Anchor 自动按新客户区重排且不累加偏移。
        var anchor = new PanelDock.Anchor(0.42, 0.66);
        PanelDock.Box first = PanelDock.Arrange(hd, 50, anchor, anchor).Map;
        PanelDock.Box repeat = PanelDock.Arrange(hd, 50, anchor, anchor).Map;
        Check.Equal(first, repeat, "相同条件重复 Arrange 不累加偏移");
        foreach (PanelDock.Box moved in new[]
                 {
                     new PanelDock.Box(300, 150, 1920, 1080),
                     new PanelDock.Box(-2560, -200, 2560, 1440),
                     new PanelDock.Box(0, 0, 3440, 1440),
                 })
        {
            PanelDock.Box nm = PanelDock.Arrange(moved, 50, anchor, anchor).Map;
            Check.Equal(moved.X + (int)Math.Round(anchor.U * (moved.Width - nm.Width)), nm.X, "换客户区后地图 U 按新范围重算");
            Check.Equal(moved.Y + (int)Math.Round(anchor.V * (moved.Height - nm.Height)), nm.Y, "换客户区后地图 V 按新范围重算");
            Check.Equal(nm, PanelDock.Arrange(moved, 50, anchor, anchor).Map, "换客户区后再次 Arrange 不漂移");
        }

        // 非有限缩放视为非法参数（与 Integration/PanelDock 实现一致）；非法客户区抛异常。
        bool nanThrew = false;
        try
        {
            PanelDock.Arrange(hd, double.NaN);
        }
        catch (ArgumentOutOfRangeException)
        {
            nanThrew = true;
        }

        Check.True(nanThrew, "非有限缩放按 PanelDock 约束抛异常");
        bool tinyThrew = false;
        try
        {
            PanelDock.Arrange(new PanelDock.Box(0, 0, 3, 100), 50);
        }
        catch (ArgumentOutOfRangeException)
        {
            tinyThrew = true;
        }

        Check.True(tinyThrew, "非法过小客户区应抛异常");

        // QuerySession：Anchor 初始为空、独立设置/复位、结束调查清空；旧 WindowX/Y 不参与定位。
        var session = new QuerySession();
        Check.True(session.MapAnchor == null && session.GhostAnchor == null, "两个独立 Anchor 初始均为空");
        session.SetMapAnchor(mapAnchor);
        Check.True(session.MapAnchor == mapAnchor && session.GhostAnchor == null, "写入地图 Anchor 不影响鬼魂 Anchor");
        session.SetGhostAnchor(ghostAnchor);
        Check.True(session.MapAnchor == mapAnchor && session.GhostAnchor == ghostAnchor, "两侧 Anchor 独立保存");
        session.ResetMapAnchor();
        Check.True(session.MapAnchor == null && session.GhostAnchor == ghostAnchor, "重置地图 Anchor 不清空鬼魂 Anchor");
        session.SetMapAnchor(mapAnchor);
        session.SetMapPickerOpen(true);
        session.EndSurvey();
        Check.True(session.MapAnchor == null && session.GhostAnchor == null, "结束调查清空两侧 Anchor");
        Check.False(session.MapPickerOpen, "结束调查关闭选图状态");

        // 真实窗口客户区：GetClientRect + ClientToScreen，与 Win32 一致。
        EnsureApplication();
        var probe = new Window
        {
            Width = 640,
            Height = 420,
            Left = -14000,
            Top = -14000,
            WindowStartupLocation = WindowStartupLocation.Manual,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        probe.Show();
        probe.UpdateLayout();
        FlushDispatcher();
        IntPtr probeHwnd = new WindowInteropHelper(probe).Handle;
        bool gotClient = NativeMethods.GetClientRect(probeHwnd, out NativeMethods.Rect cr);
        Check.True(gotClient, "测试窗口 GetClientRect 成功");
        var origin = new NativeMethods.Point { X = 0, Y = 0 };
        bool gotOrigin = NativeMethods.ClientToScreen(probeHwnd, ref origin);
        Check.True(gotOrigin, "测试窗口 ClientToScreen 成功");
        PanelDock.Box? realClient = GameClientArea.TryGetBox(probeHwnd);
        Check.True(realClient.HasValue, "GameClientArea 应返回有效客户区");
        Check.Equal(new PanelDock.Box(origin.X, origin.Y, cr.Width, cr.Height), realClient!.Value, "GameClientArea 与 GetClientRect+ClientToScreen 一致");
        probe.Close();
    }

    // =====================================================================
    // V2 测试 2：Atlas 2 数据、19 套布局、50 图层、119+14、重点地图
    // =====================================================================
    private static void TestAtlasV2Content()
    {
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        Check.True(repo.AtlasLoaded, "Atlas 2 应已加载");
        Check.Equal(0, repo.DataIssues.Count, "数据库无错误");
        Check.Equal(17, repo.Maps.Count, "17 张地图");
        Check.Equal(7, repo.Items.Count, "7 种诅咒物品");
        Check.Equal(119, repo.CursedPossessionCount, "119 条主位置");
        Check.Equal(14, repo.AlternateCursedPossessionCount, "14 条备用位置");
        HashSet<string> expectedItems = repo.Items.Select(i => i.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Check.Equal(7, expectedItems.Count, "物品 ID 唯一");

        List<MapFloorStep> allSteps = repo.Maps.SelectMany(m => m.EnumerateFloorSteps()).ToList();
        Check.Equal(50, allSteps.Count, "50 个图层（含受限版备用方案）");
        int mainSpawnTotal = repo.Maps.Sum(m => m.Floors.Sum(f => f.SpawnPoints.Count));
        int altSpawnTotal = repo.Maps.Sum(m => m.AlternateLayouts.Sum(l => l.Floors.Sum(f => f.SpawnPoints.Count)));
        Check.Equal(119, mainSpawnTotal, "主布局 spawns 合计 119");
        Check.Equal(14, altSpawnTotal, "备用布局 spawns 合计 14");

        // 全部 50 张透明 PNG 存在且 SHA-256 与 atlas.json 声明逐张匹配。
        string atlasRoot = Path.Combine(_projectRoot, "Assets", "Atlas");
        string atlasJson = File.ReadAllText(Path.Combine(atlasRoot, "atlas.json"), System.Text.Encoding.UTF8);
        using (JsonDocument atlasDoc = JsonDocument.Parse(atlasJson))
        {
            int checkedFloors = 0;
            var checkedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (JsonElement mapEl in atlasDoc.RootElement.GetProperty("maps").EnumerateArray())
            {
                foreach (JsonElement floorEl in mapEl.GetProperty("floors").EnumerateArray())
                {
                    VerifyAtlasFloorFile(atlasRoot, floorEl);
                    checkedFloors++;
                    checkedFiles.Add(floorEl.GetProperty("image").GetString() ?? string.Empty);
                }

                if (mapEl.TryGetProperty("alternateLayouts", out JsonElement alts) && alts.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement alt in alts.EnumerateArray())
                    {
                        foreach (JsonElement floorEl in alt.GetProperty("floors").EnumerateArray())
                        {
                            VerifyAtlasFloorFile(atlasRoot, floorEl);
                            checkedFloors++;
                            checkedFiles.Add(floorEl.GetProperty("image").GetString() ?? string.Empty);
                        }
                    }
                }
            }

            Check.Equal(50, checkedFloors, "atlas.json 中 50 个图层哈希逐张核对");
            Check.Equal(50, checkedFiles.Count, "50 个图层使用 50 张唯一底图");
        }

        // Data 文件同步：maps.json 不再携带可叠画的 spawnPoints；cursed-possessions.json 保留 119 主键并含 displayX/Y。
        string mapsPath = Path.Combine(_projectRoot, "Data", "maps.json");
        using (JsonDocument mapsDoc = JsonDocument.Parse(File.ReadAllText(mapsPath, System.Text.Encoding.UTF8)))
        {
            int mapsWithLegacyPoints = 0;
            int zeroListed = 0;
            foreach (JsonElement mapEl in mapsDoc.RootElement.GetProperty("maps").EnumerateArray())
            {
                foreach (JsonElement floorEl in mapEl.GetProperty("floors").EnumerateArray())
                {
                    zeroListed++;
                    if (floorEl.TryGetProperty("spawnPoints", out JsonElement sp) &&
                        sp.ValueKind == JsonValueKind.Array && sp.GetArrayLength() > 0)
                    {
                        mapsWithLegacyPoints++;
                    }
                }
            }

            Check.Equal(0, mapsWithLegacyPoints, "Data/maps.json 主 floors.spawnPoints 必须为空（禁止叠画旧坐标）");
            Check.True(zeroListed >= 46, "maps.json 保留原地图键与主楼层结构");
        }

        string cpPath = Path.Combine(_projectRoot, "Data", "cursed-possessions.json");
        using (JsonDocument cpDoc = JsonDocument.Parse(File.ReadAllText(cpPath, System.Text.Encoding.UTF8)))
        {
            JsonElement locations = cpDoc.RootElement.GetProperty("locations");
            Check.Equal(119, locations.GetArrayLength(), "cursed-possessions.json 保留 119 条位置");
            int withDisplay = locations.EnumerateArray().Count(loc =>
                loc.TryGetProperty("displayX", out JsonElement dx) && dx.ValueKind == JsonValueKind.Number &&
                loc.TryGetProperty("displayY", out JsonElement dy) && dy.ValueKind == JsonValueKind.Number);
            Check.True(withDisplay >= 1, "cursed-possessions.json 同步包含 displayX/displayY 字段");
        }

        Check.False(File.Exists(Path.Combine(_projectRoot, "Assets", "Atlas", "atlas-adjusted.json")),
            "不得复用旧图校准缓存 atlas-adjusted.json");

        // 19 套布局每套 7 种物品；逐点核对 x/y 与 displayX/Y 公式。
        int layoutSets = 0;
        var items = repo.Items.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);
        foreach (MapDefinition map in repo.Maps)
        {
            VerifyLayoutSet(map, "主布局", map.Floors, expectedItems, items, repo, ref layoutSets);
            foreach (MapLayoutDefinition alt in map.AlternateLayouts)
            {
                VerifyLayoutSet(map, $"备用方案 {alt.LayoutId}", alt.Floors, expectedItems, items, repo, ref layoutSets);
            }
        }

        Check.Equal(19, layoutSets, "17 主布局 + 高中受限 2 备用方案 = 19 套布局");
        foreach (MapFloorStep step in allSteps)
        {
            Check.Equal(step.Floor.PointCount, step.Floor.SpawnPoints.Count, $"{step.Floor.Id} pointCount 与实际点一致（{step.LayoutLabel}）");
        }

        // 重点 1：褐石高中普通与受限三入口。
        MapDefinition school = repo.FindMap("brownstone_high_school")!;
        Check.True(school.Floors.Count >= 3 && !school.RequiresLayoutChoice, "普通高中默认无需先选方案");
        Check.Equal(7, school.Floors[0].SpawnPoints.Count, "普通高中 F1 门厅 7 点");
        Check.True(school.Floors.Skip(1).All(f => f.SpawnPoints.Count == 0), "普通高中总览/其他楼层 0 点合法");

        MapDefinition restricted = repo.FindMap("brownstone_high_school_restricted")!;
        Check.True(restricted.RequiresLayoutChoice && restricted.AlternateLayouts.Count == 2, "受限高中必须先选入口方案（2 套备用）");
        Check.Equal(7, restricted.Floors.Sum(f => f.SpawnPoints.Count), "受限高中正门开放（lobby）7 点");
        Check.Equal(7, restricted.Floors[0].SpawnPoints.Count, "受限高中 lobby 首层 7 点（一楼门厅放大）");
        Check.True(restricted.AlternateLayouts.All(l => l.Floors.Count == 2), "左右备用路线各有 2 个楼层");
        MapLayoutDefinition left = restricted.AlternateLayouts.Single(l => l.LayoutId == "left");
        MapLayoutDefinition right = restricted.AlternateLayouts.Single(l => l.LayoutId == "right");
        Check.Equal(6, left.Floors[0].SpawnPoints.Count, "左侧楼梯一楼 6 点");
        Check.Equal(1, left.Floors[1].SpawnPoints.Count, "左侧楼梯二楼 1 点");
        Check.Equal(6, right.Floors[0].SpawnPoints.Count, "右侧楼梯一楼 6 点");
        Check.Equal(1, right.Floors[1].SpawnPoints.Count, "右侧楼梯二楼 1 点");
        SpawnPointDefinition leftSummon = left.Floors[1].SpawnPoints.Single();
        SpawnPointDefinition rightSummon = right.Floors[1].SpawnPoints.Single();
        Check.Equal("summoning_circle", leftSummon.ItemId, "左侧 F2 唯一候选为召唤阵");
        Check.Equal("summoning_circle", rightSummon.ItemId, "右侧 F2 唯一候选为召唤阵");
        Check.True(Math.Abs(leftSummon.X!.Value - 0.835) < 0.02 && Math.Abs(leftSummon.Y!.Value - 0.5525) < 0.02,
            $"左侧 F2 召唤阵坐标应为 0.835,0.5525（实际 {leftSummon.X},{leftSummon.Y}）");
        Check.True(Math.Abs(rightSummon.X!.Value - 0.1725) < 0.02 && Math.Abs(rightSummon.Y!.Value - 0.5525) < 0.02,
            $"右侧 F2 召唤阵坐标应为 0.1725,0.5525（实际 {rightSummon.X},{rightSummon.Y}）");
        Check.True(Math.Abs(leftSummon.X!.Value - rightSummon.X!.Value) > 0.5, "左右路线 F2 坐标不得混用");
        Check.Equal(left.Floors[0].SpawnPoints.Select(p => p.ItemId).Concat(new[] { leftSummon.ItemId }).Distinct(StringComparer.OrdinalIgnoreCase).Count(), 7, "左侧路线 7 种物品");
        Check.Equal(right.Floors[0].SpawnPoints.Select(p => p.ItemId).Concat(new[] { rightSummon.ItemId }).Distinct(StringComparer.OrdinalIgnoreCase).Count(), 7, "右侧路线 7 种物品");

        // 重点 2：灯塔同桌两件物品不得去重；偏移时锚点仍在真实 (x,y)，圆号在 displayX/Y 并画引线。
        MapDefinition lighthouse = repo.FindMap("point_hope_restricted")!;
        MapFloorDefinition lhF1 = lighthouse.Floors[0];
        SpawnPointDefinition tarot = lhF1.SpawnPoints.Single(p => p.ItemId == "tarot_cards");
        SpawnPointDefinition monkey = lhF1.SpawnPoints.Single(p => p.ItemId == "monkey_paw");
        Check.True(tarot.X.HasValue && monkey.X.HasValue && Math.Abs(tarot.X!.Value - monkey.X!.Value) < 1e-9 &&
                   Math.Abs(tarot.Y!.Value - monkey.Y!.Value) < 1e-9, "灯塔受限一楼塔罗牌与猴爪同桌同坐标");
        Check.True(monkey.DisplayX.HasValue && monkey.DisplayY.HasValue, "猴爪提供 displayX/displayY 偏移圆号");
        Check.True(Math.Abs(monkey.DisplayX!.Value - monkey.X!.Value) > 1e-4 || Math.Abs(monkey.DisplayY!.Value - monkey.Y!.Value) > 1e-4, "猴爪圆号与真实落点不同（需要引线）");
        FloorPlanSnapshot lhSnap = RenderFloorSnapshot(repo, lhF1, items, 420, 360);
        FloorPlanPinVisual tarotPin = lhSnap.Pins.Single(p => p.Point.Id == tarot.Id);
        FloorPlanPinVisual monkeyPin = lhSnap.Pins.Single(p => p.Point.Id == monkey.Id);
        Check.Equal(lhF1.SpawnPoints.Count, lhSnap.Pins.Count, "灯塔受限 F1 绘制本层全部圈号（含同桌两件）");
        Check.Equal(7, lighthouse.Floors.Sum(f => f.SpawnPoints.Count), "灯塔受限全图 7 点（F1 3 + F2 1 + F3 3）");
        Check.True((tarotPin.Anchor - monkeyPin.Anchor).Length < 0.01, "同桌两点真实锚点一致（同一桌子）");
        Check.True((tarotPin.BadgeCenter - monkeyPin.BadgeCenter).Length > 10, "同桌两点圆号按 displayX/Y 错开");
        Check.True(monkeyPin.IsDisplaced, "猴爪圆号偏移应启用细暗红引线 + 小实心点");
        Check.False(tarotPin.IsDisplaced, "无显示偏移的塔罗牌圆号直接位于真实落点");

        // 重点 3：监狱受限 F1 入口检查桌 7 点齐全且圆号不重叠到不可辨。
        MapDefinition prison = repo.FindMap("prison_restricted")!;
        FloorPlanSnapshot prisonSnap = RenderFloorSnapshot(repo, prison.Floors[0], items, 420, 360);
        Check.Equal(7, prisonSnap.Pins.Count, "监狱受限 F1 入口检查桌 7 件齐全");
        for (int i = 0; i < prisonSnap.Pins.Count; i++)
        {
            for (int j = i + 1; j < prisonSnap.Pins.Count; j++)
            {
                double dist = (prisonSnap.Pins[i].BadgeCenter - prisonSnap.Pins[j].BadgeCenter).Length;
                Check.True(dist >= 12.0, $"监狱入口检查桌圆号不得严重重叠：{prisonSnap.Pins[i].Point.Id} / {prisonSnap.Pins[j].Point.Id} 距离 {dist:0.0}");
            }
        }

        // 重点 4：枫林木屋 G 7 点、F2 0 点合法。
        MapDefinition maple = repo.FindMap("maple_lodge_campsite")!;
        MapFloorDefinition g = maple.Floors.Single(f => string.Equals(f.Id, "G", StringComparison.OrdinalIgnoreCase));
        Check.Equal(7, g.SpawnPoints.Count, "枫林木屋 G 层 7 点");
        Check.True(maple.Floors.Where(f => !string.Equals(f.Id, "G", StringComparison.OrdinalIgnoreCase)).All(f => f.SpawnPoints.Count == 0),
            "枫林木屋其他层（F2）0 点合法");
        FloorPlanSnapshot mapleG = RenderFloorSnapshot(repo, g, items, 420, 360);
        Check.Equal(7, mapleG.Pins.Count, "枫林木屋 G 层绘制 7 枚圈号");

        // 图例颜色/名称与 pin 顺序：1..7 全部中文 labels。
        Check.Equal(7, repo.Items.Count(i => i.Pin >= 1 && i.Pin <= 7), "7 件物品 pin 1..7");
        foreach (CursedItemDefinition item in repo.Items)
        {
            Check.True(!string.IsNullOrWhiteSpace(item.NameZh) && !Regex.IsMatch(item.NameZh, "[A-Za-z]"), $"物品中文名：{item.Id}");
            Check.True(item.Color.StartsWith("#", StringComparison.Ordinal) && item.Color.Length >= 7, $"物品颜色有效：{item.Id}");
        }
    }

    private static void VerifyAtlasFloorFile(string atlasRoot, JsonElement floorEl)
    {
        string image = floorEl.GetProperty("image").GetString() ?? string.Empty;
        string sha = floorEl.GetProperty("sha256").GetString() ?? string.Empty;
        string path = Path.Combine(atlasRoot, image.Replace('/', Path.DirectorySeparatorChar));
        Check.True(File.Exists(path), $"Atlas 底图存在：{image}");
        using FileStream fs = File.OpenRead(path);
        string actual = Convert.ToHexString(SHA256.HashData(fs));
        Check.Equal(sha.ToUpperInvariant(), actual, $"Atlas 底图哈希匹配：{image}");
    }

    private static void VerifyLayoutSet(
        MapDefinition map,
        string label,
        List<MapFloorDefinition> floors,
        HashSet<string> expectedItems,
        Dictionary<string, CursedItemDefinition> items,
        GameDataRepository repo,
        ref int layoutSets)
    {
        layoutSets++;
        List<SpawnPointDefinition> points = floors.SelectMany(f => f.SpawnPoints).ToList();
        Check.Equal(7, points.Count, $"{map.Id}/{label} 应恰有 7 个固定候选点");
        HashSet<string> ids = points.Select(p => p.ItemId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Check.Equal(7, ids.Count, $"{map.Id}/{label} 7 点物品不重复");
        Check.True(expectedItems.All(ids.Contains), $"{map.Id}/{label} 应覆盖全部 7 种诅咒物品");
        foreach (MapFloorDefinition floor in floors)
        {
            FloorPlanSnapshot snap = RenderFloorSnapshot(repo, floor, items, 420, 360);
            Check.True(snap.HasImage, $"{map.Id}/{floor.Id} 底图应可加载");
            Rect rect = snap.ImageRect;
            Check.True(Math.Abs(rect.Width - rect.Height) < 0.01, $"{map.Id}/{floor.Id} 1200 方图等比居中");
            Check.True(rect.X >= -0.01 && rect.Y >= -0.01 && rect.Right <= 420.01 && rect.Bottom <= 360.01, $"{map.Id}/{floor.Id} 底图不越出视口");
            Check.Equal(floor.SpawnPoints.Count, snap.Pins.Count, $"{map.Id}/{floor.Id} 绘制圈号数等于 spawns 数（唯一绘制源）");
            foreach (SpawnPointDefinition sp in floor.SpawnPoints)
            {
                FloorPlanPinVisual pin = snap.Pins.Single(p => p.Point.Id == sp.Id);
                Check.True(sp.X.HasValue && sp.Y.HasValue, $"{sp.Id} 必须有归一化真实坐标");
                Check.Equal("schematic", sp.Accuracy, $"{sp.Id} 记录为攻略示意图（schematic）");
                Check.False(sp.GameVerified, $"{sp.Id} 未实机复核标记");
                Point expectedAnchor = new(rect.X + sp.X!.Value * rect.Width, rect.Y + sp.Y!.Value * rect.Height);
                double dx = sp.DisplayX ?? sp.X.Value;
                double dy = sp.DisplayY ?? sp.Y.Value;
                Point expectedBadge = new(rect.X + dx * rect.Width, rect.Y + dy * rect.Height);
                Check.True((pin.Anchor - expectedAnchor).Length < 0.01, $"{sp.Id} 真实锚点=内容矩形+归一化 x,y");
                Check.True((pin.BadgeCenter - expectedBadge).Length < 0.01, $"{sp.Id} 圆号中心=内容矩形+displayX/Y（缺失回退 x,y）");
                Check.Equal(9.0, pin.Radius, $"{sp.Id} 圆号默认直径约 18 设计单位");
                bool displacedExpected = Math.Abs(dx - sp.X.Value) > 1e-9 || Math.Abs(dy - sp.Y.Value) > 1e-9;
                Check.Equal(displacedExpected, pin.IsDisplaced, $"{sp.Id} 是否引线偏移一致");
            }
        }
    }

    private static FloorPlanSnapshot RenderFloorSnapshot(
        GameDataRepository repo,
        MapFloorDefinition floor,
        Dictionary<string, CursedItemDefinition> items,
        double width,
        double height)
    {
        string imagePath = ResolveFloorImage(repo, floor);
        var view = new FloorPlanView();
        view.Measure(new Size(width, height));
        view.Arrange(new Rect(0, 0, width, height));
        view.UpdateLayout();
        view.SetScene(floor, imagePath, items, 1.0, 0, 0, null, showPins: true, "无");
        view.Measure(new Size(width, height));
        view.Arrange(new Rect(0, 0, width, height));
        view.UpdateLayout();
        return view.CaptureSnapshot();
    }

    // =====================================================================
    // V2 测试 3：纸面面板、图例/圈号联动、整行详情、状态保留
    // =====================================================================
    private static void TestPaperPanelsV2()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());

        // ---------- 地图面板（纸面 + 图例 + 圈号联动 + 受限高中三入口） ----------
        var normalSession = new QuerySession();
        normalSession.StartOrUpdateMap(repo.FindMap("brownstone_high_school")!);
        var mapWindow = new MapQueryWindow(repo, normalSession);
        ShowOffscreen(mapWindow);
        Check.Equal(WindowStartupLocation.Manual, mapWindow.WindowStartupLocation, "地图窗口 WindowStartupLocation=Manual");
        Check.Equal(SizeToContent.Manual, mapWindow.SizeToContent, "地图窗口 SizeToContent=Manual");
        Check.Equal(390.0, mapWindow.Width, "地图窗口设计宽 390");
        Check.Equal(362.0, mapWindow.Height, "地图窗口设计高 362");
        Check.Equal(390.0, ((FrameworkElement)mapWindow.Content).ActualWidth, "地图根内容实际宽 390（Viewbox 设计单位）");
        Check.Equal(362.0, ((FrameworkElement)mapWindow.Content).ActualHeight, "地图根内容实际高 362");
        FloorPlanSnapshot normalPins = mapWindow.Panel.PlanView.CaptureSnapshot();
        Check.Equal(7, normalPins.Pins.Count, "普通高中默认门厅 7 个圈号");
        Check.True(normalPins.Pins.All(p => Math.Abs(p.Radius - 9.0) < 0.001), "圈号直径约 18 设计单位");
        List<Button> normalLegend = EnumerateLegendButtons(mapWindow.Panel);
        Check.Equal(7, normalLegend.Count, "普通高中图例 7 项");
        int[] pinsOrder = normalLegend.Select(b => ((SpawnPointDefinition)b.Tag).Pin).ToArray();
        Check.SequenceEqual(new[] { 1, 2, 3, 4, 5, 6, 7 }, pinsOrder, "图例按 pin 升序 1..7");
        Check.Contains("正门", mapWindow.Panel.FloorButtonsPanel.Children.OfType<Button>().First().Content?.ToString() ?? string.Empty,
            "普通高中门厅楼层按钮标注正门");
        string normalTexts = string.Join("\n", CollectVisibleTexts(mapWindow));
        Check.Contains("攻略示意，未实机复核", normalTexts, "地图界面明确标注攻略示意，未实机复核");
        AssertVisibleTextClean(mapWindow, "普通高中地图（V2）");
        BitmapSource mapNormalBmp = CaptureWindow(mapWindow, 1.0);
        CheckPaperPalette(mapNormalBmp, "普通高中地图纸面");
        SavePng(mapNormalBmp, "v2-01-map-school-f1.png");

        // 交互模式下顶栏覆盖层不得遮挡地图标题下拉与楼层按钮（仅空白条/拖动柄可拖）。
        mapWindow.SetInteractive(true);
        mapWindow.UpdateLayout();
        FlushDispatcher();
        ComboBox mapPicker = (ComboBox)mapWindow.Panel.FindName("MapPicker");
        Point pickerCenter = GetCenterInWindow(mapPicker, mapWindow);
        IInputElement? pickerHit = mapWindow.InputHitTest(pickerCenter);
        Check.True(FindAncestor<ComboBox>(pickerHit as DependencyObject) == mapPicker, "交互模式下地图标题下拉可点击（不被标题栏遮挡）");
        Button floorButton = mapWindow.Panel.FloorButtonsPanel.Children.OfType<Button>().First();
        Point floorCenter = GetCenterInWindow(floorButton, mapWindow);
        IInputElement? floorHit = mapWindow.InputHitTest(floorCenter);
        Check.True(FindAncestor<Button>(floorHit as DependencyObject) == floorButton, "交互模式下楼层按钮可点击（不被标题栏遮挡）");
        IInputElement? blankStripHit = mapWindow.InputHitTest(new Point(160, 2));
        Check.False(FindAncestor<Button>(blankStripHit as DependencyObject) != null || FindAncestor<ComboBox>(blankStripHit as DependencyObject) != null,
            "顶栏最上方空白条命中拖动区域而非交互控件");
        mapWindow.SetInteractive(false);

        // 图例点击联动：Tanglewood 跨楼层汇总 7 件，点击地下室条目自动切层、高亮并展示 roomZh + detail。
        var twSession = new QuerySession();
        MapDefinition tanglewood = repo.FindMap("6_tanglewood_drive")!;
        twSession.StartOrUpdateMap(tanglewood);
        var twWindow = new MapQueryWindow(repo, twSession);
        ShowOffscreen(twWindow);
        List<Button> twLegend = EnumerateLegendButtons(twWindow.Panel);
        Check.Equal(7, twLegend.Count, "多楼层地图图例汇总全图 7 件");
        Button b1Button = twLegend.First(b => b.Tag is SpawnPointDefinition p && string.Equals(p.FloorId, "B1", StringComparison.OrdinalIgnoreCase));
        SpawnPointDefinition b1Point = (SpawnPointDefinition)b1Button.Tag;
        Click(b1Button);
        FlushDispatcher();
        Check.Equal(1, twSession.Map.FloorIndex, "点击 B1 图例自动切到所属楼层");
        Check.Equal(b1Point.Id, twSession.Map.SelectedPointId, "图例点击写入选中点");
        Check.Equal(b1Point.Id, twSession.Map.ExpandedPointId, "图例点击展开 roomZh/detail");
        FloorPlanSnapshot b1Snap = twWindow.Panel.PlanView.CaptureSnapshot();
        Check.True(b1Snap.Pins.Any(p => p.IsHighlighted && p.Point.Id == b1Point.Id), "图例点击联动高亮图上圈号");
        string twTexts = string.Join("\n", CollectVisibleTexts(twWindow));
        Check.Contains(b1Point.RoomZh, twTexts, "图例/圈号选中后展示 roomZh");
        Check.Contains(b1Point.Detail, twTexts, "图例/圈号选中后展示 detail");

        // 圈号点击（经 PlanView PinClicked 路径）：联动高亮与图例详情。
        SpawnPointDefinition f1Point = tanglewood.Floors[0].SpawnPoints.First();
        twWindow.Panel.SelectPointFromPlanForTest(f1Point);
        FlushDispatcher();
        Check.Equal(0, twSession.Map.FloorIndex, "点击其他楼层圈号自动切回所属楼层");
        Check.Equal(f1Point.Id, twSession.Map.SelectedPointId, "圈号点击选中对应点位");
        Check.True(twWindow.Panel.PlanView.CaptureSnapshot().Pins.Any(p => p.IsHighlighted && p.Point.Id == f1Point.Id), "圈号点击联动高亮");
        string twTexts2 = string.Join("\n", CollectVisibleTexts(twWindow));
        Check.Contains(f1Point.RoomZh, twTexts2, "圈号点击后图例展开展示 roomZh");
        Check.Contains(f1Point.Detail, twTexts2, "圈号点击后图例展开展示 detail");

        // 地图内部缩放/平移/复位只影响图内视口，不改变外框（Anchor 仍为空）。
        PanelDock.Box twBoxBefore = ReadWindowBox(twWindow);
        twWindow.Panel.PlanView.SetViewport(2.0, 12, -8, raiseEvent: true);
        FlushDispatcher();
        Check.Equal(2.0, twSession.Map.Zoom, "地图内部缩放写入会话");
        Check.Equal(twBoxBefore, ReadWindowBox(twWindow), "地图内部缩放不改变外框尺寸/位置");
        twWindow.Panel.PlanView.ResetViewport();
        FlushDispatcher();
        Check.Equal(1.0, twSession.Map.Zoom, "地图内部复位");
        Check.Equal(twBoxBefore, ReadWindowBox(twWindow), "地图内部复位不改变外框");
        twWindow.Close();

        // 受限高中：未选方案不画点；先选正门开放/左侧/右侧，再取对应布局与楼层。
        var restrictedSession = new QuerySession();
        MapDefinition restricted = repo.FindMap("brownstone_high_school_restricted")!;
        restrictedSession.StartOrUpdateMap(restricted);
        var restrictedWindow = new MapQueryWindow(repo, restrictedSession);
        ShowOffscreen(restrictedWindow);
        Check.False(restrictedSession.Map.IsLayoutChosen, "受限高中未选方案时 IsLayoutChosen=false");
        var pendingOverlay = (Border)restrictedWindow.Panel.FindName("PendingLayoutOverlay");
        Check.Equal(Visibility.Visible, pendingOverlay.Visibility, "受限高中未选方案时显示入口选择层");
        Check.Equal(0, restrictedWindow.Panel.PlanView.CaptureSnapshot().Pins.Count, "未选入口前不绘制任何点位");
        Check.Equal(0, EnumerateLegendButtons(restrictedWindow.Panel).Count, "未选入口前图例不列点位");
        Check.Equal(0, ((WrapPanel)restrictedWindow.Panel.FindName("FloorButtonsPanel")).Children.OfType<Button>().Count(), "未选入口前楼层按钮为空");
        WrapPanel pendingButtons = (WrapPanel)restrictedWindow.Panel.FindName("PendingSchemeButtonsPanel");
        Check.Equal(3, pendingButtons.Children.Count, "入口方案选择 3 项");
        Check.SequenceEqual(new[] { "正门开放", "左侧楼梯", "右侧楼梯" },
            pendingButtons.Children.OfType<Button>().Select(b => b.Content?.ToString() ?? string.Empty).ToList(),
            "三入口中文标签顺序固定：正门开放 / 左侧楼梯 / 右侧楼梯");
        AssertVisibleTextClean(restrictedWindow, "受限高中待选入口（V2）");
        SavePng(CaptureWindow(restrictedWindow, 1.0), "v2-02-map-restricted-pending.png");

        Click((Button)pendingButtons.Children[0]);
        FlushDispatcher();
        Check.True(restrictedSession.Map.IsLayoutChosen && restrictedSession.Map.LayoutId == "lobby", "正门开放选择 lobby");
        Check.Equal(7, restrictedWindow.Panel.PlanView.CaptureSnapshot().Pins.Count, "lobby 绘制 7 个圈号");
        Check.Equal(7, EnumerateLegendButtons(restrictedWindow.Panel).Count, "lobby 图例 7 项");
        Check.Equal(1, ((WrapPanel)restrictedWindow.Panel.FindName("FloorButtonsPanel")).Children.OfType<Button>().Count(), "lobby 仅 1 个楼层按钮");
        Check.Contains("7", restrictedWindow.Panel.LegendHeaderText.Text, "lobby 图例标题含 7 件");
        SavePng(CaptureWindow(restrictedWindow, 1.0), "v2-03-map-restricted-lobby.png");

        Button leftLayoutButton = ((WrapPanel)restrictedWindow.Panel.FindName("LayoutButtonsPanel")).Children.OfType<Button>()
            .First(b => string.Equals(b.Content?.ToString(), "左侧楼梯", StringComparison.Ordinal));
        Click(leftLayoutButton);
        FlushDispatcher();
        Check.Equal("left", restrictedSession.Map.LayoutId, "左侧楼梯选择 left");
        Check.Equal(0, restrictedSession.Map.FloorIndex, "切换方案回到一楼");
        Check.Equal(6, restrictedWindow.Panel.PlanView.CaptureSnapshot().Pins.Count, "左侧 F1 绘制 6 点");
        Check.Equal(7, EnumerateLegendButtons(restrictedWindow.Panel).Count, "左侧方案图例仍汇总 7 件");
        Check.Equal(2, ((WrapPanel)restrictedWindow.Panel.FindName("FloorButtonsPanel")).Children.OfType<Button>().Count(), "左侧方案 2 个楼层按钮");
        SavePng(CaptureWindow(restrictedWindow, 1.0), "v2-04-map-restricted-left-f1.png");

        Button leftSummonLegend = EnumerateLegendButtons(restrictedWindow.Panel).First(b => b.Tag is SpawnPointDefinition p && p.ItemId == "summoning_circle");
        SpawnPointDefinition leftSummonPoint = (SpawnPointDefinition)leftSummonLegend.Tag;
        Click(leftSummonLegend);
        FlushDispatcher();
        Check.Equal(1, restrictedSession.Map.FloorIndex, "点击左侧二楼召唤阵图例自动切层 F2");
        FloorPlanSnapshot leftF2 = restrictedWindow.Panel.PlanView.CaptureSnapshot();
        Check.Equal(1, leftF2.Pins.Count, "左侧 F2 仅 1 个圈号");
        Check.Equal("summoning_circle", leftF2.Pins[0].Point.ItemId, "左侧 F2 圈号为召唤阵");
        Check.True(leftF2.Pins[0].IsHighlighted, "左侧 F2 图例选中联动高亮");
        string leftTexts = string.Join("\n", CollectVisibleTexts(restrictedWindow));
        Check.Contains(leftSummonPoint.RoomZh, leftTexts, "左侧 F2 选中后展示 roomZh");
        Check.Contains(leftSummonPoint.Detail, leftTexts, "左侧 F2 选中后展示 detail");
        AssertVisibleTextClean(restrictedWindow, "受限高中左侧 F2（V2）");
        SavePng(CaptureWindow(restrictedWindow, 1.0), "v2-05-map-restricted-left-f2.png");

        Button rightLayoutButton = ((WrapPanel)restrictedWindow.Panel.FindName("LayoutButtonsPanel")).Children.OfType<Button>()
            .First(b => string.Equals(b.Content?.ToString(), "右侧楼梯", StringComparison.Ordinal));
        Click(rightLayoutButton);
        FlushDispatcher();
        Check.Equal("right", restrictedSession.Map.LayoutId, "右侧楼梯选择 right");
        Check.Equal(0, restrictedSession.Map.FloorIndex, "切换右侧方案回到一楼");
        Check.Equal(6, restrictedWindow.Panel.PlanView.CaptureSnapshot().Pins.Count, "右侧 F1 绘制 6 点");
        HashSet<string> rightIds = restricted.AlternateLayouts.Single(l => l.LayoutId == "right").Floors
            .SelectMany(f => f.SpawnPoints).Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Check.True(EnumerateLegendButtons(restrictedWindow.Panel).All(b => b.Tag is SpawnPointDefinition p && rightIds.Contains(p.Id)),
            "右侧图例只含右侧方案点位，不混入左/正门点");
        Button rightSummonLegend = EnumerateLegendButtons(restrictedWindow.Panel).First(b => b.Tag is SpawnPointDefinition p && p.ItemId == "summoning_circle");
        Click(rightSummonLegend);
        FlushDispatcher();
        FloorPlanSnapshot rightF2 = restrictedWindow.Panel.PlanView.CaptureSnapshot();
        Check.Equal(1, rightF2.Pins.Count, "右侧 F2 仅 1 个圈号");
        Point expectedRightAnchor = FloorPlanView.MapNormalizedToViewport(rightF2.Pins[0].Point.X!.Value, rightF2.Pins[0].Point.Y!.Value, rightF2.ImageRect);
        Check.True((rightF2.Pins[0].Anchor - expectedRightAnchor).Length < 0.01, "右侧 F2 圈号锚点使用右侧方案坐标");
        Check.True(Math.Abs(rightF2.Pins[0].Point.X!.Value - 0.1725) < 0.02, "右侧 F2 x 坐标与 Atlas 一致");
        SavePng(CaptureWindow(restrictedWindow, 1.0), "v2-06-map-restricted-right-f2.png");
        restrictedWindow.Close();
        mapWindow.Close();

        // ---------- 鬼魂查询面板（纸面 + 整行详情 + 状态保留） ----------
        var state = new GhostQueryState
        {
            SelectedGhostId = "raiju",
        };
        var ghostWindow = new GhostQueryWindow(repo, state);
        ShowOffscreen(ghostWindow);
        Check.Equal(WindowStartupLocation.Manual, ghostWindow.WindowStartupLocation, "鬼魂窗口 WindowStartupLocation=Manual");
        Check.Equal(SizeToContent.Manual, ghostWindow.SizeToContent, "鬼魂窗口 SizeToContent=Manual");
        Check.Equal(390.0, ghostWindow.Width, "鬼魂窗口设计宽 390");
        Check.Equal(362.0, ghostWindow.Height, "鬼魂窗口设计高 362");
        Check.Equal(30, ghostWindow.CandidateCount, "初始候选 30 只");

        // 鬼魂日志：中文名 5 列（保留 30 格），初始候选状态与未命中置灰。
        UniformGrid logGrid = (UniformGrid)ghostWindow.FindName("GhostLogGrid");
        Check.Equal(5, logGrid.Columns, "纸面日志为 5 列紧凑网格");
        Check.Equal(30, logGrid.Children.Count, "日志保留全部 30 只鬼魂格");
        foreach (Button button in logGrid.Children.OfType<Button>())
        {
            string text = button.Content?.ToString() ?? string.Empty;
            Check.True(text.Length > 0 && !Regex.IsMatch(text, "[A-Za-z]"), $"鬼魂日志只显示中文名：{text}");
        }

        WrapPanel evidencePanel = (WrapPanel)ghostWindow.FindName("EvidencePanel");
        Check.Equal(7, evidencePanel.Children.Count, "7 项证据三态按钮");

        // 仅看候选：暂时确认灵球，魂魄（无灵球）隐藏、拟魂保留。
        Button orbButton = FindEvidenceButton(evidencePanel, "orb");
        Click(orbButton);
        Check.True(state.GetMark("orb") == EvidenceMark.Confirmed, "证据三态首次点击 → 确认");
        ToggleButton onlyToggle = (ToggleButton)ghostWindow.FindName("OnlyCandidatesToggle");
        onlyToggle.IsChecked = true;
        onlyToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check.True(state.OnlyCandidates, "仅看候选写入状态");
        Check.True(FindLogButton(logGrid, "spirit").Visibility == Visibility.Collapsed, "仅看候选隐藏未命中鬼魂格");
        Check.True(FindLogButton(logGrid, "the_mimic").Visibility == Visibility.Visible, "仅看候选保留命中的拟魂");
        onlyToggle.IsChecked = false;
        onlyToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Click(orbButton);
        Click(orbButton);
        Check.True(state.GetMark("orb") == EvidenceMark.Unknown, "证据三态循环回到未处理");

        // 搜索（无证据约束）：中文名/旧称/隐藏英文别名均可检索。
        TextBox searchBox = (TextBox)ghostWindow.FindName("SearchBox");
        searchBox.Text = "雷魂";
        Check.Equal("raiju", ghostWindow.CandidateGhostIds.Single(), "旧称呼雷魂可检索雷兽");
        searchBox.Text = "雷兽";
        Check.Equal("raiju", ghostWindow.CandidateGhostIds.Single(), "中文名可检索雷兽");
        searchBox.Text = "Raiju";
        Check.Equal("raiju", ghostWindow.CandidateGhostIds.Single(), "英文别名可作为隐藏检索词（界面不显示英文）");
        searchBox.Text = string.Empty;

        // 设置两项证据 + 手动排除 + 选中雷兽，用于后续纸面摘要/状态保留回归。
        state.SetMark("emf5", EvidenceMark.Confirmed);
        state.SetMark("box", EvidenceMark.Confirmed);
        state.ExcludedGhostIds.Add("demon");
        ghostWindow.RefreshAll();
        Check.Equal(EvidenceFilter.Filter(repo.Ghosts, repo.Evidence, state.EvidenceMarks, state.ExcludedGhostIds).Count, ghostWindow.CandidateCount,
            "确认两项证据并手动排除后候选数与筛选算法一致");

        // 整行详情点击命中：标题行左/中/右都命中同一个 ToggleButton。
        GhostCardView card = (GhostCardView)ghostWindow.FindName("GhostCard");
        Check.Equal(Visibility.Visible, card.Visibility, "选中雷兽后资料卡可见");
        Check.Equal("雷兽", ((TextBlock)card.FindName("GhostNameZhText")).Text, "资料卡显示中文名雷兽");
        Check.Contains("雷魂", ((TextBlock)card.FindName("AliasesText")).Text, "显示中文旧称");
        ToggleButton detailToggle = (ToggleButton)card.FindName("LongInfoToggle");
        Border detailPanel = (Border)card.FindName("LongInfoPanel");
        Border summaryPanel = (Border)card.FindName("SummaryPanel");
        TextBlock toggleText = (TextBlock)card.FindName("LongInfoToggleText");
        Check.Equal(Visibility.Collapsed, detailPanel.Visibility, "详细介绍默认收起");
        Check.Equal(Visibility.Visible, summaryPanel.Visibility, "收起时显示速查摘要");
        Check.Contains("详情", toggleText.Text, "整行标题含详情入口");
        Check.True(toggleText.Text.StartsWith("▸", StringComparison.Ordinal), "收起箭头向右");
        foreach (double ratio in new[] { 0.08, 0.5, 0.92 })
        {
            Point local = new(detailToggle.ActualWidth * ratio, detailToggle.ActualHeight / 2.0);
            Point inWindow = detailToggle.TransformToAncestor(ghostWindow).Transform(local);
            IInputElement? hit = ghostWindow.InputHitTest(inWindow);
            Check.True(FindAncestor<ToggleButton>(hit as DependencyObject) == detailToggle,
                $"详情整行可点（{ratio:0%} 位置应命中详情标题行，实际 {hit}）");
        }

        // 摘要优先展示：特征、验证方法、待查证据与猎杀条件；证据小标签存在。
        string summaryText = string.Join("\n", CollectVisibleTexts(card));
        Check.Contains("待查证据", summaryText, "摘要区标明待查证据");
        Check.True(!string.IsNullOrWhiteSpace(((TextBlock)card.FindName("TraitText")).Text), "摘要显示核心特征");
        Check.True(!string.IsNullOrWhiteSpace(((TextBlock)card.FindName("TestText")).Text), "摘要显示验证方法");
        Check.True(!string.IsNullOrWhiteSpace(((TextBlock)card.FindName("HuntValueText")).Text), "摘要显示猎杀理智");
        Check.True(!string.IsNullOrWhiteSpace(((TextBlock)card.FindName("SpeedValueText")).Text), "摘要显示速度");
        Check.True(!string.IsNullOrWhiteSpace(((TextBlock)card.FindName("IncenseValueText")).Text), "摘要显示熏香");
        Check.True(((WrapPanel)card.FindName("EvidenceChipsPanel")).Children.Count > 0, "摘要展示所选鬼魂证据标签");
        Check.Contains("✓", summaryText, "已确认证据在卡内显示 ✓");

        AssertVisibleTextClean(ghostWindow, "鬼魂查询默认（V2）");
        BitmapSource ghostBmp = CaptureWindow(ghostWindow, 1.0);
        CheckPaperPalette(ghostBmp, "鬼魂查询纸面");
        SavePng(ghostBmp, "v2-07-ghost-default.png");

        // 点击整行展开：摘要折叠、完整中文资料按 特征/猎杀/验证/证据 优先并完整保留全部栏目。
        detailToggle.IsChecked = true;
        FlushDispatcher();
        Check.True(state.DetailsExpanded, "展开后写入 DetailsExpanded");
        Check.Equal(Visibility.Visible, detailPanel.Visibility, "展开后详细介绍可见");
        Check.Equal(Visibility.Collapsed, summaryPanel.Visibility, "展开后摘要折叠，仅显示详情滚动区");
        Check.True(toggleText.Text.StartsWith("▾", StringComparison.Ordinal), "展开后箭头向下");
        Check.Contains("收起详情", toggleText.Text, "展开后文案提示收起详情");
        StackPanel detailStack = (StackPanel)card.FindName("LongInfoStack");
        List<string> sectionLabels = detailStack.Children.OfType<TextBlock>().Where((_, idx) => idx % 2 == 0).Select(t => t.Text).ToList();
        Check.True(sectionLabels.Count >= 10, "完整详细介绍包含多个栏目");
        Check.Equal("核心特征", sectionLabels[0], "优先栏目第一项：核心特征");
        Check.Equal("猎杀条件", sectionLabels[1], "优先栏目第二项：猎杀条件");
        Check.Equal("验证方法", sectionLabels[2], "优先栏目第三项：验证方法");
        Check.Equal("待查证据", sectionLabels[3], "优先栏目第四项：待查证据");
        foreach (string requiredSection in new[]
                 {
                     "核心特征", "猎杀条件", "验证方法", "待查证据", "完整习性", "特殊能力", "优势（强项）", "弱点",
                     "猎杀速度", "速度变化条件", "猎杀理智阈值", "熏香防猎机制", "零证据判断方法", "易混淆鬼魂",
                     "与相似鬼魂的区别", "注意事项",
                 })
        {
            Check.True(sectionLabels.Contains(requiredSection), $"完整详细介绍保留栏目：{requiredSection}");
        }

        ScrollViewer cardScroll = (ScrollViewer)ghostWindow.FindName("CardScrollViewer");
        Check.True(cardScroll.ScrollableHeight > 20, "展开后详情区在面板内可滚动");
        cardScroll.ScrollToVerticalOffset(Math.Min(90, cardScroll.ScrollableHeight));
        cardScroll.UpdateLayout();
        FlushDispatcher();
        double savedOffset = cardScroll.VerticalOffset;
        Check.True(savedOffset > 1, "详情区实际滚动到下方");
        Check.True(Math.Abs(state.CardScrollOffset - savedOffset) < 1.5, "滚动位置写入会话状态");
        SavePng(CaptureWindow(ghostWindow, 1.0), "v2-08-ghost-details.png");

        // 展开/滚动时切换证据不收起、不回顶。
        Button emfButton = FindEvidenceButton(evidencePanel, "emf5");
        Click(emfButton);
        FlushDispatcher();
        Check.True(state.GetMark("emf5") == EvidenceMark.Excluded, "展开详情时证据三态仍可切换");
        Check.True(state.DetailsExpanded && detailPanel.Visibility == Visibility.Visible, "切换证据不得收起详情");
        Check.True(Math.Abs(cardScroll.VerticalOffset - savedOffset) < 2.0, "切换证据不得重置详情滚动位置");
        Check.True(state.GetMark("emf5") == EvidenceMark.Excluded, "证据三态首次切换 → 排除");
        Click(emfButton);
        FlushDispatcher();
        Check.True(state.GetMark("emf5") == EvidenceMark.Unknown, "证据三态再次切换 → 未处理");
        Click(emfButton);
        FlushDispatcher();
        Check.True(state.GetMark("emf5") == EvidenceMark.Confirmed, "证据切回确认态");

        // 关闭 10 次重建：证据/排除/搜索/仅看候选/选中/滚动/详情展开全部保留。
        searchBox.Text = "拟";
        onlyToggle.IsChecked = true;
        onlyToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        int expectedCandidates = ghostWindow.CandidateCount;
        ghostWindow.Close();
        for (int round = 1; round <= 10; round++)
        {
            var reopened = new GhostQueryWindow(repo, state);
            ShowOffscreen(reopened);
            FlushDispatcher();
            Check.True(state.GetMark("emf5") == EvidenceMark.Confirmed && state.GetMark("box") == EvidenceMark.Confirmed, $"第 {round} 次重开证据保留");
            Check.True(state.ExcludedGhostIds.Contains("demon"), $"第 {round} 次重开手动排除保留");
            Check.Equal("raiju", state.SelectedGhostId, $"第 {round} 次重开已选鬼魂保留");
            Check.Equal("拟", ((TextBox)reopened.FindName("SearchBox")).Text, $"第 {round} 次重开搜索词保留");
            Check.True(((ToggleButton)reopened.FindName("OnlyCandidatesToggle")).IsChecked == true, $"第 {round} 次重开仅看候选保留");
            Check.Equal(expectedCandidates, reopened.CandidateCount, $"第 {round} 次重开候选数一致");
            GhostCardView rc = (GhostCardView)reopened.FindName("GhostCard");
            Check.Equal(Visibility.Visible, rc.Visibility, $"第 {round} 次重开短卡可见");
            Check.True(state.DetailsExpanded, $"第 {round} 次重开详情展开状态保留");
            Check.Equal(Visibility.Visible, ((Border)rc.FindName("LongInfoPanel")).Visibility, $"第 {round} 次重开详情面板仍展开");
            ScrollViewer rs = (ScrollViewer)reopened.FindName("CardScrollViewer");
            rs.UpdateLayout();
            FlushDispatcher();
            Check.True(Math.Abs(rs.VerticalOffset - savedOffset) < 2.5, $"第 {round} 次重开滚动位置恢复（期望 {savedOffset:0.##} 实际 {rs.VerticalOffset:0.##}）");
            reopened.Close();
        }

        // 重置筛选：仅清空筛选，保留已选鬼魂、详情展开与滚动位置。
        var resetWindow = new GhostQueryWindow(repo, state);
        ShowOffscreen(resetWindow);
        FlushDispatcher();
        Click((Button)resetWindow.FindName("ResetFiltersButton"));
        FlushDispatcher();
        Check.Equal(0, state.ConfirmedCount + state.ExcludedEvidenceCount, "重置筛选清空证据标记");
        Check.Equal(0, state.ExcludedGhostIds.Count, "重置筛选清空手动排除");
        Check.Equal(string.Empty, state.SearchText, "重置筛选清空搜索词");
        Check.False(state.OnlyCandidates, "重置筛选关闭仅看候选");
        Check.Equal("raiju", state.SelectedGhostId, "重置筛选保留当前查看鬼魂");
        Check.True(state.DetailsExpanded, "重置筛选保留详情展开状态");
        Check.Equal(30, resetWindow.CandidateCount, "重置筛选恢复 30 只候选");

        // 切换鬼魂：内容重建无残留、滚动回顶、展开状态保留。
        resetWindow.SelectLogButtonForTest("wraith");
        FlushDispatcher();
        Check.Equal("wraith", state.SelectedGhostId, "切换鬼魂更新已选鬼魂");
        GhostCardView wraithCard = (GhostCardView)resetWindow.FindName("GhostCard");
        Check.Equal("魅影", ((TextBlock)wraithCard.FindName("GhostNameZhText")).Text, "切换后显示新鬼魂名称");
        Check.True(state.DetailsExpanded && ((Border)wraithCard.FindName("LongInfoPanel")).Visibility == Visibility.Visible, "切换鬼魂后详情仍展开");
        string wraithTexts = string.Join("\n", CollectVisibleTexts(wraithCard));
        Check.Contains("传送到玩家附近", wraithTexts, "新鬼魂详细资料已更新");
        Check.False(wraithTexts.Contains("熏香后的长禁猎期", StringComparison.Ordinal), "不得残留上一只鬼魂独有内容");
        Check.True(state.CardScrollOffset < 0.5, "切换鬼魂后滚动位置状态回顶");

        // 面板内固定“收起详情”返回入口：滚动后仍可一键返回摘要。
        ScrollViewer wraithScroll = (ScrollViewer)resetWindow.FindName("CardScrollViewer");
        wraithScroll.UpdateLayout();
        wraithScroll.ScrollToVerticalOffset(Math.Min(60, wraithScroll.ScrollableHeight));
        wraithScroll.UpdateLayout();
        FlushDispatcher();
        Button collapseButton = (Button)resetWindow.FindName("CollapseDetailsButton");
        Check.Equal(Visibility.Visible, collapseButton.Visibility, "详情展开时可看到固定的“收起详情”返回入口");
        Click(collapseButton);
        FlushDispatcher();
        Check.False(state.DetailsExpanded, "点击固定“收起详情”返回摘要并写入状态");
        Check.Equal(Visibility.Visible, ((Border)wraithCard.FindName("SummaryPanel")).Visibility, "收起后摘要区重新显示");
        Check.Equal(Visibility.Collapsed, ((Border)wraithCard.FindName("LongInfoPanel")).Visibility, "收起后详情区隐藏");
        Check.True(state.CardScrollOffset < 0.5, "收起返回后滚动位置回到顶部");
        Check.Equal(Visibility.Collapsed, collapseButton.Visibility, "收起后隐藏“收起详情”按钮");

        // 结束调查：清空全部状态（含已选/展开/滚动/Anchor）。
        state.ExcludedGhostIds.Add("demon");
        state.SearchText = "灵";
        Click((Button)resetWindow.FindName("EndSurveyButton"));
        FlushDispatcher();
        Check.True(state.SelectedGhostId == null && !state.DetailsExpanded && state.CardScrollOffset == 0.0, "结束调查清空已选/展开/滚动");
        Check.Equal(0, state.ExcludedGhostIds.Count + state.ConfirmedCount + state.ExcludedEvidenceCount, "结束调查清空筛选");
        Check.Equal(30, resetWindow.CandidateCount, "结束调查恢复 30 只候选");
        resetWindow.Close();
    }

    private static void CheckPaperPalette(BitmapSource bitmap, string label)
    {
        int width = bitmap.PixelWidth;
        int height = bitmap.PixelHeight;
        int stride = width * 4;
        var pixels = new byte[stride * height];
        bitmap.CopyPixels(pixels, stride, 0);
        int paper = 0;
        int ink = 0;
        int red = 0;
        int total = width * height;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte b = pixels[i];
            byte g = pixels[i + 1];
            byte r = pixels[i + 2];
            if (r > 140 && g > 100 && r > g + 8 && g > b + 8 && b < 215)
            {
                paper++;
            }

            if (r < 90 && g < 80 && b < 70)
            {
                ink++;
            }

            if (r > 95 && r > g * 1.65 && r > b * 1.65 && g < 110)
            {
                red++;
            }
        }

        Check.True(paper > total * 0.30, $"{label} 应以暗黄旧纸底色为主（纸色占比 {paper * 100.0 / total:0.0}%）");
        Check.True(ink > total * 0.01, $"{label} 应有清晰深墨色文字/线条（墨色像素 {ink}）");
        Check.True(red > 40, $"{label} 应有暗红圈号/标记（红色像素 {red}）");
    }

    // =====================================================================
    // V2 测试 4：控制器交互回归（F6/F7 20 次、穿透、F10、焦点、Anchor、最小化）
    // =====================================================================
    private static void TestInteractionAndLayoutV2()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());

        // 模拟游戏窗口：真实顶层窗口，1280×720 客户区，离屏显示但可参与真实前台切换。
        var dummy = new Window
        {
            Width = 1280,
            Height = 720,
            Left = -14000,
            Top = -14000,
            WindowStartupLocation = WindowStartupLocation.Manual,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = Brushes.Black,
            ShowInTaskbar = false,
            ShowActivated = true,
            Topmost = true,
            Title = "V2 模拟游戏窗口",
        };
        dummy.Show();
        dummy.UpdateLayout();
        FlushDispatcher();
        IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;
        Check.True(NativeMethods.IsWindow(dummyHwnd), "模拟游戏窗口句柄有效");
        PanelDock.Box? initialClient = GameClientArea.TryGetBox(dummyHwnd);
        Check.True(initialClient.HasValue, "模拟游戏窗口客户区有效");
        PanelDock.Box client = initialClient!.Value;
        Check.True(client.Width >= 700 && client.Height >= 500, $"模拟游戏客户区应可用（实际 {client.Width}×{client.Height}）");
        FlushDispatcher();

        var controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
        var snapshot = new GameWindowSnapshot(dummyHwnd, new PixelRect(client.X, client.Y, client.Width, client.Height), IsForeground: true, IsMinimized: false, HasClientArea: true);
        controller.SetLatestSnapshotForTest(snapshot);
        var focus = new FocusSimulator(controller, dummyHwnd);

        try
        {
            // ---- F7 连续开关 20 次：每次打开复用同一实例、进入前台交互、位置=PanelDock 默认公式；每次关闭归还游戏焦点 ----
            GhostQueryWindow? firstGhost = null;
            for (int i = 1; i <= 20; i++)
            {
                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.True(controller.Session.GhostPanelOpen, $"第 {i} 次 F7 打开状态");
                GhostQueryWindow? ghost = controller.CurrentGhostWindow;
                Check.True(ghost is { IsVisible: true }, $"第 {i} 次 F7 窗口可见");
                if (firstGhost == null)
                {
                    firstGhost = ghost;
                }
                else
                {
                    Check.True(ReferenceEquals(firstGhost, ghost), $"第 {i} 次 F7 打开必须复用同一窗口实例");
                }

                Check.Equal(1, controller.GhostWindowCreateCount, $"第 {i} 次 F7 只创建一次窗口实例");
                IntPtr ghostHwnd = new WindowInteropHelper(ghost!).Handle;
                Check.True(focus.Foreground == ghostHwnd,
                    $"第 {i} 次 F7 打开后取得前台交互焦点（fg=0x{focus.Foreground.ToInt64():X} ghost=0x{ghostHwnd.ToInt64():X} dummy=0x{dummyHwnd.ToInt64():X} borrowed={GetFieldDebug(controller, "_focusBorrowedFromGame")}）");
                Check.True(ghost!.ShowActivated && ghost.Topmost, $"第 {i} 次 F7 窗口允许激活且置顶");
                Check.Equal(Cursors.Arrow, ghost!.Cursor, $"第 {i} 次 F7 显示正常指针");
                Check.True(Mouse.Captured == null, $"第 {i} 次 F7 无残留鼠标捕获");
                client = GameClientArea.TryGetBox(dummyHwnd) ?? client;
                PanelDock.Box expected = PanelDock.Arrange(client, 50, null, controller.Session.GhostAnchor).Query;
                PanelDock.Box actualGhostBox = ReadWindowBox(ghost);
                Check.Equal(expected, actualGhostBox, $"第 {i} 次 F7 外框保持默认公式（误差 0，客户区 {client.Width}×{client.Height}）");
                Check.True(controller.Session.GhostAnchor == null, $"第 {i} 次普通打开不得写回 Anchor");

                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.False(controller.Session.GhostPanelOpen, $"第 {i} 次 F7 关闭状态");
                Check.True(controller.CurrentGhostWindow is { IsVisible: false } && ReferenceEquals(controller.CurrentGhostWindow, ghost),
                    $"第 {i} 次 F7 关闭后窗口应隐藏并可复用（不销毁）");
                Check.True(focus.Foreground == dummyHwnd, $"第 {i} 次 F7 关闭后归还游戏焦点（模拟前台）");
                Check.True(Mouse.Captured == null, $"第 {i} 次 F7 关闭后无鼠标捕获残留");
                Check.True(controller.Session.GhostAnchor == null, $"第 {i} 次关闭不得写回 Anchor");
            }

            // ---- 地图：先选图；F6 连续开关 20 次，默认穿透、不抢焦点、位置=PanelDock 公式、复用实例 ----
            controller.Session.StartOrUpdateMap(repo.FindMap("6_tanglewood_drive")!);
            controller.Session.SetMapPanelOpen(false);
            MapQueryWindow? firstMap = null;
            for (int i = 1; i <= 20; i++)
            {
                controller.HandleAction(ShortcutAction.MapPanel);
                FlushDispatcher();
                MapQueryWindow? map = controller.CurrentMapWindow;
                Check.True(controller.Session.MapPanelOpen && map is { IsVisible: true }, $"第 {i} 次 F6 打开地图");
                if (firstMap == null)
                {
                    firstMap = map;
                }
                else
                {
                    Check.True(ReferenceEquals(firstMap, map), $"第 {i} 次 F6 打开必须复用同一地图窗口实例");
                }

                Check.Equal(1, controller.MapWindowCreateCount, $"第 {i} 次 F6 只创建一次地图窗口实例");
                Check.True(PanelWindowPlacement.IsClickThrough(map!), $"第 {i} 次 F6 地图默认鼠标穿透");
                Check.True(focus.Foreground == dummyHwnd,
                    $"第 {i} 次 F6 打开地图不得抢焦点（模拟前台）");
                client = GameClientArea.TryGetBox(dummyHwnd) ?? client;
                PanelDock.Box expectedMap = PanelDock.Arrange(client, 50, controller.Session.MapAnchor, null).Map;
                Check.Equal(expectedMap, ReadWindowBox(map!), $"第 {i} 次 F6 地图外框保持默认公式");
                Check.True(controller.Session.MapAnchor == null, $"第 {i} 次 F6 打开不得写回地图 Anchor");

                // 图内缩放/复位不影响外框。
                map!.Panel.PlanView.SetViewport(1.8, 8, -6, raiseEvent: true);
                FlushDispatcher();
                Check.Equal(expectedMap, ReadWindowBox(map), $"第 {i} 次图内缩放不改变外框");
                map.Panel.PlanView.ResetViewport();

                controller.HandleAction(ShortcutAction.MapPanel);
                FlushDispatcher();
                Check.True(!controller.Session.MapPanelOpen && controller.CurrentMapWindow is { IsVisible: false } && ReferenceEquals(controller.CurrentMapWindow, map),
                    $"第 {i} 次 F6 关闭地图（隐藏复用）");
                Check.True(focus.Foreground == dummyHwnd, $"第 {i} 次 F6 关闭后焦点仍在游戏（模拟前台）");
            }

            // ---- 两侧独立 Anchor：只影响本侧；F7 拖动提交后重开复用；换客户区重排不累加；单侧/双侧复位 ----
            client = GameClientArea.TryGetBox(dummyHwnd) ?? client;
            var ghostAnchor = new PanelDock.Anchor(0.22, 0.35);
            controller.CommitGhostAnchor(ghostAnchor);
            Check.Equal(ghostAnchor, controller.Session.GhostAnchor, "用户拖动提交才写入鬼魂 Anchor");
            Check.True(controller.Session.MapAnchor == null, "提交鬼魂 Anchor 不影响地图 Anchor");
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryWindow ghostWithAnchor = controller.CurrentGhostWindow!;
            Check.Equal(PanelDock.Arrange(client, 50, null, ghostAnchor).Query, ReadWindowBox(ghostWithAnchor), "F7 重开复用鬼魂 Anchor");
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();

            var mapAnchor = new PanelDock.Anchor(0.12, 0.70);
            controller.CommitMapAnchor(mapAnchor);
            Check.Equal(mapAnchor, controller.Session.MapAnchor, "用户拖动提交写入地图 Anchor");
            Check.Equal(ghostAnchor, controller.Session.GhostAnchor, "提交地图 Anchor 不影响鬼魂 Anchor");
            controller.HandleAction(ShortcutAction.MapPanel);
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.Equal(PanelDock.Arrange(client, 50, mapAnchor, null).Map, ReadWindowBox(controller.CurrentMapWindow!), "F6+重开复用地图 Anchor");
            Check.Equal(PanelDock.Arrange(client, 50, null, ghostAnchor).Query, ReadWindowBox(controller.CurrentGhostWindow!), "F7+重开复用鬼魂 Anchor");
            Check.True(!PanelWindowPlacement.IsClickThrough(controller.CurrentMapWindow!), "F7 打开时地图可操作/可拖动（不穿透）");

            // 窗口尺寸变化：重新按新客户区 Arrange，Anchor 不变、不累加偏移。
            NativeMethods.SetWindowPos(dummyHwnd, IntPtr.Zero, client.X, client.Y, 1500, 820, NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
            FlushDispatcher();
            PanelDock.Box resizedClient = GameClientArea.TryGetBox(dummyHwnd) ?? client;
            Check.True(resizedClient.Width != client.Width || resizedClient.Height != client.Height, "模拟游戏窗口尺寸变化生效");
            controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(resizedClient.X, resizedClient.Y, resizedClient.Width, resizedClient.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            PanelDock.Box resizedMapBox = ReadWindowBox(controller.CurrentMapWindow!);
            PanelDock.Box resizedGhostBox = ReadWindowBox(controller.CurrentGhostWindow!);
            Check.Equal(PanelDock.Arrange(resizedClient, 50, mapAnchor, null).Map, resizedMapBox, "客户区变化后地图按新范围与 Anchor 重排");
            Check.Equal(PanelDock.Arrange(resizedClient, 50, null, ghostAnchor).Query, resizedGhostBox, "客户区变化后鬼魂按新范围与 Anchor 重排");
            Check.Equal(mapAnchor, controller.Session.MapAnchor, "客户区变化不写回/不改写 Anchor");
            Check.Equal(ghostAnchor, controller.Session.GhostAnchor, "客户区变化不写回/不改写鬼魂 Anchor");
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.Equal(resizedMapBox, ReadWindowBox(controller.CurrentMapWindow!), "重复同步不累加偏移（地图）");
            Check.Equal(resizedGhostBox, ReadWindowBox(controller.CurrentGhostWindow!), "重复同步不累加偏移（鬼魂）");
            client = resizedClient;

            // 双击拖动柄复位单侧（等价调用窗口复位回调），另一侧不动。
            controller.ResetGhostAnchorFromPanel();
            FlushDispatcher();
            Check.True(controller.Session.GhostAnchor == null && controller.Session.MapAnchor == mapAnchor, "双击鬼魂拖动柄只清空鬼魂 Anchor");
            Check.Equal(PanelDock.Arrange(client, 50, null, null).Query, ReadWindowBox(controller.CurrentGhostWindow!), "鬼魂恢复默认右侧位置");
            Check.Equal(PanelDock.Arrange(client, 50, mapAnchor, null).Map, ReadWindowBox(controller.CurrentMapWindow!), "复位鬼魂不影响已拖动的地图");
            controller.CommitGhostAnchor(ghostAnchor);
            controller.ResetMapAnchorFromPanel();
            FlushDispatcher();
            Check.True(controller.Session.MapAnchor == null && controller.Session.GhostAnchor == ghostAnchor, "双击地图拖动柄只清空地图 Anchor");
            Check.Equal(PanelDock.Arrange(client, 50, null, null).Map, ReadWindowBox(controller.CurrentMapWindow!), "地图恢复默认左侧位置");
            Check.Equal(PanelDock.Arrange(client, 50, null, ghostAnchor).Query, ReadWindowBox(controller.CurrentGhostWindow!), "复位地图不影响已拖动的鬼魂");

            // 设置“恢复默认位置”：同时清空两侧 Anchor，只重置位置。
            controller.CommitMapAnchor(mapAnchor);
            controller.Session.Ghost.SetMark("orb", EvidenceMark.Confirmed);
            controller.Session.Map.Zoom = 2.0;
            int resetCount = 0;
            var settingsWindow = new SettingsWindow(UserSettings.CreateDefault(), null, () => { resetCount++; controller.ResetAllPanelPositions(); });
            ShowOffscreen(settingsWindow);
            Button resetPosButton = (Button)settingsWindow.FindName("ResetPanelPositionsButton");
            Check.Equal(Visibility.Visible, resetPosButton.Visibility, "设置窗口提供“恢复默认位置”按钮");
            Click(resetPosButton);
            FlushDispatcher();
            Check.Equal(1, resetCount, "恢复默认位置按钮触发回调");
            Check.True(controller.Session.MapAnchor == null && controller.Session.GhostAnchor == null, "恢复默认位置同时清空两侧 Anchor");
            Check.Equal(PanelDock.Arrange(client, 50, null, null).Map, ReadWindowBox(controller.CurrentMapWindow!), "恢复默认位置地图回到默认公式");
            Check.Equal(PanelDock.Arrange(client, 50, null, null).Query, ReadWindowBox(controller.CurrentGhostWindow!), "恢复默认位置鬼魂回到默认公式");
            Check.True(controller.Session.Ghost.GetMark("orb") == EvidenceMark.Confirmed && Math.Abs(controller.Session.Map.Zoom - 2.0) < 0.001, "恢复默认位置不清空证据/地图状态");
            settingsWindow.Close();

            // ---- F7 关闭但 F10 选图仍打开：等待最后交互界面关闭后再恢复穿透与归还焦点 ----
            controller.HandleAction(ShortcutAction.MapPanel); // 先关闭地图(F6 toggle off)
            FlushDispatcher();
            Check.True(controller.CurrentGhostWindow is { IsVisible: true } && focus.Foreground == new WindowInteropHelper(controller.CurrentGhostWindow!).Handle, "F7 持有前台焦点（准备进入 F10）");
            // F7 已开、地图关闭；F10 开启选图状态（地图单独开启路径也在下一段验证）
            controller.HandleAction(ShortcutAction.MapPanel); // 打开地图（F7 存在，因此不穿透）
            FlushDispatcher();
            Check.True(controller.CurrentMapWindow is { IsVisible: true } && !PanelWindowPlacement.IsClickThrough(controller.CurrentMapWindow!), "F7 打开时地图可操作");
            controller.HandleAction(ShortcutAction.ManualMapSelect);
            FlushDispatcher();
            MapQueryWindow pickerMap = controller.CurrentMapWindow!;
            Check.True(controller.Session.MapPickerOpen && pickerMap.IsPickerOpen, "F10 进入选图状态并显示面板内选图");
            Check.True(focus.Foreground == new WindowInteropHelper(pickerMap).Handle, "F10 选图状态取得前台交互焦点（模拟前台）");

            controller.HandleAction(ShortcutAction.GhostQuery); // 关闭 F7，但 F10 仍在操作
            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && controller.CurrentGhostWindow is { IsVisible: false },
                "关闭 F7 后鬼魂窗口应隐藏（保留实例复用）");
            Check.True(controller.Session.MapPickerOpen && controller.CurrentMapWindow is { IsVisible: true } && !PanelWindowPlacement.IsClickThrough(controller.CurrentMapWindow!), "F10 选图仍操作时地图保持可交互（不提前恢复穿透）");
            Check.True(focus.Foreground == new WindowInteropHelper(controller.CurrentMapWindow!).Handle, "F10 仍打开时不得提前把焦点交还游戏（仍在选图地图窗口）");

            // 关闭选图：最后一个交互界面关闭 → 恢复穿透并归还游戏焦点（地图本身仍由 F6 打开）。
            controller.HandleAction(ShortcutAction.ManualMapSelect);
            FlushDispatcher();
            Check.False(controller.Session.MapPickerOpen, "再次 F10 关闭选图状态");
            Check.True(controller.Session.MapPanelOpen && controller.CurrentMapWindow is { IsVisible: true }, "关闭选图后地图保持开启");
            Check.True(PanelWindowPlacement.IsClickThrough(controller.CurrentMapWindow!), "关闭选图后地图恢复鼠标穿透");
            Check.True(focus.Foreground == dummyHwnd, "最后一个交互界面关闭后归还游戏焦点（模拟前台）");
            controller.HandleAction(ShortcutAction.MapPanel); // 关地图
            FlushDispatcher();

            // ---- 地图单独开启 + F10：可操作/拖动、不穿透；选图提交后恢复穿透与焦点 ----
            controller.HandleAction(ShortcutAction.MapPanel); // 打开地图（无 F7）
            FlushDispatcher();
            MapQueryWindow soloMap = controller.CurrentMapWindow!;
            Check.True(PanelWindowPlacement.IsClickThrough(soloMap) && focus.Foreground == dummyHwnd, "F6 地图单独开启默认穿透、焦点在游戏（模拟前台）");
            controller.HandleAction(ShortcutAction.ManualMapSelect);
            FlushDispatcher();
            Check.True(controller.Session.MapPickerOpen && soloMap.IsPickerOpen && !PanelWindowPlacement.IsClickThrough(soloMap), "地图单独开启时 F10 进入可操作状态");
            Check.True(focus.Foreground == new WindowInteropHelper(soloMap).Handle, "F10 选图状态取得前台焦点（可拖动，模拟前台）");
            soloMap.SelectPickerMapForTest("brownstone_high_school_restricted", "left");
            FlushDispatcher();
            Check.False(controller.Session.MapPickerOpen, "选图提交后关闭选图状态");
            Check.Equal("brownstone_high_school_restricted", controller.Session.MapId, "选图提交更新会话地图");
            Check.True(controller.Session.Map.IsLayoutChosen && controller.Session.Map.LayoutId == "left", "选图提交同时选择左侧楼梯方案");
            Check.True(controller.CurrentMapWindow is { IsVisible: true } && PanelWindowPlacement.IsClickThrough(controller.CurrentMapWindow!), "选图提交后恢复地图穿透");
            Check.True(focus.Foreground == dummyHwnd, "选图提交后归还游戏焦点（模拟前台）");
            Check.True(controller.Session.MapAnchor == null && controller.Session.GhostAnchor == null, "整个交互过程普通定位从未写回 Anchor");
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();

            // ---- 失焦/Alt+Tab：切走只隐藏不关闭，切回恢复显示不抢焦点；关闭 F7 不抢回其他程序焦点 ----
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryWindow ghostForSwitch = controller.CurrentGhostWindow!;
            Check.True(focus.Foreground == new WindowInteropHelper(ghostForSwitch).Handle, "F7 打开后持有焦点（失焦测试前，模拟前台）");
            var otherApp = new Window
            {
                Width = 360,
                Height = 220,
                Left = -13500,
                Top = -13500,
                WindowStartupLocation = WindowStartupLocation.Manual,
                WindowStyle = WindowStyle.None,
                ShowInTaskbar = false,
                ShowActivated = true,
                Background = Brushes.DimGray,
            };
            otherApp.Show();
            otherApp.UpdateLayout();
            FlushDispatcher();
            IntPtr otherHwnd = new WindowInteropHelper(otherApp).Handle;
            focus.Foreground = otherHwnd;
            FlushDispatcher();
            Check.True(focus.Foreground == otherHwnd, "模拟 Alt+Tab 切到其他程序（模拟前台）");

            controller.SyncWindowVisibilityForTest(false);
            FlushDispatcher();
            Check.True(controller.CurrentGhostWindow is { IsVisible: false }, "切到其他程序只隐藏鬼魂面板");
            Check.True(controller.Session.GhostPanelOpen, "切走保留鬼魂面板打开意图");
            Check.True(focus.Foreground == otherHwnd, "切到其他程序隐藏面板时不抢焦点");
            // 切回游戏（不自动抢焦点，仅恢复显示）
            focus.Foreground = dummyHwnd;
            FlushDispatcher();
            controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(client.X, client.Y, client.Width, client.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(controller.CurrentGhostWindow is { IsVisible: true }, "切回游戏后恢复先前可见鬼魂面板");
            Check.True(focus.Foreground == dummyHwnd, "切回游戏恢复显示时不抢走游戏焦点（模拟前台）");
            Check.True(controller.Session.GhostAnchor == null, "失焦/切回不写回 Anchor");

            // 用户从游戏重新点开焦点后按 F7：仅当焦点仍在本插件且由游戏交还时才归还；Alt+Tab 后关闭不抢回。
            focus.Foreground = new WindowInteropHelper(controller.CurrentGhostWindow!).Handle;
            FlushDispatcher();
            focus.Foreground = otherHwnd;
            controller.SyncWindowVisibilityForTest(false);
            FlushDispatcher();
            int activationCallsBefore = focus.ActivationCalls;
            int returnCallsBefore = focus.ReturnFocusCalls;
            controller.HandleAction(ShortcutAction.GhostQuery); // 在前台不是本插件时关闭：不得抢回焦点
            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && controller.CurrentGhostWindow is { IsVisible: false } && focus.Foreground == otherHwnd,
                "Alt+Tab 切走后关闭 F7 不得抢回焦点");
            Check.Equal(activationCallsBefore, focus.ActivationCalls, "Alt+Tab 切走后关闭 F7 不激活任何窗口");
            Check.Equal(returnCallsBefore, focus.ReturnFocusCalls, "Alt+Tab 切走后关闭 F7 不归还/抢夺其他程序焦点");
            otherApp.Close();
            focus.Foreground = dummyHwnd;
            FlushDispatcher();

            // ---- 游戏最小化/客户区无效：先隐藏且不保存异常尺寸/位置；恢复后按 Anchor 重排 ----
            controller.CommitGhostAnchor(ghostAnchor);
            controller.Session.StartOrUpdateMap(repo.FindMap("6_tanglewood_drive")!);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.True(controller.CurrentGhostWindow is { IsVisible: true } && controller.CurrentMapWindow is { IsVisible: true }, "最小化前两面板可见");
            BoxSnapshot beforeMinimizeGhost = new(ReadWindowBox(controller.CurrentGhostWindow!), controller.Session.GhostAnchor);
            dummy.WindowState = WindowState.Minimized;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            Check.True(GameClientArea.TryGetBox(dummyHwnd) == null, "游戏最小化时客户区无效（返回 null）");
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(controller.CurrentGhostWindow is { IsVisible: false } && controller.CurrentMapWindow is { IsVisible: false }, "游戏最小化时先隐藏两面板");
            Check.Equal(ghostAnchor, controller.Session.GhostAnchor, "最小化不写回异常 Anchor");
            dummy.WindowState = WindowState.Normal;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            PanelDock.Box restoredClient = GameClientArea.TryGetBox(dummyHwnd) ?? client;
            controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(restoredClient.X, restoredClient.Y, restoredClient.Width, restoredClient.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(controller.CurrentGhostWindow is { IsVisible: true } && controller.CurrentMapWindow is { IsVisible: true }, "游戏恢复后恢复两面板");
            Check.Equal(PanelDock.Arrange(restoredClient, 50, null, ghostAnchor).Query, ReadWindowBox(controller.CurrentGhostWindow!), "恢复后按新客户区与 Anchor 重排鬼魂面板");
            Check.Equal(ghostAnchor, controller.Session.GhostAnchor, "恢复后 Anchor 不变");
            _ = beforeMinimizeGhost;

            // 暂停：隐藏保留状态，恢复后重现；结束调查清空 Anchor 与状态。
            controller.HandleAction(ShortcutAction.PauseResume);
            FlushDispatcher();
            Check.True(controller.Session.IsPaused && controller.CurrentGhostWindow is { IsVisible: false } && controller.CurrentMapWindow is { IsVisible: false }, "F9 暂停隐藏面板并保留状态");
            controller.HandleAction(ShortcutAction.PauseResume);
            FlushDispatcher();
            Check.False(controller.Session.IsPaused, "再按 F9 恢复");
            // 结束调查（Ctrl+F12）必须真正销毁并释放复用窗口。
            controller.HandleAction(ShortcutAction.ManualEndRound);
            FlushDispatcher();
            Check.True(controller.CurrentGhostWindow == null && controller.CurrentMapWindow == null, "结束调查必须真正关闭并释放两侧窗口实例");
            Check.True(!controller.Session.IsSurveyActive && controller.Session.MapAnchor == null && controller.Session.GhostAnchor == null, "结束调查清空状态与两侧 Anchor");
            controller.ResetAllPanelPositions();
        }
        finally
        {
            controller.Dispose();
            dummy.Close();
        }
    }

    private readonly record struct BoxSnapshot(PanelDock.Box Box, PanelDock.Anchor? Anchor);

    private static string GetFieldDebug(object obj, string name) =>
        obj.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(obj)?.ToString() ?? "?";

    private static PanelDock.Box ReadWindowBox(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        Check.True(hwnd != IntPtr.Zero, "窗口句柄有效");
        bool ok = NativeMethods.GetWindowRect(hwnd, out NativeMethods.Rect rect);
        Check.True(ok, "读取窗口物理矩形成功");
        return new PanelDock.Box(rect.Left, rect.Top, rect.Width, rect.Height);
    }

    // =====================================================================
    // V2 测试 5：生成验收截图（纸面地图/鬼魂 + 1080p 合成布局）
    // =====================================================================
    private static void TestPreviewsV2()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());

        var mapSession = new QuerySession();
        mapSession.StartOrUpdateMap(repo.FindMap("brownstone_high_school")!);
        mapSession.Map.SelectedPointId = repo.FindMap("brownstone_high_school")!.Floors[0].SpawnPoints.First().Id;
        mapSession.Map.ExpandedPointId = mapSession.Map.SelectedPointId;
        var mapWindow = new MapQueryWindow(repo, mapSession);
        ShowOffscreen(mapWindow);
        FlushDispatcher();
        BitmapSource mapBmp = CaptureWindow(mapWindow, 1.0);
        SavePng(mapBmp, "v2-09-preview-map-390x362.png");
        mapWindow.Close();

        var ghostState = new GhostQueryState { SelectedGhostId = "raiju" };
        ghostState.SetMark("emf5", EvidenceMark.Confirmed);
        ghostState.SetMark("dots", EvidenceMark.Confirmed);
        var ghostWindow = new GhostQueryWindow(repo, ghostState);
        ShowOffscreen(ghostWindow);
        FlushDispatcher();
        BitmapSource ghostBmp = CaptureWindow(ghostWindow, 1.0);
        SavePng(ghostBmp, "v2-10-preview-ghost-390x362.png");
        ghostWindow.Close();

        (PanelDock.Box mapBox, PanelDock.Box ghostBox) = PanelDock.Arrange(new PanelDock.Box(0, 0, 1920, 1080), 50);
        Check.Equal(new PanelDock.Box(37, 359, 390, 362), mapBox, "合成预览地图框位置");
        Check.Equal(new PanelDock.Box(1493, 359, 390, 362), ghostBox, "合成预览鬼魂框位置");
        SaveComposite(
            "v2-11-layout-1920x1080.png",
            1920,
            1080,
            centerCrosshair: true,
            (mapBmp, mapBox.X, mapBox.Y),
            (ghostBmp, ghostBox.X, ghostBox.Y));
        Check.True(File.Exists(Path.Combine(_previewDir, "v2-11-layout-1920x1080.png")), "1080p 合成布局图已生成");

        // Viewbox 适配物理缩放：780×724（4K 100%/2 倍物理框）与 312×290（40% 小框）都应完整铺满纸面、不裁切。
        var scaledState = new GhostQueryState { SelectedGhostId = "raiju" };
        var scaledWindow = new GhostQueryWindow(repo, scaledState);
        ShowOffscreen(scaledWindow);
        FlushDispatcher();
        FrameworkElement host = (FrameworkElement)scaledWindow.Content;
        foreach ((int pw, int ph, string file, string label) in new[]
                 {
                     (780, 724, "v2-12-ghost-780x724.png", "鬼魂面板 780×724 物理框"),
                     (312, 290, "v2-13-ghost-312x290.png", "鬼魂面板 312×290 物理框"),
                 })
        {
            PanelWindowPlacement.PlaceWindowBox(scaledWindow, new PanelDock.Box(120, 120, pw, ph));
            scaledWindow.UpdateLayout();
            FlushDispatcher();
            double dipScale = pw / 390.0;
            double expectDipW = pw / (VisualTreeHelper.GetDpi(scaledWindow).DpiScaleX);
            Check.True(Math.Abs(scaledWindow.ActualWidth - expectDipW) <= 2.0, $"{label} 物理宽度换算 DIP 正确（实际 {scaledWindow.ActualWidth:0.##}，期望 {expectDipW:0.##}）");
            Check.True(Math.Abs(host.ActualWidth - scaledWindow.ActualWidth) <= 1.0 && Math.Abs(host.ActualHeight - scaledWindow.ActualHeight) <= 1.0,
                $"{label} Viewbox 应铺满窗口（host {host.ActualWidth:0.##}×{host.ActualHeight:0.##}）");
            double dpiScale = pw / scaledWindow.ActualWidth;
            BitmapSource bmp = CaptureWindow(scaledWindow, dpiScale);
            Check.True(Math.Abs(bmp.PixelWidth - pw) <= 1 && Math.Abs(bmp.PixelHeight - ph) <= 1,
                $"{label} 渲染输出尺寸匹配（{bmp.PixelWidth}×{bmp.PixelHeight}）");
            CheckPaperPalette(bmp, label);
            SavePng(bmp, file);
            _ = dipScale;
        }

        scaledWindow.Close();
    }

    // =====================================================================
    // V2.1 测试：窗口复用、100 次开关、图片不重复解码、状态/位置保留、真正释放
    // =====================================================================
    private static void TestWindowReuseV21()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());

        var dummy = new Window
        {
            Width = 1280,
            Height = 720,
            Left = -14000,
            Top = -14000,
            WindowStartupLocation = WindowStartupLocation.Manual,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = Brushes.Black,
            ShowInTaskbar = false,
            ShowActivated = true,
            Title = "V2.1 窗口复用测试模拟游戏窗口",
        };
        dummy.Show();
        dummy.UpdateLayout();
        FlushDispatcher();
        IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;
        PanelDock.Box client = GameClientArea.TryGetBox(dummyHwnd) ?? new PanelDock.Box(0, 0, 1280, 720);

        var controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
        controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(client.X, client.Y, client.Width, client.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
        var focus = new FocusSimulator(controller, dummyHwnd);

        try
        {
            // ---- 1) F7 连续开关 100 次：实例一致、每次可见可交互、关闭隐藏并归还焦点 ----
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryWindow ghostWindow = controller.CurrentGhostWindow!;
            Check.True(ghostWindow.IsVisible && controller.Session.GhostPanelOpen, "F7 首次打开可见");
            Check.Equal(1, controller.GhostWindowCreateCount, "F7 首次创建 1 个实例");
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.True(controller.CurrentGhostWindow is { IsVisible: false } && ReferenceEquals(controller.CurrentGhostWindow, ghostWindow), "F7 关闭隐藏同一实例");
            Check.True(focus.Foreground == dummyHwnd, "F7 首次关闭归还游戏焦点（模拟前台）");

            for (int i = 1; i <= 100; i++)
            {
                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.True(controller.Session.GhostPanelOpen && ReferenceEquals(controller.CurrentGhostWindow, ghostWindow) && ghostWindow.IsVisible,
                    $"F7 第 {i} 次打开复用同一实例且可见");
                Check.True(ghostWindow.ShowActivated && ghostWindow.Topmost && ghostWindow.Cursor == Cursors.Arrow, $"F7 第 {i} 次打开处于可交互属性状态");
                Check.True(Mouse.Captured == null, $"F7 第 {i} 次打开无残留捕获");
                Check.True(focus.Foreground == new WindowInteropHelper(ghostWindow).Handle, $"F7 第 {i} 次打开取得前台交互焦点（模拟前台）");

                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.True(!controller.Session.GhostPanelOpen && ReferenceEquals(controller.CurrentGhostWindow, ghostWindow) && !ghostWindow.IsVisible,
                    $"F7 第 {i} 次关闭仅隐藏并复用实例");
                Check.True(focus.Foreground == dummyHwnd, $"F7 第 {i} 次关闭归还游戏焦点（模拟前台）");
                Check.True(Mouse.Captured == null, $"F7 第 {i} 次关闭无残留捕获");
            }

            Check.Equal(1, controller.GhostWindowCreateCount, "F7 连续 100 次开关后窗口实例数仍为 1");

            // ---- 2) F6 连续开关 100 次：实例一致、默认穿透、图片不重复解码、图例/按钮复用 ----
            MapDefinition tanglewood = repo.FindMap("6_tanglewood_drive")!;
            controller.Session.StartOrUpdateMap(tanglewood);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            MapQueryWindow mapWindow = controller.CurrentMapWindow!;
            Check.True(mapWindow.IsVisible && controller.Session.MapPanelOpen, "F6 首次打开可见");
            Check.Equal(1, controller.MapWindowCreateCount, "F6 首次创建 1 个实例");
            Check.Equal(1, mapWindow.Panel.PlanView.ImageLoadCount, "F6 首次打开仅解码一次地图图片");
            Button firstLegendButton = EnumerateLegendButtons(mapWindow.Panel).First();
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            Check.True(controller.CurrentMapWindow is { IsVisible: false } && ReferenceEquals(controller.CurrentMapWindow, mapWindow), "F6 关闭隐藏同一实例");

            for (int i = 1; i <= 100; i++)
            {
                controller.HandleAction(ShortcutAction.MapPanel);
                FlushDispatcher();
                Check.True(controller.Session.MapPanelOpen && ReferenceEquals(controller.CurrentMapWindow, mapWindow) && mapWindow.IsVisible,
                    $"F6 第 {i} 次打开复用同一实例且可见");
                Check.True(PanelWindowPlacement.IsClickThrough(mapWindow), $"F6 第 {i} 次打开默认穿透");
                Check.True(focus.Foreground == dummyHwnd, $"F6 第 {i} 次打开不抢焦点");
                Check.Equal(1, mapWindow.Panel.PlanView.ImageLoadCount, $"F6 第 {i} 次重开不重复解码同一张图片");
                Check.Equal(1, controller.MapWindowCreateCount, $"F6 第 {i} 次开关不新建地图窗口");
                controller.HandleAction(ShortcutAction.MapPanel);
                FlushDispatcher();
                Check.True(!controller.Session.MapPanelOpen && ReferenceEquals(controller.CurrentMapWindow, mapWindow) && !mapWindow.IsVisible,
                    $"F6 第 {i} 次关闭仅隐藏并复用实例");
            }

            Check.True(ReferenceEquals(firstLegendButton, EnumerateLegendButtons(mapWindow.Panel).First()), "地图重开不重建图例按钮（复用原控件）");
            Check.Equal(1, mapWindow.Panel.PlanView.ImageLoadCount, "地图 100 次重开后同一层图片仍只解码 1 次");

            // 选中同层点位（仅高亮变化）不重建图例按钮、不重新解码图片。
            SpawnPointDefinition f1Point = tanglewood.Floors[0].SpawnPoints.First();
            mapWindow.Panel.SelectPointFromPlanForTest(f1Point);
            FlushDispatcher();
            Check.True(ReferenceEquals(firstLegendButton, EnumerateLegendButtons(mapWindow.Panel).First()), "仅选中高亮变化不重建图例按钮");
            Check.Equal(1, mapWindow.Panel.PlanView.ImageLoadCount, "仅选中高亮变化不重新解码图片");
            Check.True(mapWindow.Panel.PlanView.CaptureSnapshot().Pins.Any(p => p.IsHighlighted && p.Point.Id == f1Point.Id), "仅高亮变化仍正确高亮圈号");

            // 切层（F8）才会加载另一张图片；切回重新解码（不缓存上一楼层，避免额外常驻内存）。
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            controller.HandleAction(ShortcutAction.NextFloor);
            FlushDispatcher();
            Check.Equal(2, mapWindow.Panel.PlanView.ImageLoadCount, "F8 切层到另一层时解码新图片一次");
            controller.HandleAction(ShortcutAction.NextFloor);
            FlushDispatcher();
            Check.Equal(3, mapWindow.Panel.PlanView.ImageLoadCount, "F8 切回原层时重新解码（仅保留当前层图片）");

            // ---- 3) 两个面板交替开关 100 次：实例保持一致、交互/穿透状态正确 ----
            controller.Session.StartOrUpdateMap(tanglewood);
            controller.Session.SetMapPanelOpen(false);
            for (int i = 1; i <= 100; i++)
            {
                controller.HandleAction(ShortcutAction.MapPanel);
                FlushDispatcher();
                Check.True(ReferenceEquals(controller.CurrentMapWindow, mapWindow) && mapWindow.IsVisible, $"交替第 {i} 次地图打开复用实例");
                Check.True(PanelWindowPlacement.IsClickThrough(mapWindow), $"交替第 {i} 次仅地图打开保持穿透");
                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.True(ReferenceEquals(controller.CurrentGhostWindow, ghostWindow) && ghostWindow.IsVisible, $"交替第 {i} 次鬼魂打开复用实例");
                Check.True(!PanelWindowPlacement.IsClickThrough(mapWindow), $"交替第 {i} 次 F7 打开时地图可交互");
                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.True(ReferenceEquals(controller.CurrentGhostWindow, ghostWindow) && !ghostWindow.IsVisible, $"交替第 {i} 次鬼魂关闭隐藏复用");
                Check.True(PanelWindowPlacement.IsClickThrough(mapWindow), $"交替第 {i} 次 F7 关闭后地图恢复穿透");
                controller.HandleAction(ShortcutAction.MapPanel);
                FlushDispatcher();
                Check.True(ReferenceEquals(controller.CurrentMapWindow, mapWindow) && !mapWindow.IsVisible, $"交替第 {i} 次地图关闭隐藏复用");
            }

            Check.Equal(1, controller.MapWindowCreateCount, "交替 100 次后地图窗口只创建 1 次");
            Check.Equal(1, controller.GhostWindowCreateCount, "交替 100 次后鬼魂窗口只创建 1 次");

            // ---- 4) 状态保留 + 同一操作只执行一次（事件未重复订阅）----
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryState state = controller.Session.Ghost;
            state.SetMark("orb", EvidenceMark.Confirmed);
            state.SetMark("box", EvidenceMark.Confirmed);
            state.SelectedGhostId = "raiju";
            ghostWindow.RefreshAll();
            FlushDispatcher();
            WrapPanel evidencePanel = (WrapPanel)ghostWindow.FindName("EvidencePanel");
            GhostCardView card = (GhostCardView)ghostWindow.FindName("GhostCard");
            ToggleButton detailToggle = (ToggleButton)card.FindName("LongInfoToggle");
            detailToggle.IsChecked = true;
            FlushDispatcher();
            Check.True(state.DetailsExpanded, "复用窗口内展开详情写入状态");
            ScrollViewer cardScroll = (ScrollViewer)ghostWindow.FindName("CardScrollViewer");
            cardScroll.UpdateLayout();
            cardScroll.ScrollToVerticalOffset(Math.Min(70, cardScroll.ScrollableHeight));
            cardScroll.UpdateLayout();
            FlushDispatcher();
            double savedScroll = state.CardScrollOffset;
            Check.True(savedScroll > 1, "复用窗口内详情可滚动并记录位置");
            int candidatesBefore = ghostWindow.CandidateCount;
            Button orbButton = FindEvidenceButton(evidencePanel, "orb");
            string orbTextBefore = ((TextBlock)orbButton.Content).Text;

            controller.HandleAction(ShortcutAction.GhostQuery); // 隐藏
            FlushDispatcher();
            Check.True(!ghostWindow.IsVisible, "F7 隐藏后窗口不可见");
            controller.HandleAction(ShortcutAction.GhostQuery); // 复用显示
            FlushDispatcher();
            Check.True(ReferenceEquals(controller.CurrentGhostWindow, ghostWindow) && ghostWindow.IsVisible, "F7 再次显示复用同一实例");
            Check.Equal("raiju", state.SelectedGhostId, "隐藏重开后已选鬼魂保留");
            Check.True(state.GetMark("orb") == EvidenceMark.Confirmed && state.GetMark("box") == EvidenceMark.Confirmed, "隐藏重开后证据标记保留");
            Check.Equal(candidatesBefore, ghostWindow.CandidateCount, "隐藏重开后候选数量保留");
            Check.True(state.DetailsExpanded && ((Border)card.FindName("LongInfoPanel")).Visibility == Visibility.Visible, "隐藏重开后详情展开状态保留");
            Check.Equal(orbTextBefore, ((TextBlock)orbButton.Content).Text, "隐藏重开未变化时证据按钮文本不变");
            cardScroll.UpdateLayout();
            FlushDispatcher();
            Check.True(Math.Abs(cardScroll.VerticalOffset - savedScroll) < 2.5, $"隐藏重开后详情滚动位置保留（期望 {savedScroll:0.##}，实际 {cardScroll.VerticalOffset:0.##}）");
            Check.True(ReferenceEquals(card, ghostWindow.FindName("GhostCard")), "隐藏重开不重建鬼魂卡控件");

            // 单击一次证据按钮只循环一次（若事件重复订阅会跳过多态）。
            Click(orbButton);
            FlushDispatcher();
            Check.True(state.GetMark("orb") == EvidenceMark.Excluded, "复用窗口单击证据按钮只循环一次（无重复事件订阅）");
            Click(orbButton);
            Click(orbButton);
            FlushDispatcher();
            Check.True(state.GetMark("orb") == EvidenceMark.Confirmed, "证据三态循环正常回到确认");
            ghostWindow.SelectLogButtonForTest("wraith");
            FlushDispatcher();
            Check.Equal("wraith", state.SelectedGhostId, "复用窗口单击鬼魂格选中对应鬼魂");
            Check.True(ghostWindow.CandidateGhostIds.All(id => id != null), "复用窗口候选列表有效");

            // ---- 5) 拖动 Anchor 位置在隐藏/重开后保持 ----
            var ghostAnchor = new PanelDock.Anchor(0.23, 0.42);
            var mapAnchor = new PanelDock.Anchor(0.15, 0.66);
            controller.CommitGhostAnchor(ghostAnchor);
            controller.HandleAction(ShortcutAction.GhostQuery); // 隐藏
            FlushDispatcher();
            controller.CommitMapAnchor(mapAnchor);
            controller.HandleAction(ShortcutAction.MapPanel); // 打开地图（无 F7）
            FlushDispatcher();
            Check.True(mapWindow.IsVisible, "拖动后地图可打开");
            Check.Equal(PanelDock.Arrange(client, 50, mapAnchor, null).Map, ReadWindowBox(mapWindow), "地图 Anchor 位置在隐藏/重开后保持");
            controller.HandleAction(ShortcutAction.MapPanel); // 隐藏
            FlushDispatcher();
            controller.HandleAction(ShortcutAction.GhostQuery); // 打开鬼魂
            FlushDispatcher();
            Check.Equal(PanelDock.Arrange(client, 50, null, ghostAnchor).Query, ReadWindowBox(ghostWindow), "鬼魂 Anchor 位置在隐藏/重开后保持");

            // ---- 6) 快速开关不产生过期延迟激活/滚动任务 ----
            controller.HandleAction(ShortcutAction.GhostQuery); // 先关闭，随后快速成对开关
            FlushDispatcher();
            for (int i = 0; i < 30; i++)
            {
                controller.HandleAction(ShortcutAction.GhostQuery);
                controller.HandleAction(ShortcutAction.GhostQuery);
            }

            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && ReferenceEquals(controller.CurrentGhostWindow, ghostWindow) && !ghostWindow.IsVisible,
                "快速连续开关后最终保持隐藏状态");
            Check.True(Mouse.Captured == null, "快速连续开关后无鼠标捕获残留");
            Check.True(state.GetMark("orb") == EvidenceMark.Confirmed && state.SelectedGhostId == "wraith", "快速连续开关不破坏查询状态");

            // 关闭按钮同样只隐藏复用实例，不销毁窗口。
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Button closeButton = (Button)ghostWindow.FindName("CloseButton");
            Click(closeButton);
            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && ReferenceEquals(controller.CurrentGhostWindow, ghostWindow) && !ghostWindow.IsVisible,
                "点击鬼魂关闭按钮仅隐藏并复用窗口实例");

            // ---- 7) 真正销毁路径：结束调查释放窗口实例，Dispose 后无残留 ----
            controller.HandleAction(ShortcutAction.MapPanel); // 打开地图，确保两实例都存在
            FlushDispatcher();
            Check.True(controller.CurrentMapWindow != null && controller.CurrentGhostWindow != null, "结束调查前两侧实例存在");
            controller.HandleAction(ShortcutAction.ManualEndRound);
            FlushDispatcher();
            Check.True(controller.CurrentMapWindow == null && controller.CurrentGhostWindow == null, "结束调查真正关闭并释放两侧窗口实例");
            Check.True(!controller.Session.IsSurveyActive && controller.Session.MapAnchor == null && controller.Session.GhostAnchor == null,
                "结束调查清空调查状态与 Anchor");
            Check.Equal(1, controller.MapWindowCreateCount, "结束调查前地图窗口只创建 1 次");
            Check.Equal(1, controller.GhostWindowCreateCount, "结束调查前鬼魂窗口只创建 1 次");
        }
        finally
        {
            controller.Dispose();
            Check.True(controller.CurrentGhostWindow == null && controller.CurrentMapWindow == null, "Dispose 后不保留窗口实例");
            dummy.Close();
        }
    }

    // =====================================================================
    // V1.2.2 测试 A-D：关闭 F7 地图不闪烁、过期前台快照、关闭 F6 保留 F7、关闭 F7 保留 F10
    // =====================================================================
    private static void TestWindowStabilityV22()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        Window dummy = CreateDummyGameWindow("V1.2.2 稳定性测试模拟游戏窗口");
        dummy.Show();
        dummy.UpdateLayout();
        FlushDispatcher();
        IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;
        PanelDock.Box client = GameClientArea.TryGetBox(dummyHwnd) ?? new PanelDock.Box(0, 0, 1280, 720);
        var controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
        controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(client.X, client.Y, client.Width, client.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
        var focus = new FocusSimulator(controller, dummyHwnd);

        try
        {
            // ---------- 测试 A：F6 地图 + F7 鬼魂，关闭 F7 100 次，地图不 Hide/Show/重建/重解码/移动 ----------
            MapDefinition tanglewood = repo.FindMap("6_tanglewood_drive")!;
            controller.Session.StartOrUpdateMap(tanglewood);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            MapQueryWindow mapWindow = controller.CurrentMapWindow!;
            Check.True(mapWindow.IsVisible && PanelWindowPlacement.IsClickThrough(mapWindow), "A: F6 地图首次打开可见且穿透");
            Check.Equal(1, mapWindow.Panel.PlanView.ImageLoadCount, "A: 首次打开地图解码 1 次");
            mapWindow.Panel.PlanView.SetViewport(1.45, 9, -7, raiseEvent: true);
            FlushDispatcher();
            controller.Session.Map.SelectedPointId = tanglewood.Floors[0].SpawnPoints[0].Id;
            mapWindow.RefreshFromState();
            FlushDispatcher();
            int initialFloor = controller.Session.Map.FloorIndex;
            double initialZoom = controller.Session.Map.Zoom;
            double initialPanX = controller.Session.Map.PanX;
            double initialPanY = controller.Session.Map.PanY;
            PanelDock.Box initialBox = ReadWindowBox(mapWindow);
            IntPtr mapHwnd = new WindowInteropHelper(mapWindow).Handle;

            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryWindow ghostWindow = controller.CurrentGhostWindow!;
            Check.True(ghostWindow.IsVisible && focus.Foreground == new WindowInteropHelper(ghostWindow).Handle, "A: F7 打开可见并取得交互焦点（模拟前台）");
            Check.True(!PanelWindowPlacement.IsClickThrough(mapWindow) && mapWindow.IsInteractiveMode, "A: F7 打开时地图可交互（非穿透）");

            int mapVisibilityChanges = 0;
            int mapLoadedCount = 0;
            int mapUnloadedCount = 0;
            mapWindow.IsVisibleChanged += (_, _) => mapVisibilityChanges++;
            mapWindow.Loaded += (_, _) => mapLoadedCount++;
            mapWindow.Unloaded += (_, _) => mapUnloadedCount++;
            int baselineMapShow = controller.MapShowCount;
            int baselineMapHide = controller.MapHideCount;
            int baselineMapCreate = controller.MapWindowCreateCount;
            int baselineImageLoads = mapWindow.Panel.PlanView.ImageLoadCount;

            // 3.3 / 3.4：SetClickThrough 幂等，相同扩展样式不重复写样式、不重复 SetWindowPos(SWP_FRAMECHANGED)。
            int styleWritesBefore = PanelWindowPlacement.SetClickThroughStyleWriteCount;
            int frameUpdatesBefore = PanelWindowPlacement.SetClickThroughFrameUpdateCount;
            PanelWindowPlacement.SetClickThrough(mapWindow, false);
            Check.Equal(styleWritesBefore, PanelWindowPlacement.SetClickThroughStyleWriteCount, "A: SetClickThrough 相同状态不重复写扩展样式");
            Check.Equal(frameUpdatesBefore, PanelWindowPlacement.SetClickThroughFrameUpdateCount, "A: SetClickThrough 相同状态不重复 SetWindowPos(SWP_FRAMECHANGED)");
            PanelWindowPlacement.SetClickThrough(mapWindow, true);
            Check.Equal(styleWritesBefore + 1, PanelWindowPlacement.SetClickThroughStyleWriteCount, "A: SetClickThrough 状态变化时写样式 1 次");
            Check.Equal(frameUpdatesBefore + 1, PanelWindowPlacement.SetClickThroughFrameUpdateCount, "A: SetClickThrough 状态变化时执行框架更新 1 次");
            PanelWindowPlacement.SetClickThrough(mapWindow, true);
            Check.Equal(styleWritesBefore + 1, PanelWindowPlacement.SetClickThroughStyleWriteCount, "A: SetClickThrough 重复相同状态不再写样式");
            Check.Equal(frameUpdatesBefore + 1, PanelWindowPlacement.SetClickThroughFrameUpdateCount, "A: SetClickThrough 重复相同状态不再框架更新");
            PanelWindowPlacement.SetClickThrough(mapWindow, false);
            Check.True(!PanelWindowPlacement.IsClickThrough(mapWindow), "A: 恢复地图为可交互样式");

            for (int i = 1; i <= 100; i++)
            {
                if (!ghostWindow.IsVisible)
                {
                    controller.HandleAction(ShortcutAction.GhostQuery);
                    FlushDispatcher();
                }

                Check.True(ghostWindow.IsVisible && controller.Session.GhostPanelOpen, $"A 第 {i} 次 F7 打开可见");
                Check.True(mapWindow.IsVisible && ReferenceEquals(controller.CurrentMapWindow, mapWindow), $"A 第 {i} 次 F7 打开时地图保持可见");
                Check.True(focus.Foreground == new WindowInteropHelper(ghostWindow).Handle, $"A 第 {i} 次 F7 打开取得焦点（模拟前台）");
                Check.True(!PanelWindowPlacement.IsClickThrough(mapWindow), $"A 第 {i} 次 F7 打开时地图可交互");

                int hideBefore = controller.MapHideCount;
                int showBefore = controller.MapShowCount;
                int placeBefore = PanelWindowPlacement.PlaceWindowBoxCallCount;
                int visibilityBefore = mapVisibilityChanges;
                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.True(!ghostWindow.IsVisible && !controller.Session.GhostPanelOpen, $"A 第 {i} 次 F7 关闭隐藏鬼魂");
                Check.True(mapWindow.IsVisible && ReferenceEquals(controller.CurrentMapWindow, mapWindow), $"A 第 {i} 次关闭 F7 后地图保持可见");
                Check.True(PanelWindowPlacement.IsClickThrough(mapWindow) && !mapWindow.IsInteractiveMode, $"A 第 {i} 次关闭 F7 后地图恢复穿透");
                Check.Equal(hideBefore, controller.MapHideCount, $"A 第 {i} 次关闭 F7 地图额外 Hide 次数 0");
                Check.Equal(showBefore, controller.MapShowCount, $"A 第 {i} 次关闭 F7 地图额外 Show 次数 0");
                Check.Equal(placeBefore, PanelWindowPlacement.PlaceWindowBoxCallCount, $"A 第 {i} 次关闭 F7 地图非必要重新定位次数 0");
                Check.Equal(visibilityBefore, mapVisibilityChanges, $"A 第 {i} 次关闭 F7 地图 IsVisibleChanged 次数 0");
                Check.True(focus.Foreground == dummyHwnd, $"A 第 {i} 次关闭 F7 归还游戏焦点（模拟前台）");

                // 测试 B：同 Tick 使用旧快照 IsForeground=false，但实时前台已回到游戏 → 必须允许前台，不得隐藏 F6 地图。
                var staleSnapshot = new GameWindowSnapshot(dummyHwnd, new PixelRect(client.X, client.Y, client.Width, client.Height), IsForeground: false, IsMinimized: false, HasClientArea: true);
                bool allowed = controller.ComputeAllowedForegroundForTest(staleSnapshot, out bool ownForeground, out bool gameForeground);
                Check.True(allowed && !ownForeground && gameForeground, $"B 第 {i} 次过期快照 + 实时游戏前台应允许前台");
                int styleBeforeSync = PanelWindowPlacement.SetClickThroughStyleWriteCount;
                int frameBeforeSync = PanelWindowPlacement.SetClickThroughFrameUpdateCount;
                controller.SyncWindowVisibilityForTest(allowed);
                FlushDispatcher();
                Check.True(mapWindow.IsVisible && mapVisibilityChanges == visibilityBefore, $"B 第 {i} 次过期快照不得隐藏 F6 地图（IsVisibleChanged 0）");
                Check.Equal(styleBeforeSync, PanelWindowPlacement.SetClickThroughStyleWriteCount, $"B 第 {i} 次同步不重复写样式");
                Check.Equal(frameBeforeSync, PanelWindowPlacement.SetClickThroughFrameUpdateCount, $"B 第 {i} 次同步不重复框架更新");
                Check.Equal(hideBefore, controller.MapHideCount, $"B 第 {i} 次同步后地图额外 Hide 次数 0");
                Check.Equal(showBefore, controller.MapShowCount, $"B 第 {i} 次同步后地图额外 Show 次数 0");
            }

            Check.Equal(0, mapVisibilityChanges, "A: 100 次关闭 F7 期间地图 IsVisibleChanged 总次数为 0");
            Check.Equal(0, mapLoadedCount, "A: 100 次关闭 F7 期间地图 Loaded 次数为 0");
            Check.Equal(0, mapUnloadedCount, "A: 100 次关闭 F7 期间地图 Unloaded 次数为 0");
            Check.Equal(baselineMapHide, controller.MapHideCount, "A: 100 次关闭 F7 地图额外 Hide 总次数为 0");
            Check.Equal(baselineMapShow, controller.MapShowCount, "A: 100 次关闭 F7 地图额外 Show 总次数为 0");
            Check.Equal(baselineMapCreate, controller.MapWindowCreateCount, "A: 100 次关闭 F7 地图实例额外创建次数为 0");
            Check.Equal(baselineImageLoads, mapWindow.Panel.PlanView.ImageLoadCount, "A: 100 次关闭 F7 地图图片额外解码次数为 0");
            Check.Equal(initialBox, ReadWindowBox(mapWindow), "A: 地图位置不变");
            Check.Equal(initialFloor, controller.Session.Map.FloorIndex, "A: 地图当前楼层不变");
            Check.True(Math.Abs(controller.Session.Map.Zoom - initialZoom) < 0.0001 &&
                       Math.Abs(controller.Session.Map.PanX - initialPanX) < 0.0001 &&
                       Math.Abs(controller.Session.Map.PanY - initialPanY) < 0.0001,
                "A: 地图缩放和平移不变");
            Check.True(NativeMethods.IsWindow(mapHwnd), "A: 地图窗口句柄保持有效");

            // ---------- 测试 C：关闭 F6 保留 F7 交互（快捷键 + 关闭按钮），不提前归还游戏焦点 ----------
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.True(ghostWindow.IsVisible && mapWindow.IsVisible && !PanelWindowPlacement.IsClickThrough(mapWindow), "C: 双面板同时打开");
            focus.Foreground = mapHwnd; // 模拟用户点击地图，地图取得前台焦点
            int activationBeforeC = focus.ActivationCalls;
            int returnBeforeC = focus.ReturnFocusCalls;
            controller.HandleAction(ShortcutAction.MapPanel); // F6 关闭地图
            FlushDispatcher();
            Check.True(!controller.Session.MapPanelOpen && !mapWindow.IsVisible, "C: F6 关闭地图隐藏复用");
            Check.True(controller.Session.GhostPanelOpen && ghostWindow.IsVisible, "C: 关闭 F6 后 F7 持续可见");
            Check.True(focus.Foreground == new WindowInteropHelper(ghostWindow).Handle, "C: 地图原为前台时安全交接焦点给仍可见的 F7（模拟前台）");
            Check.Equal(activationBeforeC + 1, focus.ActivationCalls, "C: 交接 F7 激活 1 次");
            Check.Equal(returnBeforeC, focus.ReturnFocusCalls, "C: 关闭 F6 不得提前归还游戏焦点");

            WrapPanel evidencePanel = (WrapPanel)ghostWindow.FindName("EvidencePanel");
            Button orbButton = FindEvidenceButton(evidencePanel, "orb");
            EvidenceMark markBefore = controller.Session.Ghost.GetMark("orb");
            Click(orbButton);
            FlushDispatcher();
            Check.True(controller.Session.Ghost.GetMark("orb") != markBefore, "C: 关闭 F6 后 F7 证据按钮仍可点击");
            TextBox searchBox = (TextBox)ghostWindow.FindName("SearchBox");
            searchBox.Text = "a";
            FlushDispatcher();
            Check.Equal("a", controller.Session.Ghost.SearchText, "C: 关闭 F6 后 F7 搜索框仍可输入并更新状态");
            searchBox.Text = string.Empty;
            FlushDispatcher();

            int returnBeforeCloseGhost = focus.ReturnFocusCalls;
            Click((Button)ghostWindow.FindName("CloseButton"));
            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && !ghostWindow.IsVisible, "C: 点击鬼魂关闭按钮隐藏 F7");
            Check.True(focus.Foreground == dummyHwnd, "C: 最后一个交互界面关闭后归还游戏焦点（模拟前台）");
            Check.Equal(returnBeforeCloseGhost + 1, focus.ReturnFocusCalls, "C: 最后一个交互界面关闭归还焦点 1 次");
            Check.True(PanelWindowPlacement.IsClickThrough(mapWindow), "C: 全部交互关闭后隐藏地图样式也恢复穿透");

            // 右上角关闭按钮：地图原为前台时关闭地图，F7 继续可见并取得交互焦点。
            controller.HandleAction(ShortcutAction.MapPanel); // 打开地图
            controller.HandleAction(ShortcutAction.GhostQuery); // 打开 F7
            FlushDispatcher();
            Check.True(mapWindow.IsVisible && ghostWindow.IsVisible, "C: 关闭按钮测试前双面板可见");
            focus.Foreground = mapHwnd;
            int activationBeforeBtn = focus.ActivationCalls;
            int returnBeforeBtn = focus.ReturnFocusCalls;
            Click((Button)mapWindow.FindName("CloseButton"));
            FlushDispatcher();
            Check.True(!controller.Session.MapPanelOpen && !mapWindow.IsVisible && ghostWindow.IsVisible, "C: 地图关闭按钮隐藏地图，F7 保持可见");
            Check.True(focus.Foreground == new WindowInteropHelper(ghostWindow).Handle, "C: 地图关闭按钮后焦点交给 F7（模拟前台）");
            Check.Equal(activationBeforeBtn + 1, focus.ActivationCalls, "C: 地图关闭按钮交接 F7 激活 1 次");
            Check.Equal(returnBeforeBtn, focus.ReturnFocusCalls, "C: 地图关闭按钮不提前归还游戏焦点");

            // 鬼魂已在前台时关闭地图：不重复激活 F7。
            controller.HandleAction(ShortcutAction.MapPanel); // 重新打开地图
            FlushDispatcher();
            Check.True(mapWindow.IsVisible && ghostWindow.IsVisible, "C: 重新打开地图后双面板可见");
            IntPtr ghostHwnd = new WindowInteropHelper(ghostWindow).Handle;
            focus.Foreground = ghostHwnd;
            int activationBeforeAlready = focus.ActivationCalls;
            controller.HandleAction(ShortcutAction.MapPanel); // 关闭地图
            FlushDispatcher();
            Check.True(!mapWindow.IsVisible && ghostWindow.IsVisible && focus.Foreground == ghostHwnd, "C: F7 已在前台时关闭地图焦点不变");
            Check.Equal(activationBeforeAlready, focus.ActivationCalls, "C: F7 已在前台时不重复激活");
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.True(focus.Foreground == dummyHwnd, "C: 关闭 F7 归还游戏焦点（模拟前台）");

            // ---------- 测试 D：F10 选图 + F7，关闭 F7 保留 F10 交互；最后退出 F10 才归还游戏 ----------
            controller.HandleAction(ShortcutAction.MapPanel); // 打开地图
            controller.HandleAction(ShortcutAction.GhostQuery); // 打开 F7
            FlushDispatcher();
            controller.HandleAction(ShortcutAction.ManualMapSelect);
            FlushDispatcher();
            Check.True(controller.Session.MapPickerOpen && mapWindow.IsPickerOpen && mapWindow.IsVisible && !PanelWindowPlacement.IsClickThrough(mapWindow),
                "D: F10 选图状态打开且地图可交互");
            Check.True(focus.Foreground == mapHwnd, "D: F10 进入后地图取得交互焦点（模拟前台）");
            focus.Foreground = ghostHwnd; // 模拟鬼魂窗口原为前台
            int activationBeforeD = focus.ActivationCalls;
            int returnBeforeD = focus.ReturnFocusCalls;
            Click((Button)ghostWindow.FindName("CloseButton")); // 关闭 F7
            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && !ghostWindow.IsVisible, "D: 关闭 F7 隐藏鬼魂");
            Check.True(controller.Session.MapPickerOpen && mapWindow.IsPickerOpen && mapWindow.IsVisible, "D: F10 选图状态保留");
            Check.True(!PanelWindowPlacement.IsClickThrough(mapWindow) && mapWindow.IsInteractiveMode, "D: F10 仍打开时地图保持交互不恢复穿透");
            Check.True(focus.Foreground == mapHwnd, "D: F7 关闭后焦点交给仍交互的地图（模拟前台）");
            Check.Equal(activationBeforeD + 1, focus.ActivationCalls, "D: F10 仍交互时交接地图激活 1 次");
            Check.Equal(returnBeforeD, focus.ReturnFocusCalls, "D: F10 仍打开不得提前归还游戏焦点");

            TextBox pickerSearch = (TextBox)mapWindow.FindName("PickerSearchBox");
            pickerSearch.Text = "坦格";
            FlushDispatcher();
            Check.Equal("坦格", pickerSearch.Text, "D: F10 选图搜索框仍可输入");
            int returnBeforeExit = focus.ReturnFocusCalls;
            controller.HandleAction(ShortcutAction.ManualMapSelect); // 退出 F10（最后一个交互界面）
            FlushDispatcher();
            Check.False(controller.Session.MapPickerOpen, "D: 再次 F10 退出选图状态");
            Check.True(controller.Session.MapPanelOpen && mapWindow.IsVisible, "D: 退出选图后地图仍由 F6 保持打开");
            Check.True(PanelWindowPlacement.IsClickThrough(mapWindow), "D: 退出 F10 后恢复地图鼠标穿透");
            Check.True(focus.Foreground == dummyHwnd, "D: 最后一个交互界面退出后归还游戏焦点（模拟前台）");
            Check.Equal(returnBeforeExit + 1, focus.ReturnFocusCalls, "D: 退出 F10 归还游戏焦点 1 次");
        }
        finally
        {
            controller.Dispose();
            dummy.Close();
        }
    }

    // =====================================================================
    // V1.2.2 测试 E：Alt+Tab 临时隐藏保留地图/鬼魂/F10 选图/搜索文本/布局步骤/详情/滚动/缩放/拖动
    // =====================================================================
    private static void TestAltTabStatePreservationV22()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        Window dummy = CreateDummyGameWindow("V1.2.2 Alt+Tab 状态测试模拟游戏窗口");
        dummy.Show();
        dummy.UpdateLayout();
        FlushDispatcher();
        IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;
        PanelDock.Box client = GameClientArea.TryGetBox(dummyHwnd) ?? new PanelDock.Box(0, 0, 1280, 720);
        var controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
        controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(client.X, client.Y, client.Width, client.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
        var focus = new FocusSimulator(controller, dummyHwnd);
        Window? fallbackOther = null;

        try
        {
            IntPtr otherHwnd = FindExternalProcessWindow();
            if (otherHwnd == IntPtr.Zero)
            {
                fallbackOther = CreateDummyGameWindow("V1.2.2 模拟其他应用");
                fallbackOther.Show();
                fallbackOther.UpdateLayout();
                FlushDispatcher();
                otherHwnd = new WindowInteropHelper(fallbackOther).Handle;
            }

            MapDefinition tanglewood = repo.FindMap("6_tanglewood_drive")!;
            controller.Session.StartOrUpdateMap(tanglewood);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            MapQueryWindow mapWindow = controller.CurrentMapWindow!;
            int mapLoadsBefore = mapWindow.Panel.PlanView.ImageLoadCount;
            PanelDock.Box mapBoxBefore = ReadWindowBox(mapWindow);
            int mapCreatesBefore = controller.MapWindowCreateCount;

            // E1：普通地图显示状态 Alt+Tab。
            int activationBefore = focus.ActivationCalls;
            int returnBefore = focus.ReturnFocusCalls;
            focus.Foreground = otherHwnd;
            controller.SyncWindowVisibilityForTest(false);
            FlushDispatcher();
            Check.True(!mapWindow.IsVisible, "E1: Alt+Tab 后地图临时隐藏");
            Check.True(controller.Session.MapPanelOpen, "E1: Alt+Tab 保留地图打开意图");
            Check.True(focus.Foreground == otherHwnd, "E1: Alt+Tab 后其他应用保持前台，不抢焦点");
            Check.Equal(activationBefore, focus.ActivationCalls, "E1: 临时隐藏不激活窗口");
            Check.Equal(returnBefore, focus.ReturnFocusCalls, "E1: 临时隐藏不归还/抢夺焦点");
            Check.True(Mouse.Captured == null, "E1: 临时隐藏后无鼠标捕获");

            focus.Foreground = dummyHwnd;
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(mapWindow.IsVisible && ReferenceEquals(controller.CurrentMapWindow, mapWindow), "E1: 切回游戏恢复同一地图窗口");
            Check.Equal(mapBoxBefore, ReadWindowBox(mapWindow), "E1: 切回后地图位置不变");
            Check.Equal(mapLoadsBefore, mapWindow.Panel.PlanView.ImageLoadCount, "E1: 切回不重复解码地图图片");
            Check.Equal(mapCreatesBefore, controller.MapWindowCreateCount, "E1: 切回不重建地图窗口");
            Check.True(PanelWindowPlacement.IsClickThrough(mapWindow), "E1: 仅地图显示时仍保持默认穿透");
            Check.True(focus.Foreground == dummyHwnd && focus.ActivationCalls == activationBefore, "E1: 切回恢复显示不强制抢焦点");

            // E2：F7 查询状态（证据/搜索/已选鬼魂/详情展开/滚动）Alt+Tab 保留。
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryWindow ghostWindow = controller.CurrentGhostWindow!;
            GhostQueryState ghostState = controller.Session.Ghost;
            ghostState.SetMark("orb", EvidenceMark.Confirmed);
            ghostState.SetMark("box", EvidenceMark.Confirmed);
            ghostState.SelectedGhostId = "raiju";
            ghostWindow.RefreshAll();
            FlushDispatcher();
            TextBox ghostSearch = (TextBox)ghostWindow.FindName("SearchBox");
            ghostSearch.Text = "a";
            FlushDispatcher();
            GhostCardView card = (GhostCardView)ghostWindow.FindName("GhostCard");
            ToggleButton detailToggle = (ToggleButton)card.FindName("LongInfoToggle");
            detailToggle.IsChecked = true;
            FlushDispatcher();
            Check.True(ghostState.DetailsExpanded, "E2: 详情已展开");
            ScrollViewer cardScroll = (ScrollViewer)ghostWindow.FindName("CardScrollViewer");
            cardScroll.UpdateLayout();
            cardScroll.ScrollToVerticalOffset(Math.Min(70, cardScroll.ScrollableHeight));
            cardScroll.UpdateLayout();
            FlushDispatcher();
            double savedScroll = ghostState.CardScrollOffset;
            Check.True(savedScroll > 1, "E2: 详情滚动位置已记录");
            int ghostCreatesBefore = controller.GhostWindowCreateCount;
            int activationBeforeE2 = focus.ActivationCalls;
            int returnBeforeE2 = focus.ReturnFocusCalls;

            focus.Foreground = otherHwnd;
            controller.SyncWindowVisibilityForTest(false);
            FlushDispatcher();
            Check.True(!ghostWindow.IsVisible && !mapWindow.IsVisible, "E2: Alt+Tab 后双面板临时隐藏");
            Check.True(controller.Session.GhostPanelOpen && controller.Session.MapPanelOpen, "E2: 保留双面板打开意图");
            Check.True(focus.Foreground == otherHwnd, "E2: 其他应用保持前台");
            Check.Equal(activationBeforeE2, focus.ActivationCalls, "E2: 临时隐藏不激活窗口");
            Check.Equal(returnBeforeE2, focus.ReturnFocusCalls, "E2: 临时隐藏不归还/抢夺焦点");
            Check.True(ghostState.GetMark("orb") == EvidenceMark.Confirmed && ghostState.SelectedGhostId == "raiju" &&
                       ghostState.DetailsExpanded && ghostState.SearchText == "a", "E2: 临时隐藏保留鬼魂查询状态");

            focus.Foreground = dummyHwnd;
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            cardScroll.UpdateLayout();
            FlushDispatcher();
            Check.True(ghostWindow.IsVisible && mapWindow.IsVisible, "E2: 切回游戏恢复双面板显示");
            Check.Equal(ghostCreatesBefore, controller.GhostWindowCreateCount, "E2: 切回不重建鬼魂窗口");
            Check.Equal(mapCreatesBefore, controller.MapWindowCreateCount, "E2: 切回不重建地图窗口");
            Check.Equal(mapLoadsBefore, mapWindow.Panel.PlanView.ImageLoadCount, "E2: 切回不重复解码地图图片");
            Check.True(ReferenceEquals(ghostWindow.FindName("GhostCard"), card), "E2: 切回不重建鬼魂卡控件");
            Check.Equal("a", ((TextBox)ghostWindow.FindName("SearchBox")).Text, "E2: 切回保留鬼魂搜索文本");
            Check.Equal("raiju", ghostState.SelectedGhostId, "E2: 切回保留已选鬼魂");
            Check.True(ghostState.GetMark("orb") == EvidenceMark.Confirmed && ghostState.GetMark("box") == EvidenceMark.Confirmed, "E2: 切回保留证据标记");
            Check.True(ghostState.DetailsExpanded && ((Border)card.FindName("LongInfoPanel")).Visibility == Visibility.Visible, "E2: 切回保留详情展开");
            Check.True(Math.Abs(cardScroll.VerticalOffset - savedScroll) < 2.5, $"E2: 切回保留详情滚动位置（期望 {savedScroll:0.##}，实际 {cardScroll.VerticalOffset:0.##}）");
            Check.True(focus.Foreground == dummyHwnd && focus.ActivationCalls == activationBeforeE2, "E2: 切回恢复显示不强制抢焦点");

            // E3：F10 选图 + 搜索文本 + 褐石高中限制区域布局步骤 + 地图拖动/缩放，Alt+Tab 保留。
            mapWindow.Panel.PlanView.SetViewport(1.6, 12, -8, raiseEvent: true);
            FlushDispatcher();
            var mapAnchor = new PanelDock.Anchor(0.18, 0.62);
            controller.CommitMapAnchor(mapAnchor);
            FlushDispatcher();
            PanelDock.Box draggedBox = ReadWindowBox(mapWindow);
            double zoomBefore = controller.Session.Map.Zoom;
            double panXBefore = controller.Session.Map.PanX;
            double panYBefore = controller.Session.Map.PanY;

            controller.HandleAction(ShortcutAction.ManualMapSelect);
            FlushDispatcher();
            Check.True(controller.Session.MapPickerOpen && mapWindow.IsPickerOpen && mapWindow.IsVisible, "E3: F10 选图状态打开");
            Check.True(focus.Foreground == new WindowInteropHelper(mapWindow).Handle, "E3: F10 进入后地图取得交互焦点（模拟前台）");
            TextBox pickerSearch = (TextBox)mapWindow.FindName("PickerSearchBox");
            pickerSearch.Text = "褐石";
            FlushDispatcher();
            Button? restrictedButton = FindPickerMapButton(mapWindow, "brownstone_high_school_restricted");
            Check.True(restrictedButton != null, "E3: 选图列表搜索到褐石高中（限制区域）");
            Click(restrictedButton!);
            FlushDispatcher();
            Border pickerOverlay = (Border)mapWindow.FindName("PickerOverlay");
            Grid pickerMapStep = (Grid)mapWindow.FindName("PickerMapStep");
            StackPanel pickerLayoutStep = (StackPanel)mapWindow.FindName("PickerLayoutStep");
            StackPanel pickerLayoutButtons = (StackPanel)mapWindow.FindName("PickerLayoutButtons");
            TextBlock pickerLayoutTitle = (TextBlock)mapWindow.FindName("PickerLayoutTitle");
            Check.Equal(Visibility.Visible, pickerOverlay.Visibility, "E3: 选图覆盖层可见");
            Check.Equal(Visibility.Collapsed, pickerMapStep.Visibility, "E3: 已进入布局选择步骤");
            Check.Equal(Visibility.Visible, pickerLayoutStep.Visibility, "E3: 布局选择步骤可见");
            Check.Equal("褐石", pickerSearch.Text, "E3: 搜索文本已输入");
            Check.Equal(3, pickerLayoutButtons.Children.Count, "E3: 限制区域布局按钮 3 个");
            Check.True(GetPrivateField<MapDefinition>(mapWindow, "_pendingLayoutMap") is { Id: "brownstone_high_school_restricted" }, "E3: 待选布局地图为受限高中");
            string layoutTitleBefore = pickerLayoutTitle.Text;
            int loadsBeforeE3 = mapWindow.Panel.PlanView.ImageLoadCount;
            int activationBeforeE3 = focus.ActivationCalls;
            int returnBeforeE3 = focus.ReturnFocusCalls;

            focus.Foreground = otherHwnd;
            controller.SyncWindowVisibilityForTest(false);
            FlushDispatcher();
            Check.True(!mapWindow.IsVisible && !ghostWindow.IsVisible, "E3: Alt+Tab 临时隐藏双面板");
            Check.True(controller.Session.MapPickerOpen && mapWindow.IsPickerOpen, "E3: 临时隐藏保留逻辑选图状态");
            Check.Equal(Visibility.Visible, pickerOverlay.Visibility, "E3: 临时隐藏保留选图覆盖层内容");
            Check.Equal(Visibility.Visible, pickerLayoutStep.Visibility, "E3: 临时隐藏仍停留在布局选择步骤");
            Check.Equal(Visibility.Collapsed, pickerMapStep.Visibility, "E3: 临时隐藏不退回地图列表步骤");
            Check.Equal("褐石", pickerSearch.Text, "E3: 临时隐藏保留选图搜索文本");
            Check.Equal(layoutTitleBefore, pickerLayoutTitle.Text, "E3: 临时隐藏保留布局标题");
            Check.True(GetPrivateField<MapDefinition>(mapWindow, "_pendingLayoutMap") is { Id: "brownstone_high_school_restricted" }, "E3: 临时隐藏保留待选布局地图");
            Check.True(focus.Foreground == otherHwnd, "E3: 其他应用保持前台，不抢焦点");
            Check.Equal(activationBeforeE3, focus.ActivationCalls, "E3: 临时隐藏不激活窗口");
            Check.Equal(returnBeforeE3, focus.ReturnFocusCalls, "E3: 临时隐藏不归还/抢夺焦点");
            Check.True(Mouse.Captured == null, "E3: 临时隐藏无鼠标捕获");

            focus.Foreground = dummyHwnd;
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(mapWindow.IsVisible && ghostWindow.IsVisible, "E3: 切回游戏恢复双面板显示");
            Check.True(controller.Session.MapPickerOpen && mapWindow.IsPickerOpen, "E3: 切回保留逻辑选图状态");
            Check.Equal(Visibility.Visible, pickerOverlay.Visibility, "E3: 切回后逻辑选图状态与 PickerOverlay.Visibility 一致");
            Check.Equal(Visibility.Visible, pickerLayoutStep.Visibility, "E3: 切回仍停留在布局选择步骤");
            Check.Equal(Visibility.Collapsed, pickerMapStep.Visibility, "E3: 切回不重置到地图列表步骤");
            Check.Equal("褐石", pickerSearch.Text, "E3: 切回保留选图搜索文本");
            Check.Equal(layoutTitleBefore, pickerLayoutTitle.Text, "E3: 切回保留布局标题");
            Check.Equal(3, pickerLayoutButtons.Children.Count, "E3: 切回保留布局按钮");
            Check.True(ReferenceEquals(restrictedButton, FindPickerMapButton(mapWindow, "brownstone_high_school_restricted")), "E3: 切回不重建选图列表按钮（保留控件实例与滚动位置）");
            Check.True(GetPrivateField<MapDefinition>(mapWindow, "_pendingLayoutMap") is { Id: "brownstone_high_school_restricted" }, "E3: 切回保留待选布局地图");
            Check.True(!PanelWindowPlacement.IsClickThrough(mapWindow) && mapWindow.IsInteractiveMode, "E3: 切回后 F10 地图仍可交互");
            Check.Equal(draggedBox, ReadWindowBox(mapWindow), "E3: 切回后地图拖动位置保持");
            Check.True(Math.Abs(controller.Session.Map.Zoom - zoomBefore) < 0.0001 &&
                       Math.Abs(controller.Session.Map.PanX - panXBefore) < 0.0001 &&
                       Math.Abs(controller.Session.Map.PanY - panYBefore) < 0.0001,
                "E3: 切回后地图缩放/平移保持");
            Check.Equal(loadsBeforeE3, mapWindow.Panel.PlanView.ImageLoadCount, "E3: 切回不重复解码地图图片");
            Check.Equal(mapCreatesBefore, controller.MapWindowCreateCount, "E3: 切回不重建地图窗口");
            Check.Equal(ghostCreatesBefore, controller.GhostWindowCreateCount, "E3: 切回不重建鬼魂窗口");
            Check.Equal("a", ((TextBox)ghostWindow.FindName("SearchBox")).Text, "E3: 切回保留鬼魂搜索文本");
            Check.Equal("raiju", ghostState.SelectedGhostId, "E3: 切回保留已选鬼魂");
            Check.True(ghostState.DetailsExpanded && ((Border)card.FindName("LongInfoPanel")).Visibility == Visibility.Visible, "E3: 切回保留鬼魂详情展开");
            Check.True(focus.Foreground == dummyHwnd && focus.ActivationCalls == activationBeforeE3, "E3: 切回恢复显示不强制抢焦点");

            // E3b：游戏最小化（客户区无效）同样属于临时隐藏，保留 F10 选图状态；恢复后继续原步骤。
            dummy.WindowState = WindowState.Minimized;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            Check.True(GameClientArea.TryGetBox(dummyHwnd) == null, "E3: 游戏最小化客户区无效");
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(!mapWindow.IsVisible && !ghostWindow.IsVisible, "E3: 游戏最小化临时隐藏双面板");
            Check.True(controller.Session.MapPickerOpen && mapWindow.IsPickerOpen && pickerSearch.Text == "褐石" &&
                       pickerLayoutStep.Visibility == Visibility.Visible && GetPrivateField<MapDefinition>(mapWindow, "_pendingLayoutMap") is { Id: "brownstone_high_school_restricted" },
                "E3: 游戏最小化保留 F10 选图/搜索/布局步骤");
            dummy.WindowState = WindowState.Normal;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            PanelDock.Box restoredClient = GameClientArea.TryGetBox(dummyHwnd) ?? client;
            controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(restoredClient.X, restoredClient.Y, restoredClient.Width, restoredClient.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
            focus.Foreground = dummyHwnd;
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(mapWindow.IsVisible && ghostWindow.IsVisible && controller.Session.MapPickerOpen && mapWindow.IsPickerOpen &&
                       pickerLayoutStep.Visibility == Visibility.Visible && pickerSearch.Text == "褐石" &&
                       GetPrivateField<MapDefinition>(mapWindow, "_pendingLayoutMap") is { Id: "brownstone_high_school_restricted" },
                "E3: 游戏恢复后 F10 选图/搜索/布局步骤保持");
            Check.True(!PanelWindowPlacement.IsClickThrough(mapWindow) && mapWindow.IsInteractiveMode, "E3: 游戏恢复后 F10 地图仍可交互");
            Check.Equal(loadsBeforeE3, mapWindow.Panel.PlanView.ImageLoadCount, "E3: 游戏最小化恢复不重复解码地图图片");

            // 退出 F10 前先关闭 F7（地图仍持有焦点），最后退出 F10 才归还游戏控制。
            focus.Foreground = new WindowInteropHelper(mapWindow).Handle;
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && !ghostWindow.IsVisible, "E3: 关闭 F7");
            Check.True(controller.Session.MapPickerOpen && !PanelWindowPlacement.IsClickThrough(mapWindow), "E3: F7 关闭后 F10 仍保持交互");
            int returnBeforeExit = focus.ReturnFocusCalls;
            controller.HandleAction(ShortcutAction.ManualMapSelect);
            FlushDispatcher();
            Check.False(controller.Session.MapPickerOpen, "E3: 退出 F10");
            Check.Equal(Visibility.Collapsed, pickerOverlay.Visibility, "E3: 退出 F10 后覆盖层收起");
            Check.True(PanelWindowPlacement.IsClickThrough(mapWindow) && mapWindow.IsVisible, "E3: 退出 F10 后地图恢复穿透并保持可见");
            Check.True(focus.Foreground == dummyHwnd, "E3: 最后一个交互界面关闭后归还游戏焦点（模拟前台）");
            Check.Equal(returnBeforeExit + 1, focus.ReturnFocusCalls, "E3: 退出 F10 归还游戏焦点 1 次");
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
        }
        finally
        {
            controller.Dispose();
            fallbackOther?.Close();
            dummy.Close();
        }
    }

    // =====================================================================
    // V1.2.2 测试 F：F7 延迟激活安全（关闭/Alt+Tab/设置窗口/结束调查/游戏退出/新打开替代旧任务）
    // =====================================================================
    private static void TestDelayedActivationSafetyV22()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        Window dummy = CreateDummyGameWindow("V1.2.2 延迟激活测试模拟游戏窗口");
        dummy.Show();
        dummy.UpdateLayout();
        FlushDispatcher();
        IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;
        PanelDock.Box client = GameClientArea.TryGetBox(dummyHwnd) ?? new PanelDock.Box(0, 0, 1280, 720);
        var snapshot = new GameWindowSnapshot(dummyHwnd, new PixelRect(client.X, client.Y, client.Width, client.Height), IsForeground: true, IsMinimized: false, HasClientArea: true);
        var controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
        controller.SetLatestSnapshotForTest(snapshot);
        var focus = new FocusSimulator(controller, dummyHwnd);
        Window? fallbackOther = null;
        Window? settingsWindow = null;

        try
        {
            IntPtr otherHwnd = FindExternalProcessWindow();
            if (otherHwnd == IntPtr.Zero)
            {
                fallbackOther = CreateDummyGameWindow("V1.2.2 延迟激活模拟其他应用");
                fallbackOther.Show();
                fallbackOther.UpdateLayout();
                FlushDispatcher();
                otherHwnd = new WindowInteropHelper(fallbackOther).Handle;
            }

            // F-0：正常允许的重试仍会执行（游戏保持前台、实时前台为游戏）。
            int normalAttempts = 0;
            focus.ResetCounters();
            focus.Foreground = dummyHwnd;
            focus.ActivationBehavior = _ =>
            {
                normalAttempts++;
                return normalAttempts >= 2;
            };
            controller.HandleAction(ShortcutAction.GhostQuery);
            Check.Equal(1, focus.ActivationCalls, "F0: 首次激活失败进入延迟重试");
            Check.True(controller.CurrentGhostWindow is { IsVisible: true }, "F0: 鬼魂窗口可见");
            FlushDispatcher();
            Check.Equal(2, focus.ActivationCalls, "F0: 游戏仍为前台时延迟重试执行 1 次");
            Check.True(focus.Foreground == new WindowInteropHelper(controller.CurrentGhostWindow!).Handle, "F0: 重试成功后取得交互焦点（模拟前台）");
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && focus.Foreground == dummyHwnd, "F0: 关闭 F7 归还游戏焦点（模拟前台）");

            // F-1：重试执行前关闭 F7 → 旧任务失效，不再激活。
            focus.ResetCounters();
            focus.Foreground = dummyHwnd;
            focus.ActivationBehavior = _ => false;
            controller.HandleAction(ShortcutAction.GhostQuery);
            Check.Equal(1, focus.ActivationCalls, "F1: 首次激活失败进入延迟重试");
            controller.HandleAction(ShortcutAction.GhostQuery); // 关闭 F7
            FlushDispatcher();
            Check.Equal(1, focus.ActivationCalls, "F1: 关闭 F7 后旧延迟任务不得重新激活");
            Check.True(!controller.Session.GhostPanelOpen && controller.CurrentGhostWindow is { IsVisible: false }, "F1: F7 保持隐藏");
            Check.True(focus.Foreground == dummyHwnd, "F1: 关闭 F7 后前台仍为游戏（模拟前台）");

            // F-2：重试执行前 Alt+Tab 到其他应用 → 不得抢夺其他应用前台。
            focus.ResetCounters();
            focus.Foreground = dummyHwnd;
            focus.ActivationBehavior = _ => false;
            controller.HandleAction(ShortcutAction.GhostQuery);
            Check.Equal(1, focus.ActivationCalls, "F2: 首次激活失败进入延迟重试");
            focus.Foreground = otherHwnd; // 用户立即 Alt+Tab 到其他应用
            FlushDispatcher();
            Check.Equal(1, focus.ActivationCalls, "F2: 用户切换到其他应用后延迟任务不得重新激活");
            Check.True(focus.Foreground == otherHwnd, "F2: 其他应用保持前台");
            controller.HandleAction(ShortcutAction.GhostQuery); // 清理关闭
            FlushDispatcher();
            Check.True(!controller.Session.GhostPanelOpen && focus.Foreground == otherHwnd, "F2: 清理关闭不抢回其他应用焦点");

            // F-3：重试执行前打开设置窗口（本应用模态对话框）→ 不得从设置窗口抢焦点。
            settingsWindow = new SettingsWindow(UserSettings.CreateDefault(), null, null);
            ShowOffscreen(settingsWindow);
            focus.ResetCounters();
            focus.Foreground = dummyHwnd;
            focus.ActivationBehavior = _ => false;
            controller.HandleAction(ShortcutAction.GhostQuery);
            Check.Equal(1, focus.ActivationCalls, "F3: 首次激活失败进入延迟重试");
            SetPrivateField(controller, "_dialogOpen", true);
            focus.Foreground = new WindowInteropHelper(settingsWindow).Handle;
            FlushDispatcher();
            Check.Equal(1, focus.ActivationCalls, "F3: 设置窗口打开后延迟任务不得激活 F7");
            Check.True(focus.Foreground == new WindowInteropHelper(settingsWindow).Handle, "F3: 设置窗口保持前台");
            SetPrivateField(controller, "_dialogOpen", false);
            settingsWindow.Close();
            settingsWindow = null;
            focus.Foreground = dummyHwnd;
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();

            // F-4：重试执行前结束调查 → 旧任务失效。
            focus.ResetCounters();
            focus.Foreground = dummyHwnd;
            focus.ActivationBehavior = _ => false;
            controller.Session.StartOrUpdateMap(repo.FindMap("6_tanglewood_drive")!);
            controller.HandleAction(ShortcutAction.GhostQuery);
            Check.Equal(1, focus.ActivationCalls, "F4: 首次激活失败进入延迟重试");
            controller.HandleAction(ShortcutAction.ManualEndRound);
            FlushDispatcher();
            Check.Equal(1, focus.ActivationCalls, "F4: 结束调查后旧延迟任务不得重新激活");
            Check.True(controller.CurrentGhostWindow == null && controller.CurrentMapWindow == null && !controller.Session.IsSurveyActive, "F4: 结束调查释放窗口并清空状态");

            // F-5：重试执行前游戏退出 → 旧任务失效。
            focus.ResetCounters();
            focus.Foreground = dummyHwnd;
            focus.ActivationBehavior = _ => false;
            controller.HandleAction(ShortcutAction.GhostQuery);
            Check.Equal(1, focus.ActivationCalls, "F5: 首次激活失败进入延迟重试");
            controller.SetLatestSnapshotForTest(null);
            controller.SimulateGameLostForTest();
            FlushDispatcher();
            Check.Equal(1, focus.ActivationCalls, "F5: 游戏退出后旧延迟任务不得重新激活");
            Check.True(controller.CurrentGhostWindow == null && !controller.Session.IsSurveyActive, "F5: 游戏退出释放窗口并清空状态");
            controller.SetLatestSnapshotForTest(snapshot);

            // F-6：新的一次 F7 主动打开替代旧任务 → 旧任务失效，不重复激活。
            focus.ResetCounters();
            focus.Foreground = dummyHwnd;
            focus.ActivationBehavior = _ => false;
            controller.HandleAction(ShortcutAction.GhostQuery); // 第一次打开失败，排队旧任务
            Check.Equal(1, focus.ActivationCalls, "F6: 第一次 F7 激活失败进入延迟重试");
            controller.HandleAction(ShortcutAction.GhostQuery); // 关闭
            FlushDispatcher();
            focus.ResetCounters();
            focus.ActivationBehavior = _ => true; // 新一次打开直接成功
            controller.HandleAction(ShortcutAction.GhostQuery);
            Check.Equal(1, focus.ActivationCalls, "F6: 新一次 F7 主动打开激活成功");
            FlushDispatcher();
            Check.Equal(1, focus.ActivationCalls, "F6: 新一次打开后旧延迟任务不得再激活");
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();

            // F-7：F7 重试前进入 F10 选图（地图窗口在前台）→ 不抢选图状态焦点。
            focus.ResetCounters();
            focus.Foreground = dummyHwnd;
            controller.Session.StartOrUpdateMap(repo.FindMap("6_tanglewood_drive")!);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            IntPtr mapHwnd = new WindowInteropHelper(controller.CurrentMapWindow!).Handle;
            focus.ActivationBehavior = _ => false;
            controller.HandleAction(ShortcutAction.GhostQuery);
            Check.Equal(1, focus.ActivationCalls, "F7: 首次激活失败进入延迟重试");
            controller.Session.SetMapPickerOpen(true);
            focus.Foreground = mapHwnd;
            FlushDispatcher();
            Check.Equal(1, focus.ActivationCalls, "F7: F10 选图地图在前台时延迟任务不得抢占焦点");
            controller.Session.SetMapPickerOpen(false);
            focus.Foreground = dummyHwnd;
            controller.HandleAction(ShortcutAction.GhostQuery); // 清理关闭 F7
            controller.HandleAction(ShortcutAction.MapPanel); // 清理关闭地图
            FlushDispatcher();
        }
        finally
        {
            SetPrivateField(controller, "_dialogOpen", false);
            settingsWindow?.Close();
            controller.Dispose();
            fallbackOther?.Close();
            dummy.Close();
        }
    }

    // =====================================================================
    // V1.2.2 测试 G：交互压力（交替 100 次、双面板分别关闭、F10/F7 交替、Alt+Tab 反复、拖动后关闭另一侧、最小化恢复、游戏退出重启）
    // =====================================================================
    private static void TestInteractionStressV22()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        Window dummy = CreateDummyGameWindow("V1.2.2 交互压力测试模拟游戏窗口");
        dummy.Show();
        dummy.UpdateLayout();
        FlushDispatcher();
        IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;
        PanelDock.Box client = GameClientArea.TryGetBox(dummyHwnd) ?? new PanelDock.Box(0, 0, 1280, 720);
        var controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
        controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(client.X, client.Y, client.Width, client.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
        var focus = new FocusSimulator(controller, dummyHwnd);
        Window? fallbackOther = null;

        try
        {
            IntPtr otherHwnd = FindExternalProcessWindow();
            if (otherHwnd == IntPtr.Zero)
            {
                fallbackOther = CreateDummyGameWindow("V1.2.2 压力测试模拟其他应用");
                fallbackOther.Show();
                fallbackOther.UpdateLayout();
                FlushDispatcher();
                otherHwnd = new WindowInteropHelper(fallbackOther).Handle;
            }

            MapDefinition tanglewood = repo.FindMap("6_tanglewood_drive")!;
            controller.Session.StartOrUpdateMap(tanglewood);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            MapQueryWindow mapWindow = controller.CurrentMapWindow!;
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryWindow ghostWindow = controller.CurrentGhostWindow!;
            int mapCreates = controller.MapWindowCreateCount;
            int ghostCreates = controller.GhostWindowCreateCount;
            int mapLoads = mapWindow.Panel.PlanView.ImageLoadCount;
            int mapVisibilityChangesDuringGhostClose = 0;
            int ghostCloseVisibilityChanges = 0;
            mapWindow.IsVisibleChanged += (_, _) => mapVisibilityChangesDuringGhostClose++;

            // G1：F6/F7 交替开关 100 次（地图开 → 鬼魂开 → 鬼魂关 → 地图关），每次关闭 F7 时地图不得闪烁。
            for (int i = 1; i <= 100; i++)
            {
                if (i > 1)
                {
                    controller.HandleAction(ShortcutAction.MapPanel); // 打开地图
                    FlushDispatcher();
                    controller.HandleAction(ShortcutAction.GhostQuery); // 打开鬼魂
                    FlushDispatcher();
                }

                Check.True(mapWindow.IsVisible && ghostWindow.IsVisible, $"G1 第 {i} 次双面板可见");
                int visibilityBefore = mapVisibilityChangesDuringGhostClose;
                int mapHideBefore = controller.MapHideCount;
                int mapShowBefore = controller.MapShowCount;
                controller.HandleAction(ShortcutAction.GhostQuery); // 关闭鬼魂
                FlushDispatcher();
                ghostCloseVisibilityChanges += mapVisibilityChangesDuringGhostClose - visibilityBefore;
                Check.True(mapWindow.IsVisible && !ghostWindow.IsVisible, $"G1 第 {i} 次关闭 F7 后地图保持可见");
                Check.Equal(visibilityBefore, mapVisibilityChangesDuringGhostClose, $"G1 第 {i} 次关闭 F7 地图 IsVisibleChanged 0");
                Check.Equal(mapHideBefore, controller.MapHideCount, $"G1 第 {i} 次关闭 F7 地图 Hide 0");
                Check.Equal(mapShowBefore, controller.MapShowCount, $"G1 第 {i} 次关闭 F7 地图 Show 0");
                Check.True(focus.Foreground == dummyHwnd, $"G1 第 {i} 次关闭 F7 归还游戏焦点（模拟前台）");
                controller.HandleAction(ShortcutAction.MapPanel); // 关闭地图
                FlushDispatcher();
                Check.True(!mapWindow.IsVisible && !ghostWindow.IsVisible, $"G1 第 {i} 次关闭 F6 后双面板隐藏");
            }

            Check.Equal(0, ghostCloseVisibilityChanges, "G1: 100 次关闭 F7 期间地图 IsVisibleChanged 总次数 0");
            Check.Equal(mapCreates, controller.MapWindowCreateCount, "G1: 交替 100 次地图不重建");
            Check.Equal(ghostCreates, controller.GhostWindowCreateCount, "G1: 交替 100 次鬼魂不重建");
            Check.Equal(mapLoads, mapWindow.Panel.PlanView.ImageLoadCount, "G1: 交替 100 次地图图片不重复解码");
            Check.True(Mouse.Captured == null, "G1: 交替 100 次无鼠标捕获残留");

            // G2：双面板同时打开后分别关闭（F6 先关 / F7 先关）。
            controller.HandleAction(ShortcutAction.MapPanel);
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            focus.Foreground = new WindowInteropHelper(mapWindow).Handle;
            controller.HandleAction(ShortcutAction.MapPanel); // 关闭地图
            FlushDispatcher();
            Check.True(ghostWindow.IsVisible && focus.Foreground == new WindowInteropHelper(ghostWindow).Handle, "G2: 先关 F6 时 F7 保持可见并取得焦点（模拟前台）");
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.True(focus.Foreground == dummyHwnd, "G2: 再关 F7 归还游戏焦点（模拟前台）");
            controller.HandleAction(ShortcutAction.MapPanel);
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            focus.Foreground = new WindowInteropHelper(ghostWindow).Handle;
            controller.HandleAction(ShortcutAction.GhostQuery); // 关闭鬼魂
            FlushDispatcher();
            Check.True(mapWindow.IsVisible && focus.Foreground == dummyHwnd, "G2: 先关 F7 后地图保持可见并归还游戏焦点（模拟前台）");
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            Check.True(!mapWindow.IsVisible && !ghostWindow.IsVisible, "G2: 再关 F6 双面板隐藏");

            // G3：F10 与 F7 交替进入退出 30 次。
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            for (int i = 1; i <= 30; i++)
            {
                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.True(ghostWindow.IsVisible && focus.Foreground == new WindowInteropHelper(ghostWindow).Handle, $"G3 第 {i} 次 F7 打开可见并取得焦点（模拟前台）");
                controller.HandleAction(ShortcutAction.ManualMapSelect);
                FlushDispatcher();
                Check.True(controller.Session.MapPickerOpen && mapWindow.IsPickerOpen && !PanelWindowPlacement.IsClickThrough(mapWindow), $"G3 第 {i} 次 F10 进入选图可交互");
                Check.True(focus.Foreground == new WindowInteropHelper(mapWindow).Handle, $"G3 第 {i} 次 F10 进入取得地图焦点（模拟前台）");
                controller.HandleAction(ShortcutAction.ManualMapSelect);
                FlushDispatcher();
                Check.True(!controller.Session.MapPickerOpen && !PanelWindowPlacement.IsClickThrough(mapWindow), $"G3 第 {i} 次 F10 退出但 F7 仍打开时地图保持交互");
                Check.True(focus.Foreground == new WindowInteropHelper(ghostWindow).Handle, $"G3 第 {i} 次 F10 退出后焦点交回 F7（模拟前台）");
                controller.HandleAction(ShortcutAction.GhostQuery);
                FlushDispatcher();
                Check.True(!ghostWindow.IsVisible && focus.Foreground == dummyHwnd, $"G3 第 {i} 次 F7 关闭归还游戏焦点（模拟前台）");
            }
            Check.Equal(mapCreates, controller.MapWindowCreateCount, "G3: 30 次 F10/F7 交替不重建地图");
            Check.Equal(ghostCreates, controller.GhostWindowCreateCount, "G3: 30 次 F10/F7 交替不重建鬼魂");

            // G4：Alt+Tab 反复 30 次（含 F7 + F10 选图状态），状态保留且不抢焦点。
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            controller.HandleAction(ShortcutAction.ManualMapSelect);
            FlushDispatcher();
            TextBox pickerSearch = (TextBox)mapWindow.FindName("PickerSearchBox");
            pickerSearch.Text = "褐石";
            FlushDispatcher();
            Button? restrictedButton = FindPickerMapButton(mapWindow, "brownstone_high_school_restricted");
            Click(restrictedButton!);
            FlushDispatcher();
            for (int i = 1; i <= 30; i++)
            {
                int activationBefore = focus.ActivationCalls;
                int returnBefore = focus.ReturnFocusCalls;
                focus.Foreground = otherHwnd;
                controller.SyncWindowVisibilityForTest(false);
                FlushDispatcher();
                Check.True(!mapWindow.IsVisible && !ghostWindow.IsVisible, $"G4 第 {i} 次 Alt+Tab 双面板隐藏");
                Check.True(focus.Foreground == otherHwnd && focus.ActivationCalls == activationBefore && focus.ReturnFocusCalls == returnBefore, $"G4 第 {i} 次 Alt+Tab 不抢焦点/不激活/不归还");
                focus.Foreground = dummyHwnd;
                controller.SyncWindowVisibilityForTest(true);
                FlushDispatcher();
                Check.True(mapWindow.IsVisible && ghostWindow.IsVisible, $"G4 第 {i} 次切回恢复双面板");
                Check.True(controller.Session.MapPickerOpen && mapWindow.IsPickerOpen && pickerSearch.Text == "褐石" &&
                           ((StackPanel)mapWindow.FindName("PickerLayoutStep")).Visibility == Visibility.Visible,
                    $"G4 第 {i} 次切回保留 F10 搜索文本与布局选择步骤");
                Check.True(focus.Foreground == dummyHwnd && focus.ActivationCalls == activationBefore, $"G4 第 {i} 次切回不强制抢焦点");
            }
            controller.HandleAction(ShortcutAction.ManualMapSelect); // 退出选图
            controller.HandleAction(ShortcutAction.GhostQuery); // 关闭 F7
            FlushDispatcher();

            // G5：拖动窗口后关闭另一侧窗口不漂移、不改 Anchor。
            var mapAnchor = new PanelDock.Anchor(0.16, 0.60);
            var ghostAnchor = new PanelDock.Anchor(0.72, 0.25);
            controller.CommitMapAnchor(mapAnchor);
            controller.CommitGhostAnchor(ghostAnchor);
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            PanelDock.Box mapBoxDragged = ReadWindowBox(mapWindow);
            PanelDock.Box ghostBoxDragged = ReadWindowBox(ghostWindow);
            focus.Foreground = new WindowInteropHelper(ghostWindow).Handle;
            controller.HandleAction(ShortcutAction.MapPanel); // 关闭地图
            FlushDispatcher();
            Check.Equal(ghostBoxDragged, ReadWindowBox(ghostWindow), "G5: 拖动后关闭 F6 不影响 F7 位置");
            Check.Equal(ghostAnchor, controller.Session.GhostAnchor, "G5: 关闭 F6 不写回/不改动鬼魂 Anchor");
            controller.HandleAction(ShortcutAction.MapPanel); // 重新打开地图
            FlushDispatcher();
            Check.Equal(mapBoxDragged, ReadWindowBox(mapWindow), "G5: 重开地图位置保持拖动 Anchor");
            focus.Foreground = new WindowInteropHelper(ghostWindow).Handle;
            controller.HandleAction(ShortcutAction.GhostQuery); // 关闭 F7
            FlushDispatcher();
            Check.Equal(mapBoxDragged, ReadWindowBox(mapWindow), "G5: 关闭 F7 不影响地图位置");
            Check.Equal(mapAnchor, controller.Session.MapAnchor, "G5: 关闭 F7 不改动地图 Anchor");
            controller.HandleAction(ShortcutAction.GhostQuery); // 重新打开 F7
            FlushDispatcher();
            Check.Equal(ghostBoxDragged, ReadWindowBox(ghostWindow), "G5: 重开鬼魂位置保持拖动 Anchor");

            // G6：游戏最小化并恢复。
            dummy.WindowState = WindowState.Minimized;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            Check.True(GameClientArea.TryGetBox(dummyHwnd) == null, "G6: 游戏最小化客户区无效");
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(!mapWindow.IsVisible && !ghostWindow.IsVisible, "G6: 游戏最小化时双面板隐藏");
            dummy.WindowState = WindowState.Normal;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            PanelDock.Box restoredClient = GameClientArea.TryGetBox(dummyHwnd) ?? client;
            controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(restoredClient.X, restoredClient.Y, restoredClient.Width, restoredClient.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
            focus.Foreground = dummyHwnd;
            controller.SyncWindowVisibilityForTest(true);
            FlushDispatcher();
            Check.True(mapWindow.IsVisible && ghostWindow.IsVisible, "G6: 游戏恢复后双面板重新可见");
            Check.Equal(PanelDock.Arrange(restoredClient, 50, mapAnchor, null).Map, ReadWindowBox(mapWindow), "G6: 恢复后地图按 Anchor 定位无漂移");
            Check.Equal(PanelDock.Arrange(restoredClient, 50, null, ghostAnchor).Query, ReadWindowBox(ghostWindow), "G6: 恢复后鬼魂按 Anchor 定位无漂移");
            Check.Equal(mapCreates, controller.MapWindowCreateCount, "G6: 最小化/恢复不重建地图窗口");
            Check.Equal(ghostCreates, controller.GhostWindowCreateCount, "G6: 最小化/恢复不重建鬼魂窗口");
            Check.Equal(mapLoads, mapWindow.Panel.PlanView.ImageLoadCount, "G6: 最小化/恢复不重复解码地图图片");

            // G7：游戏退出并重新启动。
            focus.Foreground = dummyHwnd;
            controller.SetLatestSnapshotForTest(null);
            controller.SimulateGameLostForTest();
            FlushDispatcher();
            Check.True(controller.CurrentMapWindow == null && controller.CurrentGhostWindow == null, "G7: 游戏退出真正释放双窗口");
            Check.True(!controller.Session.IsSurveyActive, "G7: 游戏退出清空调查状态");
            controller.SetLatestSnapshotForTest(new GameWindowSnapshot(dummyHwnd, new PixelRect(restoredClient.X, restoredClient.Y, restoredClient.Width, restoredClient.Height), IsForeground: true, IsMinimized: false, HasClientArea: true));
            focus.Foreground = dummyHwnd;
            controller.Session.StartOrUpdateMap(tanglewood);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            Check.True(controller.CurrentMapWindow is { IsVisible: true } && controller.CurrentGhostWindow is { IsVisible: true }, "G7: 游戏重启后可重新打开双面板");
            Check.Equal(mapCreates + 1, controller.MapWindowCreateCount, "G7: 游戏重启后地图按需重新创建 1 次");
            Check.Equal(ghostCreates + 1, controller.GhostWindowCreateCount, "G7: 游戏重启后鬼魂按需重新创建 1 次");
            Check.True(focus.Foreground == new WindowInteropHelper(controller.CurrentGhostWindow!).Handle, "G7: 重启后 F7 打开取得交互焦点（模拟前台）");
        }
        finally
        {
            controller.Dispose();
            fallbackOther?.Close();
            dummy.Close();
        }
    }

    private static Window CreateDummyGameWindow(string title) => new()
    {
        Width = 1280,
        Height = 720,
        Left = -14000,
        Top = -14000,
        WindowStartupLocation = WindowStartupLocation.Manual,
        WindowStyle = WindowStyle.None,
        ResizeMode = ResizeMode.NoResize,
        Background = Brushes.Black,
        ShowInTaskbar = false,
        ShowActivated = true,
        Title = title,
    };

    private static Button? FindPickerMapButton(MapQueryWindow mapWindow, string mapId)
    {
        StackPanel list = (StackPanel)mapWindow.FindName("PickerMapList");
        return list.Children.OfType<Button>().FirstOrDefault(b =>
            b.Tag is MapDefinition map && string.Equals(map.Id, mapId, StringComparison.OrdinalIgnoreCase));
    }

    private static IntPtr FindExternalProcessWindow()
    {
        foreach (Process process in Process.GetProcesses())
        {
            try
            {
                if (process.Id != Environment.ProcessId && process.MainWindowHandle != IntPtr.Zero &&
                    NativeMethods.IsWindow(process.MainWindowHandle))
                {
                    return process.MainWindowHandle;
                }
            }
            catch
            {
            }
            finally
            {
                process.Dispose();
            }
        }

        return IntPtr.Zero;
    }

    private static T? GetPrivateField<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target) as T;

    private static void SetPrivateField(object target, string name, object? value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("未找到字段：" + name);
        field.SetValue(target, value);
    }

    /// <summary>
    /// 离线测试用前台模拟器：替换控制器读取的实时前台窗口与激活/归还调用，
    /// 使窗口可见性、穿透、交互与焦点决策可确定性验证，不受桌面上其他真实前台应用干扰。
    /// 仍使用真实 WPF 窗口、真实鼠标捕获与真实 Win32 扩展样式。
    /// </summary>
    private sealed class FocusSimulator
    {
        private readonly OverlayController _controller;
        private readonly IntPtr _gameHwnd;

        public FocusSimulator(OverlayController controller, IntPtr gameHwnd)
        {
            _controller = controller;
            _gameHwnd = gameHwnd;
            Foreground = gameHwnd;
            controller.ForegroundWindowProviderForTest = () => Foreground;
            controller.ActivateWindowOverrideForTest = window =>
            {
                ActivationCalls++;
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                ActivationTargets.Add(hwnd);
                if (ActivationBehavior != null)
                {
                    bool result = ActivationBehavior(window);
                    if (result)
                    {
                        Foreground = hwnd;
                    }

                    return result;
                }

                Foreground = hwnd;
                return true;
            };
            controller.ReturnFocusToGameOverrideForTest = target =>
            {
                ReturnFocusCalls++;
                ReturnFocusTargets.Add(target);
                if (!ReturnSucceeds)
                {
                    return false;
                }

                Foreground = target;
                return true;
            };
        }

        public IntPtr Foreground { get; set; }

        public int ActivationCalls { get; private set; }

        public int ReturnFocusCalls { get; private set; }

        public List<IntPtr> ActivationTargets { get; } = new();

        public List<IntPtr> ReturnFocusTargets { get; } = new();

        public Func<Window, bool>? ActivationBehavior { get; set; }

        public bool ReturnSucceeds { get; set; } = true;

        public void ResetCounters()
        {
            ActivationCalls = 0;
            ReturnFocusCalls = 0;
            ActivationTargets.Clear();
            ReturnFocusTargets.Clear();
        }

        public void BackToGame() => Foreground = _gameHwnd;
    }
}
