using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GhostOverlay.Models;
using GhostOverlay.Services;
using GhostOverlay.Views;

namespace GhostOverlay;

/// <summary>
/// F6 地图面板窗口：纸面“调查手册”外观（390×362 设计单位 Viewbox 适配物理窗口）。
/// 外框位置/大小只由 OverlayController 通过 PanelDock.Arrange 设置；本窗口不记录屏幕绝对坐标，
/// 仅在用户真实拖动标题栏空白/拖动柄提交时回调 Anchor。
/// 平时由控制器设置鼠标穿透；F7/F10/设置任一交互界面打开时取消穿透并可操作、可拖动。
/// </summary>
public partial class MapQueryWindow : Window
{
    private readonly GameDataRepository _repository;
    private readonly QuerySession _session;
    private readonly Action? _onRequestClose;
    private readonly Action? _onRequestSettings;
    private readonly Action? _onPickerCloseRequested;
    private readonly Action? _onPickerCommitted;
    private readonly PanelDragController _dragController;
    private bool _pickerOpen;
    private bool _interactive;
    private bool? _appliedInteractive;
    private IntPtr _interactionHwnd;
    private double _appliedScalePercent = double.NaN;
    private MapDefinition? _pendingLayoutMap;

    internal MapQueryWindow(
        GameDataRepository repository,
        QuerySession session,
        Action? onRequestClose = null,
        Action? onRequestSettings = null,
        Action? onPickerCloseRequested = null,
        Action? onPickerCommitted = null,
        Action<PanelDock.Anchor>? onDragCommitted = null,
        Action? onResetAnchorRequested = null,
        Func<PanelDock.Box?>? clientProvider = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(session);
        _repository = repository;
        _session = session;
        _onRequestClose = onRequestClose;
        _onRequestSettings = onRequestSettings;
        _onPickerCloseRequested = onPickerCloseRequested;
        _onPickerCommitted = onPickerCommitted;
        InitializeComponent();
        MapPanel.Bind(repository, session);
        _dragController = new PanelDragController(
            this,
            TitleBar,
            DragHandle,
            clientProvider ?? (() => null),
            onDragCommitted ?? (_ => { }),
            onResetAnchorRequested ?? (() => { }));
        ApplyUiMetrics(UiScale.DefaultPercent);
    }

    internal MapPanelView Panel => MapPanel;

    /// <summary>仅由控制器在显示前/重排时调用；Viewbox 自动适配物理窗口，不在此设置 Width/Height。</summary>
    internal void ApplyUiMetrics(double scalePercent)
    {
        _appliedScalePercent = scalePercent;
    }

    internal void RefreshFromState()
    {
        // 选图列表仅在进入选图状态/搜索文本变化时构建；临时隐藏重开不重建列表，
        // 以保留搜索文本、布局选择步骤、待选地图与列表滚动位置。
        MapPanel.RefreshFromState();
    }

    internal void SetInteractive(bool interactive)
    {
        // 幂等：状态未变化时不重复写控件属性/取消拖动；新窗口、句柄重建或状态变化时必须重新应用。
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (_appliedInteractive == interactive && _interactionHwnd == hwnd && hwnd != IntPtr.Zero)
        {
            return;
        }

        _appliedInteractive = interactive;
        _interactionHwnd = hwnd;
        _interactive = interactive;
        MapPanel.SetInteractive(interactive);
        if (!interactive)
        {
            _dragController.CancelPendingDrag();
        }
    }

    internal void CancelDragPending() => _dragController.CancelPendingDrag();

    internal bool IsInteractiveMode => _interactive;

