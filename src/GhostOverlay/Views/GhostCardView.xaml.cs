using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay.Views;

public partial class GhostCardView : UserControl
{
    private static readonly Brush TextBrush = CreateBrush("#24180E");
    private static readonly Brush MutedBrush = CreateBrush("#6B4A32");
    private static readonly Brush MarkBrush = CreateBrush("#801C13");

    private bool _suppressDetailsToggle;

    public GhostCardView()
    {
        InitializeComponent();
    }

    /// <summary>详细介绍是否展开（由外部 GhostQueryState.DetailsExpanded 驱动，窗口刷新不会重置）。</summary>
    internal bool DetailsExpanded => LongInfoToggle.IsChecked == true;

    internal event EventHandler<bool>? DetailsExpansionChanged;

    internal void Render(GhostEntry ghost)
    {
        Render(ghost, null, null, false, null);
    }

    internal void Render(
        GhostEntry ghost,
        IReadOnlyDictionary<string, EvidenceMark>? evidenceMarks,
        IReadOnlyList<EvidenceDefinition>? evidenceDefinitions,
        bool detailsExpanded = false,
        IReadOnlyList<GhostEntry>? allGhosts = null)
    {
        ArgumentNullException.ThrowIfNull(ghost);
        GhostQuickCard? card = ghost.CardZh;
        IReadOnlyList<EvidenceDefinition> definitions = evidenceDefinitions ?? Array.Empty<EvidenceDefinition>();

        string displayName = card != null && !string.IsNullOrWhiteSpace(card.Name) ? card.Name.Trim() : ghost.NameZh;
        GhostNameZhText.Text = displayName;

        string aliases = string.Join("、", ghost.Aliases
            .Where(alias => IsChineseOnlyDisplay(alias) &&
                            !string.Equals(alias.Trim(), displayName, StringComparison.OrdinalIgnoreCase))
            .Select(alias => alias.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(4));
        AliasesText.Text = aliases.Length > 0 ? "旧称 / 别名：" + aliases : string.Empty;
        AliasesText.Visibility = aliases.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        VerificationBadgeText.Text = ShortVerification(ghost.VerificationStatus);

        // 剩余证据：按当前证据三态标记显示 ✓ 确认 / ○ 未处理 / ✕ 已排除。
        IReadOnlyList<string> evidence = card != null && card.Evidence.Count > 0 ? card.Evidence : ghost.Evidence;
        EvidenceChipsPanel.Children.Clear();
        int remaining = 0;
        int total = 0;
        foreach (string item in evidence)
        {
            EvidenceMark mark = ResolveMark(item, definitions, evidenceMarks);
            if (mark != EvidenceMark.Excluded)
            {
                remaining++;
            }

            total++;
            EvidenceChipsPanel.Children.Add(CreateEvidenceChip(item, mark, isExtra: false));
        }

        IReadOnlyList<string> forced = card != null ? card.ForcedEvidence : ghost.NightmareForcedEvidence;
        ForcedChipsPanel.Children.Clear();
        if (forced.Count > 0)
        {
            foreach (string item in forced)
            {
                EvidenceMark mark = ResolveMark(item, definitions, evidenceMarks);
                if (mark != EvidenceMark.Excluded)
                {
                    remaining++;
                }

                total++;
                ForcedChipsPanel.Children.Add(CreateEvidenceChip(item, mark, isExtra: true));
            }

            ForcedRow.Visibility = Visibility.Visible;
        }
        else
        {
            ForcedRow.Visibility = Visibility.Collapsed;
        }

        List<string> additional = card != null
            ? card.AdditionalEvidence.ToList()
            : ghost.AdditionalEvidence.Concat(ghost.SpecialEvidence)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        AdditionalChipsPanel.Children.Clear();
        if (additional.Count > 0)
        {
            foreach (string item in additional)
            {
                EvidenceMark mark = ResolveMark(item, definitions, evidenceMarks);
                if (mark != EvidenceMark.Excluded)
                {
                    remaining++;
                }

                total++;
                AdditionalChipsPanel.Children.Add(CreateEvidenceChip(item, mark, isExtra: true));
            }

            AdditionalNoteText.Text = additional.Any(item => item.Contains("灵球", StringComparison.Ordinal))
                ? "灵球为额外证据，不占 3 项标准证据名额。"
                : "特殊 / 额外证据。";
            AdditionalRow.Visibility = Visibility.Visible;
        }
        else
        {
            AdditionalRow.Visibility = Visibility.Collapsed;
        }

        EvidenceSummaryText.Text = $"剩余 {remaining}/{total} 项";

        HuntValueText.Text = card != null && !string.IsNullOrWhiteSpace(card.Hunt)
            ? card.Hunt
            : FirstNonEmpty(FormatHuntThresholds(ghost.HuntThresholds), ghost.HuntThresholdText);
        SpeedValueText.Text = card != null && !string.IsNullOrWhiteSpace(card.Speed)
            ? card.Speed
            : FirstNonEmpty(BuildPrioritySpeed(ghost), ghost.SpeedSummary);
        IncenseValueText.Text = card != null && !string.IsNullOrWhiteSpace(card.Incense)
            ? card.Incense
            : ghost.IncensePreventionSeconds.HasValue
                ? $"{ghost.IncensePreventionSeconds.Value}秒"
                : "资料未注明";

        TraitText.Text = card != null && !string.IsNullOrWhiteSpace(card.Trait)
            ? card.Trait
            : FirstNonEmpty(ghost.Summary, ghost.CoreTraits, ghost.QuickIdentification);
        TestText.Text = card != null && !string.IsNullOrWhiteSpace(card.Test)
            ? card.Test
            : FirstNonEmpty(ghost.PracticalTest, ghost.InvestigationTips, ghost.QuickIdentification);

        // 每次切换鬼魂/刷新都清空并重建详细介绍，避免残留上一只鬼魂内容；展开状态由外部状态传入。
        string evidenceText = BuildEvidenceDetailText(ghost, card, definitions, evidenceMarks);
        BuildLongInfo(ghost, card, allGhosts, evidenceText);
        SetDetailsExpansion(detailsExpanded);

        string version = string.IsNullOrWhiteSpace(ghost.GameVersion) ? "未注明" : ghost.GameVersion;
        FooterText.Text = $"仅展示所选鬼魂，不推断本局鬼魂 · 适用 v{version} · 数值口径：100% 鬼速、标准设置。";
    }

    private static string BuildEvidenceDetailText(
        GhostEntry ghost,
        GhostQuickCard? card,
        IReadOnlyList<EvidenceDefinition> definitions,
        IReadOnlyDictionary<string, EvidenceMark>? marks)
    {
        var ordered = new List<string>();
        IEnumerable<string> source = card != null && card.Evidence.Count > 0
            ? card.Evidence.Concat(card.ForcedEvidence).Concat(card.AdditionalEvidence)
            : ghost.Evidence.Concat(ghost.NightmareForcedEvidence).Concat(ghost.AdditionalEvidence).Concat(ghost.SpecialEvidence);
        foreach (string item in source)
        {
            if (string.IsNullOrWhiteSpace(item))
            {
                continue;
            }

            string trimmed = item.Trim();
            if (ordered.Any(existing => string.Equals(existing, trimmed, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            ordered.Add(trimmed);
        }

        if (ordered.Count == 0)
        {
            return string.Empty;
        }

        return string.Join("、", ordered.Select(item =>
        {
            EvidenceMark mark = ResolveMark(item, definitions, marks);
            string symbol = mark switch
            {
                EvidenceMark.Confirmed => "✓ ",
                EvidenceMark.Excluded => "✕ ",
                _ => "○ ",
            };
            return symbol + item;
        }));
    }

    private void BuildLongInfo(GhostEntry ghost, GhostQuickCard? card, IReadOnlyList<GhostEntry>? allGhosts, string evidenceText)
    {
        LongInfoStack.Children.Clear();

        string notes = JoinDistinct("；", card?.Note, ghost.Caution, ghost.Cautions);
        string huntThresholds = JoinDistinct("；",
            FormatHuntThresholds(ghost.HuntThresholds),
            ghost.HuntThresholdText,
            card != null && !string.IsNullOrWhiteSpace(card.Hunt) && !string.Equals(card.Hunt, ghost.HuntThresholdText, StringComparison.Ordinal)
                ? $"速查口径：{card.Hunt}"
                : string.Empty);
        string speed = JoinDistinct("；",
            card?.Speed,
            ghost.SpeedSummary,
            BuildPrioritySpeed(ghost));
        string incense = BuildIncenseMechanism(ghost, card);
        string zeroEvidence = FirstNonEmpty(ghost.ZeroEvidenceTest, ghost.NoEvidenceTips);
        string limitedEvidence = FirstNonEmpty(ghost.LimitedEvidenceTips, ghost.NoEvidenceTips);
        string confusable = BuildConfusableGhostNames(ghost, allGhosts);
        string trait = FirstNonEmpty(card?.Trait, ghost.Summary, ghost.CoreTraits, ghost.QuickIdentification);
        string test = FirstNonEmpty(card?.Test, ghost.PracticalTest, ghost.InvestigationTips, ghost.QuickIdentification);
        string huntCondition = JoinDistinct("；", huntThresholds, ghost.SpecialHuntConditions);

        (string Label, string Value)[] sections =
        {
            ("核心特征", trait),
            ("猎杀条件", huntCondition),
            ("验证方法", JoinDistinct("；", test, zeroEvidence)),
            ("待查证据", evidenceText),
            ("完整习性", ghost.Behaviors),
            ("特殊能力", ghost.Abilities),
            ("优势（强项）", ghost.Strengths),
            ("弱点", ghost.Weaknesses),
            ("猎杀速度", speed),
            ("速度变化条件", ghost.SpeedModifiers),
            ("视线加速机制", ghost.LineOfSightAcceleration),
            ("猎杀理智阈值", huntThresholds),
            ("特殊猎杀条件", ghost.SpecialHuntConditions),
            ("熏香防猎机制", incense),
            ("零证据判断方法", zeroEvidence),
            ("少证据 / 无证据说明", limitedEvidence),
            ("易混淆鬼魂", confusable),
            ("与相似鬼魂的区别", ghost.DifferencesFromSimilar),
            ("独有行为", ghost.UniqueBehaviors),
            ("排查提示", ghost.InvestigationTips),
            ("基础介绍", ghost.Introduction),
            ("注意事项", notes),
        };

        var seen = new HashSet<string>(StringComparer.Ordinal);
        bool first = true;
        foreach ((string label, string value) in sections)
        {
            string trimmed = value?.Trim() ?? string.Empty;
            if (trimmed.Length == 0 || !seen.Add(trimmed))
            {
                continue;
            }

            bool isWarning = label == "注意事项";
            bool isPriority = label is "核心特征" or "猎杀条件" or "验证方法" or "待查证据";
            LongInfoStack.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = isWarning || isPriority ? MarkBrush : MutedBrush,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, first ? 0 : 6, 0, 1),
                TextWrapping = TextWrapping.Wrap,
            });
            LongInfoStack.Children.Add(new TextBlock
            {
                Text = trimmed,
                Foreground = TextBrush,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.5,
                LineHeight = 16,
                TextWrapping = TextWrapping.Wrap,
            });
            first = false;
        }

        if (LongInfoStack.Children.Count == 0)
        {
            LongInfoStack.Children.Add(new TextBlock
            {
                Text = "暂无更多详细资料。",
                Foreground = MutedBrush,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.5,
            });
        }
    }

    private static string BuildIncenseMechanism(GhostEntry ghost, GhostQuickCard? card)
    {
        var parts = new List<string>();
        if (card != null && !string.IsNullOrWhiteSpace(card.Incense))
        {
            parts.Add("常规猎杀熏香防猎：" + card.Incense.Trim());
        }

        if (ghost.IncensePreventionSeconds.HasValue)
        {
            string seconds = $"{ghost.IncensePreventionSeconds.Value}秒";
            if (!parts.Any(p => p.Contains(seconds, StringComparison.Ordinal)))
            {
                parts.Add("数据库记录熏香防猎：" + seconds);
            }
        }

        if (card != null && !string.IsNullOrWhiteSpace(card.Note) && card.Note.Contains("熏香", StringComparison.Ordinal))
        {
            parts.Add(card.Note.Trim());
        }

        return string.Join("；", parts.Distinct(StringComparer.Ordinal));
    }

    private static string BuildConfusableGhostNames(GhostEntry ghost, IReadOnlyList<GhostEntry>? allGhosts)
    {
        var names = new List<string>();
        foreach (string name in ghost.ConfusableGhosts ?? new List<string>())
        {
            string trimmed = name?.Trim() ?? string.Empty;
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (IsChineseOnlyDisplay(trimmed))
            {
                names.Add(trimmed);
            }
            else
            {
                string? mapped = ResolveGhostChineseName(trimmed, allGhosts);
                if (!string.IsNullOrWhiteSpace(mapped))
                {
                    names.Add(mapped);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(ghost.SimilarGhostEn))
        {
            string? mapped = ResolveGhostChineseName(ghost.SimilarGhostEn, allGhosts);
            if (!string.IsNullOrWhiteSpace(mapped))
            {
                names.Add(mapped);
            }
        }

        return string.Join("、", names.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static string? ResolveGhostChineseName(string englishName, IReadOnlyList<GhostEntry>? allGhosts)
    {
        GhostEntry? match = allGhosts?.FirstOrDefault(g =>
            string.Equals(g.NameEn, englishName, StringComparison.OrdinalIgnoreCase));
        if (match == null)
        {
            return null;
        }

        string display = !string.IsNullOrWhiteSpace(match.CardZh?.Name) ? match.CardZh!.Name : match.NameZh;
        return IsChineseOnlyDisplay(display) ? display : null;
    }

    private static string JoinDistinct(string separator, params string?[] values)
    {
        return string.Join(separator, values
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Trim())
            .Distinct(StringComparer.Ordinal));
    }

    /// <summary>供面板内固定“收起详情”按钮调用：收起完整详情并返回摘要。</summary>
    internal void CollapseDetails()
    {
        SetDetailsExpansion(false);
        DetailsExpansionChanged?.Invoke(this, false);
    }

    private void SetDetailsExpansion(bool expanded)
    {
        _suppressDetailsToggle = true;
        try
        {
            LongInfoToggle.IsChecked = expanded;
            ApplyDetailsExpansionVisuals(expanded);
        }
        finally
        {
            _suppressDetailsToggle = false;
        }
    }

    private void ApplyDetailsExpansionVisuals(bool expanded)
    {
        SummaryPanel.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;
        LongInfoPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        LongInfoToggleText.Text = expanded ? "▾ 收起详情" : "▸ 详情";
    }

    private void OnLongInfoToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressDetailsToggle || LongInfoPanel == null || LongInfoToggleText == null)
        {
            return;
        }

        bool expanded = LongInfoToggle.IsChecked == true;
        ApplyDetailsExpansionVisuals(expanded);
        DetailsExpansionChanged?.Invoke(this, expanded);
    }

    private static EvidenceMark ResolveMark(
        string evidenceName,
        IReadOnlyList<EvidenceDefinition> definitions,
        IReadOnlyDictionary<string, EvidenceMark>? marks)
    {
        if (marks == null || marks.Count == 0)
        {
            return EvidenceMark.Unknown;
        }

        string? id = definitions.Count > 0 ? EvidenceFilter.ResolveEvidenceId(evidenceName, definitions) : null;
        if (id == null)
        {
            return EvidenceMark.Unknown;
        }

        return marks.TryGetValue(id, out EvidenceMark mark) ? mark : EvidenceMark.Unknown;
    }

    private static Border CreateEvidenceChip(string text, EvidenceMark mark, bool isExtra)
    {
        (Color background, Color border, Color foreground, string symbol) = mark switch
        {
            EvidenceMark.Confirmed => (Color.FromArgb(0x1F, 0x80, 0x1C, 0x13), Color.FromArgb(0xCC, 0x80, 0x1C, 0x13), Color.FromRgb(0x80, 0x1C, 0x13), "✓ "),
            EvidenceMark.Excluded => (Color.FromArgb(0x12, 0x9A, 0x3A, 0x2E), Color.FromArgb(0x55, 0x9A, 0x3A, 0x2E), Color.FromRgb(0x8A, 0x6A, 0x55), "✕ "),
            _ => isExtra
                ? (Color.FromArgb(0x14, 0x80, 0x1C, 0x13), Color.FromArgb(0x77, 0x92, 0x47, 0x32), Color.FromRgb(0x4B, 0x2E, 0x1B), "○ ")
                : (Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0x66, 0x92, 0x47, 0x32), Color.FromRgb(0x24, 0x18, 0x0E), "○ "),
        };

        var textBlock = new TextBlock
        {
            Text = symbol + text,
            Foreground = new SolidColorBrush(foreground),
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
        };
        if (mark == EvidenceMark.Excluded)
        {
            textBlock.TextDecorations = TextDecorations.Strikethrough;
        }

        return new Border
        {
            Background = new SolidColorBrush(background),
            BorderBrush = new SolidColorBrush(border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 4, 4),
            Child = textBlock,
        };
    }

    private static string ShortVerification(string? status)
    {
        string value = status?.Trim() ?? string.Empty;
        if (value.Contains("部分核实", StringComparison.Ordinal))
        {
            return "部分核实";
        }

        if (value.Contains("未核实", StringComparison.Ordinal) || value.Contains("待核实", StringComparison.Ordinal))
        {
            return "待核实";
        }

        return value.StartsWith("已", StringComparison.Ordinal) ? "已核实" : "中文速查";
    }

    internal static bool IsChineseOnlyDisplay(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (char c in text)
        {
            if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))
            {
                return false;
            }
        }

