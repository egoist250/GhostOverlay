namespace GhostOverlay.Models;

/// <summary>诅咒物品种类目录，来自 Data/cursed_items.json。</summary>
internal sealed class CursedItemCatalog
{
    public int SchemaVersion { get; set; } = 2;

    public string GameVersion { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public List<CursedItemDefinition> Items { get; set; } = new();
}

internal sealed class CursedItemDefinition
{
    public string Id { get; set; } = string.Empty;

    public string NameZh { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    /// <summary>用于地图标记的单个汉字/字符图标。</summary>
    public string Glyph { get; set; } = string.Empty;

    /// <summary>图标与图例颜色（#AARRGGBB 或 #RRGGBB）；正式数据与 Atlas legend.color 同步。</summary>
    public string Color { get; set; } = "#FF5CC8FF";

    /// <summary>Atlas 图钉编号 1..7（用于底图标记与图例）。</summary>
    public int Pin { get; set; }
}

/// <summary>地图资料目录，来自 Data/maps.json（房间/楼层资料）；刷新点在 Data/cursed-possessions.json。</summary>
internal sealed class MapCatalog
{
    public int SchemaVersion { get; set; } = 2;

    public string GameVersion { get; set; } = string.Empty;

    public string VerifiedDate { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string DataNote { get; set; } = string.Empty;

    public List<MapDefinition> Maps { get; set; } = new();
}

internal sealed class MapDefinition
{
    public string Id { get; set; } = string.Empty;

