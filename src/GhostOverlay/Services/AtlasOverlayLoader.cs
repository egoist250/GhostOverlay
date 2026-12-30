using System.IO;
using System.Linq;
using System.Security.Cryptography;
using GhostOverlay.Models;

namespace GhostOverlay.Services;

internal sealed class AtlasApplyResult
{
    public bool Loaded { get; set; }

    public bool CountsOk { get; set; }

    public bool SchemeOk { get; set; }

    public int MatchedMaps { get; set; }

    public int MainSpawnCount { get; set; }

    public int AlternateSpawnCount { get; set; }

    public int LayerCount { get; set; }

    public int MainFloorLayers { get; set; }

    public int AlternateFloorLayers { get; set; }

    public int UniqueImageCount { get; set; }

    public int MissingImages { get; set; }

    public int HashErrors { get; set; }

    public int MatchedOldLocations { get; set; }

    public int UnmatchedOldLocations { get; set; }

    public int PointCountMismatches { get; set; }

    public int SchematicMainCount { get; set; }

    public int GameVerifiedMainCount { get; set; }

    public int LayoutCount { get; set; }

    public int LayoutsWithSevenItems { get; set; }
}

/// <summary>
/// 读取并合并 Assets/Atlas 资源包（atlas.json + base/*.png）：保留 Data 地图主键、别名、元数据与刷新点主键，
/// 用 Atlas 的楼层/底图/坐标/分区/受限版方案替换地图面板数据。坐标精度固定记录为 schematic / gameVerified=false，
/// 不把按区定位的示意图坐标标成实测坐标。
/// </summary>
internal static class AtlasOverlayLoader
{
    private static readonly string[] ExpectedItemIds =
    {
        "haunted_mirror", "music_box", "ouija_board", "summoning_circle", "tarot_cards", "voodoo_doll", "monkey_paw",
    };

