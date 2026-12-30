using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GhostOverlay.Models;
using GhostOverlay.Services;
using GhostOverlay.Views;

namespace GhostOverlay.SmokeTests;

internal static partial class Program
{
    /// <summary>
    /// 审计数据口径回归：DATA-F1（29 个来源补登记）、DATA-F3（新旧称展示/检索/预览一致）、
    /// DATA-F4（拟魂提示基于证据候选而非搜索后候选），以及 Preview 页脚手动模式文案。
    /// </summary>
    private static void TestAuditDataRegressions()
    {
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        Check.Equal(0, repo.DataIssues.Count, "正式数据不应有错误：" + string.Join("；", repo.DataIssues));
        Check.Equal(0, repo.DataWarnings.Count, "正式数据不应有警告：" + string.Join("；", repo.DataWarnings));

        // ---------- DATA-F1：来源登记完整性 ----------
        Check.Equal(151, repo.Sources.Count, "来源记录应为 151 条（既有 122 + 补登记 29）");
        string sourcesPath = Path.Combine(_projectRoot, "Data", "sources.json");
        using JsonDocument sourcesDoc = JsonDocument.Parse(File.ReadAllText(sourcesPath, Encoding.UTF8));
        JsonElement sourcesElement = sourcesDoc.RootElement.GetProperty("sources");
        Check.Equal(151, sourcesElement.GetArrayLength(), "sources.json 数组长度应为 151");

        var sourceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedSourceUrls = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement source in sourcesElement.EnumerateArray())
        {
            string id = source.GetProperty("id").GetString() ?? string.Empty;
            string title = source.GetProperty("title").GetString() ?? string.Empty;
            string url = source.GetProperty("url").GetString() ?? string.Empty;
            string kind = source.GetProperty("kind").GetString() ?? string.Empty;
            string accessedDate = source.GetProperty("accessedDate").GetString() ?? string.Empty;
            string usage = source.GetProperty("usage").GetString() ?? string.Empty;
            Check.True(!string.IsNullOrWhiteSpace(id), "来源 id 不得为空");
            Check.True(!string.IsNullOrWhiteSpace(title), $"来源 {id} title 不得为空");
            Check.True(!string.IsNullOrWhiteSpace(url), $"来源 {id} url 不得为空");
            Check.True(!string.IsNullOrWhiteSpace(kind), $"来源 {id} kind 不得为空");
            Check.True(!string.IsNullOrWhiteSpace(accessedDate), $"来源 {id} accessedDate 不得为空");
            Check.True(!string.IsNullOrWhiteSpace(usage), $"来源 {id} usage 不得为空");
            Check.True(sourceIds.Add(id), $"来源 id 应唯一：{id}");
            normalizedSourceUrls.Add(AuditDataNormalizeUrl(url));
        }

        Check.Equal(151, sourceIds.Count, "151 条来源 id 应全部唯一");
        // 既有 4 对普通/受限 Wiki 页共享 URL 属业务拆分；补登记的 29 条不得与既有或彼此归一化重复。
        Check.Equal(147, normalizedSourceUrls.Count, "归一化后应恰有 147 个唯一来源 URL（151 - 4 对共享页）");
        foreach (string requiredId in new[]
                 {
                     "phasmopedia_map_6_tanglewood_drive", "phasmopedia_map_42_edgefield_road",
                     "phasmopedia_map_13_willow_street", "phasmopedia_map_grafton_farmhouse",
                     "phasmopedia_map_bleasdale_farmhouse",
                     "kgznmsl_img_newtanglewumap", "kgznmsl_img_10hao", "kgznmsl_img_rooms_willow",
                     "kgznmsl_img_rooms_nells_diner", "kgznmsl_img_xiaoyingdi", "kgznmsl_img_dayingdi",
                     "kgznmsl_img_rooms_grafton", "kgznmsl_img_3ceng", "kgznmsl_img_hope",
                     "kgznmsl_img_prison", "kgznmsl_img_high_school", "kgznmsl_img_yangguang22",
                     "wattle_key", "wattle_car",
                     "destructoid_42_edgefield_basement_door", "youtube_42_edgefield_basement_door",
                     "dotesports_maple_lodge_campsite_key", "dotesports_point_hope_key",
                     "douyin_7712710943264289714", "douyin_7713006814971790950",
                     "douyin_7713485612507355273", "douyin_7714692232863482586",
                     "douyin_7716172274726060106", "douyin_7723085044399488626",
                 })
        {
            Check.True(sourceIds.Contains(requiredId), $"应包含补登记的来源：{requiredId}");
        }

