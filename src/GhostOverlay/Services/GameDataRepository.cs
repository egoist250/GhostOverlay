using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GhostOverlay.Models;

namespace GhostOverlay.Services;

/// <summary>
/// 读取并校验程序目录 Data/ 下的本地资料（只读不写）。任何 JSON 解析、引用、坐标或资源问题都会
/// 记录到 DataIssues（错误）或 DataWarnings（警告）并展示在预览模式，绝不静默吞掉。
/// 不联网、不使用占位数据、不伪造缺失坐标。
/// </summary>
internal sealed class GameDataRepository
{
    public const string ItemsRelativePath = "Data/cursed_items.json";
    public const string MapsRelativePath = "Data/maps.json";
    public const string GhostsRelativePath = "Data/ghosts.json";
    public const string CursedRelativePath = "Data/cursed-possessions.json";
    public const string EvidenceRelativePath = "Data/evidence.json";
    public const string SourcesRelativePath = "Data/sources.json";
    public const string DatabaseVersionRelativePath = "Data/database-version.json";
    public const string AtlasDirectoryRelativePath = "Assets/Atlas";
    public const string AtlasRelativePath = "Assets/Atlas/atlas.json";
    public const string AtlasAdjustedRelativePath = "Assets/Atlas/atlas-adjusted.json";