    public static AtlasApplyResult Apply(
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
        ref int coordinateErrors)
    {
        if (atlas == null)
        {
            issues.Add($"{atlasRelativePath} 为 null，已跳过 Atlas 合并。");
            return new AtlasApplyResult { Loaded = false };
        }

        var result = new AtlasApplyResult { Loaded = true };
        int initialReferenceErrors = referenceErrors;
        int initialCoordinateErrors = coordinateErrors;
        var itemsById = items.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        var seenSpawnIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var atlasImagesSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var atlasMapsSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var atlasMapByExistingId = new Dictionary<string, AtlasMap>(StringComparer.OrdinalIgnoreCase);

        if (!string.Equals(atlas.Schema, "GhostOverlay.Atlas/2", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"{atlasRelativePath} schema 为 {atlas.Schema}（预期 GhostOverlay.Atlas/2）。");
        }

        // ---- legend -> items（Atlas 颜色/编号为准） ----
        List<AtlasLegendItem> legendEntries = atlas.Legend ?? new List<AtlasLegendItem>();
        if (atlas.Legend == null)
        {
            issues.Add($"{atlasRelativePath} 的 legend 为 null，已按空图例处理。");
            referenceErrors++;
        }

        bool legendOk = legendEntries.Count == 7;
        var legendPins = new HashSet<int>();
        foreach (AtlasLegendItem? legend in legendEntries)
        {
            if (legend == null || legend.Pin < 1 || legend.Pin > 7 || !legendPins.Add(legend.Pin) ||
                string.IsNullOrWhiteSpace(legend.ItemKey) || !itemsById.TryGetValue(legend.ItemKey, out CursedItemDefinition? item))
            {
                issues.Add($"{atlasRelativePath} legend 条目无效或引用了未知物品：{legend?.ItemKey}");
                referenceErrors++;
                legendOk = false;
                continue;
            }

            string color = NormalizeColor(legend.Color);
            if (color.Length == 0)
            {
                issues.Add($"{atlasRelativePath} legend 物品 {legend.ItemKey} 的颜色无效：{legend.Color}");
                referenceErrors++;
                legendOk = false;
                continue;
            }

            item.Pin = legend.Pin;
            item.Color = color;
            if (!string.IsNullOrWhiteSpace(legend.Label) && string.IsNullOrWhiteSpace(item.NameZh))
            {
                item.NameZh = legend.Label.Trim();
            }
        }

        foreach (string expectedItem in ExpectedItemIds)
        {
            if (!itemsById.TryGetValue(expectedItem, out CursedItemDefinition? item) || item.Pin < 1)
            {
                issues.Add($"{atlasRelativePath} legend 缺少物品 {expectedItem} 的图钉配置。");
                referenceErrors++;
                legendOk = false;
            }
        }

        // ---- map matching（按受限标志 + key/英文名/别名；禁止普通/受限混配） ----
        List<AtlasMap> atlasMaps = atlas.Maps ?? new List<AtlasMap>();
        if (atlas.Maps == null)
        {
            issues.Add($"{atlasRelativePath} 的 maps 为 null，已按空地图列表处理。");
            referenceErrors++;
        }

        var atlasByExistingMap = new Dictionary<MapDefinition, AtlasMap>();
        foreach (AtlasMap? atlasMap in atlasMaps)
        {
            if (atlasMap == null)
            {
                issues.Add($"{atlasRelativePath} 存在空的 Atlas 地图条目，已跳过。");
                referenceErrors++;
                continue;
            }

            if (string.IsNullOrWhiteSpace(atlasMap.Key) || !atlasMapsSeen.Add(atlasMap.Key))
            {
                issues.Add($"{atlasRelativePath} 存在空 key 或重复 Atlas 地图 key：{atlasMap.Key}");
                referenceErrors++;
                continue;
            }

            string expectedDataId = MapAtlasKeyToDataId(atlasMap.Key);
            MapDefinition? matched = maps.FirstOrDefault(map =>
                string.Equals(map.Id, expectedDataId, StringComparison.OrdinalIgnoreCase));
            bool idRestricted = matched != null && matched.Id.EndsWith("_restricted", StringComparison.OrdinalIgnoreCase);
            if (matched == null || idRestricted != atlasMap.Restricted)
            {
                issues.Add($"{atlasRelativePath} 地图 {atlasMap.Key}（{atlasMap.NameEn}，restricted={atlasMap.Restricted}）无法按 Data key“{expectedDataId}”+受限标志唯一匹配（必须且只能匹配 1 张，禁止普通/受限混用，禁止按数组下标或英文名回退）。");
                referenceErrors++;
                continue;
            }

            MapDefinition existing = matched;
            if (atlasByExistingMap.ContainsKey(existing))
            {
                issues.Add($"{atlasRelativePath} 多个 Atlas 地图匹配到同一现有地图 {existing.Id}。");
                referenceErrors++;
                continue;
            }

            atlasByExistingMap[existing] = atlasMap;
            atlasMapByExistingId[existing.Id] = atlasMap;
        }

        if (atlasMaps.Count != 17 || atlasByExistingMap.Count != 17 || maps.Count != 17)
        {
            issues.Add($"{atlasRelativePath} 地图数量异常：Atlas={atlasMaps.Count}，成功匹配={atlasByExistingMap.Count}，现有地图={maps.Count}（应为 17）。");
            referenceErrors++;
        }

        foreach (MapDefinition map in maps)
        {
            if (!atlasByExistingMap.TryGetValue(map, out AtlasMap? atlasMap))
            {
                issues.Add($"现有地图 {map.Id} 未在 Atlas 资源包中找到对应条目。");
                referenceErrors++;
                continue;
            }

            ApplyMap(root, atlasRelativePath, map, atlasMap, itemsById, oldLocations, issues, warnings, seenSpawnIds, atlasImagesSeen,
                ref duplicateIds, ref referenceErrors, ref coordinateErrors, result);
        }

        // ---- 汇总与一致性检查 ----
        int totalLayers = 0, mainLayers = 0, altLayers = 0;
        int mainSpawns = 0, altSpawns = 0;
        int schematicMain = 0, gameVerifiedMain = 0;
        int layoutCount = 0, layoutsWithSeven = 0;
        foreach (MapDefinition map in maps)
        {
            mainLayers += map.Floors.Count;
            totalLayers += map.Floors.Count;
            mainSpawns += map.Floors.Sum(f => f.SpawnPoints.Count);
            foreach (SpawnPointDefinition point in map.Floors.SelectMany(f => f.SpawnPoints))
            {
                if (point.Accuracy == "schematic" || point.CoordinateStatus == "schematic") schematicMain++;
                if (point.GameVerified) gameVerifiedMain++;
            }

            foreach (MapLayoutDefinition layout in map.AlternateLayouts)
            {
                altLayers += layout.Floors.Count;
                totalLayers += layout.Floors.Count;
                altSpawns += layout.Floors.Sum(f => f.SpawnPoints.Count);
            }

            var layoutSets = new List<IReadOnlyList<SpawnPointDefinition>>
            {
                map.Floors.SelectMany(f => f.SpawnPoints).ToList(),
            };
            layoutSets.AddRange(map.AlternateLayouts.Select(layout => (IReadOnlyList<SpawnPointDefinition>)layout.Floors.SelectMany(f => f.SpawnPoints).ToList()));
            foreach (IReadOnlyList<SpawnPointDefinition> points in layoutSets)
            {
                layoutCount++;
                var layoutItemSet = points.Select(p => p.ItemId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (points.Count == 7 && ExpectedItemIds.All(layoutItemSet.Contains))
                {
                    layoutsWithSeven++;
                }
                else
                {
                    issues.Add($"{atlasRelativePath} 地图 {map.Id} 存在布局点位不是完整 7 种物品（实际 {points.Count} 点：{string.Join("、", points.Select(p => p.ItemId))}）。");
                    referenceErrors++;
                }
            }
        }

        result.MatchedMaps = atlasByExistingMap.Count;
        result.LayoutCount = layoutCount;
        result.LayoutsWithSevenItems = layoutsWithSeven;
        result.MainFloorLayers = mainLayers;
        result.AlternateFloorLayers = altLayers;
        result.LayerCount = totalLayers;
        result.MainSpawnCount = mainSpawns;
        result.AlternateSpawnCount = altSpawns;
        result.UniqueImageCount = atlasImagesSeen.Count;
        result.SchematicMainCount = schematicMain;
        result.GameVerifiedMainCount = gameVerifiedMain;

        // 褐石高中受限版三套方案检查（lobby/left/right，各 7 件且互不混用）
        MapDefinition? highSchool = maps.FirstOrDefault(m => string.Equals(m.Id, "brownstone_high_school_restricted", StringComparison.OrdinalIgnoreCase));
        bool schemeOk = highSchool != null &&
                        highSchool.RequiresLayoutChoice &&
                        string.Equals(highSchool.LayoutId, "lobby", StringComparison.OrdinalIgnoreCase) &&
                        highSchool.Floors.Count == 1 &&
                        highSchool.Floors[0].SpawnPoints.Count == 7 &&
                        highSchool.AlternateLayouts.Count == 2 &&
                        highSchool.AlternateLayouts.Select(l => l.LayoutId).OrderBy(x => x).SequenceEqual(new[] { "left", "right" }) &&
                        highSchool.AlternateLayouts.All(l => l.Floors.Sum(f => f.SpawnPoints.Count) == 7) &&
                        highSchool.EnumerateFloorSteps().All(step => step.Floor.SpawnPoints.Count > 0 || step.Floor.PointCount == 0);
        if (!schemeOk)
        {
            issues.Add($"{atlasRelativePath} 褐石高中受限版方案异常：需要 lobby/left/right 三套方案，每套 7 件，备用记录不得并入主列表。");
            referenceErrors++;
        }

        result.SchemeOk = schemeOk;
        result.CountsOk =
            result.MatchedMaps == 17 &&
            result.LayoutCount == 19 &&
            result.LayoutsWithSevenItems == 19 &&
            result.MainSpawnCount == 119 &&
            result.AlternateSpawnCount == 14 &&
            result.LayerCount == 50 &&
            result.MainFloorLayers == 46 &&
            result.AlternateFloorLayers == 4 &&
            result.UniqueImageCount == 50 &&
            result.MissingImages == 0 &&
            result.HashErrors == 0 &&
            result.UnmatchedOldLocations == 0 &&
            result.PointCountMismatches == 0 &&
            legendOk;

        if (!result.CountsOk)
        {
            warnings.Add($"{atlasRelativePath} 统计未达预期：地图 {result.MatchedMaps}/17，布局 {result.LayoutCount}/19（每套 7 项 {result.LayoutsWithSevenItems}/19），主点位 {result.MainSpawnCount}/119，备用点位 {result.AlternateSpawnCount}/14，图层 {result.LayerCount}/50（主 {result.MainFloorLayers} + 备 {result.AlternateFloorLayers}），唯一底图 {result.UniqueImageCount}/50，缺失 {result.MissingImages}，哈希错误 {result.HashErrors}，未匹配旧点位 {result.UnmatchedOldLocations}，pointCount 不一致 {result.PointCountMismatches}。");
        }

        return result;
    }

    private static void ApplyMap(
        string root,
        string atlasRelativePath,
        MapDefinition map,
        AtlasMap atlasMap,
        IReadOnlyDictionary<string, CursedItemDefinition> itemsById,
        IReadOnlyDictionary<string, SpawnPointDefinition> oldLocations,
        List<string> issues,
        List<string> warnings,
        HashSet<string> seenSpawnIds,
        HashSet<string> atlasImagesSeen,
        ref int duplicateIds,
        ref int referenceErrors,
        ref int coordinateErrors,
        AtlasApplyResult result)
    {
        // 保留现有主键/中文名/元数据；补充 Atlas 别名与来源
        map.Aliases ??= new List<string>();
        map.Sources ??= new List<string>();
        if (atlasMap.Aliases == null)
        {
            warnings.Add($"{atlasRelativePath} 地图 {map.Id} 的 aliases 为 null，已按空列表处理。");
        }

        foreach (string? alias in atlasMap.Aliases ?? new List<string>())
        {
            if (!string.IsNullOrWhiteSpace(alias) && alias != map.NameZh && alias != atlasMap.NameZh &&
                !map.Aliases.Contains(alias!, StringComparer.Ordinal))
            {
                map.Aliases.Add(alias!.Trim());
            }
        }

        if (!string.IsNullOrWhiteSpace(atlasMap.NameZh) && atlasMap.NameZh != map.NameZh &&
            !map.Aliases.Contains(atlasMap.NameZh, StringComparer.Ordinal))
        {
            map.Aliases.Add(atlasMap.NameZh.Trim());
        }

        if (atlasMap.Sources == null)
        {
            warnings.Add($"{atlasRelativePath} 地图 {map.Id} 的 sources 为 null，已按空列表处理。");
        }

        foreach (string? source in atlasMap.Sources ?? new List<string>())
        {
            if (!string.IsNullOrWhiteSpace(source) && !map.Sources.Contains(source!, StringComparer.Ordinal))
            {
                map.Sources.Add(source!.Trim());
            }
        }

        map.AtlasVariant = (atlasMap.Variant ?? string.Empty).Trim();
        map.AtlasNotes = (atlasMap.Notes ?? string.Empty).Trim();
        map.ParentKey = (atlasMap.ParentKey ?? string.Empty).Trim();
        map.AtlasRestricted = atlasMap.Restricted;
        map.LayoutId = (atlasMap.LayoutId ?? string.Empty).Trim();
        map.LayoutLabel = (atlasMap.LayoutLabel ?? string.Empty).Trim();
        map.RequiresLayoutChoice = atlasMap.RequiresLayoutChoice;

        List<MapFloorDefinition> mainFloors = BuildLayout(
            root, atlasRelativePath, map, isAlternateLayout: false, layoutId: map.LayoutId,
            atlasFloors: atlasMap.Floors, atlasSpawns: atlasMap.Spawns, itemsById, oldLocations,
            issues, warnings, seenSpawnIds, atlasImagesSeen, ref duplicateIds, ref referenceErrors, ref coordinateErrors, result,
            out int mainMatchedOld);
        result.MatchedOldLocations += mainMatchedOld;

        var altLayouts = new List<MapLayoutDefinition>();
        var seenLayoutIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(map.LayoutId))
        {
            seenLayoutIds.Add(map.LayoutId);
        }

        if (atlasMap.AlternateLayouts == null)
        {
            warnings.Add($"{atlasRelativePath} 地图 {map.Id} 的 alternateLayouts 为 null，已按空列表处理。");
        }

        foreach (AtlasLayout? atlasLayout in atlasMap.AlternateLayouts ?? new List<AtlasLayout>())
        {
            if (atlasLayout == null || string.IsNullOrWhiteSpace(atlasLayout.LayoutId) || !seenLayoutIds.Add(atlasLayout.LayoutId))
            {
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 存在空/重复的备用 layoutId：{atlasLayout?.LayoutId}");
                referenceErrors++;
                continue;
            }

            List<MapFloorDefinition> altFloors = BuildLayout(
                root, atlasRelativePath, map, isAlternateLayout: true, layoutId: atlasLayout.LayoutId,
                atlasFloors: atlasLayout.Floors, atlasSpawns: atlasLayout.Spawns, itemsById, oldLocations,
                issues, warnings, seenSpawnIds, atlasImagesSeen, ref duplicateIds, ref referenceErrors, ref coordinateErrors, result,
                out _);
            altLayouts.Add(new MapLayoutDefinition
            {
                LayoutId = atlasLayout.LayoutId.Trim(),
                LayoutLabel = string.IsNullOrWhiteSpace(atlasLayout.LayoutLabel) ? atlasLayout.LayoutId.Trim() : atlasLayout.LayoutLabel.Trim(),
                Floors = altFloors,
            });
        }

        if (mainFloors.Count == 0)
        {
            issues.Add($"{atlasRelativePath} 地图 {map.Id} 没有有效楼层。");
            referenceErrors++;
        }

        map.Floors = mainFloors;
        map.AlternateLayouts = altLayouts;
        map.FloorCount = map.TotalFloorCount;
    }

