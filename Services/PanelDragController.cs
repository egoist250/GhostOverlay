using System.Windows;
using System.Windows.Input;
using GhostOverlay.Interop;

namespace GhostOverlay.Services;

/// <summary>
/// 标题栏空白/拖动柄专用拖动器（物理像素）：
/// - 按下仅记录抓取偏移，不立即捕获；
/// - 越过系统拖动阈值后才 CaptureMouse 并移动，且限制整框在游戏客户区内；
/// - 松开时仅对当前这一侧调用 PanelDock.Capture 写入 Anchor；
/// - 普通点击不写 Anchor；失去捕获/切出取消未提交拖动并还原原框；拖动中通知外层不自动重排。
/// </summary>
internal sealed class PanelDragController : IDisposable
{
    private readonly Window _window;
    private readonly UIElement _dragSurface;
    private readonly UIElement _dragHandle;
    private readonly Func<PanelDock.Box?> _clientProvider;
    private readonly Action<PanelDock.Anchor> _onCommitted;
    private readonly Action _onResetRequested;

    private bool _candidate;
    private bool _dragging;
    private NativeMethods.Point _grabOffset;
    private PixelRect _originalBox;
    private UIElement? _captureTarget;
    private bool _disposed;

    public PanelDragController(
        Window window,
        UIElement dragSurface,
        UIElement dragHandle,
        Func<PanelDock.Box?> clientProvider,
        Action<PanelDock.Anchor> onCommitted,
        Action onResetRequested)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _dragSurface = dragSurface ?? throw new ArgumentNullException(nameof(dragSurface));
        _dragHandle = dragHandle ?? throw new ArgumentNullException(nameof(dragHandle));
        _clientProvider = clientProvider ?? throw new ArgumentNullException(nameof(clientProvider));
        _onCommitted = onCommitted ?? throw new ArgumentNullException(nameof(onCommitted));
        _onResetRequested = onResetRequested ?? throw new ArgumentNullException(nameof(onResetRequested));

