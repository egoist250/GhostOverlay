using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using GhostOverlay.Interop;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay;

/// <summary>
/// V1.2.3 纯手动查询协调器（UI 线程）：
/// - 仅通过进程名/Win32 窗口信息跟踪游戏窗口与所在显示器工作区；不读内存、不注入、不模拟输入、不截图。
/// - F6 打开/关闭左侧地图窗口；尚未选图时先弹出地图选择。F7 独立打开/关闭右侧鬼魂查询窗口，两者可并存。
/// - 快捷键在游戏前台或本应用交互窗口前台时响应；切到其他软件暂时隐藏，切回仅恢复先前可见面板。
/// - F8 当前方案内切层；F9 暂停/恢复（保留全部状态）；F10 搜索选图；Ctrl+F12 或面板按钮结束调查并清空。
/// - 所有本局查询状态保存在 QuerySession，不随窗口构造/关闭/隐藏/缩放/切换地图而清空。
/// </summary>
internal sealed class OverlayController : IDisposable
{
    private const int ActiveTickMs = 50;
    private const int UnfocusedTickMs = 200;
    private const int NoGameTickMs = 1000;
    private const int NoGameRediscoverMs = 1000;
    private const int GameRediscoverMs = 4000;

    private readonly GameDataRepository _repository;
    private readonly AppLogger _logger;
    private readonly GameWindowTracker _tracker = new();
    private readonly QuerySession _session = new();
    private readonly KeyboardShortcutMonitor _shortcutMonitor = new();
    private readonly DispatcherTimer _pollTimer;

    private UserSettings _settings;
    private IReadOnlyDictionary<ShortcutAction, HotkeyGesture> _shortcuts;
    private TrayIconService? _tray;
    private MapQueryWindow? _mapWindow;
    private GhostQueryWindow? _ghostWindow;
    private Window? _activeDialog;

    private bool _disposed;
    private bool _dialogOpen;
    private bool _inputNeedsSync = true;
    private bool _wasAllowedForeground;
    private bool _wasGamePresent;
    private long _nextRediscoveryAt;
    private IntPtr _lastGameHandle;
    private GameWindowSnapshot? _latestSnapshot;
    private string? _lastTickError;
    private int _ghostActivationGeneration;

    // V1.2.0 定位/焦点模型：默认位置唯一入口是 PanelDock.Arrange（游戏客户区物理像素 + Anchor）。
    // 只在窗口首次显示、游戏客户区变化、缩放变化、设置恢复默认位置或用户拖动提交后重排。
    private PanelDock.Box? _lastClientBox;
    private double _lastMapScalePercent = double.NaN;
    private double _lastGhostScalePercent = double.NaN;
    private bool _layoutDirty = true;
    private bool _focusBorrowedFromGame;
    private bool _lastTickSawOwnForeground;
    private IntPtr _lastTickForeground;