    private static List<MapFloorDefinition> BuildLayout(
        string root,
        string atlasRelativePath,
        MapDefinition map,
        bool isAlternateLayout,
        string layoutId,
        List<AtlasFloor> atlasFloors,
        List<AtlasSpawn> atlasSpawns,
        IReadOnlyDictionary<string, CursedItemDefinition> itemsById,
        IReadOnlyDictionary<string, SpawnPointDefinition> oldLocations,
        List<string> issues,
        List<string> warnings,
        HashSet<string> seenSpawnIds,
        HashSet<string> atlasImagesSeen,
        ref int duplicateIds,
        ref int referenceErrors,
        ref int coordinateErrors,
        AtlasApplyResult result,
        out int matchedOldCount)
    {
        matchedOldCount = 0;
        var floors = new List<MapFloorDefinition>();
        var floorById = new Dictionary<string, MapFloorDefinition>(StringComparer.OrdinalIgnoreCase);
        var floorByIdRaw = new Dictionary<string, AtlasFloor>(StringComparer.OrdinalIgnoreCase);

        foreach (AtlasFloor? rawFloor in atlasFloors ?? new List<AtlasFloor>())
        {
            if (rawFloor == null || string.IsNullOrWhiteSpace(rawFloor.Id))
            {
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 存在缺少 id 的 Atlas 楼层。");
                referenceErrors++;
                continue;
            }

            if (floorById.ContainsKey(rawFloor.Id))
            {
                duplicateIds++;
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 楼层 id 重复：{rawFloor.Id}。");
                continue;
            }

            string rel = "Assets/Atlas/" + (rawFloor.Image ?? string.Empty).Replace('\\', '/').TrimStart('/');
            string fullPath = string.Empty;
            bool resolved = !string.IsNullOrWhiteSpace(rawFloor.Image) && PathSafety.TryResolveUnderRoot(root, rel, out fullPath);
            bool exists = resolved && File.Exists(fullPath);
            bool hashOk = false;
            if (exists)
            {
                try
                {
                    string actualHash = ComputeSha256(fullPath);
                    hashOk = !string.IsNullOrWhiteSpace(rawFloor.Sha256) &&
                             string.Equals(actualHash, rawFloor.Sha256.Trim(), StringComparison.OrdinalIgnoreCase);
                    if (!hashOk)
                    {
                        issues.Add($"{atlasRelativePath} 底图 SHA-256 不匹配：{rel}");
                        result.HashErrors++;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    issues.Add($"{atlasRelativePath} 无法读取底图 {rel}：{ex.Message}");
                    result.HashErrors++;
                }
            }
            else
            {
                result.MissingImages++;
                warnings.Add($"缺少 Atlas 底图：地图 {map.Id} 图层 {rawFloor.Id}（{rel}）。");
            }

            if (exists)
            {
                atlasImagesSeen.Add(rel);
            }

            string baseImageId = isAlternateLayout
                ? $"{map.Id}_{layoutId}_{rawFloor.Id}"
                : $"{map.Id}_{rawFloor.Id}";
            var floor = new MapFloorDefinition
            {
                Id = rawFloor.Id.Trim(),
                NameZh = string.IsNullOrWhiteSpace(rawFloor.Label) ? rawFloor.Id.Trim() : rawFloor.Label.Trim(),
                NameEn = rawFloor.Id.Trim(),
                Image = rel,
                BaseImageId = baseImageId,
                ImageStatus = !exists ? "missing" : hashOk ? "available" : "sha-mismatch",
                Width = rawFloor.Width,
                Height = rawFloor.Height,
                Sha256 = (rawFloor.Sha256 ?? string.Empty).Trim(),
                PointCount = rawFloor.PointCount,
                Zones = (rawFloor.Zones ?? new List<AtlasZone>()).Where(z => z != null).Select(z => new MapFloorZone
                {
                    Label = (z.Label ?? string.Empty).Trim(),
                    BoundsPx = z.BoundsPx ?? new List<int>(),
                }).ToList(),
                LayoutSummary = "Atlas 示意图（accuracy=schematic，gameVerified=false；按区定位，未实机复核）",
                StairsZh = string.Empty,
                EntranceZh = string.Empty,
                Rooms = new List<MapRoomDefinition>(),
                SpawnPoints = new List<SpawnPointDefinition>(),
            };
            floors.Add(floor);
            floorById[floor.Id] = floor;
            floorByIdRaw[floor.Id] = rawFloor;
        }

        var layoutSpawnKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var layoutItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AtlasSpawn? spawn in atlasSpawns ?? new List<AtlasSpawn>())
        {
            if (spawn == null || string.IsNullOrWhiteSpace(spawn.ItemKey) || string.IsNullOrWhiteSpace(spawn.FloorId))
            {
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 存在缺少 itemKey/floorId 的 Atlas 点位。");
                referenceErrors++;
                continue;
            }

            if (!layoutSpawnKeys.Add(spawn.ItemKey))
            {
                duplicateIds++;
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 方案 {layoutId} 中物品 {spawn.ItemKey} 重复出现。");
                continue;
            }

            if (!itemsById.TryGetValue(spawn.ItemKey, out CursedItemDefinition? item))
            {
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 点位引用了未知物品：{spawn.ItemKey}");
                referenceErrors++;
                continue;
            }

            if (!floorById.TryGetValue(spawn.FloorId, out MapFloorDefinition? floor))
            {
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 点位 {spawn.ItemKey} 引用了不存在的楼层：{spawn.FloorId}");
                referenceErrors++;
                continue;
            }

            if (!spawn.X.HasValue || !spawn.Y.HasValue || !IsFinite(spawn.X.Value) || !IsFinite(spawn.Y.Value) ||
                spawn.X.Value < 0 || spawn.X.Value > 1 || spawn.Y.Value < 0 || spawn.Y.Value > 1)
            {
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 点位 {spawn.ItemKey} 的 x/y 缺失或越界。");
                coordinateErrors++;
                continue;
            }

            if (spawn.Pin < 1 || spawn.Pin > 7)
            {
                issues.Add($"{atlasRelativePath} 地图 {map.Id} 点位 {spawn.ItemKey} 的 pin 无效：{spawn.Pin}");
                coordinateErrors++;
                continue;
            }

            layoutItems.Add(spawn.ItemKey);

            SpawnPointDefinition? old = null;
            string id;
            if (!isAlternateLayout)
            {
                oldLocations.TryGetValue(LocationKey(map.Id, spawn.ItemKey), out old);
                if (old != null)
                {
                    matchedOldCount++;
                    id = old.Id;
                }
                else
                {
                    result.UnmatchedOldLocations++;
                    warnings.Add($"Atlas 主点位 {map.Id}/{spawn.ItemKey} 未找到旧 Data 刷新点记录，将生成新 ID。");
                    id = $"{map.Id}_{spawn.FloorId}_{spawn.ItemKey}";
                }
            }
            else
            {
                id = $"{map.Id}_{layoutId}_{spawn.FloorId}_{spawn.ItemKey}";
            }

            if (!seenSpawnIds.Add(id))
            {
                duplicateIds++;
                issues.Add($"{atlasRelativePath} 刷新点 ID 重复：{id}，已忽略。");
                continue;
            }

            var sources = new List<string>();
            if (old != null)
            {
                foreach (string? s in old.Sources ?? new List<string>())
                {
                    if (!string.IsNullOrWhiteSpace(s) && !sources.Contains(s!, StringComparer.Ordinal))
                    {
                        sources.Add(s!.Trim());
                    }
                }
            }

            foreach (string? s in map.Sources ?? new List<string>())
            {
                if (!string.IsNullOrWhiteSpace(s) && !sources.Contains(s!, StringComparer.Ordinal))
                {
                    sources.Add(s!.Trim());
                }
            }

            if (sources.Count == 0)
            {
                sources.Add(atlasRelativePath);
            }

            string accuracy = (spawn.Accuracy ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(accuracy))
            {
                accuracy = "schematic";
            }

            string locationZh = (spawn.LocationZh ?? string.Empty).Trim();
            string detail = (spawn.Detail ?? string.Empty).Trim();
            string roomZh = (spawn.RoomZh ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(locationZh))
            {
                locationZh = string.IsNullOrWhiteSpace(roomZh) ? detail : $"{spawn.Floor} · {roomZh}｜{detail}";
            }

            string verification = spawn.GameVerified
                ? "Atlas 坐标（已实机复核）"
                : "Atlas 示意图（按区定位；accuracy=schematic，gameVerified=false，未实机复核）";
            string coordinateStatus = accuracy == "schematic" || !spawn.GameVerified ? "schematic" : "calibrated";

            var point = new SpawnPointDefinition
            {
                Id = id,
                ItemId = item.Id,
                ItemNameZh = item.NameZh,
                ItemNameEn = item.NameEn,
                MapId = map.Id,
                FloorId = floor.Id,
                RoomEn = string.Empty,
                AreaZh = roomZh,
                RoomZh = roomZh,
                Detail = detail,
                SpotZh = detail,
                TipZh = locationZh,
                NoteZh = detail,
                LocationZh = locationZh,
                X = spawn.X.Value,
                Y = spawn.Y.Value,
                DisplayX = spawn.DisplayX,
                DisplayY = spawn.DisplayY,
                CoordinateStatus = coordinateStatus,
                NeedsRecalibration = false,
                BaseImageId = floor.BaseImageId,
                Pin = spawn.Pin,
                PixelX = spawn.PixelX,
                PixelY = spawn.PixelY,
                Zone = (spawn.Zone ?? string.Empty).Trim(),
                Accuracy = accuracy,
                GameVerified = spawn.GameVerified,
                Sources = sources,
                VerificationStatus = verification,
            };

            floor.SpawnPoints.Add(point);
        }

        foreach (MapFloorDefinition floor in floors)
        {
            if (floor.PointCount != floor.SpawnPoints.Count)
            {
                result.PointCountMismatches++;
                warnings.Add($"{atlasRelativePath} 地图 {map.Id} 方案 {layoutId} 图层 {floor.Id} pointCount={floor.PointCount} 与实际点数 {floor.SpawnPoints.Count} 不一致。");
            }
        }

        if (floors.Count == 0)
        {
            issues.Add($"{atlasRelativePath} 地图 {map.Id} 方案 {layoutId} 没有有效图层。");
            referenceErrors++;
        }

        // 每个 Atlas 方案应包含全部 7 种物品（备用方案也仅 7 件）
        var missingItems = ExpectedItemIds.Where(id => !layoutItems.Contains(id)).ToList();
        if (missingItems.Count > 0)
        {
            warnings.Add($"{atlasRelativePath} 地图 {map.Id} 方案 {(string.IsNullOrWhiteSpace(layoutId) ? "default" : layoutId)} 缺少物品：{string.Join("、", missingItems)}（实际 {layoutItems.Count} 件）。");
        }

        return floors;
    }