        var referencedUrls = new List<string>();
        AuditDataCollectSources(_projectRoot, referencedUrls);
        Check.True(referencedUrls.Count > 700, $"应扫描到全部实体来源引用（实际 {referencedUrls.Count} 条）");
        List<string> missingSources = referencedUrls
            .Where(url => !normalizedSourceUrls.Contains(AuditDataNormalizeUrl(url)))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Check.Equal(0, missingSources.Count, "所有实体 sources URL 归一化后必须登记在 sources.json：" + string.Join("；", missingSources.Take(5)));

        // ---------- DATA-F3：新旧称展示统一、旧称保留检索 ----------
        GhostEntry raiju = repo.FindGhost("raiju")!;
        GhostEntry dayan = repo.FindGhost("dayan")!;
        Check.Equal("雷兽", raiju.DisplayNameZh, "雷兽展示名优先使用 cardZh.name");
        Check.Equal("雷兽", raiju.CardZh?.Name, "雷兽 cardZh.name 保留新名");
        Check.Equal("雷魂", raiju.NameZh, "raiju 原始 nameZh 旧名保留");
        Check.True(raiju.Aliases.Contains("雷魂") && raiju.Aliases.Contains("雷兽"), "raiju aliases 同时保留新旧称");
        Check.Equal("达彦", dayan.DisplayNameZh, "达彦展示名优先使用 cardZh.name");
        Check.Equal("达彦", dayan.CardZh?.Name, "达彦 cardZh.name 保留新名");
        Check.Equal("达魇", dayan.NameZh, "dayan 原始 nameZh 旧名保留");
        Check.True(dayan.Aliases.Contains("达魇") && dayan.Aliases.Contains("达彦"), "dayan aliases 同时保留新旧称");

        Check.Contains("雷兽", raiju.QuickIdentification, "雷兽快速识别使用新名");
        Check.Contains("雷兽", raiju.DifferencesFromSimilar, "雷兽相似区别使用新名");
        Check.Contains("达彦", dayan.QuickIdentification, "达彦快速识别使用新名");
        Check.Contains("达彦", dayan.NoEvidenceTips, "达彦无证据提示使用新名");
        Check.Contains("达彦", dayan.DifferencesFromSimilar, "达彦相似区别使用新名");

        foreach (GhostEntry ghost in repo.Ghosts)
        {
            foreach (string displayText in AuditDataDisplayTexts(ghost))
            {
                Check.False(displayText.Contains("雷魂", StringComparison.Ordinal),
                    $"鬼魂 {ghost.Id} 展示文本仍含旧称“雷魂”：{displayText}");
                Check.False(displayText.Contains("达魇", StringComparison.Ordinal),
                    $"鬼魂 {ghost.Id} 展示文本仍含旧称“达魇”：{displayText}");
            }
        }

        EnsureApplication();

