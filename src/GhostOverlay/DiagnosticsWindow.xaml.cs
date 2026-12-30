using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using GhostOverlay.Interop;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay;

/// <summary>
/// 只读诊断窗口（--diagnostics）：显示 Windows 游戏窗口检测、客户区分辨率、DPI 与资料库状态。
/// V1.0 查询工具不进行截图、视觉识别、OCR、日志同步或键鼠推断；诊断仅用于核对窗口适配。
/// </summary>
public partial class DiagnosticsWindow : Window
{
    private readonly GameDataRepository _repository;
    private readonly AppLogger _logger;
    private readonly GameWindowTracker _tracker = new();
    private readonly DispatcherTimer _timer;
    private bool _disposed;
    private long _nextRediscoveryAt;
    private GameWindowSnapshot? _snapshot;
    private string _lastRenderedText = string.Empty;

    internal DiagnosticsWindow(GameDataRepository repository, AppLogger logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(logger);
        _repository = repository;
        _logger = logger;
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += OnTimerTick;
        Loaded += (_, _) => _timer.Start();
        Closed += (_, _) => DisposeDiagnostics();
    }

    private void DisposeDiagnostics()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            long now = Environment.TickCount64;
            bool rediscover = now >= _nextRediscoveryAt;
            if (rediscover)
            {
                _nextRediscoveryAt = now + (_snapshot.HasValue ? 4000 : 1000);
            }

            _snapshot = _tracker.Poll(rediscover);
        }
        catch (Exception ex)
        {
            _logger.Error("诊断轮询异常", ex);
        }

        string text = BuildText();
        if (text == _lastRenderedText)
        {
            return;
        }

        _lastRenderedText = text;
        DiagnosticsText.Text = text;
        FooterText.Text = _snapshot.HasValue
            ? $"游戏窗口已检测 · 客户区 {_snapshot.Value.ClientArea.Width}×{_snapshot.Value.ClientArea.Height} 物理像素"
            : "未检测到 Phasmophobia 窗口，等待游戏启动...";
    }

    private string BuildText()
    {
        var builder = new StringBuilder();
        builder.AppendLine("GhostOverlay V1.2.3 手动查询诊断（--diagnostics）");
        builder.AppendLine("说明：本版本不读取游戏内存、不注入、不模拟输入、不截图/OCR、不同步日志；仅做 Windows 窗口检测与纯手动查询。");
        builder.AppendLine();
        if (!_snapshot.HasValue)
        {
            builder.AppendLine("【游戏窗口】未检测到 Phasmophobia 窗口（等待启动）");
            builder.AppendLine("【游戏实际分辨率】-");
            builder.AppendLine("【DPI 缩放比例】-");
            builder.AppendLine("【前台/最小化】-");
        }
        else
        {
            GameWindowSnapshot current = _snapshot.Value;
            double dpi = TryGetDpi(current.Handle);
            builder.AppendLine($"【游戏窗口】已检测  HWND=0x{current.Handle.ToInt64():X}");
            builder.AppendLine(current.HasClientArea
                ? $"【游戏实际分辨率】{current.ClientArea.Width} × {current.ClientArea.Height} 物理像素（客户区）"
                : "【游戏实际分辨率】客户区不可用（最小化或尚未创建）");
            builder.AppendLine($"【DPI 缩放比例】{dpi / 96.0 * 100:0.#}%（{dpi:0} DPI，PerMonitorV2 物理像素）");
            builder.AppendLine($"【前台/最小化】{((current.IsForeground ? "前台" : "非前台（地图浮窗隐藏）"))} / {(current.IsMinimized ? "已最小化" : "正常")}");
        }

        builder.AppendLine();
        builder.AppendLine("【V1.2.3 手动查询功能】");
        builder.AppendLine("  地图查询：F6 打开/关闭左侧地图窗口（未选图时先弹出中文地图选择），F10 进入/退出面板内选图与拖动状态。");
        builder.AppendLine("  地图面板：纸面调查手册外观；地图标题下拉选图、入口方案与楼层分开选择、底图等比完整显示；地图内可独立滚轮/按钮缩放、左键拖动与复位；编号图例点击联动高亮并显示房间/说明。");
        builder.AppendLine("  褐石高中受限版：先选择“正门开放 / 左侧楼梯 / 右侧楼梯”，未选前不绘点；选定后只汇总当前方案 7 件。");
        builder.AppendLine("  鬼魂查询：F7 打开/关闭右侧窗口；七项证据三态（未处理/确认/排除）、候选计数、三列日志顺序未命中置灰、仅看候选；同窗中文速查短卡，整行“详情”可展开/收起完整资料。");
        builder.AppendLine("  F8 当前方案内切层；F9 暂停/恢复并保留状态；F6/F7 可并存；切到其他软件暂时隐藏，切回仅恢复先前可见面板。");
        builder.AppendLine("  窗口复用：F6/F7 普通关闭改为隐藏复用同一窗口实例，仅在退出/结束调查/游戏失效时销毁释放。");
        builder.AppendLine("  状态保存：窗口关闭/隐藏/失焦/暂停/缩放/切换地图均不清空证据、排除、候选、搜索与已选鬼魂；仅重置筛选、结束调查或退出清空。");
        builder.AppendLine("  手动结束调查：Ctrl+F12、托盘菜单或面板按钮清空本局状态；仅勾选“记住设置”并保存时写入程序旁 portable-settings.json。");
        builder.AppendLine();
        builder.AppendLine("【资料库】");
        builder.AppendLine($"  鬼魂 {_repository.Ghosts.Count} 只；地图 {_repository.Maps.Count} 张；Atlas 图层 {_repository.FloorCount} 个；诅咒物品主点位 {_repository.CursedPossessionCount} 条；底图缺失 {_repository.MissingMapImageCount} 个");
        builder.AppendLine($"  数据错误 {_repository.DataIssues.Count}；警告 {_repository.DataWarnings.Count}；Atlas 已加载={_repository.AtlasLoaded}");
        if (_repository.DataIssues.Count > 0)
        {
            builder.AppendLine("  数据错误列表：");
            foreach (string issue in _repository.DataIssues.Take(10))
            {
                builder.AppendLine("    - " + issue);
            }
        }

        builder.AppendLine();
        builder.AppendLine("【最近日志】（纯内存，最近 20 条，进程退出即丢弃）");
        string recentLogs = _logger.FormatRecent(20);
        if (string.IsNullOrWhiteSpace(recentLogs))
        {
            builder.AppendLine("  （暂无日志）");
        }
        else
        {
            builder.AppendLine(recentLogs);
        }

        return builder.ToString();
    }

    private static double TryGetDpi(IntPtr hwnd)
    {
        try
        {
            uint dpi = NativeMethods.GetDpiForWindow(hwnd);
            return dpi >= 48 ? dpi : 96.0;
        }
        catch (EntryPointNotFoundException)
        {
            return 96.0;
        }
        catch (DllNotFoundException)
        {
            return 96.0;
        }
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(DiagnosticsText.Text ?? string.Empty);
            FooterText.Text = "当前诊断文本已复制到剪贴板（未写入磁盘）。";
        }
        catch (Exception ex)
        {
            FooterText.Text = "复制失败：" + ex.Message;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