    internal void SetPickerOpen(bool open)
    {
        if (_pickerOpen == open)
        {
            // 状态未变化时保持现有搜索文本/选择步骤/待选方案，不重置内部状态；仅校正覆盖层可见性。
            Visibility expected = open ? Visibility.Visible : Visibility.Collapsed;
            if (PickerOverlay.Visibility != expected)
            {
                PickerOverlay.Visibility = expected;
            }

            return;
        }

        _pickerOpen = open;
        _pendingLayoutMap = null;
        PickerOverlay.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open)
        {
            PickerMapStep.Visibility = Visibility.Visible;
            PickerLayoutStep.Visibility = Visibility.Collapsed;
            PickerSearchBox.Text = string.Empty;
            PickerSearchHint.Visibility = Visibility.Visible;
            BuildPickerMapList(string.Empty);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_pickerOpen && IsVisible && IsActive)
                {
                    PickerSearchBox.Focus();
                    Keyboard.Focus(PickerSearchBox);
                }
            }), DispatcherPriority.Loaded);
        }
    }

    internal bool IsPickerOpen => _pickerOpen;

    /// <summary>测试/验收入口：等价于在选图状态点击某张地图及入口方案。</summary>
    internal void SelectPickerMapForTest(string mapId, string? layoutId = null)
    {
        MapDefinition? map = _repository.FindMap(mapId);
        if (map != null)
        {
            CommitPickerSelection(map, layoutId);
        }
    }

    /// <summary>F10 进入选图状态后调用：取得前台/键盘/鼠标交互焦点。</summary>
    internal bool ActivateForInteraction()
    {
        if (!IsVisible)
        {
            return false;
        }

        return WindowFocusService.TryActivateWindow(this, releaseCursorClip: true);
    }

    protected override void OnClosed(EventArgs e)
    {
        _dragController.Dispose();
        try
        {
            Mouse.Capture(null);
        }
        catch
        {
        }

        base.OnClosed(e);
    }

    private void BuildPickerMapList(string? search)
    {
        PickerMapList.Children.Clear();
        string term = search?.Trim() ?? string.Empty;
        IEnumerable<MapDefinition> maps = _repository.Maps
            .Where(m => term.Length == 0 ||
                        m.NameZh.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        m.NameEn.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        m.Id.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(m => m.NameZh, StringComparer.Ordinal);
        foreach (MapDefinition map in maps)
        {
            bool selected = string.Equals(_session.Map.MapId, map.Id, StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Content = map.NameZh,
                Tag = map,
                Style = (Style)FindResource("PaperListButton"),
                FontWeight = selected ? FontWeights.Bold : FontWeights.Normal,
                Foreground = selected ? new SolidColorBrush(Color.FromRgb(0x80, 0x1C, 0x13)) : new SolidColorBrush(Color.FromRgb(0x24, 0x18, 0x0E)),
                BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(0x80, 0x1C, 0x13)) : Brushes.Transparent,
            };
            button.Click += OnPickerMapChosen;
            PickerMapList.Children.Add(button);
        }

        if (PickerMapList.Children.Count == 0)
        {
            PickerMapList.Children.Add(new TextBlock
            {
                Text = "没有匹配的地图。",
                Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x4A, 0x32)),
                FontSize = 11.5,
                Margin = new Thickness(4, 6, 4, 4),
            });
        }
    }

    private void OnPickerMapChosen(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: MapDefinition map })
        {
            return;
        }

        bool needsLayout = map.RequiresLayoutChoice && map.AlternateLayouts.Count > 0;
        if (needsLayout)
        {
            _pendingLayoutMap = map;
            PickerLayoutTitle.Text = map.NameZh;
            PickerLayoutButtons.Children.Clear();
            foreach ((string id, string label) in EnumerateLayouts(map))
            {
                MapDefinition captured = map;
                string layoutId = id;
                var button = new Button
                {
                    Content = label,
                    Style = (Style)FindResource("PaperListButton"),
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    MinWidth = 118,
                    Margin = new Thickness(0, 0, 0, 4),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x92, 0x47, 0x32)),
                    BorderThickness = new Thickness(1),
                    FontWeight = FontWeights.Bold,
                    FontSize = 12,
                };
                button.Click += (_, _) => CommitPickerSelection(captured, layoutId);
                PickerLayoutButtons.Children.Add(button);
            }

            PickerMapStep.Visibility = Visibility.Collapsed;
            PickerLayoutStep.Visibility = Visibility.Visible;
            return;
        }

        CommitPickerSelection(map, null);
    }

    private void CommitPickerSelection(MapDefinition map, string? layoutId)
    {
        if (!string.IsNullOrWhiteSpace(layoutId))
        {
            _session.StartOrUpdateMap(map);
            _session.SelectLayout(layoutId, 0);
        }
        else
        {
            _session.StartOrUpdateMap(map);
        }

        RefreshFromState();
        if (_onPickerCommitted != null)
        {
            _onPickerCommitted();
        }
        else
        {
            SetPickerOpen(false);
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

    private void OnPickerSearchChanged(object sender, TextChangedEventArgs e)
    {
        PickerSearchHint.Visibility = string.IsNullOrEmpty(PickerSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        BuildPickerMapList(PickerSearchBox.Text);
    }

    private void OnPickerCloseClick(object sender, RoutedEventArgs e)
    {
        if (_onPickerCloseRequested != null)
        {
            _onPickerCloseRequested();
        }
        else
        {
            SetPickerOpen(false);
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        _onRequestSettings?.Invoke();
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

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (_pickerOpen)
            {
                if (_onPickerCloseRequested != null)
                {
                    _onPickerCloseRequested();
                }
                else
                {
                    SetPickerOpen(false);
                }

                return;
            }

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
}
