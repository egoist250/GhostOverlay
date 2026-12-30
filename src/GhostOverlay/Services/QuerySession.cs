using GhostOverlay.Models;

namespace GhostOverlay.Services;

/// <summary>
/// 纯手动查询会话状态（不依赖视觉识别、OCR、游戏日志或键鼠推断）。
/// 地图与鬼魂查询共享同一“本局”对象，但两者的面板显示与查询状态独立：
/// - F6 控制地图窗口；尚未选图时先弹出地图选择；F7 控制鬼魂查询窗口；两个窗口可并存；
/// - F9 暂停只隐藏显示、不改开关意图与查询内容；失焦/缩放/关闭窗口均保留本局状态；
/// - 只有手动结束调查或游戏退出才清空全部本局状态。
/// </summary>
internal sealed class QuerySession
{
    public MapRoundState Map { get; } = new();

    public GhostQueryState Ghost { get; } = new();

    public bool IsPaused { get; private set; }

    /// <summary>F6 切换语义下的地图窗口期望开关（暂停/失焦不改变本值）。</summary>
    public bool MapPanelOpen { get; private set; }

    /// <summary>F7 切换语义下的鬼魂窗口期望开关（暂停/失焦不改变本值）。</summary>
    public bool GhostPanelOpen { get; private set; }

    public bool HoldMapKeyDown { get; private set; }

    /// <summary>F6 地图面板拖动锚点（相对可移动范围的归一化 U,V）：仅用户真实拖动写入，初始为空。</summary>
    public PanelDock.Anchor? MapAnchor { get; private set; }

    /// <summary>F7 鬼魂面板拖动锚点：仅用户真实拖动写入，初始为空，与另一侧完全独立。</summary>
    public PanelDock.Anchor? GhostAnchor { get; private set; }

    /// <summary>F10 进入的“选图状态”（地图面板临时可交互，可拖动/平移/缩放，关闭后恢复穿透）。</summary>
    public bool MapPickerOpen { get; private set; }

    public bool HasMap => !string.IsNullOrWhiteSpace(Map.MapId);

    public bool IsSurveyActive => HasMap || MapPanelOpen || GhostPanelOpen || Ghost.HasAnyContent;

    public string? MapId => Map.MapId;

    public int FloorIndex => Map.FloorIndex;

    public bool StartOrUpdateMap(string mapId)
    {
        return StartOrUpdateMap(mapId, requiresLayoutChoice: false, defaultLayoutId: null);
    }

    public bool StartOrUpdateMap(string mapId, bool requiresLayoutChoice, string? defaultLayoutId)
    {
        if (string.IsNullOrWhiteSpace(mapId))
        {
            return false;
        }

        Map.MapId = mapId.Trim();
        Map.FloorIndex = 0;
        Map.ResetViewport();

        bool needsChoice = requiresLayoutChoice;
        Map.IsLayoutChosen = !needsChoice;
        Map.LayoutId = needsChoice ? null : (string.IsNullOrWhiteSpace(defaultLayoutId) ? null : defaultLayoutId.Trim());
        MapPanelOpen = true;
        return true;
    }

    public bool StartOrUpdateMap(MapDefinition map)
    {
        ArgumentNullException.ThrowIfNull(map);
        bool needsChoice = map.RequiresLayoutChoice && map.AlternateLayouts.Count > 0;
        return StartOrUpdateMap(map.Id, needsChoice, string.IsNullOrWhiteSpace(map.LayoutId) ? "default" : map.LayoutId);
    }

    public bool SelectLayout(string layoutId, int floorCount)
    {
        if (!HasMap || string.IsNullOrWhiteSpace(layoutId))
        {
            return false;
        }

        Map.LayoutId = layoutId.Trim();
        Map.IsLayoutChosen = true;
        Map.FloorIndex = 0;
        Map.SelectedPointId = null;
        Map.ExpandedPointId = null;
        Map.Zoom = 1.0;
        Map.PanX = 0.0;
        Map.PanY = 0.0;
        return true;
    }

    public void ToggleMapPanel()
    {
        if (HasMap)
        {
            MapPanelOpen = !MapPanelOpen;
        }
    }

    public void SetMapPanelOpen(bool open)
    {
        if (HasMap)
        {
            MapPanelOpen = open;
        }
    }

    public void ToggleGhostPanel()
    {
        GhostPanelOpen = !GhostPanelOpen;
    }

    public void SetGhostPanelOpen(bool open)
    {
        GhostPanelOpen = open;
    }

    public void SetHoldMapKeyDown(bool isDown)
    {
        HoldMapKeyDown = HasMap && isDown && !IsPaused;
    }

    public void SetMapAnchor(PanelDock.Anchor? anchor) => MapAnchor = anchor;

    public void SetGhostAnchor(PanelDock.Anchor? anchor) => GhostAnchor = anchor;

    public void ResetMapAnchor() => MapAnchor = null;

    public void ResetGhostAnchor() => GhostAnchor = null;

    public void ResetAllAnchors()
    {
        MapAnchor = null;
        GhostAnchor = null;
    }

    public void SetMapPickerOpen(bool open) => MapPickerOpen = open;

    public bool IsMapWindowRequested(MapPanelActivationMode mode)
    {
        if (!HasMap || IsPaused)
        {
            return false;
        }

        return mode == MapPanelActivationMode.Hold ? HoldMapKeyDown : MapPanelOpen;
    }

    public bool IsMapPanelShown(MapPanelActivationMode mode) => IsMapWindowRequested(mode);

    public bool IsGhostWindowRequested => GhostPanelOpen && !IsPaused;

    public bool CycleFloor(int floorCount)
    {
        if (!HasMap || !Map.IsLayoutChosen || floorCount <= 0)
        {
            return false;
        }

        _ = SetFloor((Map.FloorIndex + 1) % floorCount, floorCount);
        return true;
    }

    public bool SetFloor(int floorIndex, int floorCount)
    {
        if (!HasMap || !Map.IsLayoutChosen || floorCount <= 0)
        {
            return false;
        }

        int clamped = Math.Clamp(floorIndex, 0, floorCount - 1);
        if (Map.FloorIndex == clamped)
        {
            return false;
        }

        Map.ResetViewport();
        Map.FloorIndex = clamped;
        return true;
    }

    public void TogglePause()
    {
        IsPaused = !IsPaused;
        if (IsPaused)
        {
            HoldMapKeyDown = false;
        }
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused)
        {
            return;
        }

        IsPaused = paused;
        if (IsPaused)
        {
            HoldMapKeyDown = false;
        }
    }

    /// <summary>结束调查：清空全部本局地图与鬼魂查询内容、暂停与显示意图。</summary>
    public void EndSurvey()
    {
        Map.ResetAll();
        Ghost.ResetAll();
        MapPanelOpen = false;
        GhostPanelOpen = false;
        HoldMapKeyDown = false;
        MapPickerOpen = false;
        ResetAllAnchors();
        IsPaused = false;
    }
}