        // 旧称与新名均可检索，且资料卡展示新名、旧称仅在别名区展示。
        var searchState = new GhostQueryState { SearchText = "雷魂", SelectedGhostId = "raiju" };
        var searchWindow = new GhostQueryWindow(repo, searchState);
        try
        {
            Check.Equal("raiju", searchWindow.CandidateGhostIds.Single(), "旧称“雷魂”仍可检索雷兽");
            TextBox searchBox = (TextBox)searchWindow.FindName("SearchBox");
            searchBox.Text = "雷兽";
            Check.Equal("raiju", searchWindow.CandidateGhostIds.Single(), "新名“雷兽”可检索雷兽");
            searchBox.Text = "达魇";
            Check.Equal("dayan", searchWindow.CandidateGhostIds.Single(), "旧称“达魇”仍可检索达彦");
            searchBox.Text = "达彦";
            Check.Equal("dayan", searchWindow.CandidateGhostIds.Single(), "新名“达彦”可检索达彦");
            searchBox.Text = "Raiju";
            Check.Equal("raiju", searchWindow.CandidateGhostIds.Single(), "英文别名仍可检索 Raiju");
            searchBox.Text = string.Empty;

            GhostCardView card = (GhostCardView)searchWindow.FindName("GhostCard");
            Check.Equal("雷兽", ((TextBlock)card.FindName("GhostNameZhText")).Text, "主资料卡标题显示新名雷兽");
            Check.Contains("雷魂", ((TextBlock)card.FindName("AliasesText")).Text, "主资料卡别名区仍展示旧称雷魂");
        }
        finally
        {
            searchWindow.Close();
        }

        // Preview 窗口：列表/详情标题使用新名，相似鬼魂显示与主卡一致的新名，长文本不再出现旧称。
        var preview = new PreviewWindow(repo);
        try
        {
            ListBox ghostList = (ListBox)preview.FindName("GhostList");
            StackPanel detailPanel = (StackPanel)preview.FindName("GhostDetailPanel");

            ListBoxItem jinnItem = ghostList.Items.OfType<ListBoxItem>()
                .First(item => string.Equals(item.Tag as string, "jinn", StringComparison.OrdinalIgnoreCase));
            ghostList.SelectedItem = jinnItem;
            string jinnText = string.Join("\n", AuditDataCollectTexts(detailPanel));
            Check.Contains("雷兽（Raiju）", jinnText, "Preview 相似鬼魂应显示新名雷兽");
            Check.False(jinnText.Contains("雷魂", StringComparison.Ordinal), "Preview 相似鬼魂不得再显示旧称雷魂");

            ListBoxItem dayanItem = ghostList.Items.OfType<ListBoxItem>()
                .First(item => string.Equals(item.Tag as string, "dayan", StringComparison.OrdinalIgnoreCase));
            ghostList.SelectedItem = dayanItem;
            string dayanText = string.Join("\n", AuditDataCollectTexts(detailPanel));
            Check.Contains("达彦  [dayan]", dayanText, "Preview 详情标题应显示新名达彦");
            Check.Contains("达魇", dayanText, "Preview 别名区仍保留旧称达魇");
            Check.False(dayanText.Contains("倾向达魇", StringComparison.Ordinal), "Preview 长文本不得再出现旧称达魇");
        }
        finally
        {
            preview.Close();
        }

        string previewXaml = File.ReadAllText(Path.Combine(_projectRoot, "PreviewWindow.xaml"), Encoding.UTF8);
        Check.Contains("默认静默", previewXaml, "Preview 页脚应说明默认静默");
        Check.Contains("F6", previewXaml, "Preview 页脚应说明 F6 手动打开地图");
        Check.Contains("F7", previewXaml, "Preview 页脚应说明 F7 手动打开鬼魂查询");
        Check.Contains("托盘", previewXaml, "Preview 页脚应说明托盘手动打开");
        Check.False(previewXaml.Contains("进入调查卡车后激活", StringComparison.Ordinal), "Preview 页脚不得再写旧的进入调查卡车后激活语义");

