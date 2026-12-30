using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GhostOverlay.Interop;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay;

/// <summary>
/// F7 交互式鬼魂查询面板：七项证据“确认 / 排除 / 未处理”三态、候选数量、三列日志顺序鬼魂格
/// （未命中置灰，可切换仅看候选）与同窗中文速查短卡。全部本局查询状态保存在外部 GhostQueryState，
/// 窗口关闭/失焦/暂停/缩放/切换地图均不清空；只有“重置筛选”、结束调查或退出程序才清空相应内容。
/// </summary>
public partial class GhostQueryWindow : Window
{
    private static readonly Brush TextBrush = SolidBrush("#24180E");
    private static readonly Brush MutedBrush = SolidBrush("#6B4A32");
    private static readonly Brush MarkBrush = SolidBrush("#801C13");
    private static readonly Brush ConfirmBg = SolidBrush("#1F801C13");
    private static readonly Brush ConfirmBorder = SolidBrush("#CC801C13");
    private static readonly Brush ConfirmText = SolidBrush("#801C13");
    private static readonly Brush ExcludedBg = SolidBrush("#129A3A2E");
    private static readonly Brush ExcludedBorder = SolidBrush("#559A3A2E");
    private static readonly Brush ExcludedText = SolidBrush("#8A6A55");
    private static readonly Brush UnknownBg = Brushes.Transparent;
    private static readonly Brush UnknownBorder = Brushes.Transparent;
    private static readonly Brush UnknownText = SolidBrush("#24180E");
    private static readonly Brush CandidateBg = Brushes.Transparent;
    private static readonly Brush NonCandidateBg = Brushes.Transparent;
    private static readonly Brush SelectedCellBg = SolidBrush("#1F801C13");
    private static readonly Brush NonCandidateText = SolidBrush("#9B8068");
    private static readonly Brush TransparentBrush = Brushes.Transparent;
    private static readonly Brush MarkUnderline = SolidBrush("#801C13");

    private readonly GameDataRepository _repository;
    private readonly GhostQueryState _state;
    private readonly Action? _onEndSurvey;
    private readonly Action? _onRequestClose;
    private readonly Action? _onRequestSettings;
    private readonly bool _focusSearchOnShow;
    private readonly List<GhostEntry> _allGhosts;
    private readonly Dictionary<string, GhostEntry> _ghostsById;
    private readonly Dictionary<string, (Button Button, TextBlock Text)> _evidenceButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Button> _logButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EvidenceMark> _renderedEvidenceMarks = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _candidateIds = new();
    private readonly List<GhostEntry> _candidateEntries = new();
    private readonly HashSet<string> _candidateSet = new(StringComparer.OrdinalIgnoreCase);
    private readonly PanelDragController _dragController;
    private bool _updating;
    private bool _suppressCardScrollTracking;
    private bool _pendingCardScrollRestore;
    private bool _scrollRestoreQueued;
    private int _scrollRestoreGeneration;
    private string? _lastRenderedGhostId;
    private string? _lastRefreshSignature;
    private string? _lastCardRenderKey;
    private double _appliedScalePercent = double.NaN;

    internal GhostQueryWindow(GameDataRepository repository, Action? onEndSurvey = null)
        : this(repository, new GhostQueryState(), onEndSurvey, null, null, standaloneMode: true)
    {
    }

