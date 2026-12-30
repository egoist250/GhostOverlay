namespace GhostOverlay.Models;

internal sealed class CursedPossessionCatalog
{
    public int SchemaVersion { get; set; } = 2;

    public string GameVersion { get; set; } = string.Empty;

    public string VerifiedDate { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string DataNote { get; set; } = string.Empty;

    public List<SpawnPointDefinition> Locations { get; set; } = new();
}

internal sealed class EvidenceCatalog
{
    public int SchemaVersion { get; set; } = 2;

    public string GameVersion { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public List<EvidenceDefinition> Evidence { get; set; } = new();
}

internal sealed class EvidenceDefinition
{
    public string Id { get; set; } = string.Empty;

    public string NameZh { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public List<string> Aliases { get; set; } = new();

    public string Description { get; set; } = string.Empty;

    public string Detection { get; set; } = string.Empty;
}

internal sealed class SourcesCatalog
{
    public int SchemaVersion { get; set; } = 2;

    public string DatabaseVersion { get; set; } = string.Empty;

    public string AccessedDate { get; set; } = string.Empty;

    public List<SourceEntry> Sources { get; set; } = new();
}

internal sealed class SourceEntry
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;

    public string License { get; set; } = string.Empty;

    public string AccessedDate { get; set; } = string.Empty;

    public string Usage { get; set; } = string.Empty;
}

internal sealed class DatabaseVersionInfo
{
    public int SchemaVersion { get; set; } = 2;

    public string DatabaseName { get; set; } = string.Empty;

    public string DatabaseVersion { get; set; } = string.Empty;

    public string GameVersion { get; set; } = string.Empty;

    public string GameVersionVerifiedAt { get; set; } = string.Empty;

    public string VerifiedDate { get; set; } = string.Empty;

    public string OfficialLatestVersionCheck { get; set; } = string.Empty;

    public List<string> GameVersionEvidence { get; set; } = new();

    public DatabaseCounts Counts { get; set; } = new();

    public List<string> ScopeNotes { get; set; } = new();
}

internal sealed class DatabaseCounts
{
    public int Ghosts { get; set; }

    public int GhostsVerified { get; set; }

    public int GhostsPartial { get; set; }

    public int Maps { get; set; }

    public int StandardMaps { get; set; }

    public int RestrictedMaps { get; set; }

    public int Floors { get; set; }

    public int CursedPossessionLocations { get; set; }

    public int CursedLocationsWithCoordinates { get; set; }

    public int CursedLocationsTextOnly { get; set; }

    public int MapBaseImagesPresent { get; set; }

    public int MapBaseImagesMissing { get; set; }

    public int VisualTemplatesPresent { get; set; }

    // Atlas 17 图资源包新增统计（可选；旧夹具/旧版本文件缺省为 0）
    public int MainFloorLayers { get; set; }

    public int AlternateLayoutFloorLayers { get; set; }

    public int AlternateLayoutLocations { get; set; }

    public int CursedLocationsSchematic { get; set; }

    public int CursedLocationsGameVerified { get; set; }
}

internal sealed record DatabaseCheck(string Name, bool Passed, bool IsWarning, string Detail);
