using GhostOverlay.Models;

namespace GhostOverlay.Services;

/// <summary>
/// 鬼魂候选筛选：
/// - 确认（Confirmed）：鬼魂必须可能产生该证据（标准/特殊/额外证据，拟魂的额外灵球计入可能证据）；
/// - 排除（Excluded）：鬼魂不可能产生该证据才会保留；因此排除灵球也会排除拟魂；
/// - 未处理（Unknown）：不产生约束（兼容少证据/无证据/未辨明）。
/// 只按玩家主动设置的证据标记与手动排除筛选，不推断本局实际鬼魂。
/// </summary>
internal static class EvidenceFilter
{
    /// <summary>旧版二态（仅“已确认证据”）包含筛选，保留供兼容调用。</summary>
    public static IReadOnlyList<GhostEntry> Filter(
        IReadOnlyList<GhostEntry> ghosts,
        IReadOnlyList<EvidenceDefinition> evidenceDefinitions,
        IReadOnlySet<string> selectedEvidenceIds,
        IReadOnlySet<string> manuallyExcludedGhostIds)
    {
        ArgumentNullException.ThrowIfNull(ghosts);
        ArgumentNullException.ThrowIfNull(evidenceDefinitions);
        ArgumentNullException.ThrowIfNull(selectedEvidenceIds);
        ArgumentNullException.ThrowIfNull(manuallyExcludedGhostIds);

        var marks = new Dictionary<string, EvidenceMark>(StringComparer.OrdinalIgnoreCase);
        foreach (string id in selectedEvidenceIds)
        {
            marks[id] = EvidenceMark.Confirmed;
        }

        return Filter(ghosts, evidenceDefinitions, marks, manuallyExcludedGhostIds);
    }

    /// <summary>三态证据筛选：确认 / 排除 / 未处理 + 手动排除鬼魂。</summary>
    public static IReadOnlyList<GhostEntry> Filter(
        IReadOnlyList<GhostEntry> ghosts,
        IReadOnlyList<EvidenceDefinition> evidenceDefinitions,
        IReadOnlyDictionary<string, EvidenceMark> evidenceMarks,
        IReadOnlySet<string> manuallyExcludedGhostIds)
    {
        ArgumentNullException.ThrowIfNull(ghosts);
        ArgumentNullException.ThrowIfNull(evidenceDefinitions);
        ArgumentNullException.ThrowIfNull(evidenceMarks);
        ArgumentNullException.ThrowIfNull(manuallyExcludedGhostIds);

        var result = new List<GhostEntry>();
        foreach (GhostEntry ghost in ghosts)
        {
            if (manuallyExcludedGhostIds.Contains(ghost.Id))
            {
                continue;
            }

            if (MatchesEvidence(ghost, evidenceDefinitions, evidenceMarks))
            {
                result.Add(ghost);
            }
        }

        return result;
    }

    /// <summary>旧版二态判断：已确认证据集合必须包含于鬼魂可能证据集合。</summary>
    public static bool MatchesEvidence(
        GhostEntry ghost,
        IReadOnlyList<EvidenceDefinition> evidenceDefinitions,
        IReadOnlySet<string> selectedEvidenceIds)
    {
        if (selectedEvidenceIds.Count == 0)
        {
            return true;
        }

        HashSet<string> possible = ResolveGhostEvidenceIds(ghost, evidenceDefinitions);
        return selectedEvidenceIds.All(id => possible.Contains(id));
    }

    /// <summary>三态证据判断：确认项必须在可能证据中，排除项必须在可能证据之外。</summary>
    public static bool MatchesEvidence(
        GhostEntry ghost,
        IReadOnlyList<EvidenceDefinition> evidenceDefinitions,
        IReadOnlyDictionary<string, EvidenceMark> evidenceMarks)
    {
        if (evidenceMarks.Count == 0)
        {
            return true;
        }

        HashSet<string> possible = ResolveGhostEvidenceIds(ghost, evidenceDefinitions);
        foreach ((string evidenceId, EvidenceMark mark) in evidenceMarks)
        {
            bool canProduce = possible.Contains(evidenceId);
            if (mark == EvidenceMark.Confirmed && !canProduce)
            {
                return false;
            }

            if (mark == EvidenceMark.Excluded && canProduce)
            {
                return false;
            }
        }

        return true;
    }

