using System.Windows.Threading;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\GhostOverlay.SingleInstance";

    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private AppLogger? _logger;
    private OverlayController? _controller;
    private UserSettings? _standaloneSettings;
    private DateTime _uiErrorWindowStartedAt = DateTime.MinValue;
    private DateTime _lastUiErrorPromptAt = DateTime.MinValue;
    private int _uiErrorCountInWindow;
    private string? _lastUiErrorPromptKey;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

        _instanceMutex = new Mutex(initiallyOwned: true, name: SingleInstanceMutexName, createdNew: out bool createdNew);
        _ownsMutex = createdNew;

        if (!createdNew)
        {
            System.Windows.MessageBox.Show(
                "GhostOverlay 已在运行，请在系统托盘中查看。",
                "GhostOverlay",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        _logger = new AppLogger();
        _logger.Info($"GhostOverlay 启动（版本 {typeof(App).Assembly.GetName().Version}，进程 {Environment.ProcessId}）。");

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        try
        {
            string baseDirectory = AppContext.BaseDirectory;
            GameDataRepository repository = GameDataRepository.Load(baseDirectory, _logger);

            // 开发/验收用数据预览模式：复用同一份数据库加载与校验结果，不启动监听/托盘/悬浮窗。
            bool previewMode = e.Args.Any(arg => string.Equals(arg, "--preview", StringComparison.OrdinalIgnoreCase));
            if (previewMode)
            {
                var previewWindow = new PreviewWindow(repository);
                MainWindow = previewWindow;
                ShutdownMode = System.Windows.ShutdownMode.OnLastWindowClose;
                previewWindow.Show();
                return;
            }

            // 独立鬼魂查询模式（不依赖游戏窗口或地图；纯手动查询，可正常关闭退出）。
            bool ghostQueryMode = e.Args.Any(arg => string.Equals(arg, "--ghost-query", StringComparison.OrdinalIgnoreCase));
            if (ghostQueryMode)
            {
                StartStandaloneGhostQuery(repository, baseDirectory);
                return;
            }

            // 开发者实时诊断模式：窗口检测、DPI 与资料库状态；不写盘。
            bool diagnosticsMode = e.Args.Any(arg => string.Equals(arg, "--diagnostics", StringComparison.OrdinalIgnoreCase));
            if (diagnosticsMode)
            {
                var diagnosticsWindow = new DiagnosticsWindow(repository, _logger);
                MainWindow = diagnosticsWindow;
                ShutdownMode = System.Windows.ShutdownMode.OnLastWindowClose;
                diagnosticsWindow.Show();
                return;
            }

            if (repository.HasErrors)
            {
                System.Windows.MessageBox.Show(
                    $"GhostOverlay 数据库校验发现 {repository.DataIssues.Count} 项错误，部分资料可能无法显示。\n请运行 GhostOverlay.exe --preview 查看“数据库校验与来源”页。",
                    "GhostOverlay 数据校验",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
            }

            // 仅当程序旁存在便携配置（用户勾选“记住设置”并保存后生成）时才读取；否则使用内存默认。
            UserSettings settings = PortableSettingsStore.LoadOrDefault(baseDirectory, _logger);
            _controller = new OverlayController(repository, settings, _logger);
            _controller.Start();
        }
        catch (Exception ex)
        {
            _logger.Error("启动失败", ex);
            System.Windows.MessageBox.Show(
                $"GhostOverlay 启动失败：{ex.Message}",
                "GhostOverlay",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void StartStandaloneGhostQuery(GameDataRepository repository, string baseDirectory)
    {
        UserSettings settings = PortableSettingsStore.LoadOrDefault(baseDirectory, _logger);
        _standaloneSettings = settings;
        var state = new GhostQueryState();
        PanelDock.Box workArea = CaptureStartupSelectedWorkArea();
        GhostQueryWindow? queryWindow = null;

        queryWindow = new GhostQueryWindow(
            repository,
            state,
            onEndSurvey: null,
            onRequestClose: null,
            onRequestSettings: () => OpenStandaloneSettings(queryWindow!, baseDirectory, workArea),
            standaloneMode: true);
        queryWindow.ShowInTaskbar = true;
        queryWindow.ApplyUiMetrics(settings.EffectiveGhostScalePercent);
        MainWindow = queryWindow;
        ShutdownMode = System.Windows.ShutdownMode.OnLastWindowClose;
        PanelDock.Box box = PanelDock.Arrange(workArea, settings.EffectiveGhostScalePercent * 100.0, null, null).Query;
        PanelWindowPlacement.PlaceWindowBox(queryWindow, box);
        queryWindow.ShowActivated = true;
        queryWindow.Show();
        PanelWindowPlacement.PlaceWindowBox(queryWindow, box);
        queryWindow.ActivateForInteraction();
        _logger?.Info($"独立鬼魂查询模式启动（界面大小 {UiScale.Format(settings.EffectiveGhostScalePercent)}，工作区 {workArea.X},{workArea.Y} {workArea.Width}×{workArea.Height}）。");
    }

    private static PanelDock.Box CaptureStartupSelectedWorkArea()
    {
        // 启动时选定显示器（鼠标所在屏幕）的物理像素工作区；混合 DPI 下 PerMonitorV2 返回真实像素。
        System.Drawing.Rectangle area = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        return new PanelDock.Box(area.X, area.Y, area.Width, area.Height);
    }

    private void OpenStandaloneSettings(GhostQueryWindow queryWindow, string baseDirectory, PanelDock.Box workArea)
    {
        UserSettings settings = _standaloneSettings ?? PortableSettingsStore.LoadOrDefault(baseDirectory, _logger);
        var dialog = new SettingsWindow(
            settings,
            preview => queryWindow.ApplyUiMetrics(preview.EffectiveGhostScalePercent));
        bool? accepted = dialog.ShowDialog();
        if (accepted == true && dialog.ResultSettings != null)
        {
            settings = dialog.ResultSettings.Clone();
            _standaloneSettings = settings;
            queryWindow.ApplyUiMetrics(settings.EffectiveGhostScalePercent);
            PortableSettingsStore.ApplyPersistence(settings, baseDirectory, _logger);
        }
        else
        {
            queryWindow.ApplyUiMetrics(settings.EffectiveGhostScalePercent);
        }

        if (queryWindow.IsVisible)
        {
            PanelDock.Box box = PanelDock.Arrange(workArea, settings.EffectiveGhostScalePercent * 100.0, null, null).Query;
            PanelWindowPlacement.PlaceWindowBox(queryWindow, box);
            queryWindow.ActivateForInteraction();
        }
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        try
        {
            _controller?.Dispose();
        }
        catch
        {
            // 退出阶段不再向外抛出异常，避免残留托盘图标或窗口资源。
        }

        _controller = null;
        _standaloneSettings = null;

        if (_instanceMutex != null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
            }

            _instanceMutex.Dispose();
            _instanceMutex = null;
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.Error("UI 线程未处理异常", e.Exception);
        e.Handled = true;

        // 界面异常不能静默吞掉：记录完整堆栈（纯内存，--diagnostics 可查看），
        // 以限频提示告知用户；短时间连续大量异常时有序退出，避免半失效状态无限循环。
        DateTime now = DateTime.UtcNow;
        if (_uiErrorWindowStartedAt == DateTime.MinValue ||
            (now - _uiErrorWindowStartedAt).TotalSeconds > 60)
        {
            _uiErrorWindowStartedAt = now;
            _uiErrorCountInWindow = 0;
        }

        _uiErrorCountInWindow++;
        if (_uiErrorCountInWindow >= 10)
        {
            _logger?.Error($"界面在 60 秒内连续发生 {_uiErrorCountInWindow} 次未处理异常，程序将退出。", e.Exception);
            try
            {
                System.Windows.MessageBox.Show(
                    "GhostOverlay 界面连续发生未处理异常，程序将退出。\n" +
                    "请重新启动；如仍复现，请运行 GhostOverlay.exe --diagnostics 查看最近日志。",
                    "GhostOverlay 运行异常",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
            catch
            {
                // 弹窗失败不阻止退出。
            }

            Shutdown(1);
            return;
        }

        string promptKey = $"{e.Exception.GetType().FullName}:{e.Exception.Message}";
        if (_lastUiErrorPromptKey == promptKey && (now - _lastUiErrorPromptAt).TotalSeconds < 30)
        {
            return;
        }

        _lastUiErrorPromptKey = promptKey;
        _lastUiErrorPromptAt = now;
        try
        {
            System.Windows.MessageBox.Show(
                $"GhostOverlay 遇到未处理的界面异常，已记录到内存日志。\n\n{e.Exception.GetType().Name}: {e.Exception.Message}\n\n" +
                "如问题持续，请重启程序；运行 GhostOverlay.exe --diagnostics 可查看最近日志。",
                "GhostOverlay 运行异常",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
        }
        catch
        {
            // 异常提示本身失败时不再向外抛出，完整异常已写入日志。
        }
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        _logger?.Error("CLR 未处理异常", e.ExceptionObject as Exception);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        _logger?.Error("后台任务未观察异常", e.Exception);
    }
}