        // ---------- DATA-F4：拟魂提示使用证据候选，不受搜索词过滤影响 ----------
        var mimicState = new GhostQueryState { SearchText = "Yurei" };
        mimicState.SetMark("orb", EvidenceMark.Confirmed);
        var mimicWindow = new GhostQueryWindow(repo, mimicState);
        try
        {
            Check.Equal("yurei", mimicWindow.CandidateGhostIds.Single(), "灵球确认 + 搜索 Yurei 时显示候选仅剩 Yurei");
            TextBlock hintText = (TextBlock)mimicWindow.FindName("MimicHintText");
            Check.Equal(Visibility.Visible, hintText.Visibility, "灵球确认时应显示拟魂提示");
            Check.Contains("仍保留在候选中", hintText.Text, "搜索词过滤不应把拟魂误报为不在证据候选中");
            Check.False(hintText.Text.Contains("不在当前候选中", StringComparison.Ordinal), "搜索 Yurei 时不得提示拟魂不在当前候选中");

            TextBox searchBox = (TextBox)mimicWindow.FindName("SearchBox");
            searchBox.Text = "拟";
            Check.Equal("the_mimic", mimicWindow.CandidateGhostIds.Single(), "搜索“拟”时显示候选为拟魂");
            Check.Contains("仍保留在候选中", hintText.Text, "搜索拟魂时提示仍应说明拟魂保留");

            // 证据层面排除拟魂（灵球 + DOTS 同时确认：Yurei 仍满足，拟魂不含 DOTS）时，提示才应说拟魂不在候选中。
            mimicState.SetMark("dots", EvidenceMark.Confirmed);
            searchBox.Text = "Yurei";
            mimicWindow.RefreshAll();
            Check.Equal("yurei", mimicWindow.CandidateGhostIds.Single(), "灵球+DOTS 确认且搜索 Yurei 时仍只显示 Yurei");
            Check.Contains("不在当前候选中", hintText.Text, "证据排除拟魂时提示应说明不在当前候选中");
            Check.False(hintText.Text.Contains("仍保留在候选中", StringComparison.Ordinal), "证据排除拟魂时不得提示仍保留");

            // 排除灵球时，无论搜索词如何，拟魂都应被证据排除。
            mimicState.SetMark("orb", EvidenceMark.Excluded);
            mimicState.SetMark("dots", EvidenceMark.Unknown);
            mimicWindow.RefreshAll();
            Check.Contains("灵球已排除", hintText.Text, "排除灵球时提示应为灵球已排除");
            Check.Contains("不在候选中", hintText.Text, "排除灵球时拟魂不在证据候选中");
        }
        finally
        {
            mimicWindow.Close();
        }
    }

    private static string AuditDataNormalizeUrl(string url)
    {
        string normalized = (url ?? string.Empty).Trim();
        if (normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            normalized = "https://" + normalized.Substring("http://".Length);
        }

        if (normalized.StartsWith("https://www.", StringComparison.OrdinalIgnoreCase))
        {
            normalized = "https://" + normalized.Substring("https://www.".Length);
        }

        return normalized.TrimEnd('/').ToLowerInvariant();
    }

    private static void AuditDataCollectSources(string root, List<string> urls)
    {
        static IEnumerable<string> Strings(JsonElement element, string propertyName)
        {
            if (!element.TryGetProperty(propertyName, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
            {
                yield break;
            }

            foreach (JsonElement item in value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    string? url = item.GetString();
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        yield return url;
                    }
                }
            }
        }

        using (JsonDocument ghostsDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Data", "ghosts.json"), Encoding.UTF8)))
        {
            foreach (JsonElement ghost in ghostsDoc.RootElement.GetProperty("ghosts").EnumerateArray())
            {
                urls.AddRange(Strings(ghost, "sources"));
            }
        }

        using (JsonDocument mapsDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Data", "maps.json"), Encoding.UTF8)))
        {
            foreach (JsonElement map in mapsDoc.RootElement.GetProperty("maps").EnumerateArray())
            {
                urls.AddRange(Strings(map, "sources"));
            }
        }

        using (JsonDocument locationsDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Data", "cursed-possessions.json"), Encoding.UTF8)))
        {
            foreach (JsonElement location in locationsDoc.RootElement.GetProperty("locations").EnumerateArray())
            {
                urls.AddRange(Strings(location, "sources"));
            }
        }

        using (JsonDocument atlasDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Assets", "Atlas", "atlas.json"), Encoding.UTF8)))
        {
            JsonElement atlasRoot = atlasDoc.RootElement;
            foreach (JsonElement map in atlasRoot.GetProperty("maps").EnumerateArray())
            {
                urls.AddRange(Strings(map, "sources"));
            }

            foreach (string key in new[] { "versionSource", "layoutReference" })
            {
                if (atlasRoot.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.String)
                {
                    string? url = value.GetString();
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        urls.Add(url);
                    }
                }
            }
        }

        using (JsonDocument notesDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Assets", "Atlas", "field-notes.json"), Encoding.UTF8)))
        {
            foreach (JsonElement note in notesDoc.RootElement.EnumerateArray())
            {
                urls.AddRange(Strings(note, "sources"));
            }
        }
    }

    private static IEnumerable<string> AuditDataDisplayTexts(GhostEntry ghost)
    {
        foreach (string? text in new[]
                 {
                     ghost.QuickIdentification, ghost.Introduction, ghost.Behaviors, ghost.Abilities,
                     ghost.Strengths, ghost.Weaknesses, ghost.HuntThresholdText, ghost.SpecialHuntConditions,
                     ghost.SpeedSummary, ghost.SpeedModifiers, ghost.LineOfSightAcceleration, ghost.UniqueBehaviors,
                     ghost.InvestigationTips, ghost.NoEvidenceTips, ghost.LimitedEvidenceTips,
                     ghost.DifferencesFromSimilar, ghost.Cautions, ghost.Summary, ghost.PracticalTest,
                     ghost.ZeroEvidenceTest, ghost.Caution, ghost.SpeedDescription, ghost.CoreTraits,
                 })
        {
            if (!string.IsNullOrEmpty(text))
            {
                yield return text;
            }
        }

        foreach (string text in ghost.ConfusableGhosts)
        {
            yield return text;
        }

        foreach (GhostHuntThreshold threshold in ghost.HuntThresholds)
        {
            if (!string.IsNullOrEmpty(threshold.Condition))
            {
                yield return threshold.Condition;
            }
        }

        if (ghost.CardZh is GhostQuickCard card)
        {
            foreach (string? text in new[]
                     {
                         card.Name, card.Hunt, card.Speed, card.Incense, card.Trait, card.Test, card.Note,
                     })
            {
                if (!string.IsNullOrEmpty(text))
                {
                    yield return text;
                }
            }

            foreach (string text in card.Evidence.Concat(card.ForcedEvidence).Concat(card.AdditionalEvidence))
            {
                yield return text;
            }
        }
    }

    private static IEnumerable<string> AuditDataCollectTexts(DependencyObject root)
    {
        switch (root)
        {
            case TextBlock textBlock:
                if (!string.IsNullOrEmpty(textBlock.Text))
                {
                    yield return textBlock.Text;
                }

                break;
            case Panel panel:
                foreach (UIElement child in panel.Children)
                {
                    if (child is DependencyObject dependencyObject)
                    {
                        foreach (string text in AuditDataCollectTexts(dependencyObject))
                        {
                            yield return text;
                        }
                    }
                }

                break;
            case Border border when border.Child is DependencyObject childObject:
                foreach (string text in AuditDataCollectTexts(childObject))
                {
                    yield return text;
                }

                break;
            case ContentControl contentControl when contentControl.Content is DependencyObject contentObject:
                foreach (string text in AuditDataCollectTexts(contentObject))
                {
                    yield return text;
                }

                break;
            case ItemsControl itemsControl:
                foreach (object item in itemsControl.Items)
                {
                    if (item is DependencyObject itemObject)
                    {
                        foreach (string text in AuditDataCollectTexts(itemObject))
                        {
                            yield return text;
                        }
                    }
                }

                break;
        }
    }
}