        _dragSurface.PreviewMouseLeftButtonDown += OnDragSurfaceMouseDown;
        _dragSurface.PreviewMouseMove += OnDragSurfaceMouseMove;
        _dragSurface.PreviewMouseLeftButtonUp += OnDragSurfaceMouseUp;
        _dragHandle.PreviewMouseLeftButtonDown += OnDragHandleMouseDown;
        _dragHandle.PreviewMouseMove += OnDragSurfaceMouseMove;
        _dragHandle.PreviewMouseLeftButtonUp += OnDragSurfaceMouseUp;
        _window.PreviewMouseMove += OnWindowPreviewMouseMove;
        _window.PreviewMouseLeftButtonUp += OnWindowPreviewMouseLeftButtonUp;
        _window.Deactivated += OnWindowDeactivated;
        _window.Closed += OnWindowClosed;
    }

    public bool IsDragging => _dragging;

    public bool IsCandidate => _candidate;

    public void CancelPendingDrag()
    {
        if (_dragging)
        {
            CancelDrag();
        }
        else
        {
            _candidate = false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelPendingDrag();
        _dragSurface.PreviewMouseLeftButtonDown -= OnDragSurfaceMouseDown;
        _dragSurface.PreviewMouseMove -= OnDragSurfaceMouseMove;
        _dragSurface.PreviewMouseLeftButtonUp -= OnDragSurfaceMouseUp;
        _dragHandle.PreviewMouseLeftButtonDown -= OnDragHandleMouseDown;
        _dragHandle.PreviewMouseMove -= OnDragSurfaceMouseMove;
        _dragHandle.PreviewMouseLeftButtonUp -= OnDragSurfaceMouseUp;
        _window.PreviewMouseMove -= OnWindowPreviewMouseMove;
        _window.PreviewMouseLeftButtonUp -= OnWindowPreviewMouseLeftButtonUp;
        _window.Deactivated -= OnWindowDeactivated;
        _window.Closed -= OnWindowClosed;
    }

    private void OnDragHandleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (e.ClickCount >= 2)
        {
            _candidate = false;
            CancelDrag();
            _onResetRequested();
            e.Handled = true;
            return;
        }

        BeginCandidate(e);
    }

    private void OnDragSurfaceMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        BeginCandidate(e);
    }

    private void BeginCandidate(MouseButtonEventArgs e)
    {
        if (_disposed || _dragging || _window.WindowState != WindowState.Normal)
        {
            return;
        }

        if (!IsDragAllowedSource(e.OriginalSource as DependencyObject))
        {
            return;
        }

        if (!NativeMethods.GetCursorPos(out NativeMethods.Point cursor))
        {
            return;
        }

        PixelRect box = PanelWindowPlacement.GetWindowBox(_window);
        if (box.Width <= 0 || box.Height <= 0)
        {
            return;
        }

        _originalBox = box;
        _grabOffset = new NativeMethods.Point { X = cursor.X - box.X, Y = cursor.Y - box.Y };
        _candidate = true;
        _dragging = false;
        e.Handled = true;
    }

    private void OnWindowPreviewMouseMove(object sender, MouseEventArgs e) => UpdatePointer();

    private void OnDragSurfaceMouseMove(object sender, MouseEventArgs e) => UpdatePointer();

    private void UpdatePointer()
    {
        if (_disposed || (!_candidate && !_dragging))
        {
            return;
        }

        if (Mouse.LeftButton != MouseButtonState.Pressed)
        {
            CancelPendingDrag();
            return;
        }

        if (!NativeMethods.GetCursorPos(out NativeMethods.Point cursor))
        {
            CancelPendingDrag();
            return;
        }

        if (!_dragging)
        {
            int thresholdX = Math.Max(1, NativeMethods.GetSystemMetrics(NativeMethods.SmCxDrag));
            int thresholdY = Math.Max(1, NativeMethods.GetSystemMetrics(NativeMethods.SmCyDrag));
            double dx = Math.Abs(cursor.X - (_originalBox.X + _grabOffset.X));
            double dy = Math.Abs(cursor.Y - (_originalBox.Y + _grabOffset.Y));
            if (dx <= thresholdX && dy <= thresholdY)
            {
                return;
            }

            if (!BeginCapture())
            {
                _candidate = false;
                return;
            }

            _candidate = false;
            _dragging = true;
        }

        PanelDock.Box? client = _clientProvider();
        if (client is not PanelDock.Box clientRect || clientRect.Width <= 0 || clientRect.Height <= 0 ||
            clientRect.Width < _originalBox.Width || clientRect.Height < _originalBox.Height)
        {
            CancelDrag();
            return;
        }

        int maxX = clientRect.X + clientRect.Width - _originalBox.Width;
        int maxY = clientRect.Y + clientRect.Height - _originalBox.Height;
        int x = Math.Clamp(cursor.X - _grabOffset.X, clientRect.X, Math.Max(clientRect.X, maxX));
        int y = Math.Clamp(cursor.Y - _grabOffset.Y, clientRect.Y, Math.Max(clientRect.Y, maxY));
        PanelWindowPlacement.PlaceWindowBox(_window, new PanelDock.Box(x, y, _originalBox.Width, _originalBox.Height));
    }

    /// <summary>标题栏内的按钮、输入框、下拉框、滚动条、滑块、选择器等交互控件不可作为拖动起点。</summary>
    private bool IsDragAllowedSource(DependencyObject? source)
    {
        DependencyObject? node = source;
        while (node != null)
        {
            if (node is System.Windows.Controls.Primitives.ButtonBase ||
                node is System.Windows.Controls.Primitives.TextBoxBase ||
                node is System.Windows.Controls.Primitives.Thumb ||
                node is System.Windows.Controls.Primitives.Selector ||
                node is System.Windows.Controls.Primitives.RangeBase ||
                node is System.Windows.Controls.ComboBox ||
                node is System.Windows.Controls.Primitives.ScrollBar ||
                node is System.Windows.Controls.PasswordBox ||
                node is System.Windows.Controls.MenuItem)
            {
                return false;
            }

            if (ReferenceEquals(node, _dragSurface) || ReferenceEquals(node, _dragHandle))
            {
                return true;
            }

            node = System.Windows.Media.VisualTreeHelper.GetParent(node);
        }

        return true;
    }

    private bool BeginCapture()
    {
        try
        {
            if (_dragSurface.CaptureMouse())
            {
                _captureTarget = _dragSurface;
                _captureTarget.LostMouseCapture += OnCaptureLost;
                return true;
            }

            if (_dragHandle.CaptureMouse())
            {
                _captureTarget = _dragHandle;
                _captureTarget.LostMouseCapture += OnCaptureLost;
                return true;
            }
        }
        catch
        {
        }

        return false;
    }

    private void ReleaseCapture()
    {
        UIElement? target = _captureTarget;
        _captureTarget = null;
        if (target != null)
        {
            target.LostMouseCapture -= OnCaptureLost;
            if (target.IsMouseCaptured)
            {
                target.ReleaseMouseCapture();
            }
        }
    }

    private void OnCaptureLost(object sender, MouseEventArgs e)
    {
        if (_dragging)
        {
            CancelDrag();
        }
    }

    private void OnDragSurfaceMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            FinishPointer();
        }
    }

    private void OnWindowPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            FinishPointer();
        }
    }

    private void FinishPointer()
    {
        if (_disposed)
        {
            return;
        }

        if (!_dragging)
        {
            _candidate = false;
            return;
        }

        PanelDock.Box? client = _clientProvider();
        PixelRect panel = PanelWindowPlacement.GetWindowBox(_window);
        _dragging = false;
        ReleaseCapture();
        if (client is not PanelDock.Box clientRect || clientRect.Width <= panel.Width || clientRect.Height <= panel.Height)
        {
            PanelWindowPlacement.PlaceWindowBox(_window, PanelWindowPlacement.ToDockBox(_originalBox));
            return;
        }

        PanelDock.Anchor anchor = PanelDock.Capture(clientRect, PanelWindowPlacement.ToDockBox(panel));
        _onCommitted(anchor);
    }

    private void CancelDrag()
    {
        bool wasDragging = _dragging;
        _candidate = false;
        _dragging = false;
        ReleaseCapture();
        if (wasDragging)
        {
            PanelWindowPlacement.PlaceWindowBox(_window, PanelWindowPlacement.ToDockBox(_originalBox));
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (_dragging || _candidate)
        {
            CancelPendingDrag();
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        CancelPendingDrag();
    }
}
