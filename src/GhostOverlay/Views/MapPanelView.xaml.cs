using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay.Views;

/// <summary>
/// 纸面“调查手册”地图面板内容（390×362 设计单位，由外层 Viewbox 适配物理像素）：
/// - 左侧地图（Atlas 透明底图 + displayX/Y 圆号与引线），右侧固定点图例（pin 升序）；
/// - 点击图例或圈号联动高亮并展示 roomZh 与 detail；点击图例自动切到所属楼层；
/// - 榜单仅按选定的方案/楼层读取 Atlas spawns，是唯一绘制源；不叠加 Data 主点位。
/// </summary>
public partial class MapPanelView : UserControl
{
    private static readonly Brush InkBrush = Freeze("#24180E");
    private static readonly Brush MarkBrush = Freeze("#801C13");
    private static readonly Color MarkColor = Color.FromRgb(0x80, 0x1C, 0x13);
    private static readonly Brush RuleBrush = Freeze("#9247321F");
    private static readonly Brush PinPaperBrush = Freeze("#E6CFA8");
    private static readonly Brush SelectedRowBrush = Freeze("#1F801C13");
    private static readonly Brush SelectedBadgeTextBrush = Freeze("#F6E9D0");
    private static readonly Brush TransparentBrush = Brushes.Transparent;

    private readonly Dictionary<string, CursedItemDefinition> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LegendRowVisuals> _legendRows = new(StringComparer.OrdinalIgnoreCase);
    private GameDataRepository? _repository;
    private QuerySession? _session;
    private bool _updating;
    private string? _renderedStructureKey;
    private string? _renderedSelectionKey;
    private string? _renderedViewportKey;

    private sealed class LegendRowVisuals
    {
        public required Button Button { get; init; }

        public required Border Content { get; init; }

        public required Border Badge { get; init; }

        public required TextBlock BadgeText { get; init; }

        public required TextBlock NameText { get; init; }

        public required StackPanel DetailPanel { get; init; }
    }

    public MapPanelView()
    {
        InitializeComponent();
        PlanView.ViewportChanged += OnPlanViewViewportChanged;
        PlanView.PinClicked += OnPlanViewPinClicked;
    }

    internal event EventHandler? StateChanged;

    internal void Bind(GameDataRepository repository, QuerySession session)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(session);
        _repository = repository;
        _session = session;
        _items.Clear();
        foreach (CursedItemDefinition item in repository.Items)
        {
            _items[item.Id] = item;
        }

        _updating = true;
        try
        {
            MapPicker.ItemsSource = repository.Maps
                .Select(map => new MapChoice(map))
                .ToList();
        }
        finally
        {
            _updating = false;
        }