    /// <summary>
    /// 核对优先加载的 atlas-adjusted.json：地图主键/图层/底图路径与 SHA-256 必须与当前主 atlas.json 完全一致，
    /// 且实际 PNG 文件哈希也必须匹配；通过后才接受其中的坐标/文字校准，否则回退主资源包，旧坐标绝不静默覆盖新库。
    /// </summary>
    public static bool ValidateAdjustedCompatibility(
        string root,
        AtlasCatalog adjusted,
        AtlasCatalog? canonical,
        out string reason)
    {
        reason = string.Empty;
        if (adjusted == null || adjusted.Maps == null || adjusted.Maps.Count != 17)
        {
            reason = "修订包地图数量不是 17";
            return false;
        }

        if (!string.Equals(adjusted.Schema, "GhostOverlay.Atlas/2", StringComparison.OrdinalIgnoreCase))
        {
            reason = $"schema 不受支持：{adjusted.Schema}";
            return false;
        }

        // 显式循环校验主资源包的地图 key：空 key、空元素或重复 key 均安全返回失败原因，
        // 不用 ToDictionary 让 ArgumentException/NullReferenceException 穿透到启动路径。
        var canonicalMaps = new Dictionary<string, AtlasMap>(StringComparer.OrdinalIgnoreCase);
        if (canonical?.Maps != null)
        {
            foreach (AtlasMap? canonicalMap in canonical.Maps)
            {
                if (canonicalMap == null)
                {
                    reason = "主资源包存在空的 Atlas 地图条目";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(canonicalMap.Key))
                {
                    reason = "主资源包存在空的地图 key";
                    return false;
                }

                if (!canonicalMaps.TryAdd(canonicalMap.Key, canonicalMap))
                {
                    reason = $"主资源包地图 key 重复：{canonicalMap.Key}";
                    return false;
                }
            }
        }

        var canonicalFloorIndex = new Dictionary<string, AtlasFloor>(StringComparer.OrdinalIgnoreCase);
        if (canonical != null)
        {
            foreach (AtlasMap cm in canonicalMaps.Values)
            {
                foreach (AtlasFloor? cf in cm.Floors ?? new List<AtlasFloor>())
                {
                    if (cf == null || string.IsNullOrWhiteSpace(cf.Id))
                    {
                        continue;
                    }

                    canonicalFloorIndex[FloorLookupKey(cm.Key, "main", cf.Id)] = cf;
                }

                foreach (AtlasLayout? cl in cm.AlternateLayouts ?? new List<AtlasLayout>())
                {
                    if (cl == null || string.IsNullOrWhiteSpace(cl.LayoutId))
                    {
                        continue;
                    }

                    foreach (AtlasFloor? cf in cl.Floors ?? new List<AtlasFloor>())
                    {
                        if (cf == null || string.IsNullOrWhiteSpace(cf.Id))
                        {
                            continue;
                        }

                        canonicalFloorIndex[FloorLookupKey(cm.Key, cl.LayoutId, cf.Id)] = cf;
                    }
                }
            }

            var adjustedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AtlasMap? adjustedMap in adjusted.Maps)
            {
                if (adjustedMap == null || string.IsNullOrWhiteSpace(adjustedMap.Key))
                {
                    reason = "修订包存在空地图条目或空地图 key";
                    return false;
                }

                if (!adjustedKeys.Add(adjustedMap.Key))
                {
                    reason = $"修订包地图 key 重复：{adjustedMap.Key}";
                    return false;
                }
            }

            if (!adjustedKeys.SetEquals(canonicalMaps.Keys))
            {
                reason = "地图 key 集合与主资源包不一致";
                return false;
            }

            if (!TryBuildLegendSignature(adjusted.Legend, out string adjustedLegend, out string adjustedLegendError))
            {
                reason = $"修订包图例无效：{adjustedLegendError}";
                return false;
            }

            if (!TryBuildLegendSignature(canonical.Legend, out string canonicalLegend, out string canonicalLegendError))
            {
                reason = $"主资源包图例无效：{canonicalLegendError}";
                return false;
            }

            if (!string.Equals(adjustedLegend, canonicalLegend, StringComparison.OrdinalIgnoreCase))
            {
                reason = "图例/物品编号与主资源包不一致";
                return false;
            }
        }

