using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay;

/// <summary>
/// 仅开发/验收使用的数据预览窗口（--preview）。与正式运行共用 GameDataRepository 的加载与校验结果；
/// 不创建托盘、悬浮窗、热键或游戏检测，不联网、不写盘。
/// </summary>
public partial class PreviewWindow : Window
{
    private static readonly Brush LabelBrush = Freeze(new SolidColorBrush(Color.FromRgb(20, 58, 86)));
    private static readonly Brush ValueBrush = Freeze(new SolidColorBrush(Color.FromRgb(32, 46, 60)));
    private static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(92, 113, 136)));
    private static readonly Brush WarningBrush = Freeze(new SolidColorBrush(Color.FromRgb(156, 84, 8)));
    private static readonly Brush ErrorBrush = Freeze(new SolidColorBrush(Color.FromRgb(176, 32, 32)));
    private static readonly Brush OkBrush = Freeze(new SolidColorBrush(Color.FromRgb(22, 112, 62)));

    private readonly GameDataRepository _repository;
    private readonly Dictionary<string, CursedItemDefinition> _itemsById;
    private MapDefinition? _selectedMap;
    private List<MapFloorDefinition> _currentFloors = new();
    private string _currentLayoutId = string.Empty;
    private string _currentLayoutLabel = string.Empty;
    private bool _suppressMapEvents;

    internal PreviewWindow(GameDataRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _repository = repository;
        _itemsById = repository.Items.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        InitializeComponent();

        VersionSummaryText.Text =
            $"游戏版本 v{repository.VersionInfo?.GameVersion ?? "未注明"} ｜ 数据库 v{repository.VersionInfo?.DatabaseVersion ?? "未注明"} ｜ " +
            $"核实日期 {repository.VersionInfo?.VerifiedDate ?? "未注明"} ｜ 鬼魂 {repository.Ghosts.Count} ｜ 地图 {repository.Maps.Count} ｜ " +
            $"图层 {repository.FloorCount} ｜ 主点位 {repository.CursedPossessionCount}（示意图坐标 {repository.SchematicCursedCount} / 实机验证 {repository.GameVerifiedCursedCount}）｜ " +
            $"备用点位 {repository.AlternateCursedPossessionCount} ｜ 底图缺失 {repository.MissingMapImageCount}";

        ValidationBadgeText.Text = repository.DataIssues.Count == 0
            ? $"数据校验：0 错误 / {repository.DataWarnings.Count} 警告"
            : $"数据校验：{repository.DataIssues.Count} 错误 / {repository.DataWarnings.Count} 警告";
        ValidationBadgeText.Foreground = repository.DataIssues.Count == 0
            ? Freeze(new SolidColorBrush(Color.FromRgb(198, 245, 223)))
            : Freeze(new SolidColorBrush(Color.FromRgb(255, 205, 205)));

        GhostsTab.Header = $"鬼魂图鉴（{repository.Ghosts.Count}）";
        MapsTab.Header = $"地图与诅咒物品（{repository.Maps.Count} 张 / {repository.CursedPossessionCount} 条）";
        DiagnosticsTab.Header = $"数据库校验与来源（{repository.DataIssues.Count} 错误 / {repository.DataWarnings.Count} 警告）";

        foreach (GhostEntry ghost in repository.Ghosts)
        {
            GhostList.Items.Add(new ListBoxItem
            {
                Content = new TextBlock
                {
                    Text = $"{ghost.DisplayNameZh}  [{ghost.Id}]",
                    TextWrapping = TextWrapping.Wrap,
                },
                Tag = ghost.Id,
                Padding = new Thickness(8, 6, 8, 6),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                ToolTip = $"{ghost.VerificationStatus} ｜ 版本 v{ghost.GameVersion}",
            });
        }

        foreach (MapDefinition map in repository.Maps)
        {
            string restricted = map.Id.EndsWith("_restricted", StringComparison.OrdinalIgnoreCase) ? " · 限制区域" : string.Empty;
            MapList.Items.Add(new ListBoxItem
            {
                Content = new TextBlock
                {
                    Text = $"{map.NameZh}  ·  {map.NameEn}{restricted}",
                    TextWrapping = TextWrapping.Wrap,
                },
                Tag = map.Id,
                Padding = new Thickness(8, 6, 8, 6),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                ToolTip = $"{map.SizeZh} ｜ 图层步骤 {map.TotalFloorCount} ｜ {map.ReworkStatus}",
            });
        }

        RenderDiagnostics();

        if (GhostList.Items.Count > 0)
        {
            GhostList.SelectedIndex = 0;
        }

        if (MapList.Items.Count > 0)
        {
            MapList.SelectedIndex = 0;
        }
    }

    private void OnGhostSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GhostList.SelectedItem is not ListBoxItem { Tag: string ghostId })
        {
            return;
        }

        GhostEntry? ghost = _repository.FindGhost(ghostId);
        GhostDetailPanel.Children.Clear();
        if (ghost == null)
        {
            AddKv(GhostDetailPanel, "错误", "找不到鬼魂资料：" + ghostId, ErrorBrush);
            return;
        }

        AddTitle(GhostDetailPanel, $"{ghost.DisplayNameZh}  [{ghost.Id}]");
        AddKv(GhostDetailPanel, "常用别名/旧译", ghost.Aliases.Count > 0 ? string.Join("、", ghost.Aliases) : "无");
        AddKv(GhostDetailPanel, "核实状态", $"{ghost.VerificationStatus} ｜ 适用游戏版本 v{ghost.GameVersion}", ghost.VerificationStatus.StartsWith("已", StringComparison.Ordinal) ? OkBrush : WarningBrush);

        AddSection(GhostDetailPanel, "优先信息（快速查询层）");
        AddKv(GhostDetailPanel, "标准证据", string.Join(" / ", ghost.Evidence));
        AddKv(GhostDetailPanel, "少证据模式强制保留", ghost.NightmareForcedEvidence.Count > 0 ? string.Join("、", ghost.NightmareForcedEvidence) : "无（三项均可能被隐藏）");
        AddKv(GhostDetailPanel, "额外证据（新资料）", ghost.AdditionalEvidence.Count > 0 ? string.Join("、", ghost.AdditionalEvidence) : "无");
        AddKv(GhostDetailPanel, "特殊证据（原有）", ghost.SpecialEvidence.Count > 0 ? string.Join("、", ghost.SpecialEvidence) : "无");
        AddKv(GhostDetailPanel, "核心特性（新资料摘要）", string.IsNullOrWhiteSpace(ghost.Summary) ? "（未提供）" : ghost.Summary);
        AddKv(GhostDetailPanel, "原有核心特征", ghost.CoreTraits);
        AddKv(GhostDetailPanel, "最有效排查方法", ghost.QuickIdentification);
        AddKv(GhostDetailPanel, "猎杀理智阈值（新资料结构化）", FormatHuntThresholds(ghost.HuntThresholds));
        AddKv(GhostDetailPanel, "原有猎杀阈值说明", ghost.HuntThresholdText);
        AddKv(GhostDetailPanel, "移动速度（新资料描述）", string.IsNullOrWhiteSpace(ghost.SpeedDescription) ? "（未提供）" : ghost.SpeedDescription);
        AddKv(GhostDetailPanel, "原有速度综述", ghost.SpeedSummary);
        AddKv(GhostDetailPanel, "速度数值字段", $"最低={FormatSpeed(ghost.MinSpeed)} ｜ 标准/基础={FormatSpeed(ghost.StandardSpeed)} ｜ 最高={FormatSpeed(ghost.MaxSpeed)} ｜ baseSpeed={FormatSpeed(ghost.BaseSpeed)}");
        AddKv(GhostDetailPanel, "实战排查方法（新资料）", string.IsNullOrWhiteSpace(ghost.PracticalTest) ? "（未提供）" : ghost.PracticalTest);
        AddKv(GhostDetailPanel, "注意事项（新资料）", string.IsNullOrWhiteSpace(ghost.Caution) ? "（未提供）" : ghost.Caution, WarningBrush);
        AddKv(GhostDetailPanel, "圣木抑制时间（常规猎杀）", ghost.IncensePreventionSeconds.HasValue ? $"{ghost.IncensePreventionSeconds.Value} 秒" : "资料未注明（null）");

        AddSection(GhostDetailPanel, "详细资料层");
        AddKv(GhostDetailPanel, "基础介绍", ghost.Introduction);
        AddKv(GhostDetailPanel, "行为习性", ghost.Behaviors);
        AddKv(GhostDetailPanel, "特殊能力", ghost.Abilities);
        AddKv(GhostDetailPanel, "强项", ghost.Strengths);
        AddKv(GhostDetailPanel, "弱点", ghost.Weaknesses);
        AddKv(GhostDetailPanel, "特殊猎杀条件", ghost.SpecialHuntConditions);
        AddKv(GhostDetailPanel, "移动速度变化条件", ghost.SpeedModifiers);
        AddKv(GhostDetailPanel, "视线加速机制", ghost.LineOfSightAcceleration);
        AddKv(GhostDetailPanel, "独有行为特征", ghost.UniqueBehaviors);
        AddKv(GhostDetailPanel, "原有实战排查方法", ghost.InvestigationTips);
        AddKv(GhostDetailPanel, "零证据排查（新资料）", string.IsNullOrWhiteSpace(ghost.ZeroEvidenceTest) ? "（未提供）" : ghost.ZeroEvidenceTest);
        AddKv(GhostDetailPanel, "无证据模式排查（原有）", ghost.NoEvidenceTips);
        AddKv(GhostDetailPanel, "少证据 / 强制证据说明", ghost.LimitedEvidenceTips);
        string similarZh = string.Empty;
        if (!string.IsNullOrWhiteSpace(ghost.SimilarGhostEn))
        {
            GhostEntry? similar = _repository.Ghosts.FirstOrDefault(g => string.Equals(g.NameEn, ghost.SimilarGhostEn, StringComparison.OrdinalIgnoreCase));
            similarZh = similar != null ? $"{similar.DisplayNameZh}（{ghost.SimilarGhostEn}）" : ghost.SimilarGhostEn;
        }
        AddKv(GhostDetailPanel, "相似鬼魂（新资料）", string.IsNullOrWhiteSpace(similarZh) ? "无" : similarZh);
        AddKv(GhostDetailPanel, "容易混淆的鬼魂（原有）", ghost.ConfusableGhosts.Count > 0 ? string.Join("、", ghost.ConfusableGhosts) : "资料未注明");
        AddKv(GhostDetailPanel, "与相似鬼魂的区别", ghost.DifferencesFromSimilar);
        AddKv(GhostDetailPanel, "注意事项（原有）", ghost.Cautions, WarningBrush);

        AddSection(GhostDetailPanel, "版本与来源");
        AddKv(GhostDetailPanel, "适用游戏版本", ghost.GameVersion);
        AddKv(GhostDetailPanel, "资料来源", string.Join("\n", ghost.Sources));
    }

    private static string FormatHuntThresholds(IReadOnlyList<GhostHuntThreshold> thresholds)
    {
        if (thresholds.Count == 0)
        {
            return "（未提供）";
        }

        return string.Join("；", thresholds.Select(t =>
            (t.Percent.HasValue ? t.Percent.Value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%" : "阈值未注明") +
            $"（{t.Condition}）"));
    }

    private void OnMapSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MapList.SelectedItem is not ListBoxItem { Tag: string mapId })
        {
            return;
        }

        _selectedMap = _repository.FindMap(mapId);
        _suppressMapEvents = true;
        FloorCombo.Items.Clear();
        LayoutCombo.Items.Clear();
        _currentFloors = new List<MapFloorDefinition>();
        _currentLayoutId = string.Empty;
        _currentLayoutLabel = string.Empty;
        MapHeaderPanel.Children.Clear();

        if (_selectedMap == null)
        {
            LayoutSelectorPanel.Visibility = Visibility.Collapsed;
            _suppressMapEvents = false;
            AddKv(MapHeaderPanel, "错误", "找不到地图资料：" + mapId, ErrorBrush);
            return;
        }

        MapDefinition map = _selectedMap;
        AddTitle(MapHeaderPanel, $"{map.NameZh}  ·  {map.NameEn}");
        AddKv(MapHeaderPanel, "地图 ID / 别名", $"{map.Id} ｜ {(map.Aliases.Count > 0 ? string.Join("、", map.Aliases) : "无")}");
        AddKv(MapHeaderPanel, "尺寸分类", $"{map.SizeZh}（{map.Size}） ｜ 主方案图层：{map.Floors.Count} ｜ 备用方案：{map.AlternateLayouts.Count} ｜ 总图层/步骤：{map.TotalFloorCount}");
        AddKv(MapHeaderPanel, "版本 / 重制状态", $"适用 v{map.GameVersion} ｜ {(map.Reworked ? "已重制" : "当前未重制")} ｜ {map.ReworkStatus}");
        if (!string.IsNullOrWhiteSpace(map.AtlasVariant))
        {
            AddKv(MapHeaderPanel, "Atlas 资料标注（variant）", map.AtlasVariant);
        }
        if (!string.IsNullOrWhiteSpace(map.MergeVariant))
        {
            AddKv(MapHeaderPanel, "增量资料标注（mergeVariant）", map.MergeVariant);
        }
        if (!string.IsNullOrWhiteSpace(map.AtlasNotes))
        {
            AddKv(MapHeaderPanel, "Atlas 位置说明", map.AtlasNotes, WarningBrush);
        }
        if (map.RequiresLayoutChoice || map.AlternateLayouts.Count > 0)
        {
            string defaultLabel = string.IsNullOrWhiteSpace(map.LayoutLabel) ? "主方案" : map.LayoutLabel;
            string altSummary = string.Join("；", map.AlternateLayouts.Select(alt =>
                $"{alt.LayoutLabel}（{string.Join("/", alt.Floors.Select(f => f.NameZh))}）"));
            AddKv(MapHeaderPanel, "位置方案（需手动切换）",
                $"{1 + map.AlternateLayouts.Count} 套 ｜ 默认：{defaultLabel}；{altSummary} ｜ 离线预览默认展示门厅，仅用于校对；每套仅显示当前方案 7 件",
                WarningBrush);
        }
        if (map.AtlasRestricted)
        {
            AddKv(MapHeaderPanel, "受限版路由", "受限版与普通版独立，禁止套用普通版点位；当前只显示所选方案的 7 件", WarningBrush);
        }
        AddKv(MapHeaderPanel, "坐标精度说明", "Atlas 坐标 accuracy=schematic、gameVerified=false：按区定位的示意图坐标，非实机实测；必须与同包底图配套使用。", WarningBrush);
        AddKv(MapHeaderPanel, "核实状态", map.VerificationStatus, map.VerificationStatus.StartsWith("已", StringComparison.Ordinal) ? OkBrush : WarningBrush);
        if (!string.IsNullOrWhiteSpace(map.Note))
        {
            AddKv(MapHeaderPanel, "说明", map.Note, WarningBrush);
        }

        AddKv(MapHeaderPanel, "资料来源", string.Join("\n", map.Sources));

        bool hasLayouts = map.AlternateLayouts.Count > 0;
        LayoutSelectorPanel.Visibility = hasLayouts ? Visibility.Visible : Visibility.Collapsed;
        if (hasLayouts)
        {
            string defaultLabel = string.IsNullOrWhiteSpace(map.LayoutLabel) ? "主方案" : map.LayoutLabel;
            LayoutCombo.Items.Add(new ComboBoxItem
            {
                Content = $"{defaultLabel}（默认）",
                Tag = "default",
            });
            foreach (MapLayoutDefinition layout in map.AlternateLayouts)
            {
                LayoutCombo.Items.Add(new ComboBoxItem
                {
                    Content = layout.LayoutLabel,
                    Tag = layout.LayoutId,
                });
            }

            LayoutCombo.SelectedIndex = 0;
            _currentLayoutId = string.IsNullOrWhiteSpace(map.LayoutId) ? "default" : map.LayoutId;
            _currentLayoutLabel = defaultLabel;
            _currentFloors = map.Floors;
        }
        else
        {
            _currentLayoutId = "default";
            _currentLayoutLabel = string.Empty;
            _currentFloors = map.Floors;
        }

        PopulateFloorCombo(_currentFloors);
        _suppressMapEvents = false;
        if (FloorCombo.Items.Count > 0)
        {
            FloorCombo.SelectedIndex = 0;
        }
        else
        {
            FloorDetailPanel.Children.Clear();
            CursedListPanel.Children.Clear();
            FloorPreview.SetContent(null, null, _itemsById, 1.0, "当前方案没有可用图层");
        }
    }

    private void OnLayoutSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressMapEvents || _selectedMap == null || LayoutCombo.SelectedItem is not ComboBoxItem { Tag: string layoutTag })
        {
            return;
        }

        MapDefinition map = _selectedMap;
        _suppressMapEvents = true;
        if (layoutTag == "default")
        {
            _currentFloors = map.Floors;
            _currentLayoutId = string.IsNullOrWhiteSpace(map.LayoutId) ? "default" : map.LayoutId;
            _currentLayoutLabel = string.IsNullOrWhiteSpace(map.LayoutLabel) ? "主方案" : map.LayoutLabel;
        }
        else
        {
            MapLayoutDefinition? layout = map.AlternateLayouts.FirstOrDefault(item => string.Equals(item.LayoutId, layoutTag, StringComparison.OrdinalIgnoreCase));
            _currentFloors = layout?.Floors ?? map.Floors;
            _currentLayoutId = layout?.LayoutId ?? "default";
            _currentLayoutLabel = layout?.LayoutLabel ?? string.Empty;
        }

        PopulateFloorCombo(_currentFloors);
        _suppressMapEvents = false;
        if (FloorCombo.Items.Count > 0)
        {
            FloorCombo.SelectedIndex = 0;
        }
        else
        {
            FloorDetailPanel.Children.Clear();
            CursedListPanel.Children.Clear();
            FloorPreview.SetContent(null, null, _itemsById, 1.0, "当前方案没有可用图层");
        }
    }

    private void PopulateFloorCombo(IReadOnlyList<MapFloorDefinition> floors)
    {
        FloorCombo.Items.Clear();
        foreach (MapFloorDefinition floor in floors)
        {
            string label = string.IsNullOrWhiteSpace(floor.NameEn) ? floor.Id : floor.NameEn;
            FloorCombo.Items.Add(new ComboBoxItem
            {
                Content = $"{floor.NameZh}（{label}）",
                Tag = floor.Id,
            });
        }
    }

    private void OnFloorSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressMapEvents || _selectedMap == null || FloorCombo.SelectedItem is not ComboBoxItem { Tag: string floorId })
        {
            return;
        }

        MapFloorDefinition? floor = _currentFloors.FirstOrDefault(f => string.Equals(f.Id, floorId, StringComparison.OrdinalIgnoreCase));
        FloorDetailPanel.Children.Clear();
        CursedListPanel.Children.Clear();
        if (floor == null)
        {
            return;
        }

        string? imagePath = null;
        if (!string.IsNullOrWhiteSpace(floor.Image) && PathSafety.TryResolveUnderRoot(_repository.RootDirectory, floor.Image, out string resolved) && File.Exists(resolved))
        {
            imagePath = resolved;
        }

        FloorPreview.SetContent(
            floor,
            imagePath,
            _itemsById,
            1.0,
            $"底图缺失：{floor.Image}\n请检查 Assets/Atlas 资源包是否完整");

        if (_selectedMap.AlternateLayouts.Count > 0 || _selectedMap.RequiresLayoutChoice)
        {
            AddKv(FloorDetailPanel, "当前位置方案", $"{_currentLayoutLabel}（{_currentLayoutId}） ｜ 本方案 {_currentFloors.Count} 个图层 ｜ 全部方案共 {_selectedMap.TotalFloorCount} 个步骤", WarningBrush);
        }
        AddKv(FloorDetailPanel, "图层", $"{floor.NameZh}（{floor.Id}） ｜ 底图 ID：{floor.BaseImageId} ｜ 底图状态：{(imagePath != null ? "已找到" : "缺失")} ｜ 逻辑尺寸 {floor.Width}×{floor.Height} ｜ 本层点位 {floor.SpawnPoints.Count}");
        AddKv(FloorDetailPanel, "底图路径", string.IsNullOrWhiteSpace(floor.Image) ? "（未填写）" : floor.Image);
        AddKv(FloorDetailPanel, "布局摘要", floor.LayoutSummary);
        if (!string.IsNullOrWhiteSpace(floor.EntranceZh))
        {
            AddKv(FloorDetailPanel, "主要入口位置", floor.EntranceZh);
        }
        if (!string.IsNullOrWhiteSpace(floor.StairsZh))
        {
            AddKv(FloorDetailPanel, "楼梯位置 / 连接", floor.StairsZh);
        }

        if (floor.Zones.Count > 0)
        {
            AddKv(FloorDetailPanel, $"示意分区 zones（{floor.Zones.Count} 项；仅校对，不用于自动判断玩家位置）",
                string.Join("；", floor.Zones.Select(zone => $"{zone.Label}[{string.Join(",", zone.BoundsPx)}]")));
        }

        if (floor.Rooms.Count > 0)
        {
            AddKv(FloorDetailPanel, $"房间名称与位置（{floor.Rooms.Count} 项）", string.Join("\n", floor.Rooms.Select(room =>
                $"• {room.NameZh}（{room.NameEn}）：{room.PositionZh}")));
        }
        else if (floor.Zones.Count == 0)
        {
            AddKv(FloorDetailPanel, "房间名称与位置", "未录入房间/分区列表（待补充）", WarningBrush);
        }

        if (floor.SpawnPoints.Count == 0)
        {
            AddKv(CursedListPanel, "无记录", "该图层当前没有已录入的诅咒物品刷新点（可能是总览图或非重点楼层，请切换其他图层）。", WarningBrush);
            return;
        }

        foreach (SpawnPointDefinition point in floor.SpawnPoints)
        {
            string itemName = _itemsById.TryGetValue(point.ItemId, out CursedItemDefinition? item)
                ? $"{(item.Pin > 0 ? item.Pin + ". " : string.Empty)}{item.NameZh}（{item.NameEn}）"
                : $"{point.ItemNameZh}（{point.ItemNameEn}）";
            bool needsRecalibration = point.NeedsRecalibration ||
                string.Equals(point.CoordinateStatus, "needs_recalibration", StringComparison.OrdinalIgnoreCase);
            bool schematic = string.Equals(point.Accuracy, "schematic", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(point.CoordinateStatus, "schematic", StringComparison.OrdinalIgnoreCase);
            string coords = needsRecalibration
                ? "x=null，y=null（重制/楼层变更后的旧坐标需重新校准，已禁止显示）"
                : point.X.HasValue && point.Y.HasValue
                    ? (schematic
                        ? $"x={point.X.Value:0.#######}，y={point.Y.Value:0.#######}（accuracy=schematic，gameVerified=false；按区定位示意图坐标，非实机实测）"
                        : $"x={point.X.Value:0.#######}，y={point.Y.Value:0.#######}（accuracy={point.Accuracy}，gameVerified={point.GameVerified}）")
                    : "x=null，y=null（未标定，禁止猜测）";
            var card = new Border
            {
                Background = Freeze(new SolidColorBrush(Color.FromRgb(246, 249, 252))),
                BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(214, 222, 232))),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6),
            };
            var panel = new StackPanel();
            card.Child = panel;
            AddKv(panel, "物品", itemName);
            AddKv(panel, "房间 / 具体位置", $"{point.RoomZh}{(string.IsNullOrWhiteSpace(point.RoomEn) ? string.Empty : $"（{point.RoomEn}）")}：{point.SpotZh}");
            if (!string.IsNullOrWhiteSpace(point.LocationZh))
            {
                AddKv(panel, "完整位置（locationZh）", point.LocationZh);
            }
            if (!string.IsNullOrWhiteSpace(point.TipZh) &&
                !string.Equals(point.TipZh, point.LocationZh, StringComparison.Ordinal) &&
                !string.Equals(point.TipZh, point.SpotZh, StringComparison.Ordinal))
            {
                AddKv(panel, "寻找说明", point.TipZh);
            }
            AddKv(panel, "归一化坐标", coords, point.X.HasValue && point.Y.HasValue && !needsRecalibration && !schematic ? OkBrush : WarningBrush);
            AddKv(panel, "Atlas 图钉 / 分区 / 像素", $"pin={point.Pin} ｜ zone={point.Zone} ｜ pixel=({point.PixelX},{point.PixelY}) ｜ accuracy={point.Accuracy} ｜ gameVerified={point.GameVerified}");
            AddKv(panel, "所属底图 ID", string.IsNullOrWhiteSpace(point.BaseImageId) ? "（未填写）" : point.BaseImageId);
            AddKv(panel, "核实状态", point.VerificationStatus);
            CursedListPanel.Children.Add(card);
        }
    }

    private void RenderDiagnostics()
    {
        var sb = new System.Text.StringBuilder();
        DatabaseVersionInfo? v = _repository.VersionInfo;
        sb.AppendLine("【数据库版本】");
        sb.AppendLine($"数据库：{v?.DatabaseName ?? "未注明"}  v{v?.DatabaseVersion ?? "未注明"}");
        sb.AppendLine($"适用游戏版本：v{v?.GameVersion ?? "未注明"}（核实日期 {v?.VerifiedDate ?? "未注明"}，游戏版本核实日期 {v?.GameVersionVerifiedAt ?? "未注明"}）");
        if (!string.IsNullOrWhiteSpace(v?.OfficialLatestVersionCheck))
        {
            sb.AppendLine("官方版本核对：" + v!.OfficialLatestVersionCheck);
        }

        sb.AppendLine();
        sb.AppendLine("【实际载入统计】");
        sb.AppendLine($"鬼魂：{_repository.Ghosts.Count}（已交叉核对 {_repository.Ghosts.Count(g => g.VerificationStatus.StartsWith("已", StringComparison.Ordinal))}，部分核实 {_repository.PartialItems.Count}，未核实 {_repository.UnverifiedItems.Count}）｜ 含扩展字段：{_repository.Ghosts.Count(g => g.HuntThresholds.Count > 0 && !string.IsNullOrWhiteSpace(g.Summary))}");
        sb.AppendLine($"地图：{_repository.Maps.Count}（标准 {_repository.Maps.Count(m => !m.Id.EndsWith("_restricted", StringComparison.OrdinalIgnoreCase))}，限制区域变体 {_repository.Maps.Count(m => m.Id.EndsWith("_restricted", StringComparison.OrdinalIgnoreCase))}）｜ Atlas 资源包已载入：{_repository.AtlasLoaded}");
        int mainFloorLayers = _repository.Maps.Sum(m => m.Floors.Count);
        int alternateFloorLayers = _repository.Maps.Sum(m => m.AlternateLayouts.Sum(l => l.Floors.Count));
        sb.AppendLine($"图层/楼层：{_repository.FloorCount}（主方案 {mainFloorLayers} + 备用方案 {alternateFloorLayers}）｜ 地图底图存在：{_repository.FloorCount - _repository.MissingMapImageCount} ｜ 缺失：{_repository.MissingMapImageCount}");
        int mergedLocationCount = _repository.Maps.SelectMany(m => m.Floors).SelectMany(f => f.SpawnPoints).Count(p => !string.IsNullOrWhiteSpace(p.LocationZh));
        int needsRecalibrationCount = _repository.Maps.SelectMany(m => m.Floors).SelectMany(f => f.SpawnPoints).Count(p => p.NeedsRecalibration || string.Equals(p.CoordinateStatus, "needs_recalibration", StringComparison.OrdinalIgnoreCase));
        sb.AppendLine($"主点位：{_repository.CursedPossessionCount}（有坐标 {_repository.PositionedCursedCount}：示意图坐标 {_repository.SchematicCursedCount}，实机验证 {_repository.GameVerifiedCursedCount}；仅文字/未标定 {_repository.UnpositionedCursedCount}；需重新校准 {needsRecalibrationCount}；含 locationZh {mergedLocationCount}）");
        sb.AppendLine($"备用方案点位：{_repository.AlternateCursedPossessionCount}（褐石高中受限版 left/right 各 7 件；不并入主列表）");
        sb.AppendLine($"证据定义：{_repository.Evidence.Count} ｜ 来源记录：{_repository.Sources.Count} ｜ 数据错误：{_repository.DataIssues.Count} ｜ 数据警告：{_repository.DataWarnings.Count}");

        sb.AppendLine();
        sb.AppendLine("【校验清单】");
        foreach (DatabaseCheck check in _repository.Checks)
        {
            string mark = check.Passed ? "[通过]" : check.IsWarning ? "[警告]" : "[失败]";
            sb.AppendLine($"{mark} {check.Name}：{check.Detail}");
        }

        sb.AppendLine();
        sb.AppendLine($"【数据错误（{_repository.DataIssues.Count}）】");
        if (_repository.DataIssues.Count == 0)
        {
            sb.AppendLine("无");
        }
        else
        {
            foreach (string issue in _repository.DataIssues) sb.AppendLine("• " + issue);
        }

        sb.AppendLine();
        sb.AppendLine($"【数据警告（{_repository.DataWarnings.Count}）】");
        if (_repository.DataWarnings.Count == 0)
        {
            sb.AppendLine("无");
        }
        else
        {
            foreach (string warning in _repository.DataWarnings.Take(80)) sb.AppendLine("• " + warning);
            if (_repository.DataWarnings.Count > 80) sb.AppendLine($"…另有 {_repository.DataWarnings.Count - 80} 条警告未展开");
        }

        sb.AppendLine();
        sb.AppendLine("【数据库来源（Data/sources.json）】");
        foreach (SourceEntry source in _repository.Sources)
        {
            sb.AppendLine($"• [{source.Kind}] {source.Title}");
            sb.AppendLine($"  {source.Url}");
            if (!string.IsNullOrWhiteSpace(source.License)) sb.AppendLine($"  许可/说明：{source.License}");
            if (!string.IsNullOrWhiteSpace(source.Usage)) sb.AppendLine($"  用途：{source.Usage}");
        }

        DiagnosticsText.Text = sb.ToString();
    }

    private static void AddTitle(Panel panel, string text)
    {
        panel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 22,
            FontWeight = FontWeights.Bold,
            Foreground = LabelBrush,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
        });
    }

    private static void AddSection(Panel panel, string title)
    {
        panel.Children.Add(new Border
        {
            Background = Freeze(new SolidColorBrush(Color.FromRgb(232, 241, 249))),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 12, 0, 6),
            Child = new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = LabelBrush,
            },
        });
    }

    private static void AddKv(Panel panel, string label, string value, Brush? valueBrush = null)
    {
        var block = new StackPanel { Margin = new Thickness(0, 0, 0, 7) };
        block.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = MutedBrush,
        });
        block.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(value) ? "（空）" : value,
            FontSize = 13,
            Foreground = valueBrush ?? ValueBrush,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 19,
        });
        panel.Children.Add(block);
    }

    private static string FormatSpeed(double? value) => value.HasValue ? value.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " m/s" : "null";

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