    public OverlayController(GameDataRepository repository, UserSettings settings, AppLogger logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(logger);
        _repository = repository;
        _settings = settings.Clone();
        _logger = logger;
        _shortcuts = ShortcutResolver.Resolve(_settings);
        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(NoGameTickMs) };
    }

    internal QuerySession Session => _session;

    internal MapQueryWindow? CurrentMapWindow => _mapWindow;

    internal GhostQueryWindow? CurrentGhostWindow => _ghostWindow;

    internal UserSettings CurrentSettings => _settings.Clone();

    internal bool IsDialogOpen => _dialogOpen;

    internal int MapWindowCreateCount { get; private set; }

    internal int GhostWindowCreateCount { get; private set; }

    internal int MapShowCount { get; private set; }

    internal int MapHideCount { get; private set; }

    internal int GhostShowCount { get; private set; }

    internal int GhostHideCount { get; private set; }

    /// <summary>测试用：覆盖窗口激活调用，用于模拟首次激活失败并验证延迟重试保护。</summary>
    internal Func<Window, bool>? ActivateWindowOverrideForTest { get; set; }

    /// <summary>测试用：覆盖实时前台窗口查询，避免离线测试受桌面上其他真实应用前台状态干扰。</summary>
    internal Func<IntPtr>? ForegroundWindowProviderForTest { get; set; }

    /// <summary>测试用：覆盖主循环的游戏窗口发现结果，便于离线确定性验证 Tick（不影响生产路径）。</summary>
    internal Func<bool, GameWindowSnapshot?>? TrackerPollOverrideForTest { get; set; }

    /// <summary>测试用：覆盖“归还游戏焦点”调用，用于在无真实前台控制权的离线环境验证焦点决策。</summary>
    internal Func<IntPtr, bool>? ReturnFocusToGameOverrideForTest { get; set; }

    private IntPtr GetForegroundWindow() =>
        ForegroundWindowProviderForTest != null
            ? ForegroundWindowProviderForTest()
            : NativeMethods.GetForegroundWindow();

    internal void SetLatestSnapshotForTest(GameWindowSnapshot? snapshot) => _latestSnapshot = snapshot;

    internal void SyncWindowVisibilityForTest(bool allowedForeground) => SyncWindowVisibility(allowedForeground);

    internal void ApplyPreviewSettingsForTest(UserSettings preview) => ApplyPreviewSettings(preview);

    internal bool ComputeAllowedForegroundForTest(GameWindowSnapshot current, out bool ownForeground, out bool gameForeground) =>
        ComputeAllowedForeground(current, out ownForeground, out gameForeground);

    internal void SimulateGameLostForTest() => HandleGameLost();

    public void Start()
    {
        _tray = new TrayIconService(
            onOpenSettings: OpenSettingsDialog,
            onPause: () => SetPausedByUser(paused: true, source: "托盘菜单"),
            onResume: () => SetPausedByUser(paused: false, source: "托盘菜单"),
            onExit: RequestExit,
            onOpenMapQuery: OpenMapSelectorFromTray,
            onOpenGhostQuery: OpenGhostQueryFromTray,
            onEndSurvey: () => EndSurveyFromUser("托盘菜单"));

        _logger.Info(
            $"资料库：鬼魂 {_repository.Ghosts.Count}，地图 {_repository.Maps.Count}，图层 {_repository.FloorCount}，" +
            $"主点位 {_repository.CursedPossessionCount}，备用点位 {_repository.AlternateCursedPossessionCount}，" +
            $"底图缺失 {_repository.MissingMapImageCount}，数据错误 {_repository.DataIssues.Count}，警告 {_repository.DataWarnings.Count}。");
        _logger.Info(
            $"V1.2.3 手动查询启动：界面大小 {UiScale.Format(_settings.UiScalePercent)}；游戏默认静默；" +
            "F6 地图、F7 鬼魂查询、F8 切层、F9 暂停、F10 选图、Ctrl+F12 结束调查；不截图/不读内存/不模拟输入。");

        if (_repository.HasErrors)
        {
            _tray.ShowWarning("GhostOverlay 资料库校验异常", $"发现 {_repository.DataIssues.Count} 项数据错误，请运行 --preview 查看详情。");
        }

        _pollTimer.Tick += OnPollTimerTick;
        _pollTimer.Start();
        Tick();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pollTimer.Stop();
        _pollTimer.Tick -= OnPollTimerTick;
        ClosePanelsInternal();
        _tray?.Dispose();
        _tray = null;
        _wasGamePresent = false;
    }

    private void OnPollTimerTick(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            Tick();
            _lastTickError = null;
        }
        catch (Exception ex)
        {
            if (_lastTickError != ex.Message)
            {
                _lastTickError = ex.Message;
                _logger.Error("主循环轮询异常", ex);
                try
                {
                    _tray?.ShowWarning("GhostOverlay 运行异常", "界面刷新异常，已记录到内存日志；可运行 --diagnostics 查看。");
                }
                catch
                {
                }
            }

            try
            {
                HidePanels();
            }
            catch
            {
            }
        }
    }

    private void Tick()
    {
        long now = Environment.TickCount64;
        bool rediscover = now >= _nextRediscoveryAt;
        if (rediscover)
        {
            // 有游戏时复用缓存句柄，仅每 4 秒完整重新发现一次；无游戏时每 1 秒搜索一次。
            _nextRediscoveryAt = now + (_latestSnapshot.HasValue ? GameRediscoverMs : NoGameRediscoverMs);
        }

        GameWindowSnapshot? snapshot = TrackerPollOverrideForTest != null
            ? TrackerPollOverrideForTest(rediscover)
            : _tracker.Poll(rediscover);
        _latestSnapshot = snapshot;
        bool gamePresent = snapshot.HasValue;
        IntPtr currentHandle = snapshot?.Handle ?? IntPtr.Zero;

        if (gamePresent && !_wasGamePresent)
        {
            _wasGamePresent = true;
            _lastGameHandle = currentHandle;
            _inputNeedsSync = true;
            _logger.Info($"检测到 Phasmophobia 窗口（HWND=0x{currentHandle.ToInt64():X}），默认静默，等待玩家主动查询。");
        }
        else if (!gamePresent && _wasGamePresent)
        {
            _wasGamePresent = false;
            _lastGameHandle = IntPtr.Zero;
            HandleGameLost();
        }
        else if (gamePresent && _lastGameHandle != IntPtr.Zero && _lastGameHandle != currentHandle)
        {
            _lastGameHandle = currentHandle;
            _logger.Info("检测到游戏窗口句柄变化，清空上一窗口状态。");
            ClearSurveyState("游戏窗口重建");
        }

        if (!gamePresent)
        {
            _latestSnapshot = null;
            _inputNeedsSync = true;
            _wasAllowedForeground = false;
            // 游戏不在时地图窗口隐藏；玩家从托盘显式打开的鬼魂查询窗口保持可见（可正常关闭），默认仍静默。
            HideMapWindow();
            if (!_session.GhostPanelOpen || _ghostWindow is not { IsVisible: true })
            {
                HideGhostWindow();
            }

            if (_dialogOpen)
            {
                // 游戏不在时也可从托盘打开设置/选图：同样按实时前台决定对话框是否置顶；切到其他程序时收起鬼魂面板但保留状态。
                bool dialogOwnForeground = IsOwnWindowForeground(GetForegroundWindow());
                ApplyDialogForegroundState(dialogOwnForeground);
                if (!dialogOwnForeground && _session.GhostPanelOpen)
                {
                    HideGhostWindow();
                }
                else if (dialogOwnForeground && !_session.IsPaused && _session.GhostPanelOpen && _ghostWindow is { IsVisible: false } &&
                         GetNoGameWorkAreaBox() is PanelDock.Box available)
                {
                    ShowGhostWindow(available, activateForInteraction: false);
                    ApplyPanelInteraction();
                }
            }

            UpdateTray(null);
            SetTimerInterval(NoGameTickMs);
            return;
        }

        GameWindowSnapshot current = snapshot!.Value;
        PanelDock.Box? clientBox = GameClientArea.TryGetBox(current.Handle);
        if (clientBox is not PanelDock.Box currentClient)
        {
            // 游戏最小化或客户区无效：先按实时前台归属判断。
            // 若本应用交互窗口（地图/鬼魂/对话框）仍在前台（例如独占全屏失焦导致游戏被最小化），
            // 保留面板可见与状态，跳过重排、不写回异常尺寸/位置；其他程序前台时才隐藏。
            UpdateForegroundTracking(current.Handle);
            bool allowed = ComputeAllowedForeground(current, out bool ownInForeground, out _);
            _wasAllowedForeground = false;
            _inputNeedsSync = true;
            if (_dialogOpen)
            {
                ApplyDialogForegroundState(ownInForeground);
            }

            if (ownInForeground)
            {
                // 保留最近一次有效客户区仅用于最小化期间恢复此前已隐藏的已有面板；不重排异常尺寸、不写 Anchor，
                // _layoutDirty 保证客户区恢复有效后重新正常布局。
                _layoutDirty = true;
                if (!_session.IsPaused)
                {
                    if (_dialogOpen)
                    {
                        RestorePanelsForDialogWithoutClientArea();
                    }
                    else
                    {
                        SyncWindowVisibility(allowed, preserveOwnForegroundWithoutClientArea: true);
                    }
                }

                UpdateTray(current);
                SetTimerInterval(UnfocusedTickMs);
                return;
            }

            // 本应用不在前台（其他软件前台或游戏已最小化且用户离开）：仅隐藏，不关闭，保留全部状态。
            HidePanels();
            _layoutDirty = true;
            _focusBorrowedFromGame = false;
            UpdateTray(current);
            SetTimerInterval(UnfocusedTickMs);
            return;
        }

        if (_lastClientBox is not PanelDock.Box lastClient || lastClient != currentClient)
        {
            _lastClientBox = currentClient;
            _layoutDirty = true;
        }

        UpdateForegroundTracking(current.Handle);

        if (_dialogOpen)
        {
            // 设置/选图对话框打开期间按实时前台许可处理：游戏或本应用（对话框/面板）前台时保持可见并实时预览；
            // 其他程序前台时隐藏面板并暂停对话框置顶（保留 _dialogOpen/对话框实例与全部状态），回到本应用/游戏后恢复。
            _inputNeedsSync = true;
            _wasAllowedForeground = false;
            bool dialogAllowed = ComputeAllowedForeground(current, out _, out _);
            ApplyDialogForegroundState(dialogAllowed);
            SyncWindowVisibility(dialogAllowed);

            UpdateTray(current);
            SetTimerInterval(UnfocusedTickMs);
            return;
        }

        bool allowedForeground = ComputeAllowedForeground(current, out bool ownForeground, out bool gameForeground);
        if (allowedForeground)
        {
            if (!_wasAllowedForeground || _inputNeedsSync)
            {
                _shortcutMonitor.SyncStates(_shortcuts);
                _inputNeedsSync = false;
            }

            _wasAllowedForeground = true;
            HandleShortcuts();

            // 快捷键可能触发选图/设置模态框；重新计算前台许可，避免误隐藏。
            if (!_dialogOpen)
            {
                allowedForeground = ComputeAllowedForeground(current, out ownForeground, out gameForeground);
                SyncWindowVisibility(allowedForeground);
            }
        }
        else
        {
            _wasAllowedForeground = false;
            _inputNeedsSync = true;
            // 切到其他软件/最小化时只隐藏不关闭，保留窗口打开意图与全部查询状态；切回仅恢复先前可见面板。
            SyncWindowVisibility(false);
        }

        if (!_dialogOpen && _layoutDirty)
        {
            ArrangeVisiblePanels(currentClient);
        }

        UpdateTray(current);
        SetTimerInterval(allowedForeground ? ActiveTickMs : UnfocusedTickMs);
    }

    /// <summary>
    /// 跟踪前台归属：只有“从游戏交还/由本插件取得”的焦点才允许在最后一个交互界面关闭时归还游戏；
    /// Alt+Tab 到其他程序后清除借用标记，之后绝不抢回焦点。
    /// </summary>
    private void UpdateForegroundTracking(IntPtr gameHwnd)
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground == _lastTickForeground)
        {
            return;
        }

        bool own = IsOwnWindowForeground(foreground);
        bool game = foreground != IntPtr.Zero && foreground == gameHwnd;
        if (own)
        {
            if (_lastTickSawOwnForeground == false && _lastTickForeground == gameHwnd)
            {
                _focusBorrowedFromGame = true;
            }
            else if (_lastTickForeground == IntPtr.Zero || _lastTickForeground == gameHwnd)
            {
                _focusBorrowedFromGame = true;
            }
        }
        else if (!game && foreground != IntPtr.Zero)
        {
            _focusBorrowedFromGame = false;
        }

        _lastTickSawOwnForeground = own;
        _lastTickForeground = foreground;
    }

    /// <summary>所有交互界面的统一判定：F7 鬼魂面板、F10 选图状态、设置对话框任一生效即需要地图接收鼠标。</summary>
    private bool IsAnyInteractiveUiOpen =>
        _session.GhostPanelOpen || _session.MapPickerOpen || _dialogOpen;

    private bool IsMapInteractive => IsAnyInteractiveUiOpen;

    private void ApplyPanelInteraction()
    {
        if (_mapWindow != null)
        {
            bool interactive = IsMapInteractive;
            PanelWindowPlacement.SetClickThrough(_mapWindow, !interactive);
            _mapWindow.SetInteractive(interactive);
            _mapWindow.SetPickerOpen(_session.MapPickerOpen);
        }
    }

    private bool ComputeAllowedForeground(GameWindowSnapshot current, out bool ownForeground, out bool gameForeground)
    {
        // 统一使用同一次实时采集的前台窗口句柄判断游戏与插件窗口，避免混用旧快照 current.IsForeground
        // 造成“关闭 F7 归还游戏焦点后，同一 Tick 仍按旧快照误隐藏 F6 地图”的闪烁。
        IntPtr foreground = GetForegroundWindow();
        IntPtr gameHwnd = current.Handle;
        IntPtr mapHwnd = GetWindowHandle(_mapWindow);
        IntPtr ghostHwnd = GetWindowHandle(_ghostWindow);
        IntPtr dialogHwnd = GetWindowHandle(_activeDialog);
        gameForeground = gameHwnd != IntPtr.Zero &&
                         foreground == gameHwnd &&
                         !current.IsMinimized &&
                         current.HasClientArea;
        ownForeground = foreground != IntPtr.Zero &&
                        ((mapHwnd != IntPtr.Zero && foreground == mapHwnd) ||
                         (ghostHwnd != IntPtr.Zero && foreground == ghostHwnd) ||
                         (dialogHwnd != IntPtr.Zero && foreground == dialogHwnd));
        return IsForegroundAllowed(
            foreground,
            mapHwnd,
            ghostHwnd,
            gameForeground,
            current.IsMinimized,
            current.HasClientArea,
            dialogHwnd);
    }

    /// <summary>
    /// 前台许可策略：仅游戏前台，或本应用交互面板（地图/鬼魂查询窗口，含搜索框聚焦）前台时响应快捷键与保持显示；
    /// 切到其他软件或游戏最小化时隐藏（不关闭）。纯函数便于离线测试。
    /// </summary>
    internal static bool IsForegroundAllowed(
        IntPtr foregroundWindow,
        IntPtr mapWindowHandle,
        IntPtr ghostWindowHandle,
        bool gameForeground,
        bool gameMinimized,
        bool gameHasClientArea,
        IntPtr dialogWindowHandle = default)
    {
        bool ownForeground = foregroundWindow != IntPtr.Zero &&
                             ((mapWindowHandle != IntPtr.Zero && foregroundWindow == mapWindowHandle) ||
                              (ghostWindowHandle != IntPtr.Zero && foregroundWindow == ghostWindowHandle) ||
                              (dialogWindowHandle != IntPtr.Zero && foregroundWindow == dialogWindowHandle));
        // 本应用交互窗口在前台时始终允许交互：独占全屏游戏失焦时可能被系统最小化，
        // 不能因此把刚取得焦点的 F7 面板立刻隐藏。
        if (ownForeground)
        {
            return true;
        }

        if (gameMinimized || !gameHasClientArea)
        {
            return false;
        }

        return gameForeground;
    }

    private bool IsOwnWindowForeground(IntPtr foreground)
    {
        if (foreground == IntPtr.Zero)
        {
            return false;
        }

        IntPtr mapHwnd = GetWindowHandle(_mapWindow);
        IntPtr ghostHwnd = GetWindowHandle(_ghostWindow);
        IntPtr dialogHwnd = GetWindowHandle(_activeDialog);
        return (mapHwnd != IntPtr.Zero && foreground == mapHwnd) ||
               (ghostHwnd != IntPtr.Zero && foreground == ghostHwnd) ||
               (dialogHwnd != IntPtr.Zero && foreground == dialogHwnd);
    }

    /// <summary>
    /// 设置/选图模态对话框的置顶与前台策略：游戏/本应用在前台时保持 Topmost；
    /// 切到其他程序时取消置顶、临时恢复任务栏入口并置于当前前台应用之后，
    /// 避免 Topmost 模态对话框压住其他软件，同时仍可从任务栏/Alt+Tab 切回；不隐藏/不关闭对话框、不改变焦点。
    /// </summary>
    private void ApplyDialogForegroundState(bool ownOrGameForeground)
    {
        Window? dialog = _activeDialog;
        if (dialog == null)
        {
            return;
        }

        try
        {
            if (ownOrGameForeground)
            {
                if (dialog.ShowInTaskbar)
                {
                    dialog.ShowInTaskbar = false;
                }

                if (!dialog.Topmost)
                {
                    dialog.Topmost = true;
                }
            }
            else
            {
                if (dialog.Topmost)
                {
                    dialog.Topmost = false;
                }

                if (!dialog.ShowInTaskbar)
                {
                    dialog.ShowInTaskbar = true;
                }

                // WPF 取消 Topmost 会把窗口放到普通窗口带顶部，可能仍盖住当前前台的其他应用；
                // 这里主动插到实时前台窗口之后，不激活、不移动、不改变尺寸。
                IntPtr dialogHwnd = GetWindowHandle(dialog);
                IntPtr foreground = GetForegroundWindow();
                if (dialogHwnd != IntPtr.Zero && foreground != IntPtr.Zero && foreground != dialogHwnd)
                {
                    NativeMethods.SetWindowPos(
                        dialogHwnd,
                        foreground,
                        0,
                        0,
                        0,
                        0,
                        0x0001 | 0x0002 | 0x0010);
                }
            }
        }
        catch
        {
            // 对话框可能正在关闭；置顶/任务栏切换失败不得影响模态循环返回与焦点。
        }
    }

    private static PanelDock.Box? GetNoGameWorkAreaBox() =>
        MonitorLayout.TryGetWorkArea(IntPtr.Zero, out PixelRect workArea, out _)
            ? PanelWindowPlacement.ToDockBox(workArea)
            : null;

    /// <summary>
    /// 游戏最小化/无客户区但对话框仍在前台：按最近有效客户区恢复此前因切到其他程序而隐藏的已有面板；
    /// 不新建窗口、不重排异常尺寸、不写 Anchor、不抢焦点，待客户区恢复后由正常布局接管。
    /// </summary>
    private void RestorePanelsForDialogWithoutClientArea()
    {
        if (_lastClientBox is not PanelDock.Box lastClient)
        {
            ApplyPanelInteraction();
            return;
        }

        bool mapWanted = _session.IsMapWindowRequested(_settings.MapPanelMode) || _session.MapPickerOpen;
        if (mapWanted && _mapWindow is { IsVisible: false })
        {
            ShowMapWindow(lastClient);
        }
        else if (!mapWanted && _mapWindow is { IsVisible: true })
        {
            HideMapWindow();
        }

        if (_session.IsGhostWindowRequested && _ghostWindow is { IsVisible: false })
        {
            ShowGhostWindow(lastClient, activateForInteraction: false);
        }
        else if (!_session.IsGhostWindowRequested && _ghostWindow is { IsVisible: true })
        {
            HideGhostWindow();
        }

        ApplyPanelInteraction();
    }

    private static IntPtr GetWindowHandle(Window? window)
    {
        if (window == null)
        {
            return IntPtr.Zero;
        }

        try
        {
            return new WindowInteropHelper(window).Handle;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    private bool IsWindowForeground(IntPtr hwnd) =>
        hwnd != IntPtr.Zero && GetForegroundWindow() == hwnd;

    private void HandleShortcuts()
    {
        bool holdWasDown = _session.HoldMapKeyDown;
        IReadOnlyList<ShortcutAction> triggered = _shortcutMonitor.Poll(
            _shortcuts,
            _session.IsPaused ? ShortcutAction.PauseResume : null,
            out bool mapKeyDown);
        _session.SetHoldMapKeyDown(_settings.MapPanelMode == MapPanelActivationMode.Hold && mapKeyDown);

        if (triggered.Count == 0)
        {
            if (holdWasDown != _session.HoldMapKeyDown)
            {
                SyncWindowVisibility(ComputeAllowedForeground(_latestSnapshot!.Value, out _, out _));
            }

            return;
        }

        foreach (ShortcutAction action in triggered)
        {
            HandleAction(action);
        }
    }

    internal void HandleAction(ShortcutAction action)
    {
        switch (action)
        {
            case ShortcutAction.PauseResume:
                TogglePauseByUser("快捷键 F9");
                break;

            case ShortcutAction.MapPanel:
                if (_session.IsPaused)
                {
                    break;
                }

                if (_settings.MapPanelMode == MapPanelActivationMode.Hold)
                {
                    if (!_session.HasMap)
                    {
                        OpenMapSelectorDialog();
                    }

                    break;
                }

                if (!_session.HasMap)
                {
                    OpenMapSelectorDialog();
                }
                else if (_session.MapPanelOpen)
                {
                    IntPtr mapHwnd = GetWindowHandle(_mapWindow);
                    bool mapWasForeground = IsWindowForeground(mapHwnd);
                    _session.SetMapPanelOpen(false);
                    // 用户明确按 F6 关闭地图：同时退出 F10 选图状态；临时隐藏（Alt+Tab/最小化）不走此路径。
                    CloseMapPickerInternal(applyFocus: false);
                    HideMapWindow();
                    _logger.Info("地图面板已关闭（F6），地图、楼层、方案与缩放状态保留。");
                    FinalizePanelClose(mapWasForeground, mapHwnd);
                }
                else
                {
                    _session.SetMapPanelOpen(true);
                    _logger.Info("地图面板已打开（F6），恢复本局地图、楼层、方案与缩放状态。");
                    SyncWindowVisibility(ComputeAllowedForeground(_latestSnapshot!.Value, out _, out _));
                }

                break;

            case ShortcutAction.GhostQuery:
                if (_session.IsPaused)
                {
                    break;
                }

                if (_session.GhostPanelOpen)
                {
                    IntPtr ghostHwnd = GetWindowHandle(_ghostWindow);
                    bool ghostWasForeground = IsWindowForeground(ghostHwnd);
                    _session.SetGhostPanelOpen(false);
                    HideGhostWindow();
                    _logger.Info("鬼魂查询面板已关闭（F7），证据标记、排除、搜索、详细介绍状态与已选鬼魂保留。");
                    // 若 F10 选图或设置仍打开，等待最后一个交互界面关闭后再恢复穿透与归还焦点。
                    FinalizePanelClose(ghostWasForeground, ghostHwnd);
                }
                else
                {
                    _session.SetGhostPanelOpen(true);
                    _logger.Info("鬼魂查询面板已打开（F7），进入鼠标交互状态并恢复本局证据标记与已选鬼魂。");
                    if (_latestSnapshot is GameWindowSnapshot openSnapshot &&
                        ComputeAllowedForeground(openSnapshot, out _, out _) &&
                        GameClientArea.TryGetBox(openSnapshot.Handle) is PanelDock.Box openClient)
                    {
                        ShowGhostWindow(openClient, activateForInteraction: true);
                        ApplyPanelInteraction();
                    }
                    else
                    {
                        SyncWindowVisibility(ComputeAllowedForeground(_latestSnapshot!.Value, out _, out _));
                    }
                }

                break;

            case ShortcutAction.NextFloor:
                if (_session.IsPaused || !_session.HasMap)
                {
                    break;
                }

                CycleCurrentFloor();
                break;

            case ShortcutAction.ManualMapSelect:
                if (!_session.IsPaused)
                {
                    ToggleMapPickerByHotkey();
                }

                break;

            case ShortcutAction.ManualEndRound:
                if (_session.IsSurveyActive)
                {
                    EndSurveyFromUser("快捷键 Ctrl+F12");
                }

                break;
        }
    }

    private void CycleCurrentFloor()
    {
        MapDefinition? map = _repository.FindMap(_session.MapId);
        if (map == null)
        {
            return;
        }

        if (RequiresLayoutChoice(map) && !_session.Map.IsLayoutChosen)
        {
            _logger.Info($"地图 {map.NameZh} 需先选择入口方案；F8 只在当前方案内切换楼层。");
            return;
        }

        (List<MapFloorDefinition> floors, string layoutLabel) = ResolveFloors(map, _session.Map);
        if (floors.Count <= 1)
        {
            _logger.Info($"地图 {map.NameZh} 当前方案（{layoutLabel}）只有一个楼层，F8 无需切换。");
            return;
        }

        _session.CycleFloor(floors.Count);
        int floorIndex = Math.Clamp(_session.Map.FloorIndex, 0, map.TotalFloorCount - 1);
        string scheme = map.AlternateLayouts.Count > 0 ? $"方案：{layoutLabel} / " : string.Empty;
        _logger.Info($"切换地图楼层：{scheme}{floors[_session.Map.FloorIndex].NameZh}（层 {_session.Map.FloorIndex + 1}/{floors.Count}）。");
        _mapWindow?.RefreshFromState();
    }

    private static bool RequiresLayoutChoice(MapDefinition map) =>
        map.RequiresLayoutChoice && map.AlternateLayouts.Count > 0;

    private static (List<MapFloorDefinition> Floors, string LayoutLabel) ResolveFloors(MapDefinition map, MapRoundState state)
    {
        if (map.AlternateLayouts.Count == 0)
        {
            return (map.Floors, string.Empty);
        }

        if (!state.IsLayoutChosen)
        {
            return (map.Floors, "待选入口方案");
        }

        if (!string.IsNullOrWhiteSpace(state.LayoutId) &&
            !string.Equals(state.LayoutId, "default", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(state.LayoutId, map.LayoutId, StringComparison.OrdinalIgnoreCase))
        {
            MapLayoutDefinition? layout = map.AlternateLayouts.FirstOrDefault(l =>
                string.Equals(l.LayoutId, state.LayoutId, StringComparison.OrdinalIgnoreCase));
            if (layout != null)
            {
                return (layout.Floors, layout.LayoutLabel);
            }
        }

        return (map.Floors, string.IsNullOrWhiteSpace(map.LayoutLabel) ? "默认方案" : map.LayoutLabel);
    }

    private void SyncWindowVisibility(bool allowedForeground, bool preserveOwnForegroundWithoutClientArea = false)
    {
        if (_disposed)
        {
            return;
        }

        PanelDock.Box? clientBox = _latestSnapshot is GameWindowSnapshot snapshot
            ? GameClientArea.TryGetBox(snapshot.Handle)
            : null;
        bool visible = allowedForeground && !_session.IsPaused &&
                       (clientBox != null || (preserveOwnForegroundWithoutClientArea && allowedForeground));
        if (!visible)
        {
            HidePanels();
            return;
        }

        if (clientBox is not PanelDock.Box client)
        {
            // 游戏最小化/无客户区但本应用交互窗口在前台：保留现有面板可见，不重排、不写回异常尺寸/位置；
            // 客户区恢复有效后再走正常布局。
            ApplyPanelInteraction();
            return;
        }

        if (_lastClientBox is not PanelDock.Box last || last != client)
        {
            _lastClientBox = client;
            _layoutDirty = true;
        }

        bool mapWanted = _session.IsMapWindowRequested(_settings.MapPanelMode) || _session.MapPickerOpen;
        if (mapWanted)
        {
            ShowMapWindow(client);
        }
        else
        {
            HideMapWindow();
        }

        if (_session.IsGhostWindowRequested)
        {
            ShowGhostWindow(client, activateForInteraction: false);
        }
        else
        {
            HideGhostWindow();
        }

        ApplyPanelInteraction();
        if (_layoutDirty)
        {
            ArrangeVisiblePanels(client);
        }
    }

    /// <summary>scaleFraction 为 UserSettings 的 0.40–1.20 口径；PanelDock 使用 40–120 百分比口径。</summary>
    private PanelDock.Box ComputeMapBox(PanelDock.Box client, double scaleFraction) =>
        PanelDock.Arrange(client, scaleFraction * 100.0, _session.MapAnchor, null).Map;

    /// <summary>scaleFraction 为 UserSettings 的 0.40–1.20 口径；PanelDock 使用 40–120 百分比口径。</summary>
    private PanelDock.Box ComputeGhostBox(PanelDock.Box client, double scaleFraction) =>
        PanelDock.Arrange(client, scaleFraction * 100.0, null, _session.GhostAnchor).Query;

    /// <summary>安排后的面板必须完整在游戏客户区内且尺寸可用；极小的异常客户区只隐藏，不保存尺寸/位置。</summary>
    internal static bool IsPanelBoxUsable(PanelDock.Box client, PanelDock.Box box) =>
        box.Width >= 140 && box.Height >= 130 &&
        box.X >= client.X && box.Y >= client.Y &&
        box.X + box.Width <= client.X + client.Width &&
        box.Y + box.Height <= client.Y + client.Height;

    /// <summary>
    /// 按最新游戏客户区与各自缩放重新 Arrange（默认公式或已保存的 Anchor），只移动外框、不写 Anchor。
    /// 仅在本插件窗口可见时执行；内容/图内缩放/筛选/切层不会调用本方法。
    /// </summary>
    private void ArrangeVisiblePanels(PanelDock.Box client)
    {
        double mapScale = _settings.EffectiveMapScalePercent;
        double ghostScale = _settings.EffectiveGhostScalePercent;
        if (_mapWindow is { IsVisible: true } mapWindow)
        {
            PanelDock.Box box = ComputeMapBox(client, mapScale);
            if (IsPanelBoxUsable(client, box))
            {
                PanelWindowPlacement.PlaceWindowBox(mapWindow, box);
            }
            else
            {
                HideMapWindow();
            }
        }

        if (_ghostWindow is { IsVisible: true } ghostWindow)
        {
            PanelDock.Box box = ComputeGhostBox(client, ghostScale);
            if (IsPanelBoxUsable(client, box))
            {
                if (Math.Abs(_lastGhostScalePercent - ghostScale) > 0.0001)
                {
                    ghostWindow.ApplyUiMetrics(ghostScale);
                }

                PanelWindowPlacement.PlaceWindowBox(ghostWindow, box);
            }
            else
            {
                HideGhostWindow();
            }
        }

        _lastMapScalePercent = mapScale;
        _lastGhostScalePercent = ghostScale;
        _layoutDirty = false;
    }

    private void OnPanelDpiChanged(object sender, System.Windows.DpiChangedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _layoutDirty = true;
        if (_latestSnapshot is GameWindowSnapshot snapshot &&
            GameClientArea.TryGetBox(snapshot.Handle) is PanelDock.Box client)
        {
            _lastClientBox = client;
            ArrangeVisiblePanels(client);
            // WPF 处理 WM_DPICHANGED 可能晚一帧应用建议矩形，这里在 Loaded 优先级再按物理框校正一次。
            Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() =>
            {
                if (_disposed)
                {
                    return;
                }

                if (GetCurrentGameClientBox() is PanelDock.Box current)
                {
                    _lastClientBox = current;
                    ArrangeVisiblePanels(current);
                }
            }), DispatcherPriority.Loaded);
        }
    }

    private void ShowMapWindow(PanelDock.Box client)
    {
        MapQueryWindow? window = _mapWindow;
        double scale = _settings.EffectiveMapScalePercent;
        PanelDock.Box box = ComputeMapBox(client, scale);
        if (!IsPanelBoxUsable(client, box))
        {
            HideMapWindow();
            return;
        }

        if (window == null)
        {
            window = new MapQueryWindow(
                _repository,
                _session,
                onRequestClose: () => CloseMapWindowByUser("地图面板关闭按钮"),
                onRequestSettings: OpenSettingsDialog,
                onPickerCloseRequested: CloseMapPickerFromPanel,
                onPickerCommitted: OnMapPickerCommitted,
                onDragCommitted: CommitMapAnchor,
                onResetAnchorRequested: ResetMapAnchorFromPanel,
                clientProvider: GetCurrentGameClientBox);
            window.Closed += OnMapWindowClosed;
            window.DpiChanged += OnPanelDpiChanged;
            _mapWindow = window;
            MapWindowCreateCount++;
            window.ApplyUiMetrics(scale);
            // 构造函数内 MapPanel.Bind 已完成首次刷新，此处不再重复 RefreshFromState。
            window.ShowActivated = false;
            PanelWindowPlacement.PlaceWindowBox(window, box);
            window.Show();
            MapShowCount++;
            PanelWindowPlacement.PlaceWindowBox(window, box);
            _lastMapScalePercent = scale;
            return;
        }

        if (!window.IsVisible)
        {
            window.ApplyUiMetrics(scale);
            // 状态未变化时 MapPanelView 内部按结构签名跳过重建；仅变化时刷新。
            window.RefreshFromState();
            window.ShowActivated = false;
            PanelWindowPlacement.PlaceWindowBox(window, box);
            window.Show();
            MapShowCount++;
            PanelWindowPlacement.PlaceWindowBox(window, box);
            _lastMapScalePercent = scale;
        }
    }

    /// <summary>
    /// 显示鬼魂查询窗口。显式 F7/托盘打开时 activateForInteraction=true：每次打开都重新进入前台鼠标交互状态；
    /// 从失焦/暂停恢复时 activateForInteraction=false：只恢复可见，不强制从游戏抢焦点。
    /// </summary>
    private void ShowGhostWindow(PanelDock.Box client, bool activateForInteraction = false)
    {
        GhostQueryWindow? window = _ghostWindow;
        double scale = _settings.EffectiveGhostScalePercent;
        PanelDock.Box box = ComputeGhostBox(client, scale);
        if (!IsPanelBoxUsable(client, box))
        {
            HideGhostWindow();
            return;
        }

        if (window == null)
        {
            window = new GhostQueryWindow(
                _repository,
                _session.Ghost,
                onEndSurvey: () => EndSurveyFromUser("鬼魂查询面板按钮"),
                onRequestClose: () => CloseGhostWindowByUser("鬼魂面板关闭按钮"),
                onRequestSettings: OpenSettingsDialog,
                standaloneMode: false,
                onDragCommitted: CommitGhostAnchor,
                onResetAnchorRequested: ResetGhostAnchorFromPanel,
                clientProvider: GetCurrentGameClientBox);
            window.Closed += OnGhostWindowClosed;
            window.DpiChanged += OnPanelDpiChanged;
            _ghostWindow = window;
            GhostWindowCreateCount++;
            window.ApplyUiMetrics(scale);
            // 构造函数内已 BuildEvidenceButtons/BuildLogButtons/RefreshAll，此处不再重复 RefreshAll。
            bool gameWasForegroundBeforeShow = IsGameForeground();
            window.ShowActivated = activateForInteraction;
            PanelWindowPlacement.PlaceWindowBox(window, box);
            window.Show();
            GhostShowCount++;
            PanelWindowPlacement.PlaceWindowBox(window, box);
            _lastGhostScalePercent = scale;
            if (activateForInteraction)
            {
                ActivateGhostWindowForInteraction(window, gameWasForegroundBeforeShow);
            }

            return;
        }

        if (!window.IsVisible)
        {
            window.ApplyUiMetrics(scale);
            // 状态未变化时跳过完整 RefreshAll；有外部状态变化（证据/搜索/排除/选中/详情）时才刷新。
            window.RefreshIfStateChanged();
            bool gameWasForegroundBeforeShow = IsGameForeground();
            window.ShowActivated = activateForInteraction;
            PanelWindowPlacement.PlaceWindowBox(window, box);
            window.Show();
            GhostShowCount++;
            PanelWindowPlacement.PlaceWindowBox(window, box);
            window.RestoreViewAfterShow();
            _lastGhostScalePercent = scale;
            if (activateForInteraction)
            {
                ActivateGhostWindowForInteraction(window, gameWasForegroundBeforeShow);
            }
        }
        else if (activateForInteraction)
        {
            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }

            ActivateGhostWindowForInteraction(window);
        }
    }

    private PanelDock.Box? GetCurrentGameClientBox()
    {
        IntPtr handle = _latestSnapshot?.Handle ?? IntPtr.Zero;
        return GameClientArea.TryGetBox(handle);
    }

    /// <summary>仅用户真实拖动提交时写入 Anchor；重排由 ArrangeVisiblePanels 在下次客户区/缩放变化时使用。</summary>
    internal void CommitMapAnchor(PanelDock.Anchor anchor)
    {
        _session.SetMapAnchor(anchor);
        _layoutDirty = true;
        _logger.Info($"地图面板拖动已提交（Anchor U={anchor.U:0.####}, V={anchor.V:0.####}），仅保存地图面板位置。");
        if (GetCurrentGameClientBox() is PanelDock.Box client)
        {
            _layoutDirty = false;
            double scale = _settings.EffectiveMapScalePercent;
            PanelDock.Box box = ComputeMapBox(client, scale);
            if (_mapWindow is { IsVisible: true } w && IsPanelBoxUsable(client, box))
            {
                PanelWindowPlacement.PlaceWindowBox(w, box);
            }
        }
    }

    internal void CommitGhostAnchor(PanelDock.Anchor anchor)
    {
        _session.SetGhostAnchor(anchor);
        _layoutDirty = true;
        _logger.Info($"鬼魂查询面板拖动已提交（Anchor U={anchor.U:0.####}, V={anchor.V:0.####}），仅保存鬼魂面板位置。");
        if (GetCurrentGameClientBox() is PanelDock.Box client)
        {
            _layoutDirty = false;
            double scale = _settings.EffectiveGhostScalePercent;
            PanelDock.Box box = ComputeGhostBox(client, scale);
            if (_ghostWindow is { IsVisible: true } w && IsPanelBoxUsable(client, box))
            {
                PanelWindowPlacement.PlaceWindowBox(w, box);
            }
        }
    }

    internal void ResetMapAnchorFromPanel()
    {
        _session.ResetMapAnchor();
        _layoutDirty = true;
        _logger.Info("已通过双击地图拖动柄恢复地图面板默认位置（仅重置地图面板）。");
        RearrangeIfPossible();
    }

    internal void ResetGhostAnchorFromPanel()
    {
        _session.ResetGhostAnchor();
        _layoutDirty = true;
        _logger.Info("已通过双击鬼魂拖动柄恢复鬼魂面板默认位置（仅重置鬼魂面板）。");
        RearrangeIfPossible();
    }

    /// <summary>设置窗口“恢复默认位置”：同时清空两侧 Anchor，只重置位置，不清空调查状态与设置项。</summary>
    internal void ResetAllPanelPositions()
    {
        _session.ResetAllAnchors();
        _layoutDirty = true;
        _logger.Info("已通过设置恢复默认位置：两侧面板 Anchor 已清空并回到默认公式位置。");
        RearrangeIfPossible();
    }

    private void RearrangeIfPossible()
    {
        if (GetCurrentGameClientBox() is PanelDock.Box client)
        {
            _lastClientBox = client;
            ArrangeVisiblePanels(client);
        }
    }

    private bool IsGameForeground()
    {
        IntPtr gameHwnd = _latestSnapshot?.Handle ?? IntPtr.Zero;
        return gameHwnd != IntPtr.Zero && GetForegroundWindow() == gameHwnd;
    }

    private bool TryActivateWindowForInteraction(Window window)
    {
        if (ActivateWindowOverrideForTest != null)
        {
            return ActivateWindowOverrideForTest(window);
        }

        return window switch
        {
            GhostQueryWindow ghost => ghost.ActivateForInteraction(),
            MapQueryWindow map => map.ActivateForInteraction(),
            _ => false,
        };
    }

    /// <summary>仅当当前前台是本应用进程/游戏，或前台句柄为空/已失效时才允许交接，避免从其他真实应用抢回焦点。</summary>
    private bool IsFocusHandoffSafe(IntPtr foreground)
    {
        if (foreground == IntPtr.Zero || !NativeMethods.IsWindow(foreground))
        {
            return true;
        }

        IntPtr gameHwnd = _latestSnapshot?.Handle ?? IntPtr.Zero;
        if (gameHwnd != IntPtr.Zero && foreground == gameHwnd)
        {
            return true;
        }

        if (IsOwnWindowForeground(foreground))
        {
            return true;
        }

        NativeMethods.GetWindowThreadProcessId(foreground, out uint processId);
        return processId == 0 || processId == (uint)Environment.ProcessId;
    }

    /// <summary>
    /// 关闭一个面板后的统一焦点决策：先应用剩余面板交互，再根据剩余交互窗口决定焦点去向。
    /// - 仍有 F7/F10/对话框：绝不提前归还游戏焦点；若刚关闭的面板原为前台且前台仍安全，则交接给剩余交互面板；
    /// - 已无交互界面：仅当关闭的面板原为前台时按借用规则归还游戏焦点（Alt+Tab 到其他程序后不抢回）。
    /// </summary>
    private void FinalizePanelClose(bool closedWasForeground, IntPtr closedHwnd)
    {
        ApplyPanelInteraction();
        if (!IsAnyInteractiveUiOpen)
        {
            if (closedWasForeground)
            {
                ReturnGameFocusIfBorrowedAfterHide(closedWasForeground, closedHwnd);
            }

            return;
        }

        if (!closedWasForeground)
        {
            return;
        }

        IntPtr foreground = GetForegroundWindow();
        if (!IsFocusHandoffSafe(foreground))
        {
            return;
        }

        if (_ghostWindow is { IsVisible: true } ghostWindow && _session.GhostPanelOpen)
        {
            if (foreground != GetWindowHandle(ghostWindow))
            {
                ActivateGhostWindowForInteraction(ghostWindow);
            }

            return;
        }

        if (_mapWindow is { IsVisible: true } mapWindow && IsMapInteractive)
        {
            if (foreground != GetWindowHandle(mapWindow))
            {
                ActivateMapWindowForPicker(mapWindow);
            }
        }
    }

    private void ActivateGhostWindowForInteraction(GhostQueryWindow window, bool? gameWasForegroundBeforeActivation = null)
    {
        int generation = ++_ghostActivationGeneration;
        IntPtr gameHwnd = _latestSnapshot?.Handle ?? IntPtr.Zero;
        // ShowActivated=true 的 Show() 可能已先把前台交给窗口，因此优先使用显示前捕获的“游戏是否前台”状态。
        bool gameWasForeground = gameWasForegroundBeforeActivation ?? IsGameForeground();
        bool wasBorrowed = _focusBorrowedFromGame;
        bool activated = TryActivateWindowForInteraction(window);
        if (activated)
        {
            if (gameWasForeground || wasBorrowed)
            {
                _focusBorrowedFromGame = true;
            }

            _logger.Info("F7 鬼魂查询窗口已取得前台鼠标交互焦点（系统光标可用，游戏鼠标控制已释放）。");
            return;
        }

        _logger.Warn("F7 鬼魂查询窗口首次前台激活未成功，将在窗口就绪后重试。");
        Dispatcher.CurrentDispatcher.BeginInvoke(
            new Action(() =>
            {
                if (_disposed || generation != _ghostActivationGeneration || !_session.GhostPanelOpen ||
                    !ReferenceEquals(_ghostWindow, window) || !window.IsVisible || _dialogOpen)
                {
                    return;
                }

                // 重试执行前重新确认实时前台：仅当游戏或本应用允许的交互窗口仍在前台时才允许激活；
                // 用户已 Alt+Tab 到其他应用、打开设置/选图模态框或游戏失效时一律放弃，不抢焦点。
                IntPtr retryGameHwnd = _latestSnapshot?.Handle ?? IntPtr.Zero;
                if (retryGameHwnd == IntPtr.Zero || !NativeMethods.IsWindow(retryGameHwnd))
                {
                    return;
                }

                IntPtr foreground = GetForegroundWindow();
                if (foreground == IntPtr.Zero)
                {
                    return;
                }

                IntPtr ghostHwnd = GetWindowHandle(window);
                IntPtr mapHwnd = GetWindowHandle(_mapWindow);
                bool foregroundIsGame = foreground == retryGameHwnd;
                bool foregroundIsGhost = ghostHwnd != IntPtr.Zero && foreground == ghostHwnd;
                bool foregroundIsAllowedMap = mapHwnd != IntPtr.Zero && foreground == mapHwnd &&
                                              !_session.MapPickerOpen && !_dialogOpen;
                if (!foregroundIsGame && !foregroundIsGhost && !foregroundIsAllowedMap)
                {
                    return;
                }

                if (foregroundIsGhost)
                {
                    // 已在前台：不重复激活。
                    if (gameWasForeground || _focusBorrowedFromGame)
                    {
                        _focusBorrowedFromGame = true;
                    }

                    return;
                }

                bool retryGameForeground = gameWasForeground || _focusBorrowedFromGame;
                if (TryActivateWindowForInteraction(window))
                {
                    if (retryGameForeground)
                    {
                        _focusBorrowedFromGame = true;
                    }

                    _logger.Info("F7 鬼魂查询窗口重试前台激活成功。");
                }
                else
                {
                    _logger.Warn("F7 鬼魂查询窗口未能取得前台焦点：游戏可能处于独占全屏或禁止切出前台模式；建议改用无边框全屏/窗口化。");
                }
            }),
            DispatcherPriority.ApplicationIdle);
    }

    private void HideMapWindow()
    {
        // 仅取消未完成拖动、释放本窗口捕获并隐藏；不重置 F10 选图业务状态与面板内选图控件状态，
        // 这样 Alt+Tab/游戏最小化等临时隐藏后切回仍停留在原搜索文本与布局选择步骤。
        _mapWindow?.CancelDragPending();
        if (_mapWindow is { IsVisible: true } mapWindow)
        {
            ReleaseMouseCaptureFor(mapWindow);
            mapWindow.Hide();
            MapHideCount++;
        }
    }

    private void HideGhostWindow()
    {
        _ghostActivationGeneration++;
        _ghostWindow?.CancelDragPending();
        if (_ghostWindow is { IsVisible: true } ghostWindow)
        {
            ghostWindow.OnHiddenFromHost();
            ReleaseMouseCaptureFor(ghostWindow);
            ghostWindow.Hide();
            GhostHideCount++;
        }
        else
        {
            _ghostWindow?.OnHiddenFromHost();
        }
    }

    private void HidePanels()
    {
        HideMapWindow();
        HideGhostWindow();
    }

    /// <summary>仅释放由本应用指定窗口（或其子元素）持有的 WPF 鼠标捕获，不干扰其他窗口。</summary>
    private static void ReleaseMouseCaptureFor(Window window)
    {
        try
        {
            System.Windows.IInputElement? captured = System.Windows.Input.Mouse.Captured;
            if (captured is DependencyObject capturedObject &&
                (ReferenceEquals(capturedObject, window) || IsVisualDescendantOf(capturedObject, window)))
            {
                System.Windows.Input.Mouse.Capture(null);
            }
        }
        catch
        {
        }
    }

    private static bool IsVisualDescendantOf(DependencyObject node, DependencyObject ancestor)
    {
        DependencyObject? current = node;
        while (current != null)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }

            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private void CloseMapWindowByUser(string source)
    {
        IntPtr mapHwnd = GetWindowHandle(_mapWindow);
        bool wasMapForeground = IsWindowForeground(mapHwnd);
        _session.SetMapPanelOpen(false);
        CloseMapPickerInternal(applyFocus: false);
        HideMapWindow();
        _logger.Info($"地图面板已由用户关闭（{source}），本局状态保留。");
        FinalizePanelClose(wasMapForeground, mapHwnd);
        UpdateTray(_latestSnapshot);
    }

    private void CloseGhostWindowByUser(string source)
    {
        IntPtr ghostHwnd = GetWindowHandle(_ghostWindow);
        bool wasGhostForeground = IsWindowForeground(ghostHwnd);
        _session.SetGhostPanelOpen(false);
        HideGhostWindow();
        _logger.Info($"鬼魂查询面板已由用户关闭（{source}），本局查询状态保留；恢复游戏控制。");
        FinalizePanelClose(wasGhostForeground, ghostHwnd);
        UpdateTray(_latestSnapshot);
    }

    private void CloseMapWindowInternal()
    {
        MapQueryWindow? window = _mapWindow;
        _mapWindow = null;
        if (window == null)
        {
            return;
        }

        window.Closed -= OnMapWindowClosed;
        window.DpiChanged -= OnPanelDpiChanged;
        window.CancelDragPending();
        ReleaseMouseCaptureFor(window);
        try
        {
            window.Close();
        }
        catch
        {
        }
    }

    private void CloseGhostWindowInternal()
    {
        _ghostActivationGeneration++;
        GhostQueryWindow? window = _ghostWindow;
        _ghostWindow = null;
        if (window == null)
        {
            return;
        }

        window.Closed -= OnGhostWindowClosed;
        window.DpiChanged -= OnPanelDpiChanged;
        window.CancelDragPending();
        ReleaseMouseCaptureFor(window);
        try
        {
            window.Close();
        }
        catch
        {
        }
    }

    private void ClosePanelsInternal()
    {
        CloseMapWindowInternal();
        CloseGhostWindowInternal();
    }

    private void OnMapWindowClosed(object? sender, EventArgs e)
    {
        IntPtr closedHwnd = sender is MapQueryWindow closedWindow ? GetWindowHandle(closedWindow) : IntPtr.Zero;
        if (sender is MapQueryWindow window && ReferenceEquals(window, _mapWindow))
        {
            window.Closed -= OnMapWindowClosed;
            window.DpiChanged -= OnPanelDpiChanged;
            _mapWindow = null;
            _session.SetMapPanelOpen(false);
            _session.SetMapPickerOpen(false);
        }

        _inputNeedsSync = true;
        FinalizePanelClose(true, closedHwnd);
        UpdateTray(_latestSnapshot);
    }

    private void OnGhostWindowClosed(object? sender, EventArgs e)
    {
        IntPtr closedHwnd = sender is GhostQueryWindow closedWindow ? GetWindowHandle(closedWindow) : IntPtr.Zero;
        if (sender is GhostQueryWindow window && ReferenceEquals(window, _ghostWindow))
        {
            window.Closed -= OnGhostWindowClosed;
            window.DpiChanged -= OnPanelDpiChanged;
            _ghostWindow = null;
            _session.SetGhostPanelOpen(false);
        }

        _inputNeedsSync = true;
        FinalizePanelClose(true, closedHwnd);
        UpdateTray(_latestSnapshot);
    }

    private void CloseMapPickerFromPanel() => CloseMapPickerInternal(applyFocus: true);

    private void OnMapPickerCommitted()
    {
        _logger.Info("已通过 F10 选图状态确认地图/入口方案。");
        CloseMapPickerInternal(applyFocus: true);
        UpdateTray(_latestSnapshot);
    }

    private void CloseMapPickerInternal(bool applyFocus)
    {
        bool wasOpen = _session.MapPickerOpen;
        IntPtr mapHwnd = GetWindowHandle(_mapWindow);
        bool mapWasForeground = IsWindowForeground(mapHwnd);
        _session.SetMapPickerOpen(false);
        _mapWindow?.SetPickerOpen(false);
        if (!applyFocus)
        {
            return;
        }

        ApplyPanelInteraction();
        if (_latestSnapshot is GameWindowSnapshot snapshot)
        {
            SyncWindowVisibility(ComputeAllowedForeground(snapshot, out _, out _));
        }

        FinalizePanelClose(wasOpen && mapWasForeground, mapHwnd);
    }

    /// <summary>
    /// F10 进入/退出可操作选图状态：
    /// - 地图单独开启时也会临时取消鼠标穿透并接受前台输入，可拖动标题栏、平移缩放地图、在面板内选图；
    /// - 选图/地图变更完成后关闭选图状态，若没有 F7/设置等交互界面则恢复穿透并归还游戏焦点。
    /// </summary>
    private void ToggleMapPickerByHotkey()
    {
        if (_session.MapPickerOpen)
        {
            _logger.Info("F10 关闭选图状态，恢复地图鼠标穿透。");
            CloseMapPickerInternal(applyFocus: true);
            UpdateTray(_latestSnapshot);
            return;
        }

        _session.SetMapPickerOpen(true);
        _logger.Info("F10 进入选图状态：地图面板临时可交互（可拖动/平移/缩放/选图）。");
        UpdateTray(_latestSnapshot);

        if (_latestSnapshot is not GameWindowSnapshot snapshot ||
            !ComputeAllowedForeground(snapshot, out _, out _) ||
            GameClientArea.TryGetBox(snapshot.Handle) is not PanelDock.Box client)
        {
            // 游戏不在前台：保持状态，等回到游戏前台时再显示，不抢焦点。
            return;
        }

        ShowMapWindow(client);
        ApplyPanelInteraction();
        if (_mapWindow is { IsVisible: true } mapWindow)
        {
            ActivateMapWindowForPicker(mapWindow);
        }
    }

    private void ActivateMapWindowForPicker(MapQueryWindow window)
    {
        bool gameWasForeground = IsGameForeground();
        bool wasBorrowed = _focusBorrowedFromGame;
        bool activated = TryActivateWindowForInteraction(window);
        if (activated)
        {
            if (gameWasForeground || wasBorrowed)
            {
                _focusBorrowedFromGame = true;
            }

            _logger.Info("F10 选图状态已取得前台交互焦点，地图可操作/可拖动。");
        }
        else
        {
            _logger.Warn("F10 选图状态未能取得前台焦点：游戏可能处于独占全屏/禁止切出前台模式；建议改用无边框全屏/窗口化。");
        }
    }

    private void ApplyPreviewSettings(UserSettings preview)
    {
        if (GetCurrentGameClientBox() is not PanelDock.Box client)
        {
            return;
        }

        if (_mapWindow is { IsVisible: true } mapWindow)
        {
            mapWindow.ApplyUiMetrics(preview.EffectiveMapScalePercent);
            PanelDock.Box box = PanelDock.Arrange(client, preview.EffectiveMapScalePercent * 100.0, _session.MapAnchor, null).Map;
            if (IsPanelBoxUsable(client, box))
            {
                PanelWindowPlacement.PlaceWindowBox(mapWindow, box);
            }
        }

        if (_ghostWindow is { IsVisible: true } ghostWindow)
        {
            ghostWindow.ApplyUiMetrics(preview.EffectiveGhostScalePercent);
            PanelDock.Box box = PanelDock.Arrange(client, preview.EffectiveGhostScalePercent * 100.0, null, _session.GhostAnchor).Query;
            if (IsPanelBoxUsable(client, box))
            {
                PanelWindowPlacement.PlaceWindowBox(ghostWindow, box);
            }
        }
    }

    private void SetPausedByUser(bool paused, string source)
    {
        if (_disposed || _session.IsPaused == paused)
        {
            return;
        }

        TogglePauseByUser(source);
    }

    private void TogglePauseByUser(string source)
    {
        if (_disposed)
        {
            return;
        }

        _session.TogglePause();
        if (_session.IsPaused)
        {
            IntPtr mapHwnd = GetWindowHandle(_mapWindow);
            IntPtr ghostHwnd = GetWindowHandle(_ghostWindow);
            bool wasOwn = IsOwnWindowForeground(GetForegroundWindow());
            _logger.Info($"辅助显示已暂停（{source}）：隐藏地图与鬼魂面板，保留全部本局状态；仅 F9/托盘可恢复。");
            // 暂停是明确的收起操作：同时退出 F10 选图状态（临时 Alt+Tab 隐藏不会走这里）。
            CloseMapPickerInternal(applyFocus: false);
            HidePanels();
            ApplyPanelInteraction();
            if (wasOwn)
            {
                ReturnGameFocusIfBorrowedAfterHide(wasOwn, mapHwnd, ghostHwnd);
            }
        }
        else
        {
            _logger.Info($"辅助显示已恢复（{source}）：恢复暂停前可见面板与全部查询状态。");
            if (!_dialogOpen)
            {
                if (_latestSnapshot is GameWindowSnapshot snapshot)
                {
                    bool allowed = ComputeAllowedForeground(snapshot, out _, out _);
                    SyncWindowVisibility(allowed);
                }
                else if (_session.GhostPanelOpen && _ghostWindow is { IsVisible: false } &&
                         GetNoGameWorkAreaBox() is PanelDock.Box available)
                {
                    // 无游戏时经托盘打开的鬼魂窗被暂停隐藏后，恢复时按工作区回退复用已有实例重新显示，不抢焦点、不新建窗口。
                    ShowGhostWindow(available, activateForInteraction: false);
                    ApplyPanelInteraction();
                }
            }
        }

        _inputNeedsSync = true;
        UpdateTray(_latestSnapshot);
    }

    private void OpenMapSelectorFromTray()
    {
        if (_disposed || _dialogOpen || _session.IsPaused)
        {
            return;
        }

        OpenMapSelectorDialog();
    }

    private void OpenMapSelectorDialog()
    {
        if (_disposed || _dialogOpen)
        {
            return;
        }

        IntPtr gameHwnd = _latestSnapshot?.Handle ?? IntPtr.Zero;
        IntPtr previousForeground = GetForegroundWindow();
        _dialogOpen = true;
        _inputNeedsSync = true;
        ApplyPanelInteraction();

        try
        {
            var dialog = new MapSelectorWindow(
                _repository.Maps,
                _session.MapId,
                canEndSurvey: _session.IsSurveyActive);
            _activeDialog = dialog;
            bool? accepted = dialog.ShowDialog();
            if (accepted == true)
            {
                if (dialog.EndSurveyRequested)
                {
                    EndSurveyFromUser("地图选择窗口按钮");
                }
                else if (!string.IsNullOrWhiteSpace(dialog.SelectedMapId) &&
                         _repository.FindMap(dialog.SelectedMapId) is MapDefinition map)
                {
                    _session.StartOrUpdateMap(map);
                    _logger.Info($"已选择地图：{map.NameZh}（{(RequiresLayoutChoice(map) ? "需先手动选择入口方案" : "默认显示首个楼层")}）。");
                    _mapWindow?.RefreshFromState();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error("打开地图选择窗口失败", ex);
        }
        finally
        {
            _activeDialog = null;
            _dialogOpen = false;
            _inputNeedsSync = true;
            _wasAllowedForeground = false;
            RestoreFocusAfterDialog(previousForeground, gameHwnd);
        }

        if (!_disposed && _latestSnapshot is GameWindowSnapshot current)
        {
            bool allowed = ComputeAllowedForeground(current, out _, out _);
            SyncWindowVisibility(allowed);
        }

        UpdateTray(_latestSnapshot);
    }

    private void OpenGhostQueryFromTray()
    {
        if (_disposed || _session.IsPaused)
        {
            return;
        }

        _session.SetGhostPanelOpen(true);
        PanelDock.Box? client = GetCurrentGameClientBox();
        if (_latestSnapshot == null)
        {
            // 游戏未运行时从托盘显式打开：使用默认显示器工作区作为可用范围，仍不写任何位置记录。
            client ??= GetNoGameWorkAreaBox();
        }

        if (_latestSnapshot == null)
        {
            if (client is PanelDock.Box available)
            {
                // 托盘是显式用户操作：每次打开都重新激活窗口进入鼠标交互状态。
                ShowGhostWindow(available, activateForInteraction: true);
                ApplyPanelInteraction();
            }
        }
        else if (client is PanelDock.Box available)
        {
            // 游戏存在且客户区有效：托盘显式操作，显示并激活窗口进入鼠标交互状态。
            ShowGhostWindow(available, activateForInteraction: true);
            ApplyPanelInteraction();
        }
        // 游戏存在但最小化/无客户区：只保留 GhostPanelOpen 意图与托盘状态，不显示、不激活、不抢焦点；
        // 待游戏恢复有效客户区且前台许可时由 SyncWindowVisibility 显示。

        UpdateTray(_latestSnapshot);
    }

    private void OpenSettingsDialog()
    {
        if (_disposed || _dialogOpen)
        {
            return;
        }

        IntPtr gameHwnd = _latestSnapshot?.Handle ?? IntPtr.Zero;
        IntPtr previousForeground = GetForegroundWindow();
        UserSettings original = _settings.Clone();
        _dialogOpen = true;
        _inputNeedsSync = true;
        ApplyPanelInteraction();

        try
        {
            var dialog = new SettingsWindow(
                _settings,
                ApplyPreviewSettings,
                onResetPanelPositions: ResetAllPanelPositions);
            _activeDialog = dialog;
            bool? accepted = dialog.ShowDialog();
            if (accepted == true && dialog.ResultSettings != null)
            {
                _settings = dialog.ResultSettings.Clone();
                _shortcuts = ShortcutResolver.Resolve(_settings);
                if (_settings.MapPanelMode == MapPanelActivationMode.Toggle)
                {
                    _session.SetHoldMapKeyDown(false);
                }

                ApplyPreviewSettings(_settings);
                PortableSettingsSaveResult persistence = PortableSettingsStore.ApplyPersistence(
                    _settings,
                    AppContext.BaseDirectory,
                    _logger);
                if (persistence.Warning != null)
                {
                    _tray?.ShowWarning("便携配置未写入", persistence.Warning + "；设置已在本次运行内存中生效。");
                }

                _logger.Info(
                    $"设置已更新：界面大小 {UiScale.Format(_settings.UiScalePercent)}，" +
                    $"联动={_settings.LinkPanelScale}，地图 {UiScale.Format(_settings.EffectiveMapScalePercent)}，" +
                    $"鬼魂 {UiScale.Format(_settings.EffectiveGhostScalePercent)}，记住设置={_settings.RememberSettings}。");
            }
            else
            {
                ApplyPreviewSettings(original);
            }
        }
        catch (Exception ex)
        {
            _logger.Error("打开设置窗口失败", ex);
            ApplyPreviewSettings(original);
        }
        finally
        {
            _activeDialog = null;
            _dialogOpen = false;
            _inputNeedsSync = true;
            _wasAllowedForeground = false;
            RestoreFocusAfterDialog(previousForeground, gameHwnd);
        }

        if (!_disposed && _latestSnapshot is GameWindowSnapshot current)
        {
            bool allowed = ComputeAllowedForeground(current, out _, out _);
            SyncWindowVisibility(allowed);
        }

        UpdateTray(_latestSnapshot);
    }

    private void RestoreFocusAfterDialog(IntPtr previousForeground, IntPtr gameHwnd)
    {
        ApplyPanelInteraction();
        if (previousForeground != IntPtr.Zero)
        {
            if (_ghostWindow is { IsVisible: true } ghostWindow && previousForeground == GetWindowHandle(ghostWindow))
            {
                if (IsFocusHandoffSafe(GetForegroundWindow()))
                {
                    ActivateGhostWindowForInteraction(ghostWindow);
                }

                return;
            }

            if (_mapWindow is { IsVisible: true } mapWindow && previousForeground == GetWindowHandle(mapWindow))
            {
                if (IsMapInteractive && IsFocusHandoffSafe(GetForegroundWindow()))
                {
                    ActivateMapWindowForPicker(mapWindow);
                    return;
                }

                return;
            }

            if (previousForeground == gameHwnd)
            {
                if (IsFocusHandoffSafe(GetForegroundWindow()))
                {
                    ReturnFocusToGame(gameHwnd);
                }

                return;
            }
        }

        if (_mapWindow is { IsVisible: true } && !IsMapInteractive)
        {
            // 地图穿透时绝不抢焦点。
            return;
        }

        if (IsAnyInteractiveUiOpen)
        {
            // 仍有 F7/F10 等交互界面时，不因对话框关闭而把焦点提前归还游戏。
            return;
        }

        ReturnGameFocusIfBorrowed();
    }

    private void EndSurveyFromUser(string source)
    {
        if (_disposed)
        {
            return;
        }

        IntPtr mapHwnd = GetWindowHandle(_mapWindow);
        IntPtr ghostHwnd = GetWindowHandle(_ghostWindow);
        bool wasOwn = IsOwnWindowForeground(GetForegroundWindow());
        _session.EndSurvey();
        ClosePanelsInternal();
        _layoutDirty = true;
        ApplyPanelInteraction();
        if (wasOwn)
        {
            ReturnGameFocusIfBorrowedAfterHide(wasOwn, mapHwnd, ghostHwnd);
        }

        _inputNeedsSync = true;
        _wasAllowedForeground = false;
        _logger.Info($"玩家手动结束调查（{source}）：已清空本局地图、方案、楼层、缩放、证据标记、排除、搜索、已选鬼魂与两侧面板 Anchor。");
        UpdateTray(_latestSnapshot);
    }

    private void HandleGameLost()
    {
        // 资源清理路径：即使面板只是隐藏（实例仍存在），游戏退出/窗口消失时也需要真正关闭窗口释放资源。
        if (_session.IsSurveyActive || _ghostWindow != null || _mapWindow != null)
        {
            ClearSurveyState("游戏退出或窗口消失");
        }
    }

    private void ClearSurveyState(string reason)
    {
        _session.EndSurvey();
        ClosePanelsInternal();
        _layoutDirty = true;
        ApplyPanelInteraction();
        _inputNeedsSync = true;
        _wasAllowedForeground = false;
        _logger.Info($"已清空本局地图、方案、楼层、缩放、证据筛选、鬼魂查询状态与面板位置 Anchor（原因：{reason}）。");
    }

    private void ReturnGameFocusIfBorrowed()
    {
        if (!IsOwnWindowForeground(GetForegroundWindow()) || !_focusBorrowedFromGame)
        {
            return;
        }

        IntPtr handle = _latestSnapshot?.Handle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        _focusBorrowedFromGame = false;
        ReturnFocusToGame(handle);
    }

    /// <summary>
    /// 面板隐藏后的焦点归还：结合隐藏前是否本应用前台、借用标记与隐藏后的实际前台窗口决定；
    /// 若隐藏后前台已切到其他程序（例如用户主动 Alt+Tab），绝不抢回焦点。
    /// </summary>
    private void ReturnGameFocusIfBorrowedAfterHide(bool wasOwnForeground, params IntPtr[] hiddenHandles)
    {
        if (!_focusBorrowedFromGame)
        {
            return;
        }

        IntPtr foreground = GetForegroundWindow();
        IntPtr gameHwnd = _latestSnapshot?.Handle ?? IntPtr.Zero;
        if (gameHwnd != IntPtr.Zero && foreground == gameHwnd)
        {
            _focusBorrowedFromGame = false;
            return;
        }

        bool stillOurs = foreground == IntPtr.Zero || IsOwnWindowForeground(foreground);
        if (!stillOurs && hiddenHandles != null)
        {
            foreach (IntPtr handle in hiddenHandles)
            {
                if (handle != IntPtr.Zero && foreground == handle)
                {
                    stillOurs = true;
                    break;
                }
            }
        }

        if (!wasOwnForeground || !stillOurs || gameHwnd == IntPtr.Zero)
        {
            return;
        }

        _focusBorrowedFromGame = false;
        ReturnFocusToGame(gameHwnd);
    }

    private void ReturnFocusToGame(IntPtr gameHwnd)
    {
        if (gameHwnd == IntPtr.Zero || !NativeMethods.IsWindow(gameHwnd))
        {
            return;
        }

        bool restored = ReturnFocusToGameOverrideForTest != null
            ? ReturnFocusToGameOverrideForTest(gameHwnd)
            : WindowFocusService.TryReturnFocusToGame(gameHwnd);
        _focusBorrowedFromGame = false;
        if (restored)
        {
            _logger.Info("已将前台焦点归还游戏窗口，恢复游戏鼠标控制。");
        }
        else
        {
            _logger.Warn("未能立即将前台焦点归还游戏窗口；等待游戏重新取得前台，不强制解锁系统鼠标。");
        }
    }

    private void UpdateTray(GameWindowSnapshot? snapshot)
    {
        if (_tray == null)
        {
            return;
        }

        bool gamePresent = snapshot.HasValue;
        bool foreground = snapshot is { IsForeground: true, IsMinimized: false, HasClientArea: true };
        bool ghostOpen = _session.GhostPanelOpen || _ghostWindow is { IsVisible: true };
        MapDefinition? map = _repository.FindMap(_session.MapId);

        string status;
        string tooltip;
        if (_session.IsPaused)
        {
            status = $"辅助已暂停（{_settings.Shortcuts.PauseResume} 或托盘恢复）";
            tooltip = "GhostOverlay：辅助已暂停，状态已保留";
        }
        else if (!gamePresent)
        {
            status = "等待 Phasmophobia 启动（可按托盘打开鬼魂查询）";
            tooltip = "GhostOverlay：等待游戏启动";
        }
        else if (!_session.IsSurveyActive)
        {
            status = foreground ? $"默认静默：{_settings.Shortcuts.MapPanel} 地图，{_settings.Shortcuts.GhostQuery} 鬼魂查询" : "切到其他窗口，面板暂时隐藏";
            tooltip = "GhostOverlay：默认静默，等待玩家主动查询";
        }
        else if (!foreground && _session.IsMapWindowRequested(_settings.MapPanelMode))
        {
            status = "游戏不在前台，面板暂时隐藏（状态保留）";
            tooltip = "GhostOverlay：切回游戏后恢复此前可见面板";
        }
        else
        {
            string mapPart = map?.NameZh ?? "未选地图";
            string mapPanel = (_session.IsMapWindowRequested(_settings.MapPanelMode) || _session.MapPickerOpen) ? "地图显示" : "地图已隐藏";
            string ghostPart = ghostOpen ? " · 鬼魂查询打开" : string.Empty;
            int floorCount = 0;
            if (map != null)
            {
                (List<MapFloorDefinition> floors, _) = ResolveFloors(map, _session.Map);
                floorCount = floors.Count;
            }

            string floorPart = floorCount > 0 && _session.Map.IsLayoutChosen
                ? $" · 层 {Math.Clamp(_session.Map.FloorIndex + 1, 1, floorCount)}/{floorCount}"
                : string.Empty;
            status = $"手动查询 · {mapPart}{floorPart} · {mapPanel}{ghostPart}";
            tooltip = $"GhostOverlay：{mapPart}（手动查询）";
        }

        _tray.UpdateState(status, tooltip, _session.IsPaused, gamePresent, _session.IsSurveyActive, ghostOpen);
    }

    private void RequestExit()
    {
        if (_disposed)
        {
            return;
        }

        _logger.Info("用户通过托盘菜单退出。");
        System.Windows.Application.Current?.Shutdown();
    }

    private void SetTimerInterval(int milliseconds)
    {
        var interval = TimeSpan.FromMilliseconds(milliseconds);
        if (_pollTimer.Interval != interval)
        {
            _pollTimer.Interval = interval;
        }
    }
}
