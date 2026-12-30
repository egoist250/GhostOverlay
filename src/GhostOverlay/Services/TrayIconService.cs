using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace GhostOverlay.Services;

/// <summary>系统托盘图标与菜单：状态、暂停/恢复、地图查询、鬼魂查询、手动结束调查、设置、退出。</summary>
internal sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _resumeItem;
    private readonly ToolStripMenuItem _mapQueryItem;
    private readonly ToolStripMenuItem _ghostQueryItem;
    private readonly ToolStripMenuItem _endSurveyItem;
    private readonly Icon _icon;

    private string _lastStatusText = string.Empty;
    private string _lastTooltip = string.Empty;
    private bool? _lastPaused;
    private bool? _lastMapEnabled;
    private bool? _lastEndSurveyEnabled;
    private bool _disposed;

    public TrayIconService(
        Action onOpenSettings,
        Action onPause,
        Action onResume,
        Action onExit,
        Action onOpenMapQuery,
        Action onOpenGhostQuery,
        Action onEndSurvey)
    {
        _statusItem = new ToolStripMenuItem("状态：启动中") { Enabled = false };

        _pauseItem = new ToolStripMenuItem("暂停全部辅助显示");
        _pauseItem.Click += (_, _) => onPause();

        _resumeItem = new ToolStripMenuItem("恢复全部辅助显示") { Enabled = false };
        _resumeItem.Click += (_, _) => onResume();

        _mapQueryItem = new ToolStripMenuItem("地图查询 / 选择地图…");
        _mapQueryItem.Click += (_, _) => onOpenMapQuery();

        _ghostQueryItem = new ToolStripMenuItem("鬼魂查询与证据筛选…");
        _ghostQueryItem.Click += (_, _) => onOpenGhostQuery();

        _endSurveyItem = new ToolStripMenuItem("结束调查并清空本局");
        _endSurveyItem.Click += (_, _) => onEndSurvey();

        var settingsItem = new ToolStripMenuItem("设置…");
        settingsItem.Click += (_, _) => onOpenSettings();

        var exitItem = new ToolStripMenuItem("退出");
        exitItem.Click += (_, _) => onExit();

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange(new ToolStripItem[]
        {
            _statusItem,
            new ToolStripSeparator(),
            _pauseItem,
            _resumeItem,
            new ToolStripSeparator(),
            _mapQueryItem,
            _ghostQueryItem,
            _endSurveyItem,
            new ToolStripSeparator(),
            settingsItem,
            new ToolStripSeparator(),
            exitItem,
        });

        _icon = LoadTrayIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "GhostOverlay",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _notifyIcon.DoubleClick += (_, _) => onOpenGhostQuery();
    }

    public void UpdateState(
        string statusText,
        string tooltip,
        bool isPaused,
        bool gamePresent,
        bool surveyActive,
        bool ghostQueryOpen)
    {
        if (_disposed)
        {
            return;
        }

        if (_lastStatusText != statusText)
        {
            _statusItem.Text = "状态：" + statusText;
            _lastStatusText = statusText;
        }

        string clippedTooltip = Truncate(tooltip, 63);
        if (_lastTooltip != clippedTooltip)
        {
            _notifyIcon.Text = clippedTooltip;
            _lastTooltip = clippedTooltip;
        }

        if (_lastPaused != isPaused)
        {
            _pauseItem.Enabled = !isPaused;
            _resumeItem.Enabled = isPaused;
            _lastPaused = isPaused;
        }

        if (_lastMapEnabled != gamePresent)
        {
            _lastMapEnabled = gamePresent;
            _mapQueryItem.Enabled = gamePresent;
        }

        bool endSurveyEnabled = surveyActive || ghostQueryOpen;
        if (_lastEndSurveyEnabled != endSurveyEnabled)
        {
            _lastEndSurveyEnabled = endSurveyEnabled;
            _endSurveyItem.Enabled = endSurveyEnabled;
        }
    }

    public void ShowInfo(string title, string message) => ShowBalloon(title, message, ToolTipIcon.Info, 3500);

    public void ShowWarning(string title, string message) => ShowBalloon(title, message, ToolTipIcon.Warning, 5000);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menu.Dispose();
        }
        finally
        {
            _icon.Dispose();
        }
    }

    private void ShowBalloon(string title, string message, ToolTipIcon icon, int timeoutMs)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _notifyIcon.ShowBalloonTip(timeoutMs, title, Truncate(message, 240), icon);
        }
        catch
        {
            // 托盘气泡失败不影响主流程。
        }
    }

    private static Icon LoadTrayIcon()
    {
        try
        {
            var resourceUri = new Uri("pack://application:,,,/GhostOverlay;component/Assets/GhostOverlay.ico", UriKind.Absolute);
            System.Windows.Resources.StreamResourceInfo? resource = System.Windows.Application.GetResourceStream(resourceUri);
            if (resource?.Stream != null)
            {
                using Stream stream = resource.Stream;
                return new Icon(stream);
            }
        }
        catch
        {
            // 内嵌图标异常时退回系统默认图标。
        }

        return (Icon)SystemIcons.Application.Clone();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
