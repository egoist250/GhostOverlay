using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GhostOverlay.Models;

namespace GhostOverlay.Views;

/// <summary>一次地图渲染结果（坐标均为 WPF DIP，便于测试核对锚点/底图内容矩形）。</summary>
internal sealed class FloorPlanSnapshot
{
    public bool HasImage { get; init; }

    public bool ShowPins { get; init; }

    public Rect ImageRect { get; init; }

    public IReadOnlyList<FloorPlanPinVisual> Pins { get; init; } = Array.Empty<FloorPlanPinVisual>();
}

internal sealed class FloorPlanPinVisual
{
    public required SpawnPointDefinition Point { get; init; }

    public required CursedItemDefinition Item { get; init; }

    /// <summary>实际归一化坐标在图上的锚点（DIP）；不随避让移动。</summary>
    public Point Anchor { get; init; }

    /// <summary>图钉圆牌中心（DIP）；密集时由引线错开，允许偏离锚点。</summary>
    public Point BadgeCenter { get; init; }

    public double Radius { get; init; }

    public bool IsHighlighted { get; init; }

    public bool IsDisplaced => (BadgeCenter - Anchor).LengthSquared > 0.01;
}

/// <summary>
/// 交互式 Atlas 示意图渲染：
/// - 等比完整显示底图（实际 PNG 像素尺寸计算内容矩形，居中留白），图钉严格按
///   “图片内容矩形左上角 + 归一化 x/y × 显示宽高”定位；缩放/拖动后仍按同一公式计算；
/// - 密集图钉用引线错开圆牌，锚点固定不移动；支持滚轮缩放、左键拖动空白区域平移、图钉点击；
/// - 全部坐标为 DIP，不手动乘 DPI（WPF + PerMonitorV2 负责物理像素换算）。
/// </summary>
public sealed class FloorPlanView : FrameworkElement
{
    private const double PinDiameter = 18.0;
    private static readonly FontFamily UiFont = new("SimSun, Microsoft YaHei UI");
    private static readonly Brush PinTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x2A, 0x18, 0x0E)));
    private static readonly Brush PinHighlightTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF6, 0xE9, 0xD0)));
    private static readonly Brush PinFillBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xCF, 0xA8)));
    private static readonly Brush PinHighlightFillBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x80, 0x1C, 0x13)));
    private static readonly Brush AlertBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x80, 0x1C, 0x13)));
    private static readonly Brush DimTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x6B, 0x4A, 0x32)));
    private static readonly Pen PinRingPen = FreezePen(new Pen(AlertBrush, 1.4));
    private static readonly Pen HighlightRingPen = FreezePen(new Pen(AlertBrush, 2.0));
    private static readonly Pen HighlightHaloPen = FreezePen(new Pen(new SolidColorBrush(Color.FromArgb(150, 0x80, 0x1C, 0x13)), 1.6));
    private static readonly Pen LeaderPen = FreezePen(new Pen(new SolidColorBrush(Color.FromArgb(210, 0x80, 0x1C, 0x13)), 1.0));

    private BitmapSource? _image;
    private string? _loadedImagePath;
    private MapFloorDefinition? _floor;
    private IReadOnlyDictionary<string, CursedItemDefinition> _items =
        new Dictionary<string, CursedItemDefinition>(StringComparer.OrdinalIgnoreCase);
    private string _emptyMessage = "尚未选择地图";
    private string? _selectedPointId;
    private bool _showPins = true;
    private bool _interactive;
    private bool _dragging;
    private Point _dragStart;
    private double _dragStartPanX;
    private double _dragStartPanY;
    private double _zoom = 1.0;
    private double _panX;
    private double _panY;

    public FloorPlanView()
    {
        ClipToBounds = true;
        Focusable = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    public event EventHandler? ViewportChanged;

    internal event EventHandler<SpawnPointDefinition>? PinClicked;

    public double Zoom => _zoom;

    public double PanX => _panX;

    public double PanY => _panY;

    /// <summary>本实例实际调用 LoadImage 的次数（用于测试/性能核验同一图片不被重复解码）。</summary>
    internal int ImageLoadCount { get; private set; }

    public bool IsInteractive
    {
        get => _interactive;
        set
        {
            if (_interactive == value)
            {
                return;
            }

            _interactive = value;
            if (!value)
            {
                EndDrag();
            }
        }
    }

    /// <summary>旧版/预览调用兼容入口。</summary>
    internal void SetContent(
        MapFloorDefinition? floor,
        string? imageFullPath,
        IReadOnlyDictionary<string, CursedItemDefinition> items,
        double zoom,
        string emptyMessage)
    {
        SetScene(floor, imageFullPath, items, zoom, 0, 0, selectedPointId: null, showPins: true, emptyMessage);
    }

    internal void SetScene(
        MapFloorDefinition? floor,
        string? imageFullPath,
        IReadOnlyDictionary<string, CursedItemDefinition> items,
        double zoom,
        double panX,
        double panY,
        string? selectedPointId,
        bool showPins,
        string emptyMessage)
    {
        _floor = floor;
        _items = items ?? new Dictionary<string, CursedItemDefinition>(StringComparer.OrdinalIgnoreCase);
        _emptyMessage = string.IsNullOrWhiteSpace(emptyMessage) ? "暂无地图" : emptyMessage;
        _selectedPointId = selectedPointId;
        _showPins = showPins;
        _zoom = Math.Clamp(zoom, MapRoundState.MinZoom, MapRoundState.MaxZoom);

        string? normalizedImagePath = null;
        if (floor != null && !string.IsNullOrWhiteSpace(imageFullPath))
        {
            try
            {
                normalizedImagePath = Path.GetFullPath(imageFullPath);
            }
            catch
            {
                normalizedImagePath = imageFullPath;
            }
        }

        if (floor == null || string.IsNullOrWhiteSpace(normalizedImagePath))
        {
            // 没有图层或没有图片：释放旧图片引用。
            _loadedImagePath = null;
            _image = null;
        }
        else if (_image != null &&
                 string.Equals(_loadedImagePath, normalizedImagePath, StringComparison.OrdinalIgnoreCase))
        {
            // 同一张图片重复显示：复用已解码并冻结的 BitmapSource；点位/布局/高亮仍继续更新。
        }
        else
        {
            // 切换图片：先替换路径与引用，旧 BitmapSource 交由 GC 回收。
            _loadedImagePath = normalizedImagePath;
            ImageLoadCount++;
            _image = LoadImage(normalizedImagePath);
            if (_image == null)
            {
                _loadedImagePath = null;
            }
        }

        _panX = panX;
        _panY = panY;
        ClampPanForCurrentSize();
        InvalidateVisual();
    }

    internal void SetSelectedPoint(string? pointId)
    {
        _selectedPointId = pointId;
        InvalidateVisual();
    }

    public void SetViewport(double zoom, double panX, double panY, bool raiseEvent = false)
    {
        double clampedZoom = Math.Clamp(zoom, MapRoundState.MinZoom, MapRoundState.MaxZoom);
        if (double.IsNaN(clampedZoom) || double.IsInfinity(clampedZoom))
        {
            clampedZoom = 1.0;
        }

        if (_image != null && ActualWidth > 1 && ActualHeight > 1)
        {
            (_zoom, _panX, _panY) = ClampViewportForImage(clampedZoom, panX, panY, ActualWidth, ActualHeight);
        }
        else
        {
            (_zoom, _panX, _panY) = ClampViewport(clampedZoom, panX, panY, ActualWidth, ActualHeight);
        }

        InvalidateVisual();
        if (raiseEvent)
        {
            ViewportChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ResetViewport()
    {
        SetViewport(1.0, 0.0, 0.0, raiseEvent: true);
    }

    public void ZoomBy(double factor)
    {
        double targetZoom = Math.Clamp(_zoom * factor, MapRoundState.MinZoom, MapRoundState.MaxZoom);
        SetViewport(targetZoom, _panX, _panY, raiseEvent: true);
    }

    internal void ZoomAt(Point viewportPoint, double factor)
    {
        if (ActualWidth <= 1 || ActualHeight <= 1)
        {
            return;
        }

        double newZoom = Math.Clamp(_zoom * factor, MapRoundState.MinZoom, MapRoundState.MaxZoom);
        double pixelWidth = _image?.PixelWidth ?? 1;
        double pixelHeight = _image?.PixelHeight ?? 1;
        Rect baseRect = ComputeBaseContentRect(ActualWidth, ActualHeight, pixelWidth, pixelHeight);
        Rect oldRect = ComputeContentRect(baseRect, ActualWidth, ActualHeight, _zoom, _panX, _panY);
        double normalizedX = oldRect.Width > 0 ? (viewportPoint.X - oldRect.X) / oldRect.Width : 0.5;
        double normalizedY = oldRect.Height > 0 ? (viewportPoint.Y - oldRect.Y) / oldRect.Height : 0.5;
        double centerX = ActualWidth / 2.0;
        double centerY = ActualHeight / 2.0;
        double newWidth = baseRect.Width * newZoom;
        double newHeight = baseRect.Height * newZoom;
        double desiredLeft = viewportPoint.X - normalizedX * newWidth;
        double desiredTop = viewportPoint.Y - normalizedY * newHeight;
        double newPanX = desiredLeft - centerX - (baseRect.X - centerX) * newZoom;
        double newPanY = desiredTop - centerY - (baseRect.Y - centerY) * newZoom;
        SetViewport(newZoom, newPanX, newPanY, raiseEvent: true);
    }

    internal FloorPlanSnapshot CaptureSnapshot()
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 1 || height <= 1)
        {
            return new FloorPlanSnapshot();
        }

        return BuildSnapshot(width, height);
    }

    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters) =>
        _interactive
            ? new PointHitTestResult(this, hitTestParameters.HitPoint)
            : base.HitTestCore(hitTestParameters);

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_interactive)
        {
            return;
        }

        Point position = e.GetPosition(this);
        double factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
        ZoomAt(position, factor);
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!_interactive)
        {
            return;
        }

        Point position = e.GetPosition(this);
        FloorPlanSnapshot snapshot = BuildSnapshot(ActualWidth, ActualHeight);
        FloorPlanPinVisual? hit = snapshot.Pins
            .OrderByDescending(p => p.IsHighlighted)
            .FirstOrDefault(p => (p.BadgeCenter - position).Length <= p.Radius + 2.0);
        if (hit != null)
        {
            PinClicked?.Invoke(this, hit.Point);
            e.Handled = true;
            return;
        }

        _dragging = true;
        _dragStart = position;
        _dragStartPanX = _panX;
        _dragStartPanY = _panY;
        CaptureMouse();
        Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_interactive)
        {
            return;
        }

        if (!_dragging)
        {
            Point position = e.GetPosition(this);
            FloorPlanSnapshot snapshot = BuildSnapshot(ActualWidth, ActualHeight);
            bool overPin = snapshot.Pins.Any(p => (p.BadgeCenter - position).Length <= p.Radius + 2.0);
            Cursor = overPin ? Cursors.Hand : Cursors.SizeAll;
            return;
        }

        Point current = e.GetPosition(this);
        Vector delta = current - _dragStart;
        SetViewport(_zoom, _dragStartPanX + delta.X, _dragStartPanY + delta.Y, raiseEvent: true);
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragging)
        {
            EndDrag();
            e.Handled = true;
        }
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragging = false;
        Cursor = Cursors.Arrow;
    }

    private void EndDrag()
    {
        if (_dragging)
        {
            _dragging = false;
            if (IsMouseCaptured)
            {
                ReleaseMouseCapture();
            }
        }

        Cursor = Cursors.Arrow;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 1 || height <= 1)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, width, height)));
        FloorPlanSnapshot snapshot = BuildSnapshot(width, height);
        if (!snapshot.HasImage)
        {
            DrawCenteredMessage(drawingContext, _floor == null ? _emptyMessage : "该楼层地图底图缺失，请检查地图资源是否完整", width, height);
            drawingContext.Pop();
            return;
        }

        drawingContext.DrawImage(_image!, snapshot.ImageRect);
        if (_showPins && _floor != null)
            FieldNotes.Draw(drawingContext, _floor, snapshot, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        // 点位只相对实际图片内容矩形绘制：圆号在 displayX/displayY（缺失回退 x/y），
        // 偏移时从真实落点 (x,y) 画细暗红引线与小实心点；不做任何自动避让/推导。
        foreach (FloorPlanPinVisual pin in snapshot.Pins)
        {
            double radius = pin.Radius;
            if (pin.IsDisplaced)
            {
                Vector direction = pin.BadgeCenter - pin.Anchor;
                double length = direction.Length;
                if (length > 0.01)
                {
                    Vector unit = direction / length;
                    Point lineEnd = pin.BadgeCenter - unit * Math.Min(length, radius + 0.5);
                    drawingContext.DrawLine(LeaderPen, pin.Anchor, lineEnd);
                }

                drawingContext.DrawEllipse(AlertBrush, null, pin.Anchor, 2.0, 2.0);
            }

            if (pin.IsHighlighted)
            {
                drawingContext.DrawEllipse(null, HighlightHaloPen, pin.BadgeCenter, radius + 2.6, radius + 2.6);
            }

            drawingContext.DrawEllipse(
                pin.IsHighlighted ? PinHighlightFillBrush : PinFillBrush,
                pin.IsHighlighted ? HighlightRingPen : PinRingPen,
                pin.BadgeCenter,
                radius,
                radius);

            string label = pin.Point.Pin > 0
                ? pin.Point.Pin.ToString(CultureInfo.InvariantCulture)
                : pin.Item.Glyph;
            double fontSize = pin.Point.Pin > 0 ? Math.Max(10.5, radius * 1.05) : Math.Max(10.0, radius * 1.05);
            var typeface = new Typeface(UiFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            var formatted = new FormattedText(
                label,
                CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                pin.IsHighlighted ? PinHighlightTextBrush : PinTextBrush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            drawingContext.DrawText(
                formatted,
                new Point(pin.BadgeCenter.X - formatted.Width / 2.0, pin.BadgeCenter.Y - formatted.Height / 2.0 - 0.3));
        }

        drawingContext.Pop();
    }

    private FloorPlanSnapshot BuildSnapshot(double width, double height)
    {
        if (_floor == null || _image == null || width <= 1 || height <= 1)
        {
            return new FloorPlanSnapshot();
        }

        double pixelWidth = _image.PixelWidth;
        double pixelHeight = _image.PixelHeight;
        if (pixelWidth <= 0 || pixelHeight <= 0)
        {
            return new FloorPlanSnapshot();
        }

        Rect baseRect = ComputeBaseContentRect(width, height, pixelWidth, pixelHeight);
        Rect imageRect = ComputeContentRect(baseRect, width, height, _zoom, _panX, _panY);
        var pins = new List<FloorPlanPinVisual>();

        if (_showPins)
        {
            const double radius = PinDiameter / 2.0;
            var placed = new List<FloorPlanPinVisual>();
            foreach (SpawnPointDefinition point in _floor.SpawnPoints)
            {
                if (point.NeedsRecalibration || point.X is not double relX || point.Y is not double relY)
                {
                    continue;
                }

                if (!_items.TryGetValue(point.ItemId, out CursedItemDefinition? item))
                {
                    continue;
                }

                double displayX = point.DisplayX is double dx && double.IsFinite(dx) ? dx : relX;
                double displayY = point.DisplayY is double dy && double.IsFinite(dy) ? dy : relY;
                Point anchor = MapNormalizedToViewport(relX, relY, imageRect);
                Point badgeCenter = MapNormalizedToViewport(displayX, displayY, imageRect);
                bool highlighted = !string.IsNullOrWhiteSpace(_selectedPointId) &&
                                   string.Equals(point.Id, _selectedPointId, StringComparison.OrdinalIgnoreCase);
                placed.Add(new FloorPlanPinVisual
                {
                    Point = point,
                    Item = item,
                    Anchor = anchor,
                    BadgeCenter = badgeCenter,
                    Radius = radius,
                    IsHighlighted = highlighted,
                });
            }

            pins.AddRange(placed);
        }

        return new FloorPlanSnapshot
        {
            HasImage = true,
            ShowPins = _showPins,
            ImageRect = imageRect,
            Pins = pins,
        };
    }

    /// <summary>把归一化坐标映射到视口：图片内容矩形左上角 + 归一化坐标 × 显示宽高。</summary>
    internal static Point MapNormalizedToViewport(double normalizedX, double normalizedY, Rect imageRect) =>
        new(imageRect.X + Math.Clamp(normalizedX, 0.0, 1.0) * imageRect.Width,
            imageRect.Y + Math.Clamp(normalizedY, 0.0, 1.0) * imageRect.Height);

    internal static Rect ComputeBaseContentRect(double viewportWidth, double viewportHeight, double imagePixelWidth, double imagePixelHeight)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0 || imagePixelWidth <= 0 || imagePixelHeight <= 0)
        {
            return Rect.Empty;
        }

        double scale = Math.Min(viewportWidth / imagePixelWidth, viewportHeight / imagePixelHeight);
        double width = imagePixelWidth * scale;
        double height = imagePixelHeight * scale;
        return new Rect((viewportWidth - width) / 2.0, (viewportHeight - height) / 2.0, width, height);
    }

    internal static Rect ComputeContentRect(Rect baseRect, double viewportWidth, double viewportHeight, double zoom, double panX, double panY)
    {
        double centerX = viewportWidth / 2.0;
        double centerY = viewportHeight / 2.0;
        double width = baseRect.Width * zoom;
        double height = baseRect.Height * zoom;
        double left = centerX + (baseRect.X - centerX) * zoom + panX;
        double top = centerY + (baseRect.Y - centerY) * zoom + panY;
        return new Rect(left, top, width, height);
    }

    internal static (double Zoom, double PanX, double PanY) ClampViewport(
        double zoom,
        double panX,
        double panY,
        double viewportWidth,
        double viewportHeight)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0)
        {
            return (zoom, 0.0, 0.0);
        }

        Rect baseRect = ComputeBaseContentRect(viewportWidth, viewportHeight, 1.0, 1.0);
        // 使用正方形基准只用于求最大平移：实际底图宽高比在 ClampPanForSize 中按实际尺寸计算。
        double drawWidth = baseRect.Width * zoom;
        double drawHeight = baseRect.Height * zoom;
        double maxPanX = Math.Max(0.0, (drawWidth - viewportWidth) / 2.0);
        double maxPanY = Math.Max(0.0, (drawHeight - viewportHeight) / 2.0);
        return (zoom, Math.Clamp(panX, -maxPanX, maxPanX), Math.Clamp(panY, -maxPanY, maxPanY));
    }

    internal static (double Zoom, double PanX, double PanY) ZoomAroundPoint(
        double currentZoom,
        double currentPanX,
        double currentPanY,
        Point viewportPoint,
        double factor,
        double viewportWidth,
        double viewportHeight)
    {
        if (viewportWidth <= 1 || viewportHeight <= 1)
        {
            return (Math.Clamp(currentZoom * factor, MapRoundState.MinZoom, MapRoundState.MaxZoom), currentPanX, currentPanY);
        }

        double newZoom = Math.Clamp(currentZoom * factor, MapRoundState.MinZoom, MapRoundState.MaxZoom);
        Rect baseRect = ComputeBaseContentRect(viewportWidth, viewportHeight, 1.0, 1.0);
        Rect oldRect = ComputeContentRect(baseRect, viewportWidth, viewportHeight, currentZoom, currentPanX, currentPanY);
        double normalizedX = oldRect.Width > 0 ? (viewportPoint.X - oldRect.X) / oldRect.Width : 0.5;
        double normalizedY = oldRect.Height > 0 ? (viewportPoint.Y - oldRect.Y) / oldRect.Height : 0.5;
        double centerX = viewportWidth / 2.0;
        double centerY = viewportHeight / 2.0;
        double newWidth = baseRect.Width * newZoom;
        double newHeight = baseRect.Height * newZoom;
        double desiredLeft = viewportPoint.X - normalizedX * newWidth;
        double desiredTop = viewportPoint.Y - normalizedY * newHeight;
        double newPanX = desiredLeft - centerX - (baseRect.X - centerX) * newZoom;
        double newPanY = desiredTop - centerY - (baseRect.Y - centerY) * newZoom;
        return ClampViewport(newZoom, newPanX, newPanY, viewportWidth, viewportHeight);
    }

    private void ClampPanForCurrentSize()
    {
        if (ActualWidth <= 1 || ActualHeight <= 1 || _image == null)
        {
            return;
        }

        (_zoom, _panX, _panY) = ClampViewportForImage(_zoom, _panX, _panY, ActualWidth, ActualHeight);
    }

    private (double Zoom, double PanX, double PanY) ClampViewportForImage(
        double zoom,
        double panX,
        double panY,
        double viewportWidth,
        double viewportHeight)
    {
        if (_image == null || viewportWidth <= 1 || viewportHeight <= 1)
        {
            return (zoom, 0.0, 0.0);
        }

        Rect baseRect = ComputeBaseContentRect(viewportWidth, viewportHeight, _image.PixelWidth, _image.PixelHeight);
        double drawWidth = baseRect.Width * zoom;
        double drawHeight = baseRect.Height * zoom;
        double maxPanX = Math.Max(0.0, (drawWidth - viewportWidth) / 2.0);
        double maxPanY = Math.Max(0.0, (drawHeight - viewportHeight) / 2.0);
        return (zoom, Math.Clamp(panX, -maxPanX, maxPanX), Math.Clamp(panY, -maxPanY, maxPanY));
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (_image != null)
        {
            (_zoom, _panX, _panY) = ClampViewportForImage(_zoom, _panX, _panY, ActualWidth, ActualHeight);
        }
    }

    private static Pen FreezePen(Pen pen)
    {
        pen.Freeze();
        return pen;
    }

    private static BitmapSource? LoadImage(string? fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            using FileStream stream = new(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private static void DrawCenteredMessage(DrawingContext dc, string message, double width, double height)
    {
        var formatted = new FormattedText(
            message,
            CultureInfo.GetCultureInfo("zh-CN"),
            FlowDirection.LeftToRight,
            new Typeface(UiFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            13.0,
            DimTextBrush,
            VisualTreeHelper.GetDpi(new DrawingVisual()).PixelsPerDip)
        {
            TextAlignment = TextAlignment.Center,
            MaxTextWidth = Math.Max(80, width - 32),
        };

        dc.DrawText(formatted, new Point(Math.Max(12, (width - formatted.Width) / 2.0), Math.Max(12, (height - formatted.Height) / 2.0)));
    }

    private static Color ParseColor(string? hex, Color fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                string value = hex.Trim();
                if (value.Length == 7)
                {
                    value = "#FF" + value[1..];
                }

                if (value.Length == 9 && value[0] == '#')
                {
                    return Color.FromArgb(
                        Convert.ToByte(value.Substring(1, 2), 16),
                        Convert.ToByte(value.Substring(3, 2), 16),
                        Convert.ToByte(value.Substring(5, 2), 16),
                        Convert.ToByte(value.Substring(7, 2), 16));
                }
            }
        }
        catch
        {
            // 回退颜色。
        }

        return fallback;
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}

internal static class UiBrushes
{
    public static Brush FromHex(string? hex, Color fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                string value = hex.Trim();
                if (value.Length == 7)
                {
                    value = "#FF" + value[1..];
                }

                if (value.Length == 9 && value[0] == '#')
                {
                    var brush = new SolidColorBrush(Color.FromArgb(
                        Convert.ToByte(value.Substring(1, 2), 16),
                        Convert.ToByte(value.Substring(3, 2), 16),
                        Convert.ToByte(value.Substring(5, 2), 16),
                        Convert.ToByte(value.Substring(7, 2), 16)));
                    brush.Freeze();
                    return brush;
                }
            }
        }
        catch
        {
            // 使用兜底色。
        }

        var fallbackBrush = new SolidColorBrush(fallback);
        fallbackBrush.Freeze();
        return fallbackBrush;
    }
}