    internal GhostQueryWindow(
        GameDataRepository repository,
        GhostQueryState state,
        Action? onEndSurvey = null,
        Action? onRequestClose = null,
        Action? onRequestSettings = null,
        bool standaloneMode = false,
        Action<PanelDock.Anchor>? onDragCommitted = null,
        Action? onResetAnchorRequested = null,
        Func<PanelDock.Box?>? clientProvider = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(state);
        _repository = repository;
        _state = state;
        _onEndSurvey = onEndSurvey;
        _onRequestClose = onRequestClose;
        _onRequestSettings = onRequestSettings;
        _focusSearchOnShow = standaloneMode;

        // 日志顺序：按游戏原生日志的英文名字母序（Aswang → Yurei），界面只显示中文名。
        _allGhosts = repository.Ghosts
            .OrderBy(ghost => ghost.NameEn, StringComparer.OrdinalIgnoreCase)
            .ThenBy(ghost => ghost.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _ghostsById = _allGhosts.ToDictionary(ghost => ghost.Id, StringComparer.OrdinalIgnoreCase);

        InitializeComponent();
        // 每次 F7 显示都必须取得真实的前台/鼠标交互焦点（不能沿用 ShowActivated=False 的被动显示）。
        ShowActivated = true;
        Cursor = Cursors.Arrow;
        GhostCard.DetailsExpansionChanged += OnCardDetailsExpansionChanged;
        _dragController = new PanelDragController(
            this,
            TitleBar,
            DragHandle,
            clientProvider ?? (() => null),
            onDragCommitted ?? (_ => { }),
            onResetAnchorRequested ?? (() => { }));
        BuildEvidenceButtons();
        BuildLogButtons();
        SyncControlsFromState();
        ApplyUiMetrics(UiScale.DefaultPercent);
        // 重开窗口时已选鬼魂来自外部会话，不应被误判为“切换鬼魂”而清空已保存的滚动位置。
        _lastRenderedGhostId = state.SelectedGhostId;
        RefreshAll();

        Loaded += (_, _) =>
        {
            ScrollSelectedGhostIntoView();
            RestoreCardScrollOffsetFromState();
            if (_focusSearchOnShow)
            {
                SearchBox.Focus();
                Keyboard.Focus(SearchBox);
            }
        };
    }

    /// <summary>显式 F7/托盘/独立模式打开时调用：把本窗口带到前台、取得焦点并解除游戏光标裁剪。</summary>
    internal bool ActivateForInteraction()
    {
        if (!IsVisible)
        {
            return false;
        }

        return WindowFocusService.TryActivateWindow(this, releaseCursorClip: true);
    }

    internal void CancelDragPending() => _dragController.CancelPendingDrag();

    /// <summary>面板被宿主隐藏时调用：使排队中的滚动恢复/延迟任务失效，避免隐藏后覆盖状态。</summary>
    internal void OnHiddenFromHost()
    {
        _scrollRestoreGeneration++;
        _scrollRestoreQueued = false;
        _pendingCardScrollRestore = false;
    }

    /// <summary>窗口重新显示后恢复选中项可见性与详情滚动位置（不依赖 Loaded 事件）。</summary>
    internal void RestoreViewAfterShow()
    {
        ScrollSelectedGhostIntoView();
        if (!string.IsNullOrWhiteSpace(_state.SelectedGhostId))
        {
            _pendingCardScrollRestore = true;
            QueueRestoreCardScrollOffset();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        // 关闭时释放可能残留的鼠标捕获，避免影响游戏鼠标。
        _scrollRestoreGeneration++;
        _scrollRestoreQueued = false;
        _dragController.Dispose();
        try
        {
            Mouse.Capture(null);
        }
        catch
        {
        }

        GhostCard.DetailsExpansionChanged -= OnCardDetailsExpansionChanged;
        base.OnClosed(e);
    }

    internal GhostQueryState State => _state;

    public string? SelectedGhostId => _state.SelectedGhostId;

    public int CandidateCount => _candidateIds.Count;

    public IReadOnlyList<string> CandidateGhostIds => _candidateIds.ToList();

    public int SelectedEvidenceCount => _state.ConfirmedCount;

    public int ExcludedEvidenceCount => _state.ExcludedEvidenceCount;

    public int ExcludedGhostCount => _state.ExcludedGhostIds.Count;

    public IReadOnlyList<string> GhostLogOrderIds => _allGhosts.Select(ghost => ghost.Id).ToList();

    internal void ApplyUiMetrics(double scalePercent)
    {
        if (double.IsFinite(_appliedScalePercent) && Math.Abs(_appliedScalePercent - scalePercent) < 0.0001)
        {
            return;
        }

        _appliedScalePercent = scalePercent;

        // 外框尺寸由 PanelDock.Arrange 以物理像素设置；内部 390×362 设计视图由 Viewbox 自动适配，
        // 因此这里只记录缩放值并保持资料滚动位置，不改 Width/Height，也不写位置。
        if (IsLoaded && IsVisible)
        {
            _pendingCardScrollRestore = true;
            QueueRestoreCardScrollOffset();
        }
    }

    private string BuildStateSignature()
    {
        IEnumerable<string> marks = _repository.Evidence.Select(e => e.Id + ":" + (int)_state.GetMark(e.Id));
        IEnumerable<string> excluded = _state.ExcludedGhostIds.OrderBy(id => id, StringComparer.OrdinalIgnoreCase);
        return string.Join("|", marks) +
               "|" + string.Join(",", excluded) +
               "|" + (_state.SearchText ?? string.Empty) +
               "|" + _state.OnlyCandidates +
               "|" + (_state.SelectedGhostId ?? string.Empty) +
               "|" + _state.DetailsExpanded;
    }

    private string BuildCardRenderKey(string? ghostId)
    {
        IEnumerable<int> marks = _repository.Evidence.Select(e => (int)_state.GetMark(e.Id));
        return (ghostId ?? string.Empty) + "|" + string.Join(",", marks) + "|" + _state.DetailsExpanded;
    }

    /// <summary>外部状态可能变化时调用：仅签名变化才执行 RefreshAll，避免每次重新显示都全量刷新。</summary>
    internal void RefreshIfStateChanged()
    {
        string signature = BuildStateSignature();
        if (string.Equals(signature, _lastRefreshSignature, StringComparison.Ordinal))
        {
            return;
        }

        RefreshAll();
    }

    internal void RefreshAll()
    {
        if (IsLoaded && !_suppressCardScrollTracking && !_pendingCardScrollRestore)
        {
            _state.CardScrollOffset = CardScrollViewer.VerticalOffset;
        }

        string term = _state.SearchText?.Trim() ?? string.Empty;
        IReadOnlyList<GhostEntry> evidenceCandidates = EvidenceFilter.Filter(
            _allGhosts,
            _repository.Evidence,
            _state.EvidenceMarks,
            _state.ExcludedGhostIds);
        _candidateEntries.Clear();
        _candidateIds.Clear();
        _candidateSet.Clear();
        foreach (GhostEntry ghost in evidenceCandidates)
        {
            if (!MatchesSearch(ghost, term))
            {
                continue;
            }

            _candidateEntries.Add(ghost);
            _candidateSet.Add(ghost.Id);
            _candidateIds.Add(ghost.Id);
        }

        int candidateCount = _candidateIds.Count;
        UpdateEvidenceButtons();

        CandidateCountText.Text = $"候选 {candidateCount} / {_allGhosts.Count}";
        ExcludeSelectedButton.IsEnabled =
            !string.IsNullOrWhiteSpace(_state.SelectedGhostId) &&
            _ghostsById.ContainsKey(_state.SelectedGhostId!) &&
            !_state.ExcludedGhostIds.Contains(_state.SelectedGhostId!);

        foreach (GhostEntry ghost in _allGhosts)
        {
            if (!_logButtons.TryGetValue(ghost.Id, out Button? button))
            {
                continue;
            }

            bool candidate = _candidateSet.Contains(ghost.Id);
            bool selected = string.Equals(_state.SelectedGhostId, ghost.Id, StringComparison.OrdinalIgnoreCase);
            button.Visibility = _state.OnlyCandidates && !candidate ? Visibility.Collapsed : Visibility.Visible;
            button.Background = selected ? SelectedCellBg : TransparentBrush;
            button.BorderBrush = selected ? MarkUnderline : TransparentBrush;
            button.BorderThickness = new Thickness(0, 0, 0, selected ? 1.5 : 0);
            button.Foreground = selected ? MarkBrush : (candidate ? TextBrush : NonCandidateText);
            button.FontWeight = selected || candidate ? FontWeights.Bold : FontWeights.Normal;
        }

        ExcludeSelectedButton.Opacity = ExcludeSelectedButton.IsEnabled ? 1.0 : 0.45;

        // 拟魂提示只反映证据标记与手动排除后的证据候选，不受搜索词过滤影响；
        // 搜索词只决定当前显示的候选列表，不能把“被搜索过滤”误报成“被证据排除”。
        string hint = EvidenceFilter.BuildMimicHint(
            _allGhosts,
            _repository.Evidence,
            _state.EvidenceMarks,
            evidenceCandidates.Select(ghost => ghost.Id).ToList());
        MimicHintText.Text = hint;
        MimicHintText.Visibility = hint.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        var detail = new List<string>
        {
            $"确认 {_state.ConfirmedCount}/7",
            $"排除证据 {_state.ExcludedEvidenceCount}/7",
            $"手动排除 {_state.ExcludedGhostIds.Count} 只",
            $"候选 {candidateCount} 只",
        };
        if (term.Length > 0)
        {
            detail.Add($"搜索“{term}”");
        }

        if (candidateCount == 0)
        {
            detail.Add("无候选：可调整标记、清空搜索或点击重置筛选");
        }

        StatusText.Text = string.Join(" · ", detail) + "。";

        GhostEntry? selectedGhost = string.IsNullOrWhiteSpace(_state.SelectedGhostId)
            ? null
            : _repository.FindGhost(_state.SelectedGhostId);
        bool ghostChanged = !string.Equals(_lastRenderedGhostId, selectedGhost?.Id, StringComparison.OrdinalIgnoreCase);
        if (ghostChanged)
        {
            _state.CardScrollOffset = 0.0;
            _lastRenderedGhostId = selectedGhost?.Id;
        }

        if (selectedGhost == null)
        {
            _lastCardRenderKey = null;
            _pendingCardScrollRestore = false;
            _suppressCardScrollTracking = true;
            try
            {
                GhostCard.Visibility = Visibility.Collapsed;
                EmptyHintText.Visibility = Visibility.Visible;
                CardScrollViewer.ScrollToVerticalOffset(0);
            }
            finally
            {
                _suppressCardScrollTracking = false;
            }
        }
        else
        {
            string cardKey = BuildCardRenderKey(selectedGhost.Id);
            if (!string.Equals(cardKey, _lastCardRenderKey, StringComparison.Ordinal) || GhostCard.Visibility != Visibility.Visible)
            {
                _pendingCardScrollRestore = true;
                _suppressCardScrollTracking = true;
                try
                {
                    GhostCard.Render(selectedGhost, _state.EvidenceMarks, _repository.Evidence, _state.DetailsExpanded, _allGhosts);
                    GhostCard.Visibility = Visibility.Visible;
                    EmptyHintText.Visibility = Visibility.Collapsed;
                }
                finally
                {
                    _suppressCardScrollTracking = false;
                }

                _lastCardRenderKey = cardKey;
                QueueRestoreCardScrollOffset();
            }
        }

        CollapseDetailsButton.Visibility =
            selectedGhost != null && _state.DetailsExpanded ? Visibility.Visible : Visibility.Collapsed;
        _lastRefreshSignature = BuildStateSignature();

        if (IsLoaded)
        {
            ScrollSelectedGhostIntoView();
        }
    }

    private void QueueRestoreCardScrollOffset()
    {
        if (_scrollRestoreQueued)
        {
            return;
        }

        _scrollRestoreQueued = true;
        int generation = _scrollRestoreGeneration;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (generation != _scrollRestoreGeneration)
            {
                return;
            }

            _scrollRestoreQueued = false;
            if (!IsLoaded || !IsVisible)
            {
                return;
            }

            RestoreCardScrollOffsetFromState();
        }), DispatcherPriority.Loaded);
    }

    private void RestoreCardScrollOffsetFromState()
    {
        if (!IsLoaded || CardScrollViewer == null)
        {
            return;
        }

        _suppressCardScrollTracking = true;
        try
        {
            double maxOffset = Math.Max(0.0, CardScrollViewer.ScrollableHeight);
            double target = Math.Clamp(_state.CardScrollOffset, 0.0, maxOffset);
            CardScrollViewer.ScrollToVerticalOffset(target);
            CardScrollViewer.UpdateLayout();
            _state.CardScrollOffset = CardScrollViewer.VerticalOffset;
        }
        finally
        {
            _suppressCardScrollTracking = false;
            _pendingCardScrollRestore = false;
        }
    }

    private void OnCardScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_suppressCardScrollTracking || _pendingCardScrollRestore || !IsLoaded)
        {
            return;
        }

        _state.CardScrollOffset = CardScrollViewer.VerticalOffset;
    }

    private void OnCardDetailsExpansionChanged(object? sender, bool expanded)
    {
        // 详细介绍展开状态存入外部会话；不触发 RefreshAll，避免重置展开或滚动位置。
        _state.DetailsExpanded = expanded;
        _lastRefreshSignature = BuildStateSignature();
        if (!string.IsNullOrWhiteSpace(_state.SelectedGhostId))
        {
            _lastCardRenderKey = BuildCardRenderKey(_state.SelectedGhostId);
        }

        CollapseDetailsButton.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCollapseDetailsClick(object sender, RoutedEventArgs e)
    {
        GhostCard.CollapseDetails();
        _suppressCardScrollTracking = true;
        try
        {
            CardScrollViewer.ScrollToVerticalOffset(0);
            CardScrollViewer.UpdateLayout();
            _state.CardScrollOffset = 0.0;
        }
        finally
        {
            _suppressCardScrollTracking = false;
        }

        CollapseDetailsButton.Visibility = Visibility.Collapsed;
    }

    private void ScrollSelectedGhostIntoView()
    {
        if (string.IsNullOrWhiteSpace(_state.SelectedGhostId) ||
            !_logButtons.TryGetValue(_state.SelectedGhostId, out Button? button) ||
            button.Visibility != Visibility.Visible)
        {
            return;
        }

        try
        {
            button.BringIntoView();
        }
        catch
        {
            // 离屏/未布局阶段滚动失败不影响状态。
        }
    }

    internal bool SetEvidenceState(string evidenceId, EvidenceMark mark)
    {
        if (_repository.Evidence.All(e => !string.Equals(e.Id, evidenceId, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        _state.SetMark(evidenceId, mark);
        RefreshAll();
        return true;
    }

    internal void ExcludeGhost(string ghostId)
    {
        if (!string.IsNullOrWhiteSpace(ghostId) && _ghostsById.ContainsKey(ghostId))
        {
            _state.ExcludedGhostIds.Add(ghostId);
            RefreshAll();
        }
    }

    internal void SelectGhost(string ghostId)
    {
        if (!string.IsNullOrWhiteSpace(ghostId) && _ghostsById.ContainsKey(ghostId))
        {
            SetSelectedGhost(ghostId);
        }
    }

    private void SetSelectedGhost(string ghostId)
    {
        bool changed = !string.Equals(_state.SelectedGhostId, ghostId, StringComparison.OrdinalIgnoreCase);
        _state.SelectedGhostId = ghostId;
        if (changed)
        {
            // 切换鬼魂：资料滚动位置回到顶部；详细介绍展开状态保留并由新鬼魂内容重建。
            _state.CardScrollOffset = 0.0;
            _pendingCardScrollRestore = true;
            _suppressCardScrollTracking = true;
            try
            {
                CardScrollViewer.ScrollToVerticalOffset(0);
            }
            finally
            {
                _suppressCardScrollTracking = false;
            }
        }

        RefreshAll();
    }

    internal void ResetFiltersFromUser()
    {
        _state.ResetFilters();
        SyncControlsFromState();
        RefreshAll();
    }

    /// <summary>仅用于独立查询模式或无回调时的“结束调查”：清空全部状态并刷新界面。</summary>
    internal void ResetAllQueryState()
    {
        _state.ResetAll();
        _lastRenderedGhostId = null;
        _lastRefreshSignature = null;
        _lastCardRenderKey = null;
        _pendingCardScrollRestore = false;
        _scrollRestoreGeneration++;
        _scrollRestoreQueued = false;
        SyncControlsFromState();
        RefreshAll();
    }

    internal void SelectLogButtonForTest(string ghostId)
    {
        if (_logButtons.TryGetValue(ghostId, out Button? button))
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    private void SyncControlsFromState()
    {
        _updating = true;
        try
        {
            if (!string.Equals(SearchBox.Text ?? string.Empty, _state.SearchText, StringComparison.Ordinal))
            {
                SearchBox.Text = _state.SearchText;
            }

            OnlyCandidatesToggle.IsChecked = _state.OnlyCandidates;
            SearchHintText.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _updating = false;
        }
    }

    private void BuildEvidenceButtons()
    {
        EvidencePanel.Children.Clear();
        _evidenceButtons.Clear();
        foreach (EvidenceDefinition evidence in _repository.Evidence)
        {
            var label = new TextBlock
            {
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11,
                Text = EvidenceLabelZh(evidence),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var button = new Button
            {
                Content = label,
                Tag = evidence.Id,
                Style = (Style)FindResource("EvidenceButton"),
                ToolTip = $"{EvidenceLabelZh(evidence)}：{evidence.Detection}（点击循环：未处理 → 确认 → 排除）",
            };
            button.Click += OnEvidenceClick;
            EvidencePanel.Children.Add(button);
            _evidenceButtons[evidence.Id] = (button, label);
        }
    }

    private void UpdateEvidenceButtons()
    {
        foreach (EvidenceDefinition evidence in _repository.Evidence)
        {
            if (!_evidenceButtons.TryGetValue(evidence.Id, out (Button Button, TextBlock Text) item))
            {
                continue;
            }

            EvidenceMark mark = _state.GetMark(evidence.Id);
            if (_renderedEvidenceMarks.TryGetValue(evidence.Id, out EvidenceMark rendered) && rendered == mark)
            {
                continue;
            }

            (string symbol, Brush background, Brush border, Brush foreground) = mark switch
            {
                EvidenceMark.Confirmed => ("✓ ", ConfirmBg, ConfirmBorder, ConfirmText),
                EvidenceMark.Excluded => ("✕ ", ExcludedBg, ExcludedBorder, ExcludedText),
                _ => ("○ ", UnknownBg, UnknownBorder, UnknownText),
            };

            item.Button.Background = background;
            item.Button.BorderBrush = border;
            item.Button.BorderThickness = new Thickness(1);
            item.Button.Foreground = foreground;
            item.Text.Foreground = foreground;
            item.Text.Text = symbol + EvidenceLabelZh(evidence);
            item.Text.FontWeight = mark == EvidenceMark.Confirmed ? FontWeights.Bold : FontWeights.Normal;
            item.Text.TextDecorations = mark == EvidenceMark.Excluded ? TextDecorations.Strikethrough : null;
            _renderedEvidenceMarks[evidence.Id] = mark;
        }
    }

    /// <summary>界面统一使用简体中文证据名（与预览参考一致），避免混合英文/缩写标签。</summary>
    private static string EvidenceLabelZh(EvidenceDefinition evidence) =>
        evidence.Id.Trim().ToLowerInvariant() switch
        {
            "emf5" => "电磁场5级",
            "dots" => "点阵投影仪",
            "writing" => "鬼魂笔迹",
            "uv" => "紫外线",
            "freezing" => "刺骨寒温",
            "box" => "通灵盒",
            "orb" => "灵球",
            _ => evidence.NameZh,
        };

    private void BuildLogButtons()
    {
        GhostLogGrid.Children.Clear();
        _logButtons.Clear();
        GhostLogGrid.Columns = 5;
        foreach (GhostEntry ghost in _allGhosts)
        {
            string displayName = !string.IsNullOrWhiteSpace(ghost.CardZh?.Name) ? ghost.CardZh!.Name : ghost.NameZh;
            var button = new Button
            {
                Content = displayName,
                Tag = ghost.Id,
                Style = (Style)FindResource("LogCellButton"),
                ToolTip = "点击查看中文速查短卡（不推断本局鬼魂）",
            };
            button.Click += OnLogButtonClick;
            GhostLogGrid.Children.Add(button);
            _logButtons[ghost.Id] = button;
        }
    }

    private static bool MatchesSearch(GhostEntry ghost, string term)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return true;
        }

        return ghost.Id.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               ghost.DisplayNameZh.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               ghost.NameZh.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               ghost.NameEn.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               ghost.Aliases.Any(alias => alias.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private void OnEvidenceClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string evidenceId })
        {
            return;
        }

        _state.CycleMark(evidenceId);
        RefreshAll();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating)
        {
            return;
        }

        _state.SearchText = SearchBox.Text ?? string.Empty;
        SearchHintText.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        RefreshAll();
    }

    private void OnOnlyCandidatesClick(object sender, RoutedEventArgs e)
    {
        _state.OnlyCandidates = OnlyCandidatesToggle.IsChecked == true;
        RefreshAll();
    }

    private void OnResetFiltersClick(object sender, RoutedEventArgs e)
    {
        ResetFiltersFromUser();
    }

    private void OnExcludeSelectedClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_state.SelectedGhostId) ||
            _state.ExcludedGhostIds.Contains(_state.SelectedGhostId))
        {
            return;
        }

        if (_ghostsById.ContainsKey(_state.SelectedGhostId))
        {
            _state.ExcludedGhostIds.Add(_state.SelectedGhostId);
            RefreshAll();
        }
    }

    private void OnLogButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string ghostId } && _ghostsById.ContainsKey(ghostId))
        {
            SetSelectedGhost(ghostId);
        }
    }

    private void OnEndSurveyClick(object sender, RoutedEventArgs e)
    {
        if (_onEndSurvey != null)
        {
            _onEndSurvey();
        }
        else
        {
            ResetAllQueryState();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (_onRequestClose != null)
        {
            _onRequestClose();
        }
        else
        {
            Close();
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        _onRequestSettings?.Invoke();
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (_onRequestClose != null)
            {
                _onRequestClose();
            }
            else
            {
                Close();
            }
        }
    }

    private static Brush SolidBrush(string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
