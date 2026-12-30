namespace GhostOverlay.Models;

/// <summary>单条标准证据在本次调查中的主动标记：未处理 / 已确认存在 / 已排除。</summary>
internal enum EvidenceMark
{
    Unknown = 0,
    Confirmed = 1,
    Excluded = 2,
}

/// <summary>
/// 鬼魂查询会话状态：独立于窗口生命周期保存，关闭/隐藏/失焦/暂停/缩放/切换地图均不得清空。
/// 只有“重置筛选”、手动结束调查或退出程序会清空相应内容。
/// </summary>
internal sealed class GhostQueryState
{
    public Dictionary<string, EvidenceMark> EvidenceMarks { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> ExcludedGhostIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string SearchText { get; set; } = string.Empty;

    public bool OnlyCandidates { get; set; }

    public string? SelectedGhostId { get; set; }

    /// <summary>详细介绍展开状态：F7 关闭/重开、切换鬼魂、缩放、失焦均保留；仅结束调查清空。</summary>
    public bool DetailsExpanded { get; set; }

    /// <summary>资料卡滚动位置（DIP）：F7 重开/缩放/刷新时恢复；切换鬼魂时回到 0。</summary>
    public double CardScrollOffset { get; set; }

    public EvidenceMark GetMark(string? evidenceId) =>
        !string.IsNullOrWhiteSpace(evidenceId) && EvidenceMarks.TryGetValue(evidenceId, out EvidenceMark mark)
            ? mark
            : EvidenceMark.Unknown;

    public void SetMark(string evidenceId, EvidenceMark mark)
    {
        if (string.IsNullOrWhiteSpace(evidenceId))
        {
            return;
        }

        if (mark == EvidenceMark.Unknown)
        {
            EvidenceMarks.Remove(evidenceId);
        }
        else
        {
            EvidenceMarks[evidenceId] = mark;
        }
    }

    public EvidenceMark CycleMark(string evidenceId)
    {
        EvidenceMark next = GetMark(evidenceId) switch
        {
            EvidenceMark.Unknown => EvidenceMark.Confirmed,
            EvidenceMark.Confirmed => EvidenceMark.Excluded,
            _ => EvidenceMark.Unknown,
        };
        SetMark(evidenceId, next);
        return next;
    }

    public int CountMark(EvidenceMark mark)
    {
        int count = 0;
        foreach (EvidenceMark value in EvidenceMarks.Values)
        {
            if (value == mark)
            {
                count++;
            }
        }

        return count;
    }

    public int ConfirmedCount => CountMark(EvidenceMark.Confirmed);

    public int ExcludedEvidenceCount => CountMark(EvidenceMark.Excluded);

    public bool HasActiveFilter =>
        EvidenceMarks.Count > 0 || ExcludedGhostIds.Count > 0 || OnlyCandidates ||
        !string.IsNullOrWhiteSpace(SearchText);

    public bool HasAnyContent => HasActiveFilter || !string.IsNullOrWhiteSpace(SelectedGhostId);

    /// <summary>显式“重置筛选”：清空证据标记、手动排除、搜索词与仅看候选；保留当前查看的鬼魂选择。</summary>
    public void ResetFilters()
    {
        EvidenceMarks.Clear();
        ExcludedGhostIds.Clear();
        SearchText = string.Empty;
        OnlyCandidates = false;
    }

    /// <summary>结束调查：清空全部本局查询内容（含已选鬼魂、详情展开与滚动位置）。</summary>
    public void ResetAll()
    {
        ResetFilters();
        SelectedGhostId = null;
        DetailsExpanded = false;
        CardScrollOffset = 0.0;
    }
}

/// <summary>
/// 地图面板状态：独立于窗口生命周期保存。切图只重置地图相关的楼层/方案/缩放/选中项，不影响鬼魂查询。
/// </summary>
internal sealed class MapRoundState
{
    public const double MinZoom = 1.0;
    public const double MaxZoom = 4.0;

    public string? MapId { get; set; }

    /// <summary>当前所选位置方案的 Atlas layoutId；未选方案时为 null。</summary>
    public string? LayoutId { get; set; }

    /// <summary>是否已经选定入口/位置方案；褐石高中受限版首次选图后为 false，必须先手动选入口。</summary>
    public bool IsLayoutChosen { get; set; }

    public int FloorIndex { get; set; }

    public double Zoom { get; set; } = 1.0;

    public double PanX { get; set; }

    public double PanY { get; set; }

    public string? SelectedPointId { get; set; }

    public string? ExpandedPointId { get; set; }

    public bool IsRestrictedHighSchoolLayoutPending =>
        string.Equals(MapId, "brownstone_high_school_restricted", StringComparison.OrdinalIgnoreCase) && !IsLayoutChosen;

    public void ResetViewport()
    {
        Zoom = 1.0;
        PanX = 0.0;
        PanY = 0.0;
        SelectedPointId = null;
        ExpandedPointId = null;
    }

    public void ResetAll()
    {
        MapId = null;
        LayoutId = null;
        IsLayoutChosen = false;
        FloorIndex = 0;
        ResetViewport();
    }
}