        RefreshFromState();
    }

    internal void RefreshFromState()
    {
        RenderAll();
    }

    internal void SetInteractive(bool interactive)
    {
        PlanView.IsInteractive = interactive;
    }

    internal void SelectPointFromPlanForTest(SpawnPointDefinition point) => OnPlanViewPinClicked(null, point);

    internal void SelectLayoutById(string layoutId)
    {
        if (_session == null || string.IsNullOrWhiteSpace(layoutId))
        {
            return;
        }

        _session.SelectLayout(layoutId, 0);
        RenderAll();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string BuildViewportKey(MapRoundState state, bool pending) =>
        pending
            ? "pending"
            : string.Join("|",
                state.Zoom.ToString("0.####", CultureInfo.InvariantCulture),
                state.PanX.ToString("0.###", CultureInfo.InvariantCulture),
                state.PanY.ToString("0.###", CultureInfo.InvariantCulture));

    private void RenderAll()
    {
        if (_repository == null || _session == null)
        {
            return;
        }

        MapRoundState state = _session.Map;
        MapDefinition? map = _repository.FindMap(state.MapId);
        if (map == null)
        {
            const string emptyKey = "<none>";
            if (string.Equals(_renderedStructureKey, emptyKey, StringComparison.Ordinal) &&
                _renderedSelectionKey == null && _renderedViewportKey == null)
            {
                return;
            }

            _updating = true;
            try
            {
                SyncMapPickerSelection(null);
                LayoutBar.Visibility = Visibility.Collapsed;
                PendingLayoutOverlay.Visibility = Visibility.Collapsed;
                EmptyFloorHint.Visibility = Visibility.Collapsed;
                PlanView.SetScene(null, null, _items, 1.0, 0, 0, null, showPins: false, "尚未选择本局地图");
                ZoomText.Text = "100%";
                SetZoomControlsEnabled(false);
                LegendHeaderText.Text = "固定点图例";
                LegendColumnLeft.Children.Clear();
                LegendColumnRight.Children.Clear();
                _legendRows.Clear();
                AddLegendHint(LegendColumnLeft, "选择地图后显示固定候选位置（不推断本局物品）。");
                _renderedStructureKey = emptyKey;
                _renderedSelectionKey = null;
                _renderedViewportKey = null;
            }
            finally
            {
                _updating = false;
            }

            return;
        }

        bool hasSchemes = map.AlternateLayouts.Count > 0;
        bool pending = RequiresLayoutChoice(map) && !state.IsLayoutChosen;
        List<MapFloorDefinition> floors;
        string layoutLabel;
        if (!hasSchemes)
        {
            floors = map.Floors;
            layoutLabel = string.Empty;
        }
        else if (pending)
        {
            floors = map.Floors;
            layoutLabel = string.Empty;
        }
        else
        {
            (floors, layoutLabel) = ResolveSelectedLayout(map, state);
        }

        if (floors.Count == 0)
        {
            if (string.Equals(_renderedStructureKey, "<nofloors>", StringComparison.Ordinal))
            {
                return;
            }

            PlanView.SetScene(null, null, _items, 1.0, 0, 0, null, showPins: false, "当前方案没有可用图层");
            _legendRows.Clear();
            _renderedStructureKey = "<nofloors>";
            _renderedSelectionKey = null;
            _renderedViewportKey = null;
            return;
        }

        int floorIndex = pending ? 0 : Math.Clamp(state.FloorIndex, 0, floors.Count - 1);
        if (!pending && state.FloorIndex != floorIndex)
        {
            state.FloorIndex = floorIndex;
        }

        MapFloorDefinition currentFloor = floors[floorIndex];
        string? imageFullPath = null;
        if (!string.IsNullOrWhiteSpace(currentFloor.Image) &&
            _repository.TryResolveAssetPath(currentFloor.Image, out string resolved) &&
            File.Exists(resolved))
        {
            imageFullPath = resolved;
        }

        string structureKey = string.Join("|",
            map.Id,
            state.LayoutId ?? string.Empty,
            state.IsLayoutChosen,
            pending,
            floorIndex,
            currentFloor.Id,
            imageFullPath ?? string.Empty);
        string selectionKey = pending
            ? string.Empty
            : (state.SelectedPointId ?? string.Empty) + "|" + (state.ExpandedPointId ?? string.Empty);
        string viewportKey = BuildViewportKey(state, pending);

        bool structureChanged = !string.Equals(_renderedStructureKey, structureKey, StringComparison.Ordinal);
        bool selectionChanged = !string.Equals(_renderedSelectionKey, selectionKey, StringComparison.Ordinal);
        bool viewportChanged = !string.Equals(_renderedViewportKey, viewportKey, StringComparison.Ordinal);
        if (!structureChanged && !selectionChanged && !viewportChanged)
        {
            return;
        }

        _updating = true;
        try
        {
            if (structureChanged)
            {
                SyncMapPickerSelection(map);
                LayoutBar.Visibility = hasSchemes ? Visibility.Visible : Visibility.Collapsed;
                BuildSchemeButtons(map, state);
                RebuildPendingSchemeButtons(map, state);
                BuildFloorButtons(map, floors, floorIndex, pending);

                PendingLayoutOverlay.Visibility = pending ? Visibility.Visible : Visibility.Collapsed;
                EmptyFloorHint.Visibility = !pending && currentFloor.SpawnPoints.Count == 0 && !FieldNotes.For(currentFloor).Any() ? Visibility.Visible : Visibility.Collapsed;
                EmptyFloorHintText.Text = "本层无固定候选点";
                if (pending)
                {
                    PendingLayoutHint.Text = "正门能进就选正门。否则按能进的侧门选左梯或右梯。";
                }

                RenderLegend(map, state, floors, currentFloor, layoutLabel, pending, hasSchemes);
                PlanView.SetScene(
                    currentFloor,
                    imageFullPath,
                    _items,
                    pending ? 1.0 : state.Zoom,
                    pending ? 0.0 : state.PanX,
                    pending ? 0.0 : state.PanY,
                    pending ? null : state.SelectedPointId,
                    showPins: !pending,
                    pending ? "请选择入口方案" : "本层无固定候选点");
                ZoomText.Text = $"{Math.Round((pending ? 1.0 : state.Zoom) * 100.0):0}%";
                SetZoomControlsEnabled(!pending);
            }
            else
            {
                if (selectionChanged)
                {
                    // 仅选中/展开项变化：更新图上高亮与图例行，不重建按钮/图例集合、不重新加载图片。
                    PlanView.SetSelectedPoint(pending ? null : state.SelectedPointId);
                    UpdateLegendSelection(state);
                }

                if (viewportChanged)
                {
                    PlanView.SetScene(
                        currentFloor,
                        imageFullPath,
                        _items,
                        pending ? 1.0 : state.Zoom,
                        pending ? 0.0 : state.PanX,
                        pending ? 0.0 : state.PanY,
                        pending ? null : state.SelectedPointId,
                        showPins: !pending,
                        pending ? "请选择入口方案" : "本层无固定候选点");
                    ZoomText.Text = $"{Math.Round((pending ? 1.0 : state.Zoom) * 100.0):0}%";
                    SetZoomControlsEnabled(!pending);
                }
            }

            _renderedStructureKey = structureKey;
            _renderedSelectionKey = selectionKey;
            _renderedViewportKey = viewportKey;
            if (!pending && !string.IsNullOrWhiteSpace(state.SelectedPointId))
            {
                ScrollSelectedLegendIntoView(state.SelectedPointId);
            }
        }
        finally
        {
            _updating = false;
        }
    }

    private static bool RequiresLayoutChoice(MapDefinition map) =>
        map.RequiresLayoutChoice && map.AlternateLayouts.Count > 0;

    private static (List<MapFloorDefinition> Floors, string Label) ResolveSelectedLayout(MapDefinition map, MapRoundState state)
    {
        if (!state.IsLayoutChosen)
        {
            return (map.Floors, string.IsNullOrWhiteSpace(map.LayoutLabel) ? "默认方案" : map.LayoutLabel);
        }

        string selectedId = state.LayoutId ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(selectedId) &&
            !string.Equals(selectedId, "default", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(selectedId, map.LayoutId, StringComparison.OrdinalIgnoreCase))
        {
            MapLayoutDefinition? alt = map.AlternateLayouts.FirstOrDefault(l => string.Equals(l.LayoutId, selectedId, StringComparison.OrdinalIgnoreCase));
            if (alt != null)
            {
                return (alt.Floors, string.IsNullOrWhiteSpace(alt.LayoutLabel) ? "备用方案" : alt.LayoutLabel);
            }
        }

        return (map.Floors, string.IsNullOrWhiteSpace(map.LayoutLabel) ? "默认方案" : map.LayoutLabel);
    }

    private void BuildSchemeButtons(MapDefinition map, MapRoundState state)
    {
        LayoutButtonsPanel.Children.Clear();
        if (map.AlternateLayouts.Count == 0)
        {
            return;
        }

        foreach ((string id, string label) in EnumerateLayouts(map))
        {
            bool active = state.IsLayoutChosen &&
                          string.Equals(state.LayoutId ?? map.LayoutId, id, StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Content = label,
                Tag = id,
                Style = (Style)FindResource("ChoiceButton"),
            };
            ApplyChoiceState(button, active);
            button.Click += OnLayoutButtonClick;
            LayoutButtonsPanel.Children.Add(button);
        }
    }

    private void RebuildPendingSchemeButtons(MapDefinition map, MapRoundState state)
    {
        PendingSchemeButtonsPanel.Children.Clear();
        if (!RequiresLayoutChoice(map) || state.IsLayoutChosen)
        {
            return;
        }

        PendingLayoutTitle.Text = "请选择本局入口方案";
        foreach ((string id, string label) in EnumerateLayouts(map))
        {
            var button = new Button
            {
                Content = label,
                Tag = id,
                Style = (Style)FindResource("ChoiceButton"),
                Padding = new Thickness(8, 3, 8, 3),
                FontSize = 11,
            };
            button.Click += OnLayoutButtonClick;
            PendingSchemeButtonsPanel.Children.Add(button);
        }
    }

    private static IEnumerable<(string Id, string Label)> EnumerateLayouts(MapDefinition map)
    {
        yield return (string.IsNullOrWhiteSpace(map.LayoutId) ? "default" : map.LayoutId,
            string.IsNullOrWhiteSpace(map.LayoutLabel) ? "默认方案" : map.LayoutLabel);
        foreach (MapLayoutDefinition layout in map.AlternateLayouts)
        {
            yield return (layout.LayoutId, string.IsNullOrWhiteSpace(layout.LayoutLabel) ? layout.LayoutId : layout.LayoutLabel);
        }
    }

    private void BuildFloorButtons(MapDefinition map, IReadOnlyList<MapFloorDefinition> floors, int floorIndex, bool pending)
    {
        FloorButtonsPanel.Children.Clear();
        if (pending)
        {
            return;
        }

        for (int i = 0; i < floors.Count; i++)
        {
            int index = i;
            var button = new Button
            {
                Content = FloorDisplayName(map, floors[i]),
                Tag = i,
                Style = (Style)FindResource("ChoiceButton"),
                Margin = new Thickness(0, 0, 2, 0),
                Padding = new Thickness(4, 1, 4, 1),
                FontWeight = i == floorIndex ? FontWeights.Bold : FontWeights.Normal,
            };
            ApplyChoiceState(button, i == floorIndex);
            button.Click += (_, _) => SelectFloor(index);
            FloorButtonsPanel.Children.Add(button);
        }
    }

    /// <summary>界面只显示中文楼层名；普通版褐石高中首个门厅放大层明确标注“正门”。</summary>
    private static string FloorDisplayName(MapDefinition map, MapFloorDefinition floor)
    {
        if (string.Equals(map.Id, "brownstone_high_school", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(floor.Id, "F1", StringComparison.OrdinalIgnoreCase))
        {
            return "正门 · " + floor.NameZh;
        }

        if (string.Equals(map.Id, "brownstone_high_school_restricted", StringComparison.OrdinalIgnoreCase))
        {
            int split = floor.NameZh.IndexOf('·');
            return split > 0 ? floor.NameZh[..split].Trim() : floor.NameZh;
        }

        return floor.NameZh;
    }

    private void SelectFloor(int index)
    {
        if (_repository == null || _session == null)
        {
            return;
        }

        MapDefinition? map = _repository.FindMap(_session.Map.MapId);
        if (map == null || !_session.Map.IsLayoutChosen)
        {
            return;
        }

        (List<MapFloorDefinition> floors, _) = map.AlternateLayouts.Count > 0
            ? ResolveSelectedLayout(map, _session.Map)
            : (map.Floors, string.Empty);
        _session.SetFloor(index, floors.Count);
        RenderAll();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyChoiceState(Button button, bool active)
    {
        button.Background = active ? Freeze("#26E6CFA8") : TransparentBrush;
        button.BorderBrush = active ? MarkBrush : RuleBrush;
        button.Foreground = active ? MarkBrush : InkBrush;
    }

    private void RenderLegend(
        MapDefinition map,
        MapRoundState state,
        IReadOnlyList<MapFloorDefinition> floors,
        MapFloorDefinition currentFloor,
        string layoutLabel,
        bool pending,
        bool hasSchemes)
    {
        LegendColumnLeft.Children.Clear();
        LegendColumnRight.Children.Clear();
        _legendRows.Clear();

        if (pending)
        {
            LegendHeaderText.Text = "固定点 · 待选入口";
            AddLegendHint(LegendColumnLeft, "先选择入口方案；选定后只列出该方案 7 件固定候选位置。");
            return;
        }

        List<SpawnPointDefinition> points = floors
            .SelectMany(f => f.SpawnPoints)
            .OrderBy(p => p.Pin)
            .ThenBy(p => p.ItemNameZh, StringComparer.Ordinal)
            .ToList();
        string prefix = hasSchemes ? layoutLabel : map.NameZh;
        LegendHeaderText.Text = $"{prefix} · {points.Count} 件（本层 {currentFloor.SpawnPoints.Count}）";

        if (points.Count == 0)
        {
            AddLegendHint(LegendColumnLeft, "当前地图没有固定候选点；只展示公开可能位置。");
            return;
        }

        foreach (var n in FieldNotes.For(currentFloor))
        {
            string label = n.glyph switch { "钥" => "钥", _ => $"{n.glyph}·待验证" };
            AddLegendHint(LegendColumnLeft, $"【{label}】{n.title}  {n.detail}");
        }
        foreach (SpawnPointDefinition point in points)
        {
            LegendColumnLeft.Children.Add(CreateLegendRow(map, point, floors, state));
        }
    }

    private void UpdateLegendSelection(MapRoundState state)
    {
        foreach ((string pointId, LegendRowVisuals row) in _legendRows)
        {
            bool selected = string.Equals(state.SelectedPointId, pointId, StringComparison.OrdinalIgnoreCase);
            bool showDetail = selected || string.Equals(state.ExpandedPointId, pointId, StringComparison.OrdinalIgnoreCase);
            row.Content.Background = selected ? SelectedRowBrush : TransparentBrush;
            row.Content.BorderBrush = selected ? MarkBrush : TransparentBrush;
            row.Content.BorderThickness = new Thickness(selected ? 2 : 0, 0, 0, 0);
            row.Content.Padding = new Thickness(selected ? 4 : 0, 2, 2, 2);
            row.Badge.Background = selected ? MarkBrush : PinPaperBrush;
            row.BadgeText.Foreground = selected ? SelectedBadgeTextBrush : MarkBrush;
            row.NameText.Foreground = selected ? MarkBrush : InkBrush;
            row.NameText.FontWeight = selected ? FontWeights.Bold : FontWeights.Normal;
            row.DetailPanel.Visibility = showDetail ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private FrameworkElement CreateLegendRow(
        MapDefinition map,
        SpawnPointDefinition point,
        IReadOnlyList<MapFloorDefinition> floors,
        MapRoundState state)
    {
        bool selected = string.Equals(state.SelectedPointId, point.Id, StringComparison.OrdinalIgnoreCase);
        bool showDetail = selected || string.Equals(state.ExpandedPointId, point.Id, StringComparison.OrdinalIgnoreCase);
        ItemFor(point, out CursedItemDefinition? item, out Color _, out string badgeText);

        MapFloorDefinition? floorForPoint = floors.FirstOrDefault(f => string.Equals(f.Id, point.FloorId, StringComparison.OrdinalIgnoreCase));
        string floorName = floorForPoint != null ? FloorDisplayName(map, floorForPoint) : string.Empty;
        string room = !string.IsNullOrWhiteSpace(point.RoomZh) ? point.RoomZh.Trim() : point.AreaZh?.Trim() ?? string.Empty;
        string detail = !string.IsNullOrWhiteSpace(point.Detail) ? point.Detail.Trim() : string.Empty;
        if (detail.Length == 0)
        {
            detail = !string.IsNullOrWhiteSpace(point.LocationZh) ? point.LocationZh.Trim() : point.SpotZh?.Trim() ?? string.Empty;
        }

        var content = new Border
        {
            Background = selected ? SelectedRowBrush : TransparentBrush,
            BorderBrush = selected ? MarkBrush : TransparentBrush,
            BorderThickness = new Thickness(selected ? 2 : 0, 0, 0, 0),
            Padding = new Thickness(selected ? 4 : 0, 2, 2, 2),
            Margin = new Thickness(0, 0, 0, 1),
        };

        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var badgeTextBlock = new TextBlock
        {
            Text = badgeText,
            Foreground = selected ? SelectedBadgeTextBrush : MarkBrush,
            FontFamily = new FontFamily("SimSun, Microsoft YaHei UI"),
            FontWeight = FontWeights.Bold,
            FontSize = 11.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var badge = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            Background = selected ? MarkBrush : PinPaperBrush,
            BorderBrush = MarkBrush,
            BorderThickness = new Thickness(1.2),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 0, 5, 0),
            Child = badgeTextBlock,
        };
        Grid.SetColumn(badge, 0);
        top.Children.Add(badge);

        var textStack = new StackPanel();
        string itemName = item?.NameZh ?? point.ItemNameZh;
        var nameText = new TextBlock
        {
            Text = itemName,
            Foreground = selected ? MarkBrush : InkBrush,
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
            FontWeight = selected ? FontWeights.Bold : FontWeights.Normal,
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
        };
        textStack.Children.Add(nameText);

        var detailPanel = new StackPanel
        {
            Visibility = showDetail ? Visibility.Visible : Visibility.Collapsed,
        };
        string roomLine = string.Join(" · ", new[] { floorName, room }.Where(s => !string.IsNullOrWhiteSpace(s)));
        detailPanel.Children.Add(new TextBlock
        {
            Text = roomLine.Length > 0 ? roomLine : "位置",
            Foreground = MarkBrush,
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
            FontWeight = FontWeights.Bold,
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0),
        });
        if (detail.Length > 0)
        {
            detailPanel.Children.Add(new TextBlock
            {
                Text = detail,
                Foreground = InkBrush,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 10,
                LineHeight = 13.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 1, 0, 0),
            });
        }

        textStack.Children.Add(detailPanel);
        Grid.SetColumn(textStack, 1);
        top.Children.Add(textStack);
        content.Child = top;

        var button = new Button
        {
            Content = content,
            Tag = point,
            Style = (Style)FindResource("LegendButton"),
            ToolTip = $"{itemName} · 点击联动高亮并显示房间与说明",
        };
        button.Click += OnLegendButtonClick;
        _legendRows[point.Id] = new LegendRowVisuals
        {
            Button = button,
            Content = content,
            Badge = badge,
            BadgeText = badgeTextBlock,
            NameText = nameText,
            DetailPanel = detailPanel,
        };
        return button;
    }

    private void AddLegendHint(Panel panel, string text)
    {
        panel.Children.Add(new TextBlock
        {
            Text = text,
            Foreground = InkBrush,
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 15,
        });
    }

    private void SyncMapPickerSelection(MapDefinition? map)
    {
        if (MapPicker.ItemsSource is not IEnumerable<MapChoice> choices)
        {
            return;
        }

        MapChoice? match = map == null
            ? null
            : choices.FirstOrDefault(c => string.Equals(c.Map.Id, map.Id, StringComparison.OrdinalIgnoreCase));
        if (!ReferenceEquals(MapPicker.SelectedItem, match))
        {
            MapPicker.SelectedItem = match;
        }
    }

    private void SetZoomControlsEnabled(bool enabled)
    {
        ZoomInButton.IsEnabled = enabled;
        ZoomOutButton.IsEnabled = enabled;
        ResetViewButton.IsEnabled = enabled;
    }

    private void OnMapPickerChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || _session == null || MapPicker.SelectedItem is not MapChoice choice)
        {
            return;
        }

        if (string.Equals(_session.Map.MapId, choice.Map.Id, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _session.StartOrUpdateMap(choice.Map);
        RenderAll();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnLayoutButtonClick(object sender, RoutedEventArgs e)
    {
        if (_session == null || sender is not Button { Tag: string layoutId })
        {
            return;
        }

        SelectLayoutById(layoutId);
    }

    private void OnLegendButtonClick(object sender, RoutedEventArgs e)
    {
        if (_repository == null || _session == null || sender is not Button { Tag: SpawnPointDefinition point })
        {
            return;
        }

        MapRoundState state = _session.Map;
        state.SelectedPointId = point.Id;
        state.ExpandedPointId = point.Id;
        SwitchToPointFloor(point);

        RenderAll();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPlanViewPinClicked(object? sender, SpawnPointDefinition point)
    {
        if (_repository == null || _session == null)
        {
            return;
        }

        MapRoundState state = _session.Map;
        state.SelectedPointId = point.Id;
        state.ExpandedPointId = point.Id;
        SwitchToPointFloor(point);

        RenderAll();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SwitchToPointFloor(SpawnPointDefinition point)
    {
        if (_repository == null || _session == null)
        {
            return;
        }

        MapRoundState state = _session.Map;
        MapDefinition? map = _repository.FindMap(state.MapId);
        if (map == null)
        {
            return;
        }

        List<MapFloorDefinition> floors = map.AlternateLayouts.Count > 0
            ? (state.IsLayoutChosen ? ResolveSelectedLayout(map, state).Floors : map.Floors)
            : map.Floors;
        int floorIndex = floors.FindIndex(f => string.Equals(f.Id, point.FloorId, StringComparison.OrdinalIgnoreCase));
        if (floorIndex >= 0 && state.FloorIndex != floorIndex) { state.Zoom = 1; state.PanX = state.PanY = 0; }
        if (floorIndex >= 0)
        {
            state.FloorIndex = floorIndex;
        }
    }

    private void ScrollSelectedLegendIntoView(string pointId)
    {
        Button? button = LegendColumnLeft.Children.OfType<Button>()
            .FirstOrDefault(b => b.Tag is SpawnPointDefinition p && string.Equals(p.Id, pointId, StringComparison.OrdinalIgnoreCase));
        if (button == null)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                button.BringIntoView();
            }
            catch
            {
                // 离屏/未布局阶段滚动失败不影响状态。
            }
        }), DispatcherPriority.Loaded);
    }

    private void OnPlanViewViewportChanged(object? sender, EventArgs e)
    {
        if (_session == null || _updating)
        {
            return;
        }

        _session.Map.Zoom = PlanView.Zoom;
        _session.Map.PanX = PlanView.PanX;
        _session.Map.PanY = PlanView.PanY;
        _renderedViewportKey = BuildViewportKey(_session.Map, pending: false);
        ZoomText.Text = $"{Math.Round(PlanView.Zoom * 100.0):0}%";
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => PlanView.ZoomBy(1.2);

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => PlanView.ZoomBy(1.0 / 1.2);

    private void OnResetViewClick(object sender, RoutedEventArgs e) => PlanView.ResetViewport();

    private void ItemFor(SpawnPointDefinition point, out CursedItemDefinition? item, out Color color, out string badgeText)
    {
        _ = _items.TryGetValue(point.ItemId, out item);
        color = MarkColor;
        int pin = point.Pin > 0 ? point.Pin : item?.Pin ?? 0;
        badgeText = pin > 0 ? pin.ToString() : item?.Glyph ?? "?";
    }

    private sealed record MapChoice(MapDefinition Map)
    {
        public string Display => Map.NameZh;

        public override string ToString() => Display;
    }

    private static Brush Freeze(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
