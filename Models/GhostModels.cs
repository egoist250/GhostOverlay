namespace GhostOverlay.Models;

/// <summary>鬼魂资料库，来自 Data/ghosts.json。</summary>
internal sealed class GhostCatalog
{
    public int SchemaVersion { get; set; } = 2;

    public string GameVersion { get; set; } = string.Empty;

    public string VerifiedDate { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string VerificationNote { get; set; } = string.Empty;

    public List<GhostEntry> Ghosts { get; set; } = new();
}

/// <summary>
/// 单个鬼魂的完整中文资料。字段覆盖需求第四节的 26 项内容；数值不确定时使用 null，并在文字字段说明。
/// </summary>
internal sealed class GhostEntry
{
    public string Id { get; set; } = string.Empty;

    public string NameZh { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public List<string> Aliases { get; set; } = new();

    public List<string> Evidence { get; set; } = new();

    public List<string> SpecialEvidence { get; set; } = new();

    public List<string> NightmareForcedEvidence { get; set; } = new();

    /// <summary>额外证据（不占常规三项证据名额，例如拟魂的灵球）。</summary>
    public List<string> AdditionalEvidence { get; set; } = new();

    // 增量合并扩展资料（来自 GhostOverlay_Ghosts_30.json）
    /// <summary>结构化猎杀阈值列表；percent 可为 null（如拟魂随模仿对象改变）。</summary>
    public List<GhostHuntThreshold> HuntThresholds { get; set; } = new();

    /// <summary>成功熏香抑制常规猎杀的基准秒数；未提供时为 null。</summary>
    public int? IncensePreventionSeconds { get; set; }

    /// <summary>新资料摘要/核心特性（短句）。</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>新资料实战排查方法。</summary>
    public string PracticalTest { get; set; } = string.Empty;

    /// <summary>新资料零证据排查方法。</summary>
    public string ZeroEvidenceTest { get; set; } = string.Empty;

    /// <summary>新资料标注的相似鬼魂英文名。</summary>
    public string SimilarGhostEn { get; set; } = string.Empty;

    /// <summary>2026-12-18 合并的中文速查显示层（不替换原数据库证据/阈值/筛选逻辑）。</summary>
    public GhostQuickCard? CardZh { get; set; }

    /// <summary>界面统一中文显示名：优先使用 cardZh.name，旧字段保留作数据/检索兼容。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string DisplayNameZh => !string.IsNullOrWhiteSpace(CardZh?.Name) ? CardZh!.Name : NameZh;

    /// <summary>新资料速度机制描述。</summary>
    public string SpeedDescription { get; set; } = string.Empty;

    /// <summary>新资料注意事项。</summary>
    public string Caution { get; set; } = string.Empty;

    // 第一层：快速查询
    public string CoreTraits { get; set; } = string.Empty;

    public string QuickIdentification { get; set; } = string.Empty;

    // 第二层：详细资料
    public string Introduction { get; set; } = string.Empty;

    public string Behaviors { get; set; } = string.Empty;

    public string Abilities { get; set; } = string.Empty;

    public string Strengths { get; set; } = string.Empty;

    public string Weaknesses { get; set; } = string.Empty;

    public string HuntThresholdText { get; set; } = string.Empty;

    /// <summary>常规/代表猎杀理智阈值；动态阈值（如多状态/随年龄）为 null，详见 HuntThresholdText。</summary>
    public double? HuntSanityThreshold { get; set; }

    public string SpecialHuntConditions { get; set; } = string.Empty;

    public double? MinSpeed { get; set; }

    public double? StandardSpeed { get; set; }

    public double? MaxSpeed { get; set; }

    /// <summary>兼容旧字段：通常等于 StandardSpeed；动态鬼魂取最低基础速度。</summary>
    public double? BaseSpeed { get; set; }

    public string SpeedSummary { get; set; } = string.Empty;

    public string SpeedModifiers { get; set; } = string.Empty;

    public string LineOfSightAcceleration { get; set; } = string.Empty;

    public string UniqueBehaviors { get; set; } = string.Empty;

    public string InvestigationTips { get; set; } = string.Empty;

    public string NoEvidenceTips { get; set; } = string.Empty;

    public string LimitedEvidenceTips { get; set; } = string.Empty;

    public List<string> ConfusableGhosts { get; set; } = new();

    public string DifferencesFromSimilar { get; set; } = string.Empty;

    public string Cautions { get; set; } = string.Empty;

    public string GameVersion { get; set; } = string.Empty;

    public List<string> Sources { get; set; } = new();

    public string VerificationStatus { get; set; } = string.Empty;
}

/// <summary>单条猎杀理智阈值：percent 为 0..100 或 null（随状态/模仿对象变化），condition 为触发条件。</summary>
internal sealed class GhostHuntThreshold
{
    public double? Percent { get; set; }

    public string Condition { get; set; } = string.Empty;
}

/// <summary>中文速查资料卡显示层（来自 GhostOverlay_Ghosts_QuickCards_ZH.json 的 cardZh）。</summary>
internal sealed class GhostQuickCard
{
    public string Name { get; set; } = string.Empty;

    public List<string> Evidence { get; set; } = new();

    public List<string> ForcedEvidence { get; set; } = new();

    public List<string> AdditionalEvidence { get; set; } = new();

    public string Hunt { get; set; } = string.Empty;

    public string Speed { get; set; } = string.Empty;

    public string Incense { get; set; } = string.Empty;

    public string Trait { get; set; } = string.Empty;

    public string Test { get; set; } = string.Empty;

    public string Note { get; set; } = string.Empty;
}