        int floorTotal = 0;
        var hashCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AtlasMap? map in adjusted.Maps)
        {
            if (map == null)
            {
                reason = "修订包存在空的 Atlas 地图条目";
                return false;
            }

            if (string.IsNullOrWhiteSpace(map.Key) || !seenKeys.Add(map.Key))
            {
                reason = $"地图 key 为空或重复：{map.Key}";
                return false;
            }

            if (!ValidateLayout(map, "main", map.Floors, root, canonicalFloorIndex, canonical != null, hashCache, out reason, ref floorTotal) ||
                !ValidateLegend(adjusted.Legend, map, out reason))
            {
                return false;
            }

            var layoutIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AtlasLayout? layout in map.AlternateLayouts ?? new List<AtlasLayout>())
            {
                if (layout == null || string.IsNullOrWhiteSpace(layout.LayoutId) || !layoutIds.Add(layout.LayoutId))
                {
                    reason = $"地图 {map.Key} 备用方案为空或重复";
                    return false;
                }

                if (!ValidateLayout(map, layout.LayoutId, layout.Floors, root, canonicalFloorIndex, canonical != null, hashCache, out reason, ref floorTotal))
                {
                    return false;
                }
            }
        }

        if (floorTotal != 50)
        {
            reason = $"图层数量为 {floorTotal}，应为 50";
            return false;
        }

        return true;
    }

    private static bool ValidateLayout(
        AtlasMap map,
        string layoutId,
        List<AtlasFloor>? floors,
        string root,
        IReadOnlyDictionary<string, AtlasFloor> canonicalFloors,
        bool hasCanonical,
        Dictionary<string, string> hashCache,
        out string reason,
        ref int floorTotal)
    {
        reason = string.Empty;
        if (floors == null)
        {
            reason = $"地图 {map.Key} 方案 {layoutId} 缺少楼层";
            return false;
        }

        foreach (AtlasFloor? floor in floors)
        {
            if (floor == null || string.IsNullOrWhiteSpace(floor.Id) || string.IsNullOrWhiteSpace(floor.Image))
            {
                reason = $"地图 {map.Key} 存在缺少 id/底图路径的图层";
                return false;
            }

            floorTotal++;
            string rel = "Assets/Atlas/" + floor.Image.Replace('\\', '/').TrimStart('/');
            if (!PathSafety.TryResolveUnderRoot(root, rel, out string fullPath) || !File.Exists(fullPath))
            {
                reason = $"地图 {map.Key} 图层 {floor.Id} 底图缺失（{rel}）";
                return false;
            }

            if (!hashCache.TryGetValue(fullPath, out string? actualHash))
            {
                try
                {
                    actualHash = ComputeSha256(fullPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    reason = $"地图 {map.Key} 图层 {floor.Id} 底图无法读取（{rel}）：{ex.Message}";
                    return false;
                }

                hashCache[fullPath] = actualHash;
            }

            if (string.IsNullOrWhiteSpace(floor.Sha256) ||
                !string.Equals(actualHash, floor.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                reason = $"地图 {map.Key} 图层 {floor.Id} 底图实际哈希与修订包不一致";
                return false;
            }

            if (hasCanonical)
            {
                string lookup = FloorLookupKey(map.Key, layoutId == "main" ? "main" : layoutId, floor.Id);
                if (!canonicalFloors.TryGetValue(lookup, out AtlasFloor? canonicalFloor))
                {
                    reason = $"地图 {map.Key} 图层 {floor.Id} 在修订包中存在，但主资源包没有对应图层";
                    return false;
                }

                if (canonicalFloor == null)
                {
                    reason = $"地图 {map.Key} 图层 {floor.Id} 在修订包中存在，但主资源包条目为空";
                    return false;
                }

                if (!string.Equals(canonicalFloor.Image, floor.Image, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(canonicalFloor.Sha256, floor.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    reason = $"地图 {map.Key} 图层 {floor.Id} 的底图路径/哈希与主资源包不一致";
                    return false;
                }
            }
        }

        return true;
    }

    private static bool ValidateLegend(List<AtlasLegendItem>? legend, AtlasMap map, out string reason)
    {
        reason = string.Empty;
        if (legend == null || legend.Count != 7)
        {
            reason = "图例不是 7 项";
            return false;
        }

        foreach (AtlasLegendItem? legendItem in legend)
        {
            if (legendItem == null)
            {
                reason = "图例包含空条目";
                return false;
            }
        }

        foreach (AtlasSpawn? spawn in map.Spawns ?? new List<AtlasSpawn>())
        {
            if (!ValidateSpawnLegend(legend, map, spawn, out reason))
            {
                return false;
            }
        }

        foreach (AtlasLayout? layout in map.AlternateLayouts ?? new List<AtlasLayout>())
        {
            if (layout == null)
            {
                reason = $"地图 {map.Key} 备用方案为空或重复";
                return false;
            }

            foreach (AtlasSpawn? spawn in layout.Spawns ?? new List<AtlasSpawn>())
            {
                if (!ValidateSpawnLegend(legend, map, spawn, out reason))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool ValidateSpawnLegend(List<AtlasLegendItem> legend, AtlasMap map, AtlasSpawn? spawn, out string reason)
    {
        reason = string.Empty;
        if (spawn == null)
        {
            reason = $"地图 {map.Key} 存在空的点位条目";
            return false;
        }

        foreach (AtlasLegendItem? legendItem in legend)
        {
            if (legendItem != null &&
                string.Equals(legendItem.ItemKey, spawn.ItemKey, StringComparison.OrdinalIgnoreCase) &&
                legendItem.Pin == spawn.Pin)
            {
                return true;
            }
        }

        reason = $"地图 {map.Key} 物品 {spawn.ItemKey} 的图钉编号与图例不一致";
        return false;
    }

    private static bool TryBuildLegendSignature(List<AtlasLegendItem>? legend, out string signature, out string error)
    {
        signature = string.Empty;
        error = string.Empty;
        if (legend == null)
        {
            error = "图例为 null";
            return false;
        }

        var items = new List<AtlasLegendItem>(legend.Count);
        foreach (AtlasLegendItem? item in legend)
        {
            if (item == null)
            {
                error = "图例包含空条目";
                return false;
            }

            items.Add(item);
        }

        signature = string.Join("|", items.OrderBy(l => l.Pin).Select(l => $"{l.Pin}:{l.ItemKey}:{NormalizeColor(l.Color)}"));
        return true;
    }

    private static string FloorLookupKey(string mapKey, string layoutId, string floorId) =>
        $"{mapKey.Trim()}|{(layoutId == "main" ? string.Empty : layoutId.Trim())}|{floorId.Trim()}".ToLowerInvariant();

    /// <summary>Atlas key 与 Data 地图主键不同时的固定映射（禁止按英文名重新生成主键）。</summary>
    public static string MapAtlasKeyToDataId(string? atlasKey) => (atlasKey ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "nells_diner" => "nell_diner",
        "sunny_meadows_mental_institution_restricted" => "sunny_meadows_restricted",
        _ => (atlasKey ?? string.Empty).Trim(),
    };

    private static bool NameMatches(MapDefinition map, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string normalized = NormalizeName(name);
        if (NormalizeName(map.NameEn) == normalized)
        {
            return true;
        }

        return map.Aliases.Any(alias => NormalizeName(alias) == normalized);
    }

    private static string NormalizeName(string? value) =>
        System.Text.RegularExpressions.Regex.Replace((value ?? string.Empty).Trim().ToLowerInvariant().Replace('’', '\''), "\\s+", " ");

    private static string NormalizeColor(string? color)
    {
        string c = (color ?? string.Empty).Trim();
        if (c.Length == 7 && c.StartsWith('#'))
        {
            c = "#FF" + c[1..];
        }

        return System.Text.RegularExpressions.Regex.IsMatch(c, "^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$") ? c.ToUpperInvariant() : string.Empty;
    }

    private static string LocationKey(string mapId, string itemId) => mapId.Trim().ToLowerInvariant() + "/" + itemId.Trim().ToLowerInvariant();

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static string ComputeSha256(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
