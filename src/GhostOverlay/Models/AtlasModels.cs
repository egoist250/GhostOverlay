namespace GhostOverlay.Models;

/// <summary>Atlas 17 图资源包（Assets/Atlas/atlas.json）的原始结构，仅用于只读解析与校验。</summary>
internal sealed class AtlasCatalog
{
    public string Schema { get; set; } = string.Empty;

    public string TargetGameVersion { get; set; } = string.Empty;

    public string CompiledOn { get; set; } = string.Empty;

    public string Verification { get; set; } = string.Empty;

    public string VersionSource { get; set; } = string.Empty;

    public string Merge { get; set; } = string.Empty;

    public string Scope { get; set; } = string.Empty;

    public string LayoutReference { get; set; } = string.Empty;

    public string Coordinates { get; set; } = string.Empty;

    public List<AtlasMap> Maps { get; set; } = new();

    public List<AtlasLegendItem> Legend { get; set; } = new();
}

internal sealed class AtlasMap
{
    public string Key { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public string NameZh { get; set; } = string.Empty;

    public List<string> Aliases { get; set; } = new();

    public string Variant { get; set; } = string.Empty;

    public List<string> Sources { get; set; } = new();

    public List<AtlasSpawn> Spawns { get; set; } = new();

    public List<AtlasFloor> Floors { get; set; } = new();

    public string Notes { get; set; } = string.Empty;

    public string ParentKey { get; set; } = string.Empty;

    public bool Restricted { get; set; }

    public string LayoutId { get; set; } = string.Empty;

    public string LayoutLabel { get; set; } = string.Empty;

    public bool RequiresLayoutChoice { get; set; }

    public List<AtlasLayout> AlternateLayouts { get; set; } = new();
}

internal sealed class AtlasLayout
{
    public string LayoutId { get; set; } = string.Empty;

    public string LayoutLabel { get; set; } = string.Empty;

    public List<AtlasFloor> Floors { get; set; } = new();

    public List<AtlasSpawn> Spawns { get; set; } = new();
}

internal sealed class AtlasFloor
{
    public string Id { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string Image { get; set; } = string.Empty;

    public int Width { get; set; }

    public int Height { get; set; }

    public string Sha256 { get; set; } = string.Empty;

    public List<AtlasZone> Zones { get; set; } = new();

    public int PointCount { get; set; }
}

internal sealed class AtlasZone
{
    public string Label { get; set; } = string.Empty;

    public List<int> BoundsPx { get; set; } = new();
}

internal sealed class AtlasSpawn
{
    public string ItemKey { get; set; } = string.Empty;

    public string ItemZh { get; set; } = string.Empty;

    public string Floor { get; set; } = string.Empty;

    public string RoomZh { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;

    public string LocationZh { get; set; } = string.Empty;

    public double? X { get; set; }

    public double? Y { get; set; }

    /// <summary>圈号显示中心（归一化）：缺失时回退到 x、y；真实落点仍为 x、y。</summary>
    public double? DisplayX { get; set; }

    public double? DisplayY { get; set; }

    public string FloorId { get; set; } = string.Empty;

    public int Pin { get; set; }

    public int PixelX { get; set; }

    public int PixelY { get; set; }

    public string Zone { get; set; } = string.Empty;

    public string Accuracy { get; set; } = string.Empty;

    public bool GameVerified { get; set; }
}

internal sealed class AtlasLegendItem
{
    public int Pin { get; set; }

    public string ItemKey { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string Color { get; set; } = string.Empty;
}