        return true;
    }

    private static string FormatHuntThresholds(IReadOnlyList<GhostHuntThreshold> thresholds)
    {
        if (thresholds.Count == 0)
        {
            return string.Empty;
        }

        return string.Join("；", thresholds.Select(threshold =>
            (threshold.Percent.HasValue
                ? threshold.Percent.Value.ToString("0.#", CultureInfo.InvariantCulture) + "%"
                : "阈值未注明") + $"（{threshold.Condition}）"));
    }

    private static string BuildPrioritySpeed(GhostEntry ghost)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(ghost.SpeedDescription))
        {
            parts.Add(ghost.SpeedDescription.Trim());
        }

        if (ghost.MinSpeed.HasValue && ghost.MaxSpeed.HasValue)
        {
            parts.Add($"速度区间：{FormatNumber(ghost.MinSpeed.Value)}–{FormatNumber(ghost.MaxSpeed.Value)} m/s");
        }
        else if (ghost.StandardSpeed.HasValue)
        {
            parts.Add($"标准速度：{FormatNumber(ghost.StandardSpeed.Value)} m/s");
        }
        else if (ghost.BaseSpeed.HasValue)
        {
            parts.Add($"基础速度：{FormatNumber(ghost.BaseSpeed.Value)} m/s");
        }

        return parts.Count > 0 ? string.Join("；", parts) : ghost.SpeedSummary;
    }

    private static string FormatNumber(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return string.Empty;
    }

    private static Brush CreateBrush(string hex)
    {
        Color color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