    public string NameZh { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public List<string> Aliases { get; set; } = new();

    /// <summary>Small / Medium / Large。</summary>
    public string Size { get; set; } = string.Empty;

    public string SizeZh { get; set; } = string.Empty;

    public int FloorCount { get; set; }

    public List<MapFloorDefinition> Floors { get; set; } = new();

    public string GameVersion { get; set; } = string.Empty;

    public bool Reworked { get; set; }

    public string ReworkStatus { get; set; } = string.Empty;

    public List<string> Sources { get; set; } = new();

    public string VerificationStatus { get; set; } = string.Empty;

    public string Note { get; set; } = string.Empty;

    /// <summary>增量资料标注（如“重制 0.21，旧图禁用”/“标准”），保留用于核对。</summary>
    public string MergeVariant { get; set; } = string.Empty;

    /// <summary>Atlas 资源包标注（variant/notes/parentKey/restricted）。</summary>
    public string AtlasVariant { get; set; } = string.Empty;

    public string AtlasNotes { get; set; } = string.Empty;

    public string ParentKey { get; set; } = string.Empty;

    public bool AtlasRestricted { get; set; }

    /// <summary>Atlas 主位置方案（如褐石高中受限版 lobby；其他地图为空）。</summary>
    public string LayoutId { get; set; } = string.Empty;

    public string LayoutLabel { get; set; } = string.Empty;

    public bool RequiresLayoutChoice { get; set; }

    /// <summary>备用位置方案（褐石高中受限版 left/right）；主 Floors 始终是默认方案。</summary>
    public List<MapLayoutDefinition> AlternateLayouts { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public int TotalFloorCount
    {
        get
        {
            int total = Floors.Count;
            foreach (MapLayoutDefinition layout in AlternateLayouts)
            {
                total += layout.Floors.Count;
            }

            return total;
        }
    }

    /// <summary>把主方案楼层与备用方案楼层按顺序展开为可循环的“方案 + 楼层”步骤。</summary>
    public IReadOnlyList<MapFloorStep> EnumerateFloorSteps()
    {
        var steps = new List<MapFloorStep>(TotalFloorCount);
        int index = 0;
        foreach (MapFloorDefinition floor in Floors)
        {
            steps.Add(new MapFloorStep(index++, LayoutId, LayoutLabel, floor, isDefaultLayout: true));
        }

        foreach (MapLayoutDefinition layout in AlternateLayouts)
        {
            foreach (MapFloorDefinition floor in layout.Floors)
            {
                steps.Add(new MapFloorStep(index++, layout.LayoutId, layout.LayoutLabel, floor, isDefaultLayout: false));
            }
        }

        return steps;
    }

    public MapFloorStep? ResolveFloorStep(int stepIndex)
    {
        if (stepIndex < 0)
        {
            return null;
        }

        if (stepIndex < Floors.Count)
        {
            return new MapFloorStep(stepIndex, LayoutId, LayoutLabel, Floors[stepIndex], isDefaultLayout: true);
        }

        int remaining = stepIndex - Floors.Count;
        foreach (MapLayoutDefinition layout in AlternateLayouts)
        {
            if (remaining < layout.Floors.Count)
            {
                return new MapFloorStep(stepIndex, layout.LayoutId, layout.LayoutLabel, layout.Floors[remaining], isDefaultLayout: false);
            }

            remaining -= layout.Floors.Count;
        }

        return null;
    }
}

internal sealed class MapLayoutDefinition
{
    public string LayoutId { get; set; } = string.Empty;

    public string LayoutLabel { get; set; } = string.Empty;

    public List<MapFloorDefinition> Floors { get; set; } = new();
}

internal sealed class MapFloorStep
{
    public MapFloorStep(int stepIndex, string layoutId, string layoutLabel, MapFloorDefinition floor, bool isDefaultLayout)
    {
        StepIndex = stepIndex;
        LayoutId = layoutId ?? string.Empty;
        LayoutLabel = layoutLabel ?? string.Empty;
        Floor = floor;
        IsDefaultLayout = isDefaultLayout;
    }

    public int StepIndex { get; }

    public string LayoutId { get; }

    public string LayoutLabel { get; }

    public MapFloorDefinition Floor { get; }

    public bool IsDefaultLayout { get; }
}

internal sealed class MapFloorZone
{
    public string Label { get; set; } = string.Empty;

    public List<int> BoundsPx { get; set; } = new();
}

internal sealed class MapFloorDefinition
{
    public string Id { get; set; } = string.Empty;

    public string NameZh { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    /// <summary>相对于程序根目录的底图文件路径，例如 Assets/Maps/tanglewood/first_floor.png。</summary>
    public string Image { get; set; } = string.Empty;

    public string BaseImageId { get; set; } = string.Empty;

    /// <summary>Atlas 示意图底图逻辑尺寸（像素）；旧夹具可为 0。</summary>
    public int Width { get; set; }

    public int Height { get; set; }

    public string Sha256 { get; set; } = string.Empty;

    public int PointCount { get; set; }

    /// <summary>Atlas 示意分区（仅校对展示，不用于自动判断玩家位置）。</summary>
    public List<MapFloorZone> Zones { get; set; } = new();

    public string ImageStatus { get; set; } = string.Empty;

    public string LayoutSummary { get; set; } = string.Empty;

    public string StairsZh { get; set; } = string.Empty;

    public string EntranceZh { get; set; } = string.Empty;

    public List<MapRoomDefinition> Rooms { get; set; } = new();

    /// <summary>由 Data/cursed-possessions.json 合并而来；兼容旧版内嵌 spawnPoints。</summary>
    public List<SpawnPointDefinition> SpawnPoints { get; set; } = new();
}

internal sealed class MapRoomDefinition
{
    public string NameZh { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public string PositionZh { get; set; } = string.Empty;
}

/// <summary>诅咒物品固定刷新点（公开可能位置，不代表本局实际生成）。坐标允许为 null（未标定）。</summary>
internal sealed class SpawnPointDefinition
{
    public string Id { get; set; } = string.Empty;

    public string ItemId { get; set; } = string.Empty;

    public string ItemNameZh { get; set; } = string.Empty;

    public string ItemNameEn { get; set; } = string.Empty;

    public string MapId { get; set; } = string.Empty;

    public string FloorId { get; set; } = string.Empty;

    /// <summary>Wattle 等来源使用的英文房间名（便于追溯）。</summary>
    public string RoomEn { get; set; } = string.Empty;

    public string AreaZh { get; set; } = string.Empty;

    public string RoomZh { get; set; } = string.Empty;

    /// <summary>Atlas 点位说明（展示于图例联动详情）。</summary>
    public string Detail { get; set; } = string.Empty;

    public string SpotZh { get; set; } = string.Empty;

    public string TipZh { get; set; } = string.Empty;

    public string NoteZh { get; set; } = string.Empty;

    /// <summary>增量资料提供的完整位置（楼层 · 房间｜详细位置）。</summary>
    public string LocationZh { get; set; } = string.Empty;

    /// <summary>相对底图归一化 X（0..1）；缺失/未标定时为 null，禁止用默认值或猜测替代。</summary>
    public double? X { get; set; }

    public double? Y { get; set; }

    /// <summary>圈号显示中心（归一化）；缺失时回退 x、y。真实图上落点始终为 X、Y。</summary>
    public double? DisplayX { get; set; }

    public double? DisplayY { get; set; }

    public string CoordinateStatus { get; set; } = string.Empty;

    /// <summary>重制地图/楼层变更导致旧坐标失效，需重新校准；为 true 时禁止显示/绘制坐标。</summary>
    public bool NeedsRecalibration { get; set; }

    /// <summary>Atlas 图钉编号 1..7（旧夹具可为 0，回退显示物品字形）。</summary>
    public int Pin { get; set; }

    public int PixelX { get; set; }

    public int PixelY { get; set; }

    /// <summary>Atlas 示意分区标签（仅参考）。</summary>
    public string Zone { get; set; } = string.Empty;

    /// <summary>坐标精度：schematic=按区定位示意图，gameVerified=false；不得标成实测坐标。</summary>
    public string Accuracy { get; set; } = string.Empty;

    public bool GameVerified { get; set; }

    public string BaseImageId { get; set; } = string.Empty;

    public List<string> Sources { get; set; } = new();

    public string VerificationStatus { get; set; } = string.Empty;
}