    private static readonly Regex IdPattern = new("^[a-z0-9_]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex FloorIdPattern = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex HexColorPattern = new("^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, CursedItemDefinition> _itemsById;
    private readonly Dictionary<string, MapDefinition> _mapsById;
    private readonly Dictionary<string, GhostEntry> _ghostsById;
    private readonly Dictionary<string, SourceEntry> _sourcesById;

    private GameDataRepository(
        string rootDirectory,
        List<CursedItemDefinition> items,
        List<MapDefinition> maps,
        List<GhostEntry> ghosts,
        List<EvidenceDefinition> evidence,
        List<SourceEntry> sources,
        DatabaseVersionInfo? versionInfo,
        List<string> issues,
        List<string> warnings,
        List<string> unverifiedItems,
        List<string> partialItems,
        List<DatabaseCheck> checks,
        int floorCount,
        int positionedCursedCount,
        int missingImageCount,
        int alternateCursedCount,
        int schematicCursedCount,
        int gameVerifiedCursedCount,
        bool atlasLoaded)
    {
        RootDirectory = rootDirectory;
        Items = items;
        Maps = maps;
        Ghosts = ghosts;
        Evidence = evidence;
        Sources = sources;
        VersionInfo = versionInfo;
        DataIssues = issues;
        DataWarnings = warnings;
        UnverifiedItems = unverifiedItems;
        PartialItems = partialItems;
        Checks = checks;
        _itemsById = items.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        _mapsById = maps.ToDictionary(map => map.Id, StringComparer.OrdinalIgnoreCase);
        _ghostsById = ghosts.ToDictionary(ghost => ghost.Id, StringComparer.OrdinalIgnoreCase);
        _sourcesById = sources.Where(source => !string.IsNullOrWhiteSpace(source.Id))
            .GroupBy(source => source.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        FloorCount = floorCount;
        PositionedCursedCount = positionedCursedCount;
        MissingMapImageCount = missingImageCount;
        AlternateCursedPossessionCount = alternateCursedCount;
        SchematicCursedCount = schematicCursedCount;
        GameVerifiedCursedCount = gameVerifiedCursedCount;
        AtlasLoaded = atlasLoaded;
    }

    public string RootDirectory { get; }

    public IReadOnlyList<CursedItemDefinition> Items { get; }

    public IReadOnlyList<MapDefinition> Maps { get; }

    public IReadOnlyList<GhostEntry> Ghosts { get; }

    public IReadOnlyList<EvidenceDefinition> Evidence { get; }

    public IReadOnlyList<SourceEntry> Sources { get; }

    public DatabaseVersionInfo? VersionInfo { get; }

    public IReadOnlyList<string> DataIssues { get; }

    public IReadOnlyList<string> DataWarnings { get; }

    public IReadOnlyList<string> UnverifiedItems { get; }

    public IReadOnlyList<string> PartialItems { get; }

    public IReadOnlyList<DatabaseCheck> Checks { get; }

    public int FloorCount { get; }

    public int PositionedCursedCount { get; }

    public int UnpositionedCursedCount => CursedPossessionCount - PositionedCursedCount;

    public int CursedPossessionCount => Maps.Sum(map => map.Floors.Sum(floor => floor.SpawnPoints.Count));

    public int MissingMapImageCount { get; }

    /// <summary>褐石高中受限版等备用位置方案中的刷新点记录数（不并入主列表）。</summary>
    public int AlternateCursedPossessionCount { get; }

    /// <summary>主点位中坐标精度为 schematic（按区定位示意图，gameVerified=false）的数量。</summary>
    public int SchematicCursedCount { get; }

    /// <summary>主点位中 gameVerified=true 的数量；Atlas 资源包全部为 false，不得虚报为实测。</summary>
    public int GameVerifiedCursedCount { get; }

    public bool AtlasLoaded { get; }

    public bool HasErrors => DataIssues.Count > 0;

    public static GameDataRepository Load(string rootDirectory, AppLogger logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        ArgumentNullException.ThrowIfNull(logger);

        string root = Path.GetFullPath(rootDirectory);
        var issues = new List<string>();
        var warnings = new List<string>();
        var unverified = new List<string>();
        var partial = new List<string>();
        int parseErrors = 0, duplicateIds = 0, ghostFieldErrors = 0, referenceErrors = 0, coordinateErrors = 0;
        int missingImages = 0, missingOptionalFiles = 0;

        // 1. Cursed item types
        CursedItemCatalog? itemsCatalog = ReadDataFile<CursedItemCatalog>(root, ItemsRelativePath, required: true, issues, warnings, ref parseErrors, ref missingOptionalFiles);
        List<CursedItemDefinition> items = LoadItems(itemsCatalog, issues, ref duplicateIds);

        // 2. Maps & floors
        MapCatalog? mapCatalog = ReadDataFile<MapCatalog>(root, MapsRelativePath, required: true, issues, warnings, ref parseErrors, ref missingOptionalFiles);
        List<MapDefinition> maps = LoadMaps(root, mapCatalog, items, issues, warnings, ref duplicateIds, ref referenceErrors, ref missingImages);
        var floors = new Dictionary<string, MapFloorDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (MapDefinition map in maps)
        {
            foreach (MapFloorDefinition floor in map.Floors)
            {
                floors[FloorKey(map.Id, floor.Id)] = floor;
            }
        }

        int floorCount = floors.Count;

        // 3. Cursed possession spawn locations (separate JSON, merged into floors)
        int positionedCursed = 0;
        var oldLocationsByKey = new Dictionary<string, SpawnPointDefinition>(StringComparer.OrdinalIgnoreCase);
        CursedPossessionCatalog? cursedCatalog = ReadDataFile<CursedPossessionCatalog>(root, CursedRelativePath, required: true, issues, warnings, ref parseErrors, ref missingOptionalFiles);
        if (cursedCatalog != null)
        {
            var seenSpawnIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SpawnPointDefinition? raw in cursedCatalog.Locations ?? new List<SpawnPointDefinition>())
            {
                if (raw == null)
                {
                    issues.Add($"{CursedRelativePath} 中存在空记录，已忽略。");
                    continue;
                }

                if (!ValidateCursedLocation(root, raw, items, maps, floors, seenSpawnIds, issues, warnings, ref duplicateIds, ref referenceErrors, ref coordinateErrors))
                {
                    continue;
                }

                if (raw.X.HasValue && raw.Y.HasValue)
                {
                    positionedCursed++;
                }

                oldLocationsByKey[LocationKey(raw.MapId, raw.ItemId)] = raw;

                string key = FloorKey(raw.MapId, raw.FloorId);
                raw.AreaZh = string.IsNullOrWhiteSpace(raw.AreaZh) ? raw.RoomZh : raw.AreaZh;
                raw.RoomZh = string.IsNullOrWhiteSpace(raw.RoomZh) ? raw.AreaZh : raw.RoomZh;
                if (string.IsNullOrWhiteSpace(raw.NoteZh))
                {
                    raw.NoteZh = raw.TipZh;
                }

                floors[key].SpawnPoints.Add(raw);
            }
        }

        // 4. Ghosts
        GhostCatalog? ghostCatalog = ReadDataFile<GhostCatalog>(root, GhostsRelativePath, required: true, issues, warnings, ref parseErrors, ref missingOptionalFiles);
        List<GhostEntry> ghosts = LoadGhosts(ghostCatalog, issues, warnings, unverified, partial, ref duplicateIds, ref ghostFieldErrors);

        // 5. Auxiliary catalogs (optional for minimal test fixtures; present and required by formal database checks)
        EvidenceCatalog? evidenceCatalog = ReadDataFile<EvidenceCatalog>(root, EvidenceRelativePath, required: false, issues, warnings, ref parseErrors, ref missingOptionalFiles);
        List<EvidenceDefinition> evidence = evidenceCatalog?.Evidence ?? new List<EvidenceDefinition>();
        SourcesCatalog? sourcesCatalog = ReadDataFile<SourcesCatalog>(root, SourcesRelativePath, required: false, issues, warnings, ref parseErrors, ref missingOptionalFiles);
        List<SourceEntry> sources = sourcesCatalog?.Sources ?? new List<SourceEntry>();
        DatabaseVersionInfo? versionInfo = ReadDataFile<DatabaseVersionInfo>(root, DatabaseVersionRelativePath, required: false, issues, warnings, ref parseErrors, ref missingOptionalFiles);

        // 6. Atlas 17 图资源包（Assets/Atlas/atlas.json；若存在 atlas-adjusted.json 须先核对底图哈希与主资源兼容）
        bool atlasLoaded = false;
        AtlasApplyResult? atlasResult = null;
        AtlasCatalog? chosenAtlas = null;
        string chosenAtlasRelative = AtlasRelativePath;
        bool canonicalExists = File.Exists(Path.Combine(root, AtlasRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        AtlasCatalog? canonicalAtlas = null;
        if (canonicalExists)
        {
            if (TryReadJson<AtlasCatalog>(root, AtlasRelativePath, out AtlasCatalog? canonicalParsed, out string? canonicalError))
            {
                canonicalAtlas = canonicalParsed;
            }
            else if (!string.IsNullOrWhiteSpace(canonicalError))
            {
                issues.Add(canonicalError!);
                parseErrors++;
            }
        }

        bool adjustedExists = File.Exists(Path.Combine(root, AtlasAdjustedRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (adjustedExists)
        {
            if (TryReadJson<AtlasCatalog>(root, AtlasAdjustedRelativePath, out AtlasCatalog? adjustedCatalog, out string? adjustedError) &&
                adjustedCatalog != null)
            {
                bool adjustedCompatible;
                string adjustedReason;
                try
                {
                    adjustedCompatible = AtlasOverlayLoader.ValidateAdjustedCompatibility(root, adjustedCatalog, canonicalAtlas, out adjustedReason);
                }
                catch (Exception ex)
                {
                    adjustedCompatible = false;
                    adjustedReason = $"核对过程发生异常（{ex.GetType().Name}: {ex.Message}）";
                }

                if (adjustedCompatible)
                {
                    chosenAtlas = adjustedCatalog;
                    chosenAtlasRelative = AtlasAdjustedRelativePath;
                    warnings.Add($"已载入 {AtlasAdjustedRelativePath}：底图哈希与主资源包核对通过（用户校准不会覆盖不同底图）。");
                }
                else
                {
                    warnings.Add($"检测到 {AtlasAdjustedRelativePath}，但核对未通过：{adjustedReason}；已忽略并改用 {AtlasRelativePath}，旧坐标不会覆盖新库。");
                }
            }
            else
            {
                warnings.Add($"检测到 {AtlasAdjustedRelativePath}，但无法解析：{adjustedError}；已忽略并改用 {AtlasRelativePath}。");
            }
        }

        if (chosenAtlas == null)
        {
            chosenAtlas = canonicalAtlas;
            chosenAtlasRelative = AtlasRelativePath;
        }

        if (chosenAtlas != null)
        {
            List<MapDefinition> mapsBeforeAtlas = CloneForFallback(maps);
            List<CursedItemDefinition> itemsBeforeAtlas = CloneForFallback(items);
            bool applySucceeded = TryApplyAtlas(
                root, chosenAtlas, chosenAtlasRelative, maps, items, oldLocationsByKey,
                issues, warnings, ref duplicateIds, ref referenceErrors, ref coordinateErrors,
                out AtlasApplyResult? appliedResult, out string? applyError);
            if (applySucceeded)
            {
                atlasResult = appliedResult;
                atlasLoaded = atlasResult?.Loaded ?? false;
                if (atlasLoaded && atlasResult != null)
                {
                    missingImages = atlasResult.MissingImages;
                }
            }
            else
            {
                issues.Add($"载入 Atlas 资源包 {chosenAtlasRelative} 时发生异常（{applyError}），已隔离。");
                parseErrors++;
                RestoreList(maps, mapsBeforeAtlas);
                RestoreList(items, itemsBeforeAtlas);

                if (!string.Equals(chosenAtlasRelative, AtlasRelativePath, StringComparison.OrdinalIgnoreCase) && canonicalAtlas != null)
                {
                    warnings.Add($"已回退尝试主 Atlas 资源包 {AtlasRelativePath}。");
                    bool fallbackSucceeded = TryApplyAtlas(
                        root, canonicalAtlas, AtlasRelativePath, maps, items, oldLocationsByKey,
                        issues, warnings, ref duplicateIds, ref referenceErrors, ref coordinateErrors,
                        out AtlasApplyResult? fallbackResult, out string? fallbackError);
                    if (fallbackSucceeded)
                    {
                        atlasResult = fallbackResult;
                        atlasLoaded = atlasResult?.Loaded ?? false;
                        if (atlasLoaded && atlasResult != null)
                        {
                            missingImages = atlasResult.MissingImages;
                        }
                    }
                    else
                    {
                        issues.Add($"回退载入主 Atlas 资源包 {AtlasRelativePath} 时发生异常（{fallbackError}），已使用 Data 基础数据。");
                        parseErrors++;
                        RestoreList(maps, mapsBeforeAtlas);
                        RestoreList(items, itemsBeforeAtlas);
                        atlasResult = null;
                        atlasLoaded = false;
                    }
                }
            }
        }
        else if (!adjustedExists)
        {
            issues.Add($"缺少 Atlas 资源包：{AtlasRelativePath}（或无法解析）。");
            parseErrors++;
        }

        // 最终统计以载入后的地图/楼层/刷新点为准（含备用方案图层，但不把备用点位并入主列表）。
        int mainFloorLayers = maps.Sum(map => map.Floors.Count);
        int alternateFloorLayers = maps.Sum(map => map.AlternateLayouts.Sum(layout => layout.Floors.Count));
        floorCount = mainFloorLayers + alternateFloorLayers;
        List<SpawnPointDefinition> mainPoints = maps.SelectMany(map => map.Floors).SelectMany(floor => floor.SpawnPoints).ToList();
        List<SpawnPointDefinition> alternatePoints = maps.SelectMany(map => map.AlternateLayouts).SelectMany(layout => layout.Floors).SelectMany(floor => floor.SpawnPoints).ToList();
        int totalCursed = mainPoints.Count;
        int alternateCursed = alternatePoints.Count;
        positionedCursed = mainPoints.Count(point => point.X.HasValue && point.Y.HasValue);
        int schematicCursed = mainPoints.Count(point =>
            string.Equals(point.Accuracy, "schematic", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(point.CoordinateStatus, "schematic", StringComparison.OrdinalIgnoreCase));
        int gameVerifiedCursed = mainPoints.Count(point => point.GameVerified);

        var checks = new List<DatabaseCheck>();
        bool countMismatch = false;
        if (versionInfo?.Counts != null)
        {
            DatabaseCounts c = versionInfo.Counts;
            var mismatches = new List<string>();
            if (c.Ghosts != ghosts.Count) mismatches.Add($"鬼魂 {c.Ghosts}≠{ghosts.Count}");
            if (c.Maps != maps.Count) mismatches.Add($"地图 {c.Maps}≠{maps.Count}");
            if (c.Floors != floorCount) mismatches.Add($"图层/楼层 {c.Floors}≠{floorCount}");
            if (c.CursedPossessionLocations != totalCursed) mismatches.Add($"主点位 {c.CursedPossessionLocations}≠{totalCursed}");
            if (c.CursedLocationsWithCoordinates != positionedCursed) mismatches.Add($"有点位坐标 {c.CursedLocationsWithCoordinates}≠{positionedCursed}");
            if (c.CursedLocationsTextOnly != totalCursed - positionedCursed) mismatches.Add($"仅文字点位 {c.CursedLocationsTextOnly}≠{totalCursed - positionedCursed}");
            if (c.MapBaseImagesPresent != floorCount - missingImages) mismatches.Add($"底图存在 {c.MapBaseImagesPresent}≠{floorCount - missingImages}");
            if (c.MapBaseImagesMissing != missingImages) mismatches.Add($"缺失底图 {c.MapBaseImagesMissing}≠{missingImages}");
            if (c.MainFloorLayers != 0 && c.MainFloorLayers != mainFloorLayers) mismatches.Add($"主方案图层 {c.MainFloorLayers}≠{mainFloorLayers}");
            if (c.AlternateLayoutFloorLayers != 0 && c.AlternateLayoutFloorLayers != alternateFloorLayers) mismatches.Add($"备用方案图层 {c.AlternateLayoutFloorLayers}≠{alternateFloorLayers}");
            if (c.AlternateLayoutLocations != 0 && c.AlternateLayoutLocations != alternateCursed) mismatches.Add($"备用点位 {c.AlternateLayoutLocations}≠{alternateCursed}");
            if (c.CursedLocationsSchematic != 0 && c.CursedLocationsSchematic != schematicCursed) mismatches.Add($"示意图坐标 {c.CursedLocationsSchematic}≠{schematicCursed}");
            if (c.CursedLocationsGameVerified != 0 && c.CursedLocationsGameVerified != gameVerifiedCursed) mismatches.Add($"实测坐标 {c.CursedLocationsGameVerified}≠{gameVerifiedCursed}");
            if (mismatches.Count > 0)
            {
                countMismatch = true;
                warnings.Add("database-version.json 计数与实际资料不一致：" + string.Join("；", mismatches));
            }
        }

        bool atlasCountsOk = atlasLoaded && atlasResult != null && atlasResult.CountsOk;
        bool atlasSchemeOk = atlasLoaded && atlasResult != null && atlasResult.SchemeOk;
        checks.Add(new DatabaseCheck("JSON 解析与文件存在性", parseErrors == 0, false, parseErrors == 0 ? "全部必需 JSON（含 Atlas）可解析" : $"存在 {parseErrors} 项 JSON/文件错误"));
        checks.Add(new DatabaseCheck("重复 ID", duplicateIds == 0, false, duplicateIds == 0 ? "物品/地图/楼层/鬼魂/刷新点 ID 未发现重复" : $"发现 {duplicateIds} 个重复 ID"));
        checks.Add(new DatabaseCheck("基础数据非空", maps.Count > 0 && ghosts.Count > 0 && totalCursed > 0, false, $"地图 {maps.Count}，鬼魂 {ghosts.Count}，主点位 {totalCursed}，备用点位 {alternateCursed}"));
        checks.Add(new DatabaseCheck("鬼魂必填字段/数值", ghostFieldErrors == 0, false, ghostFieldErrors == 0 ? "30 项字段完整且数值范围有效（null 需有说明）" : $"存在 {ghostFieldErrors} 项鬼魂字段/数值问题"));
        checks.Add(new DatabaseCheck("地图/楼层/物品/底图 ID 引用", referenceErrors == 0, false, referenceErrors == 0 ? "所有刷新点均指向有效地图、楼层与诅咒物品种类" : $"发现 {referenceErrors} 项无效引用"));
        checks.Add(new DatabaseCheck("刷新点坐标范围", coordinateErrors == 0, false, coordinateErrors == 0
            ? $"主点位 {totalCursed}：示意图坐标 {schematicCursed}（schematic，gameVerified=false），实机验证 {gameVerifiedCursed}；备用点位 {alternateCursed}；无越界/半坐标"
            : $"发现 {coordinateErrors} 项坐标问题"));
        checks.Add(new DatabaseCheck("地图底图完整性", missingImages == 0, true, missingImages == 0
            ? (atlasLoaded ? $"Atlas 图层 {floorCount - missingImages}/{floorCount} 存在且 SHA-256 校验通过" : "全部楼层底图存在")
            : $"{missingImages} 个楼层底图缺失"));
        checks.Add(new DatabaseCheck("Atlas 资源包完整性", atlasCountsOk, true, atlasLoaded && atlasResult != null
            ? $"Atlas 17 图：主点位 {atlasResult.MainSpawnCount}/119，备用点位 {atlasResult.AlternateSpawnCount}/14，图层 {atlasResult.LayerCount}/50（主 {atlasResult.MainFloorLayers} + 备 {atlasResult.AlternateFloorLayers}），底图路径 {atlasResult.UniqueImageCount}/50（按路径统计；内容哈希可复用），缺失 {atlasResult.MissingImages}，SHA 错误 {atlasResult.HashErrors}，旧点位未匹配 {atlasResult.UnmatchedOldLocations}"
            : $"未找到/未载入 {AtlasRelativePath}（使用回退数据）"));
        checks.Add(new DatabaseCheck("受限版与位置方案", atlasSchemeOk, true, atlasSchemeOk
            ? "褐石高中受限版 lobby/left/right 三套方案各 7 件；14 条备用记录不并入主列表；50 个图层路径对应 45 个唯一内容哈希（5 对受限/普通复用）"
            : "受限版三套位置方案未通过 Atlas 校验"));
        checks.Add(new DatabaseCheck("资料核实状态", unverified.Count == 0, true, unverified.Count == 0 ? $"无未核实条目；部分核实 {partial.Count} 项；地图坐标精度 schematic" : $"存在 {unverified.Count} 项未核实：{string.Join("、", unverified.Take(10))}"));
        checks.Add(new DatabaseCheck("数据库版本计数一致", versionInfo != null && !countMismatch && missingOptionalFiles == 0, true, versionInfo == null ? "缺少 database-version.json" : countMismatch ? "版本计数与实际不一致" : "database-version.json 与 Atlas/来源计数一致"));

        foreach (string issue in issues) logger.Warn("资料错误：" + issue);
        foreach (string warning in warnings) logger.Warn("资料警告：" + warning);
        logger.Info($"资料载入：鬼魂 {ghosts.Count}（完整 {ghosts.Count - partial.Count}/{ghosts.Count}，部分核实 {partial.Count}），地图 {maps.Count}，图层 {floorCount}（主 {mainFloorLayers} + 备 {alternateFloorLayers}），主点位 {totalCursed}（示意图坐标 {schematicCursed}，实测 {gameVerifiedCursed}），备用点位 {alternateCursed}，底图缺失 {missingImages}，Atlas={atlasLoaded}，错误 {issues.Count}，警告 {warnings.Count}。");

        return new GameDataRepository(root, items, maps, ghosts, evidence, sources, versionInfo, issues, warnings, unverified, partial, checks, floorCount, positionedCursed, missingImages, alternateCursed, schematicCursed, gameVerifiedCursed, atlasLoaded);
    }

    public CursedItemDefinition? FindItem(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : _itemsById.GetValueOrDefault(id);

    public MapDefinition? FindMap(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : _mapsById.GetValueOrDefault(id);

    public GhostEntry? FindGhost(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : _ghostsById.GetValueOrDefault(id);

    public SourceEntry? FindSource(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : _sourcesById.GetValueOrDefault(id);

    public bool TryResolveAssetPath(string? relativePath, out string fullPath) =>
        PathSafety.TryResolveUnderRoot(RootDirectory, relativePath, out fullPath);

    private static bool TryApplyAtlas(
        string root,
        AtlasCatalog atlas,
        string atlasRelativePath,
        List<MapDefinition> maps,
        List<CursedItemDefinition> items,
        IReadOnlyDictionary<string, SpawnPointDefinition> oldLocations,
        List<string> issues,
        List<string> warnings,
        ref int duplicateIds,
        ref int referenceErrors,
        ref int coordinateErrors,
        out AtlasApplyResult? result,
        out string? error)
    {
        try
        {
            result = AtlasOverlayLoader.Apply(
                root, atlas, atlasRelativePath, maps, items, oldLocations,
                issues, warnings, ref duplicateIds, ref referenceErrors, ref coordinateErrors);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            result = null;
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static List<T> CloneForFallback<T>(List<T> source)
    {
        try
        {
            string json = JsonSerializer.Serialize(source, JsonOptions);
            return JsonSerializer.Deserialize<List<T>>(json, JsonOptions) ?? new List<T>(source);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return new List<T>(source);
        }
    }

    private static void RestoreList<T>(List<T> target, List<T> snapshot)
    {
        target.Clear();
        target.AddRange(snapshot);
    }

    private static T? ReadDataFile<T>(
        string root,
        string relativePath,
        bool required,
        List<string> issues,
        List<string> warnings,
        ref int parseErrors,
        ref int missingOptionalFiles)
        where T : class
    {
        string fullPath = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            if (required)
            {
                issues.Add($"缺少资料文件：{relativePath}");
                parseErrors++;
            }
            else
            {
                warnings.Add($"缺少可选资料文件：{relativePath}");
                missingOptionalFiles++;
            }

            return null;
        }

        if (!TryReadJson<T>(root, relativePath, out T? parsed, out string? error))
        {
            if (required)
            {
                issues.Add(error ?? $"无法读取 {relativePath}");
                parseErrors++;
            }
            else
            {
                warnings.Add(error ?? $"无法读取 {relativePath}");
                parseErrors++;
            }

            return null;
        }

        return parsed;
    }

    private static List<CursedItemDefinition> LoadItems(
        CursedItemCatalog? catalog,
        List<string> issues,
        ref int duplicateIds)
    {
        if (catalog == null)
        {
            return new List<CursedItemDefinition>();
        }

        var result = new List<CursedItemDefinition>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (CursedItemDefinition? item in catalog.Items ?? new List<CursedItemDefinition>())
        {
            if (item == null || !IsValidId(item.Id))
            {
                issues.Add($"{ItemsRelativePath} 中存在无效的诅咒物品 id，已忽略。");
                continue;
            }

            if (!seen.Add(item.Id))
            {
                duplicateIds++;
                issues.Add($"{ItemsRelativePath} 中诅咒物品 id 重复：{item.Id}，已忽略重复项。");
                continue;
            }

            if (string.IsNullOrWhiteSpace(item.NameZh) || string.IsNullOrWhiteSpace(item.Glyph) || item.Glyph.Trim().Length != 1 ||
                string.IsNullOrWhiteSpace(item.Color) || !HexColorPattern.IsMatch(item.Color.Trim()) ||
                item.Pin < 1 || item.Pin > 7)
            {
                issues.Add($"{ItemsRelativePath} 中诅咒物品 {item.Id} 的名称、单字符图标、颜色或 Atlas 图钉编号（1..7）无效，已忽略。");
                continue;
            }

            item.NameZh = item.NameZh.Trim();
            item.NameEn = item.NameEn?.Trim() ?? string.Empty;
            item.Glyph = item.Glyph.Trim();
            item.Color = item.Color.Trim();
            result.Add(item);
        }

        return result;
    }

    private static List<MapDefinition> LoadMaps(
        string root,
        MapCatalog? catalog,
        IReadOnlyList<CursedItemDefinition> items,
        List<string> issues,
        List<string> warnings,
        ref int duplicateIds,
        ref int referenceErrors,
        ref int missingImages)
    {
        if (catalog == null)
        {
            return new List<MapDefinition>();
        }

        var itemsById = items.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        var result = new List<MapDefinition>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (MapDefinition? map in catalog.Maps ?? new List<MapDefinition>())
        {
            if (map == null || !IsValidId(map.Id) || string.IsNullOrWhiteSpace(map.NameZh))
            {
                issues.Add($"{MapsRelativePath} 中存在缺少有效 id 或中文名称的地图，已忽略。");
                continue;
            }

            if (!seen.Add(map.Id))
            {
                duplicateIds++;
                issues.Add($"{MapsRelativePath} 中地图 id 重复：{map.Id}，已忽略重复项。");
                continue;
            }

            var validFloors = new List<MapFloorDefinition>();
            var floorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (MapFloorDefinition? floor in map.Floors ?? new List<MapFloorDefinition>())
            {
                if (floor == null || !IsValidFloorId(floor.Id) || string.IsNullOrWhiteSpace(floor.NameZh))
                {
                    issues.Add($"{MapsRelativePath} 地图 {map.Id} 中存在无效楼层，已忽略。");
                    continue;
                }

                if (!floorIds.Add(floor.Id))
                {
                    duplicateIds++;
                    issues.Add($"{MapsRelativePath} 地图 {map.Id} 中楼层 id 重复：{floor.Id}，已忽略重复项。");
                    continue;
                }

                floor.NameZh = floor.NameZh.Trim();
                floor.NameEn = floor.NameEn?.Trim() ?? string.Empty;
                floor.BaseImageId = string.IsNullOrWhiteSpace(floor.BaseImageId) ? $"{map.Id}_{floor.Id}" : floor.BaseImageId.Trim();
                floor.Image = floor.Image?.Trim() ?? string.Empty;
                floor.Rooms ??= new List<MapRoomDefinition>();
                floor.Zones ??= new List<MapFloorZone>();
                floor.Sha256 = floor.Sha256?.Trim() ?? string.Empty;
                floor.ImageStatus ??= string.Empty;
                floor.ImageStatus = string.Empty;

                bool imageOk = false;
                if (!string.IsNullOrEmpty(floor.Image) && PathSafety.TryResolveUnderRoot(root, floor.Image, out string imageFullPath))
                {
                    imageOk = File.Exists(imageFullPath);
                }

                if (!imageOk)
                {
                    missingImages++;
                    floor.ImageStatus = "missing";
                    warnings.Add($"缺少地图底图：地图 {map.Id} 楼层 {floor.Id}（期望路径：{(string.IsNullOrEmpty(floor.Image) ? "（未填写）" : floor.Image)}）");
                }
                else
                {
                    floor.ImageStatus = "available";
                }

                // 兼容旧版内嵌 spawnPoints（测试夹具/旧数据）；正式数据在 cursed-possessions.json。
                var validPoints = new List<SpawnPointDefinition>();
                foreach (SpawnPointDefinition? point in floor.SpawnPoints ?? new List<SpawnPointDefinition>())
                {
                    if (point == null || string.IsNullOrWhiteSpace(point.ItemId) || !itemsById.ContainsKey(point.ItemId) ||
                        !point.X.HasValue || !point.Y.HasValue || !IsFinite(point.X.Value) || !IsFinite(point.Y.Value) ||
                        point.X < 0 || point.X > 1 || point.Y < 0 || point.Y > 1 || string.IsNullOrWhiteSpace(point.AreaZh))
                    {
                        issues.Add($"{MapsRelativePath} 地图 {map.Id} 楼层 {floor.Id} 中存在无效内嵌刷新点（物品、相对坐标或位置描述不合法），已忽略。");
                        continue;
                    }

                    CursedItemDefinition item = itemsById[point.ItemId];
                    point.AreaZh = point.AreaZh.Trim();
                    point.NoteZh = point.NoteZh?.Trim() ?? string.Empty;
                    point.RoomZh = string.IsNullOrWhiteSpace(point.RoomZh) ? point.AreaZh : point.RoomZh.Trim();
                    point.SpotZh = string.IsNullOrWhiteSpace(point.SpotZh) ? point.AreaZh : point.SpotZh.Trim();
                    point.TipZh = string.IsNullOrWhiteSpace(point.TipZh) ? point.NoteZh : point.TipZh.Trim();
                    point.ItemNameZh = item.NameZh;
                    point.ItemNameEn = item.NameEn;
                    point.MapId = map.Id;
                    point.FloorId = floor.Id;
                    point.BaseImageId = floor.BaseImageId;
                    point.CoordinateStatus = "calibrated";
                    point.VerificationStatus = "测试夹具/旧内嵌数据";
                    validPoints.Add(point);
                }

                floor.SpawnPoints = validPoints;
                validFloors.Add(floor);
            }

            if (validFloors.Count == 0)
            {
                referenceErrors++;
                issues.Add($"{MapsRelativePath} 地图 {map.Id} 没有有效楼层，已忽略。");
                continue;
            }

            map.NameZh = map.NameZh.Trim();
            map.NameEn = map.NameEn?.Trim() ?? string.Empty;
            map.Aliases ??= new List<string>();
            map.Sources ??= new List<string>();
            map.MergeVariant = Normalize(map.MergeVariant);
            map.AtlasVariant = Normalize(map.AtlasVariant);
            map.AtlasNotes = Normalize(map.AtlasNotes);
            map.ParentKey = Normalize(map.ParentKey);
            map.LayoutId = Normalize(map.LayoutId);
            map.LayoutLabel = Normalize(map.LayoutLabel);
            map.AlternateLayouts ??= new List<MapLayoutDefinition>();
            map.SizeZh = string.IsNullOrWhiteSpace(map.SizeZh) ? map.Size ?? string.Empty : map.SizeZh;
            map.Floors = validFloors;
            if (map.FloorCount <= 0)
            {
                map.FloorCount = map.TotalFloorCount;
            }

            result.Add(map);
        }

        return result;
    }

    private static bool ValidateCursedLocation(
        string root,
        SpawnPointDefinition raw,
        IReadOnlyList<CursedItemDefinition> items,
        IReadOnlyList<MapDefinition> maps,
        IReadOnlyDictionary<string, MapFloorDefinition> floors,
        HashSet<string> seenSpawnIds,
        List<string> issues,
        List<string> warnings,
        ref int duplicateIds,
        ref int referenceErrors,
        ref int coordinateErrors)
    {
        var itemsById = items.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        string sourceName = CursedRelativePath;

        if (string.IsNullOrWhiteSpace(raw.Id) || !IsValidId(raw.Id))
        {
            issues.Add($"{sourceName} 中存在缺少有效 id 的刷新点，已忽略。");
            return false;
        }

        if (!seenSpawnIds.Add(raw.Id))
        {
            duplicateIds++;
            issues.Add($"{sourceName} 刷新点 id 重复：{raw.Id}，已忽略重复项。");
            return false;
        }

        if (string.IsNullOrWhiteSpace(raw.MapId) || !maps.Any(map => string.Equals(map.Id, raw.MapId, StringComparison.OrdinalIgnoreCase)))
        {
            referenceErrors++;
            issues.Add($"{sourceName} 刷新点 {raw.Id} 引用了不存在的地图：{raw.MapId}，已忽略。");
            return false;
        }

        if (string.IsNullOrWhiteSpace(raw.FloorId) || !floors.TryGetValue(FloorKey(raw.MapId, raw.FloorId), out MapFloorDefinition? floor))
        {
            referenceErrors++;
            issues.Add($"{sourceName} 刷新点 {raw.Id} 引用了不存在的楼层：{raw.MapId}/{raw.FloorId}，已忽略。");
            return false;
        }

        if (string.IsNullOrWhiteSpace(raw.ItemId) || !itemsById.TryGetValue(raw.ItemId, out CursedItemDefinition? item))
        {
            referenceErrors++;
            issues.Add($"{sourceName} 刷新点 {raw.Id} 引用了未知诅咒物品：{raw.ItemId}，已忽略。");
            return false;
        }

        if (string.IsNullOrWhiteSpace(raw.RoomZh) || string.IsNullOrWhiteSpace(raw.SpotZh) || string.IsNullOrWhiteSpace(raw.TipZh) ||
            string.IsNullOrWhiteSpace(raw.VerificationStatus) || raw.Sources == null || raw.Sources.Count == 0 ||
            raw.Sources.Any(string.IsNullOrWhiteSpace))
        {
            issues.Add($"{sourceName} 刷新点 {raw.Id} 缺少房间/具体位置/说明/来源/核实状态，已忽略。");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(raw.BaseImageId) &&
            !string.Equals(raw.BaseImageId, floor.BaseImageId, StringComparison.OrdinalIgnoreCase))
        {
            referenceErrors++;
            issues.Add($"{sourceName} 刷新点 {raw.Id} 的底图 ID {raw.BaseImageId} 与楼层 {floor.BaseImageId} 不一致，已忽略。");
            return false;
        }

        if (raw.NeedsRecalibration)
        {
            // 重制地图或楼层变更后的旧坐标不得继续显示或参与定位，统一清空并标记为需要重新校准。
            raw.X = null;
            raw.Y = null;
            raw.CoordinateStatus = "needs_recalibration";
        }
        else
        {
            bool hasX = raw.X.HasValue, hasY = raw.Y.HasValue;
            if (hasX != hasY)
            {
                coordinateErrors++;
                issues.Add($"{sourceName} 刷新点 {raw.Id} 坐标只填写了一半（x/y 必须同时存在或同时为 null），已忽略。");
                return false;
            }

            if (hasX)
            {
                double x = raw.X!.Value, y = raw.Y!.Value;
                if (!IsFinite(x) || !IsFinite(y) || x < 0 || x > 1 || y < 0 || y > 1)
                {
                    coordinateErrors++;
                    issues.Add($"{sourceName} 刷新点 {raw.Id} 坐标越界（必须在 0..1），已忽略。");
                    return false;
                }

                bool schematic = !raw.GameVerified &&
                                 (string.Equals(raw.Accuracy, "schematic", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(raw.CoordinateStatus, "schematic", StringComparison.OrdinalIgnoreCase));
                raw.CoordinateStatus = schematic ? "schematic" : "calibrated";
            }
            else
            {
                raw.CoordinateStatus = "uncalibrated";
            }
        }

        raw.MapId = raw.MapId.Trim();
        raw.FloorId = raw.FloorId.Trim();
        raw.ItemId = raw.ItemId.Trim();
        raw.ItemNameZh = item.NameZh;
        raw.ItemNameEn = item.NameEn;
        raw.Id = raw.Id.Trim();
        raw.RoomZh = raw.RoomZh.Trim();
        raw.RoomEn = raw.RoomEn?.Trim() ?? string.Empty;
        raw.SpotZh = raw.SpotZh.Trim();
        raw.TipZh = raw.TipZh.Trim();
        raw.LocationZh = Normalize(raw.LocationZh);
        raw.Zone = Normalize(raw.Zone);
        raw.Accuracy = Normalize(raw.Accuracy);
        if (raw.LocationZh.Length > 500)
        {
            issues.Add($"{sourceName} 刷新点 {raw.Id} 的 locationZh 过长（>500），已截断保留前 500 字符。");
            raw.LocationZh = raw.LocationZh[..500];
        }

        raw.BaseImageId = string.IsNullOrWhiteSpace(raw.BaseImageId) ? floor.BaseImageId : raw.BaseImageId.Trim();
        raw.AreaZh = string.IsNullOrWhiteSpace(raw.AreaZh) ? raw.RoomZh : raw.AreaZh.Trim();
        raw.VerificationStatus = raw.VerificationStatus.Trim();
        raw.Sources = raw.Sources.Select(source => source.Trim()).ToList();
        if (string.IsNullOrWhiteSpace(raw.NoteZh))
        {
            raw.NoteZh = raw.TipZh;
        }
        else
        {
            raw.NoteZh = raw.NoteZh.Trim();
        }

        return true;
    }

    private static List<GhostEntry> LoadGhosts(
        GhostCatalog? catalog,
        List<string> issues,
        List<string> warnings,
        List<string> unverified,
        List<string> partial,
        ref int duplicateIds,
        ref int ghostFieldErrors)
    {
        if (catalog == null)
        {
            return new List<GhostEntry>();
        }

        var result = new List<GhostEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (GhostEntry? ghost in catalog.Ghosts ?? new List<GhostEntry>())
        {
            if (ghost == null)
            {
                ghostFieldErrors++;
                issues.Add($"{GhostsRelativePath} 中存在空鬼魂条目，已忽略。");
                continue;
            }

            if (!ValidateAndNormalizeGhost(ghost, out string error))
            {
                ghostFieldErrors++;
                issues.Add($"{GhostsRelativePath} 鬼魂条目无效（{ghost.Id}：{error}），已忽略。");
                continue;
            }

            if (!seen.Add(ghost.Id))
            {
                duplicateIds++;
                issues.Add($"{GhostsRelativePath} 中鬼魂 id 重复：{ghost.Id}，已忽略重复项。");
                continue;
            }

            result.Add(ghost);
            if (ghost.VerificationStatus.Contains("待核实", StringComparison.Ordinal) ||
                ghost.VerificationStatus.Contains("未核实", StringComparison.Ordinal))
            {
                unverified.Add($"{ghost.NameZh}（{ghost.NameEn}）");
            }
            else if (!ghost.VerificationStatus.StartsWith("已", StringComparison.Ordinal))
            {
                partial.Add($"{ghost.NameZh}（{ghost.VerificationStatus}）");
            }
        }

        if (unverified.Count > 0)
        {
            warnings.Add("存在未核实鬼魂资料：" + string.Join("、", unverified));
        }

        // 扩展字段 similarGhostEn 应指向现有鬼魂英文名；缺失仅警告，不影响原有资料显示。
        var knownEnglishNames = new HashSet<string>(result.Select(ghost => ghost.NameEn), StringComparer.OrdinalIgnoreCase);
        foreach (GhostEntry ghost in result)
        {
            if (!string.IsNullOrWhiteSpace(ghost.SimilarGhostEn) && !knownEnglishNames.Contains(ghost.SimilarGhostEn))
            {
                warnings.Add($"鬼魂 {ghost.Id} 的 similarGhostEn 引用了不存在的英文名：{ghost.SimilarGhostEn}");
            }
        }

        return result;
    }

    private static bool ValidateAndNormalizeGhost(GhostEntry ghost, out string error)
    {
        if (!IsValidId(ghost.Id))
        {
            error = "id 无效（仅允许小写字母/数字/下划线）";
            return false;
        }

        ghost.Id = ghost.Id.Trim();
        var textFields = new (string Field, string Value, int MaxLength)[]
        {
            ("nameZh", Normalize(ghost.NameZh), 40),
            ("nameEn", Normalize(ghost.NameEn), 60),
            ("coreTraits", Normalize(ghost.CoreTraits), 400),
            ("quickIdentification", Normalize(ghost.QuickIdentification), 400),
            ("introduction", Normalize(ghost.Introduction), 400),
            ("behaviors", Normalize(ghost.Behaviors), 600),
            ("abilities", Normalize(ghost.Abilities), 700),
            ("strengths", Normalize(ghost.Strengths), 500),
            ("weaknesses", Normalize(ghost.Weaknesses), 500),
            ("huntThresholdText", Normalize(ghost.HuntThresholdText), 120),
            ("specialHuntConditions", Normalize(ghost.SpecialHuntConditions), 800),
            ("speedSummary", Normalize(ghost.SpeedSummary), 300),
            ("speedModifiers", Normalize(ghost.SpeedModifiers), 700),
            ("lineOfSightAcceleration", Normalize(ghost.LineOfSightAcceleration), 500),
            ("uniqueBehaviors", Normalize(ghost.UniqueBehaviors), 600),
            ("investigationTips", Normalize(ghost.InvestigationTips), 700),
            ("noEvidenceTips", Normalize(ghost.NoEvidenceTips), 700),
            ("limitedEvidenceTips", Normalize(ghost.LimitedEvidenceTips), 700),
            ("differencesFromSimilar", Normalize(ghost.DifferencesFromSimilar), 700),
            ("cautions", Normalize(ghost.Cautions), 700),
            ("gameVersion", Normalize(ghost.GameVersion), 40),
            ("verificationStatus", Normalize(ghost.VerificationStatus), 60),
        };

        foreach ((string field, string value, int maxLength) in textFields)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                error = $"缺少必填字段 {field}";
                return false;
            }

            if (value.Length > maxLength)
            {
                error = $"字段 {field} 过长（{value.Length} > {maxLength}）";
                return false;
            }
        }

        // 扩展字段（增量合并新增）：可选以兼容旧夹具，但存在时必须满足长度与格式约束。
        foreach ((string field, string value, int maxLength) in new[]
                 {
                     ("summary", Normalize(ghost.Summary), 200),
                     ("practicalTest", Normalize(ghost.PracticalTest), 400),
                     ("zeroEvidenceTest", Normalize(ghost.ZeroEvidenceTest), 400),
                     ("similarGhostEn", Normalize(ghost.SimilarGhostEn), 80),
                     ("speedDescription", Normalize(ghost.SpeedDescription), 400),
                     ("caution", Normalize(ghost.Caution), 400),
                 })
        {
            if (value.Length > maxLength)
            {
                error = $"字段 {field} 过长（{value.Length} > {maxLength}）";
                return false;
            }
        }

        ghost.NameZh = Normalize(ghost.NameZh);
        ghost.NameEn = Normalize(ghost.NameEn);
        ghost.Summary = Normalize(ghost.Summary);
        ghost.PracticalTest = Normalize(ghost.PracticalTest);
        ghost.ZeroEvidenceTest = Normalize(ghost.ZeroEvidenceTest);
        ghost.SimilarGhostEn = Normalize(ghost.SimilarGhostEn);
        ghost.SpeedDescription = Normalize(ghost.SpeedDescription);
        ghost.Caution = Normalize(ghost.Caution);
        ghost.CoreTraits = Normalize(ghost.CoreTraits);
        ghost.QuickIdentification = Normalize(ghost.QuickIdentification);
        ghost.Introduction = Normalize(ghost.Introduction);
        ghost.Behaviors = Normalize(ghost.Behaviors);
        ghost.Abilities = Normalize(ghost.Abilities);
        ghost.Strengths = Normalize(ghost.Strengths);
        ghost.Weaknesses = Normalize(ghost.Weaknesses);
        ghost.HuntThresholdText = Normalize(ghost.HuntThresholdText);
        ghost.SpecialHuntConditions = Normalize(ghost.SpecialHuntConditions);
        ghost.SpeedSummary = Normalize(ghost.SpeedSummary);
        ghost.SpeedModifiers = Normalize(ghost.SpeedModifiers);
        ghost.LineOfSightAcceleration = Normalize(ghost.LineOfSightAcceleration);
        ghost.UniqueBehaviors = Normalize(ghost.UniqueBehaviors);
        ghost.InvestigationTips = Normalize(ghost.InvestigationTips);
        ghost.NoEvidenceTips = Normalize(ghost.NoEvidenceTips);
        ghost.LimitedEvidenceTips = Normalize(ghost.LimitedEvidenceTips);
        ghost.DifferencesFromSimilar = Normalize(ghost.DifferencesFromSimilar);
        ghost.Cautions = Normalize(ghost.Cautions);
        ghost.GameVersion = Normalize(ghost.GameVersion);
        ghost.VerificationStatus = Normalize(ghost.VerificationStatus);

        if (ghost.CardZh != null)
        {
            GhostQuickCard card = ghost.CardZh;
            card.Name = Normalize(card.Name);
            card.Hunt = Normalize(card.Hunt);
            card.Speed = Normalize(card.Speed);
            card.Incense = Normalize(card.Incense);
            card.Trait = Normalize(card.Trait);
            card.Test = Normalize(card.Test);
            card.Note = Normalize(card.Note);
            card.Evidence ??= new List<string>();
            card.ForcedEvidence ??= new List<string>();
            card.AdditionalEvidence ??= new List<string>();
            card.Evidence = card.Evidence.Select(Normalize).ToList();
            card.ForcedEvidence = card.ForcedEvidence.Select(Normalize).ToList();
            card.AdditionalEvidence = card.AdditionalEvidence.Select(Normalize).ToList();
            if (string.IsNullOrWhiteSpace(card.Name) || card.Name.Length > 40)
            {
                error = "cardZh.name 必须为 1..40 字符的非空文本";
                return false;
            }

            if (card.Evidence.Count == 0 || card.Evidence.Any(string.IsNullOrWhiteSpace) || card.Evidence.Count > 7 ||
                card.ForcedEvidence.Any(string.IsNullOrWhiteSpace) || card.AdditionalEvidence.Any(string.IsNullOrWhiteSpace))
            {
                error = "cardZh.evidence 必须为非空证据数组，forcedEvidence/additionalEvidence 不能包含空项";
                return false;
            }

            foreach ((string field, string value, int maxLength) in new[]
                     {
                         ("hunt", card.Hunt, 200),
                         ("speed", card.Speed, 300),
                         ("incense", card.Incense, 80),
                         ("trait", card.Trait, 300),
                         ("test", card.Test, 300),
                         ("note", card.Note, 400),
                     })
            {
                if (string.IsNullOrWhiteSpace(value) && field is not "note")
                {
                    error = $"cardZh.{field} 不能为空";
                    return false;
                }

                if (value.Length > maxLength)
                {
                    error = $"cardZh.{field} 过长（{value.Length} > {maxLength}）";
                    return false;
                }
            }
        }

        ghost.Aliases ??= new List<string>();
        ghost.SpecialEvidence ??= new List<string>();
        ghost.NightmareForcedEvidence ??= new List<string>();
        ghost.AdditionalEvidence ??= new List<string>();
        ghost.ConfusableGhosts ??= new List<string>();
        ghost.HuntThresholds ??= new List<GhostHuntThreshold>();

        if (ghost.Evidence == null || ghost.Evidence.Count == 0 || ghost.Evidence.Any(string.IsNullOrWhiteSpace))
        {
            error = "evidence 必须为非空字符串数组";
            return false;
        }

        if (ghost.Aliases.Any(string.IsNullOrWhiteSpace) || ghost.SpecialEvidence.Any(string.IsNullOrWhiteSpace) ||
            ghost.NightmareForcedEvidence.Any(string.IsNullOrWhiteSpace) || ghost.AdditionalEvidence.Any(string.IsNullOrWhiteSpace) ||
            ghost.ConfusableGhosts.Any(string.IsNullOrWhiteSpace))
        {
            error = "aliases/specialEvidence/nightmareForcedEvidence/additionalEvidence/confusableGhosts 不能包含空项";
            return false;
        }

        if (ghost.Sources == null || ghost.Sources.Count == 0 || ghost.Sources.Any(string.IsNullOrWhiteSpace))
        {
            error = "sources 必须至少包含一条非空来源";
            return false;
        }

        ghost.Evidence = ghost.Evidence.Select(Normalize).ToList();
        ghost.Aliases = ghost.Aliases.Select(Normalize).ToList();
        ghost.SpecialEvidence = ghost.SpecialEvidence.Select(Normalize).ToList();
        ghost.NightmareForcedEvidence = ghost.NightmareForcedEvidence.Select(Normalize).ToList();
        ghost.AdditionalEvidence = ghost.AdditionalEvidence.Select(Normalize).ToList();
        ghost.ConfusableGhosts = ghost.ConfusableGhosts.Select(Normalize).ToList();
        ghost.Sources = ghost.Sources.Select(Normalize).ToList();

        foreach (GhostHuntThreshold? huntThreshold in ghost.HuntThresholds)
        {
            if (huntThreshold == null)
            {
                error = "huntThresholds 不能包含空项";
                return false;
            }

            huntThreshold.Condition = Normalize(huntThreshold.Condition);
            if (string.IsNullOrWhiteSpace(huntThreshold.Condition) || huntThreshold.Condition.Length > 120)
            {
                error = "huntThresholds[].condition 必须为 1..120 字符的非空文本";
                return false;
            }

            if (huntThreshold.Percent is double percent && (!IsFinite(percent) || percent < 0 || percent > 100))
            {
                error = "huntThresholds[].percent 必须在 0..100 之间或为 null";
                return false;
            }
        }

        if (ghost.IncensePreventionSeconds is int incense && (incense < 0 || incense > 3600))
        {
            error = "incensePreventionSeconds 必须在 0..3600 之间或为 null";
            return false;
        }

        if (ghost.HuntSanityThreshold is double threshold && (!IsFinite(threshold) || threshold < 0 || threshold > 100))
        {
            error = "huntSanityThreshold 必须在 0..100 之间或为 null";
            return false;
        }

        foreach ((string field, double? value) in new[]
                 {
                     ("minSpeed", ghost.MinSpeed), ("standardSpeed", ghost.StandardSpeed),
                     ("maxSpeed", ghost.MaxSpeed), ("baseSpeed", ghost.BaseSpeed),
                 })
        {
            if (value is double speed && (!IsFinite(speed) || speed <= 0 || speed > 20))
            {
                error = $"{field} 必须是合理正数（≤20 m/s）或为 null";
                return false;
            }
        }

        if (ghost.MinSpeed.HasValue && ghost.MaxSpeed.HasValue && ghost.MinSpeed > ghost.MaxSpeed)
        {
            error = "minSpeed 不能大于 maxSpeed";
            return false;
        }

        if (ghost.StandardSpeed.HasValue && ghost.MinSpeed.HasValue && ghost.StandardSpeed < ghost.MinSpeed)
        {
            error = "standardSpeed 不能小于 minSpeed";
            return false;
        }

        if (ghost.StandardSpeed.HasValue && ghost.MaxSpeed.HasValue && ghost.StandardSpeed > ghost.MaxSpeed)
        {
            error = "standardSpeed 不能大于 maxSpeed";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryReadJson<T>(string root, string relativePath, out T? value, out string? error)
        where T : class
    {
        value = null;
        error = null;
        string fullPath = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            error = $"缺少资料文件：{relativePath}";
            return false;
        }

        try
        {
            string json = File.ReadAllText(fullPath, Encoding.UTF8);
            value = JsonSerializer.Deserialize<T>(json, JsonOptions);
            if (value == null)
            {
                error = $"{relativePath} 内容为空或不是有效 JSON 对象。";
                return false;
            }

            return true;
        }
        catch (JsonException ex)
        {
            error = $"{relativePath} JSON 格式错误（行 {ex.LineNumber + 1} 附近）：{ex.Message}";
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = $"无法读取 {relativePath}：{ex.Message}";
            return false;
        }
    }

    private static bool TryResolveAtlasFile(string root, out string relativePath, out string fullPath)
    {
        foreach (string relative in new[] { AtlasAdjustedRelativePath, AtlasRelativePath })
        {
            string candidate = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                relativePath = relative;
                fullPath = candidate;
                return true;
            }
        }

        relativePath = string.Empty;
        fullPath = string.Empty;
        return false;
    }

    private static string LocationKey(string mapId, string itemId) =>
        mapId.Trim().ToLowerInvariant() + "/" + itemId.Trim().ToLowerInvariant();

    private static string FloorKey(string mapId, string floorId) => mapId.Trim().ToLowerInvariant() + "/" + floorId.Trim().ToLowerInvariant();

    private static bool IsValidId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && IdPattern.IsMatch(id.Trim());

    private static bool IsValidFloorId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && FloorIdPattern.IsMatch(id.Trim());

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
}