    public static HashSet<string> ResolveGhostEvidenceIds(
        GhostEntry ghost,
        IReadOnlyList<EvidenceDefinition> evidenceDefinitions)
    {
        var possible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> names = ghost.Evidence
            .Concat(ghost.SpecialEvidence)
            .Concat(ghost.AdditionalEvidence)
            .Concat(ghost.NightmareForcedEvidence);
        foreach (string name in names)
        {
            string? id = ResolveEvidenceId(name, evidenceDefinitions);
            if (id != null)
            {
                possible.Add(id);
            }
        }

        return possible;
    }

    public static string? ResolveEvidenceId(string? name, IReadOnlyList<EvidenceDefinition> evidenceDefinitions)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string normalized = Normalize(name);
        foreach (EvidenceDefinition definition in evidenceDefinitions)
        {
            if (string.Equals(definition.Id, name.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return definition.Id;
            }

            if (string.Equals(Normalize(definition.NameZh), normalized, StringComparison.Ordinal) ||
                string.Equals(Normalize(definition.NameEn), normalized, StringComparison.Ordinal) ||
                (definition.Aliases ?? new List<string>()).Any(alias => string.Equals(Normalize(alias), normalized, StringComparison.Ordinal)))
            {
                return definition.Id;
            }
        }

        // 速查短卡使用简体中文习惯名（如“电磁场5级”“鬼魂笔迹”），旧资料别名未完全覆盖时仍映射到标准证据 ID。
        string? fallbackId = normalized switch
        {
            "电磁场5级" or "电磁五级" or "emf5级" or "emf5" => "emf5",
            "点阵投影仪" or "dots投影仪" or "dots" or "d o t s投影仪" => "dots",
            "灵球" or "鬼魂宝珠" or "orb" => "orb",
            "通灵盒" or "spiritbox" or "box" => "box",
            "刺骨寒温" or "freezing" or "freezingtemperatures" => "freezing",
            "紫外线" or "uv" or "指纹" => "uv",
            "鬼魂笔迹" or "鬼魂笔记" or "灵异书写" or "writing" => "writing",
            _ => null,
        };
        if (fallbackId != null &&
            evidenceDefinitions.Any(definition => string.Equals(definition.Id, fallbackId, StringComparison.OrdinalIgnoreCase)))
        {
            return fallbackId;
        }

        return null;
    }

    /// <summary>拟魂当前是否为候选，以及是否因额外灵球兼容而保留，用于生成与候选项一致的提示。</summary>
    public static string BuildMimicHint(
        IReadOnlyList<GhostEntry> allGhosts,
        IReadOnlyList<EvidenceDefinition> evidenceDefinitions,
        IReadOnlyDictionary<string, EvidenceMark> evidenceMarks,
        IReadOnlyCollection<string> candidateIds)
    {
        ArgumentNullException.ThrowIfNull(candidateIds);
        bool orbConfirmed = evidenceMarks.TryGetValue("orb", out EvidenceMark orbMark) && orbMark == EvidenceMark.Confirmed;
        bool orbExcluded = evidenceMarks.TryGetValue("orb", out orbMark) && orbMark == EvidenceMark.Excluded;
        if (!orbConfirmed && !orbExcluded)
        {
            return string.Empty;
        }

        bool mimicIsCandidate = candidateIds.Any(id => string.Equals(id, "the_mimic", StringComparison.OrdinalIgnoreCase));
        GhostEntry? mimic = allGhosts.FirstOrDefault(g => string.Equals(g.Id, "the_mimic", StringComparison.OrdinalIgnoreCase));
        bool mimicCanProduceOrb = mimic != null && ResolveGhostEvidenceIds(mimic, evidenceDefinitions).Contains("orb");

        if (orbConfirmed)
        {
            if (mimicIsCandidate && mimicCanProduceOrb)
            {
                return "灵球已确认：拟魂的灵球属于额外证据，拟魂仍保留在候选中。";
            }

            return "灵球已确认：拟魂不在当前候选中。";
        }

        if (mimicCanProduceOrb)
        {
            return mimicIsCandidate
                ? "灵球已排除：拟魂仍在候选中。" // 正常逻辑下不会发生；保持提示与候选一致。
                : "灵球已排除：拟魂会表现出额外灵球，当前已不在候选中。";
        }

        return string.Empty;
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(value.Length);
        foreach (char c in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
