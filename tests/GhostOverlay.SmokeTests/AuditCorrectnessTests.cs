using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using GhostOverlay.Interop;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay.SmokeTests;

internal static partial class Program
{
    // =====================================================================
    // 审计核心交互正确性回归（F-01 / F-02 / F-03 / F-04）
    // - 全程真实 WPF 窗口 + 真实 OverlayController 私有 Tick/OpenGhostQueryFromTray（反射调用，与既有测试同口径）
    // - FocusSimulator 提供确定性前台归属；TrackerPollOverrideForTest 由真实模拟游戏窗口的 Win32 状态构造快照，
    //   不枚举/依赖真实 Phasmophobia 进程，不创建外部 exe、不残留进程/临时目录。
    // =====================================================================
    private static void TestAuditCorrectnessRegressions()
    {
        EnsureApplication();
        GameDataRepository repo = GameDataRepository.Load(_projectRoot, new AppLogger());
        TestAuditFocusPolicyDialogHandle();
        TestAuditF01NoGameTrayPauseResume(repo);
        TestAuditF02DialogForeground(repo);
        TestAuditF03MinimizedOwnForeground(repo);
        TestAuditF04TrayOpenWhileMinimized(repo);
    }

    private static void TestAuditFocusPolicyDialogHandle()
    {
        IntPtr game = new(0x1101);
        IntPtr map = new(0x2202);
        IntPtr ghost = new(0x3303);
        IntPtr other = new(0x4404);
        IntPtr dialog = new(0x5505);

        Check.True(OverlayController.IsForegroundAllowed(dialog, map, ghost, gameForeground: false, gameMinimized: true, gameHasClientArea: false, dialog), "F-02 纯函数: 对话框前台即便游戏最小化仍允许");
        Check.True(OverlayController.IsForegroundAllowed(dialog, map, ghost, gameForeground: false, gameMinimized: false, gameHasClientArea: true, dialog), "F-02 纯函数: 对话框前台应响应");
        Check.False(OverlayController.IsForegroundAllowed(other, map, ghost, gameForeground: false, gameMinimized: false, gameHasClientArea: true, dialog), "F-02 纯函数: 其他应用前台不允许");
        Check.True(OverlayController.IsForegroundAllowed(game, map, ghost, gameForeground: true, gameMinimized: false, gameHasClientArea: true, dialog), "F-02 纯函数: 游戏前台仍允许");
        Check.True(OverlayController.IsForegroundAllowed(ghost, map, ghost, gameForeground: false, gameMinimized: true, gameHasClientArea: false), "F-03 纯函数: 旧 6 参数调用语义保持（鬼魂前台最小化仍允许）");
    }

    private static void TestAuditF01NoGameTrayPauseResume(GameDataRepository repo)
    {
        Window other = CreateDummyGameWindow("审计回归 F-01 模拟其他应用");
        other.Show();
        other.UpdateLayout();
        FlushDispatcher();
        IntPtr otherHwnd = new WindowInteropHelper(other).Handle;
        var controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
        controller.TrackerPollOverrideForTest = _ => null;
        var focus = new FocusSimulator(controller, IntPtr.Zero);
        try
        {
            // 无游戏：托盘显式打开鬼魂查询 → 工作区回退显示并取得交互焦点（原语义保持）。
            InvokeControllerPrivate(controller, "OpenGhostQueryFromTray");
            FlushDispatcher();
            GhostQueryWindow ghost = controller.CurrentGhostWindow
                ?? throw new InvalidOperationException("F-01: 托盘打开应创建鬼魂窗口");
            IntPtr ghostHwnd = new WindowInteropHelper(ghost).Handle;
            Check.True(controller.Session.GhostPanelOpen && ghost.IsVisible, "F-01: 无游戏托盘打开鬼魂窗可见");
            Check.Equal(1, controller.GhostWindowCreateCount, "F-01: 首次创建窗口 1 次");
            Check.Equal(1, controller.GhostShowCount, "F-01: 首次显示 1 次");
            Check.Equal(1, focus.ActivationCalls, "F-01: 托盘显式打开激活 1 次");
            Check.True(focus.Foreground == ghostHwnd, "F-01: 托盘显式打开取得交互焦点（模拟）");

            GhostQueryState ghostState = controller.Session.Ghost;
            ghostState.SetMark("orb", EvidenceMark.Confirmed);
            ghostState.SelectedGhostId = "raiju";

            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && controller.GhostShowCount == 1 && controller.GhostHideCount == 0, "F-01: 无游戏 Tick 保持托盘鬼魂窗可见");

            // 暂停 → 隐藏但保留 GhostPanelOpen 与查询状态。
            controller.HandleAction(ShortcutAction.PauseResume);
            FlushDispatcher();
            Check.True(controller.Session.IsPaused, "F-01: 暂停生效");
            Check.True(!ghost.IsVisible, "F-01: 暂停隐藏鬼魂窗");
            Check.True(controller.Session.GhostPanelOpen, "F-01: 暂停保留鬼魂打开意图");
            Check.Equal(1, controller.GhostHideCount, "F-01: 暂停隐藏 1 次");
            Check.Equal(0, focus.ReturnFocusCalls, "F-01: 无游戏暂停不触发游戏焦点归还");

            // 恢复前模拟用户已切到其他应用：恢复必须只重新显示，不抢焦点、不新建窗口。
            focus.Foreground = otherHwnd;
            int activationBeforeResume = focus.ActivationCalls;
            int returnBeforeResume = focus.ReturnFocusCalls;
            controller.HandleAction(ShortcutAction.PauseResume);
            FlushDispatcher();
            Check.False(controller.Session.IsPaused, "F-01: 恢复取消暂停");
            Check.True(ghost.IsVisible, "F-01: 恢复后鬼魂窗重新显示");
            Check.True(ReferenceEquals(controller.CurrentGhostWindow, ghost), "F-01: 恢复复用同一窗口实例");
            Check.Equal(1, controller.GhostWindowCreateCount, "F-01: 恢复不新建窗口");
            Check.Equal(2, controller.GhostShowCount, "F-01: 恢复重新显示 1 次（累计 2）");
            Check.Equal(activationBeforeResume, focus.ActivationCalls, "F-01: 恢复不调用激活");
            Check.Equal(returnBeforeResume, focus.ReturnFocusCalls, "F-01: 恢复不归还/抢夺焦点");
            Check.True(focus.Foreground == otherHwnd, "F-01: 恢复后其他应用保持前台（模拟）");
            Check.True(ghostState.GetMark("orb") == EvidenceMark.Confirmed && ghostState.SelectedGhostId == "raiju", "F-01: 恢复保留鬼魂证据标记与已选鬼魂");
            Check.True(controller.Session.GhostPanelOpen && !controller.Session.IsPaused, "F-01: 恢复保留打开意图与未暂停");

            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && controller.GhostShowCount == 2 && controller.GhostHideCount == 1, "F-01: 恢复后后续 Tick 不再隐藏");

            // 再次点托盘：现有可见实例重新激活（显示次数不增、不新建）。
            InvokeControllerPrivate(controller, "OpenGhostQueryFromTray");
            FlushDispatcher();
            Check.True(ghost.IsVisible && ReferenceEquals(controller.CurrentGhostWindow, ghost), "F-01: 再次托盘打开复用实例");
            Check.Equal(1, controller.GhostWindowCreateCount, "F-01: 再次托盘打开不新建窗口");
            Check.Equal(2, controller.GhostShowCount, "F-01: 再次托盘打开可见实例不重复 Show");
            Check.Equal(activationBeforeResume + 1, focus.ActivationCalls, "F-01: 再次托盘显式打开重新激活");
            Check.True(focus.Foreground == ghostHwnd, "F-01: 再次托盘打开取得交互焦点（模拟）");
        }
        finally
        {
            controller.Dispose();
            other.Close();
        }

        // 恢复仅复用已创建实例：只有 GhostPanelOpen 意图、从未创建窗口时，暂停→恢复不得自动新建窗口。
        var noWindowController = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
        noWindowController.TrackerPollOverrideForTest = _ => null;
        noWindowController.ForegroundWindowProviderForTest = () => IntPtr.Zero;
        int activationCalls = 0;
        noWindowController.ActivateWindowOverrideForTest = _ =>
        {
            activationCalls++;
            return true;
        };
        try
        {
            noWindowController.Session.SetGhostPanelOpen(true);
            noWindowController.HandleAction(ShortcutAction.PauseResume);
            FlushDispatcher();
            Check.True(noWindowController.Session.IsPaused, "F-01: 无窗口意图暂停生效");
            noWindowController.HandleAction(ShortcutAction.PauseResume);
            FlushDispatcher();
            Check.False(noWindowController.Session.IsPaused, "F-01: 无窗口意图恢复生效");
            Check.True(noWindowController.Session.GhostPanelOpen, "F-01: 无窗口意图恢复保留 GhostPanelOpen");
            Check.True(noWindowController.CurrentGhostWindow == null, "F-01: 无已有窗口实例时恢复不自动创建窗口");
            Check.Equal(0, noWindowController.GhostWindowCreateCount, "F-01: 无已有实例恢复创建次数 0");
            Check.Equal(0, noWindowController.GhostShowCount, "F-01: 无已有实例恢复显示次数 0");
            Check.Equal(0, activationCalls, "F-01: 无已有实例恢复不激活/不抢焦点");
        }
        finally
        {
            noWindowController.Dispose();
        }
    }

    private static void TestAuditF02DialogForeground(GameDataRepository repo)
    {
        Window? dummy = null;
        Window? other = null;
        SettingsWindow? settingsWindow = null;
        OverlayController? controller = null;
        OverlayController? noGameController = null;
        try
        {
            dummy = CreateDummyGameWindow("审计回归 F-02 模拟游戏窗口");
            ShowOffscreen(dummy);
            IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;
            PanelDock.Box client = GameClientArea.TryGetBox(dummyHwnd)
                ?? throw new InvalidOperationException("F-02: 模拟游戏窗口应具备有效客户区");

            other = CreateDummyGameWindow("审计回归 F-02 模拟其他应用");
            ShowOffscreen(other);
            IntPtr otherHwnd = new WindowInteropHelper(other).Handle;

            // 真实设置对话框实例（模拟 ShowDialog 模态期间的 _dialogOpen + _activeDialog；不阻塞测试线程）。
            settingsWindow = new SettingsWindow(UserSettings.CreateDefault(), null, null);
            ShowOffscreen(settingsWindow);
            IntPtr settingsHwnd = new WindowInteropHelper(settingsWindow).Handle;
            Check.True(settingsWindow.IsVisible && settingsWindow.Topmost && !settingsWindow.ShowInTaskbar, "F-02: 初始设置对话框可见/Topmost/不占任务栏");

            controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
            controller.TrackerPollOverrideForTest = _ => PollRealGameWindow(dummyHwnd);
            var focus = new FocusSimulator(controller, dummyHwnd);
            focus.Foreground = dummyHwnd;

            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(GetPrivateFieldValue(controller, "_latestSnapshot") is GameWindowSnapshot, "F-02: Tick 识别到游戏快照");

            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryWindow ghost = controller.CurrentGhostWindow
                ?? throw new InvalidOperationException("F-02: F7 应创建鬼魂窗口");
            controller.Session.StartOrUpdateMap(repo.FindMap("6_tanglewood_drive")!);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            MapQueryWindow map = controller.CurrentMapWindow
                ?? throw new InvalidOperationException("F-02: F6 应创建地图窗口");
            Check.True(ghost.IsVisible && map.IsVisible, "F-02: 双面板已打开");

            SetPrivateField(controller, "_dialogOpen", true);
            SetPrivateField(controller, "_activeDialog", settingsWindow);
            int activationBefore = focus.ActivationCalls;
            int returnBefore = focus.ReturnFocusCalls;

            // A：对话框在前台 → 保持双面板可见与实时预览（不处理快捷键、不抢焦点）。
            focus.Foreground = settingsHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && map.IsVisible, "F-02-A: 对话框前台保持面板可见与实时预览");
            Check.True(settingsWindow.Topmost && !settingsWindow.ShowInTaskbar, "F-02-A: 对话框前台保持 Topmost 与不占任务栏");
            Check.True(controller.IsDialogOpen, "F-02-A: 对话框打开状态保持");
            Check.True(focus.Foreground == settingsHwnd && focus.ActivationCalls == activationBefore && focus.ReturnFocusCalls == returnBefore, "F-02-A: 对话框前台不抢焦点/不激活");

            // A2：游戏在前台 → 同样保持可见与实时预览。
            focus.Foreground = dummyHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && map.IsVisible, "F-02-A2: 游戏前台保持面板可见");
            Check.True(settingsWindow.Topmost && !settingsWindow.ShowInTaskbar, "F-02-A2: 游戏前台保持对话框 Topmost");

            // B：其他应用在前台（模拟对话框打开时 Alt+Tab 离开）→ 隐藏面板、对话框取消置顶且不再压住其他应用。
            other.ShowActivated = true;
            other.Activate();
            FlushDispatcher();
            focus.Foreground = otherHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(!ghost.IsVisible && !map.IsVisible, "F-02-B: 其他应用前台隐藏双面板");
            Check.True(controller.IsDialogOpen && ReferenceEquals(GetPrivateFieldValue(controller, "_activeDialog"), settingsWindow), "F-02-B: 保留 _dialogOpen 与对话框实例");
            Check.True(settingsWindow.IsVisible, "F-02-B: 对话框未隐藏/未关闭（模态可返回）");
            Check.False(settingsWindow.Topmost, "F-02-B: 其他应用前台取消对话框 Topmost");
            Check.True(settingsWindow.ShowInTaskbar, "F-02-B: 其他应用前台临时恢复任务栏入口（模态可返回）");
            Check.True(controller.Session.GhostPanelOpen && controller.Session.MapPanelOpen && !controller.Session.IsPaused, "F-02-B: 保留双面板打开意图与查询状态");
            Check.True(focus.Foreground == otherHwnd && focus.ActivationCalls == activationBefore && focus.ReturnFocusCalls == returnBefore, "F-02-B: 其他应用保持前台，不激活/不归还焦点");
            int otherIndex = CorrectnessZOrderIndex(otherHwnd);
            int dialogIndex = CorrectnessZOrderIndex(settingsHwnd);
            Check.True(otherIndex >= 0 && dialogIndex >= 0, $"F-02-B: 其他应用与对话框均位于顶层窗口链（other={otherIndex}, dialog={dialogIndex}）");
            Check.True(otherIndex < dialogIndex, $"F-02-B: 其他应用位于对话框之上（other={otherIndex}, dialog={dialogIndex}）");

            // C：回到对话框 → 恢复 Topmost 与双面板显示，不抢焦点。
            focus.Foreground = settingsHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && map.IsVisible, "F-02-C: 回到对话框恢复双面板显示");
            Check.True(settingsWindow.Topmost && !settingsWindow.ShowInTaskbar, "F-02-C: 回到对话框恢复 Topmost 与不占任务栏");
            Check.True(controller.IsDialogOpen, "F-02-C: 回到对话框后仍打开");
            Check.True(focus.Foreground == settingsHwnd && focus.ActivationCalls == activationBefore && focus.ReturnFocusCalls == returnBefore, "F-02-C: 恢复显示不抢焦点/不激活");

            // D：再次切到其他应用 → 再隐藏；切回游戏 → 恢复面板，对话框仍保持安全置顶状态。
            focus.Foreground = otherHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(!ghost.IsVisible && !map.IsVisible && !settingsWindow.Topmost, "F-02-D: 再次切到其他应用再次隐藏并取消置顶");
            int otherIndex2 = CorrectnessZOrderIndex(otherHwnd);
            int dialogIndex2 = CorrectnessZOrderIndex(settingsHwnd);
            Check.True(otherIndex2 >= 0 && dialogIndex2 >= 0 && otherIndex2 < dialogIndex2, $"F-02-D: 其他应用仍位于对话框之上（other={otherIndex2}, dialog={dialogIndex2}）");
            focus.Foreground = dummyHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && map.IsVisible, "F-02-D: 切回游戏恢复双面板");
            Check.True(settingsWindow.Topmost && !settingsWindow.ShowInTaskbar, "F-02-D: 切回游戏恢复对话框 Topmost 与不占任务栏");
            Check.True(focus.Foreground == dummyHwnd && focus.ActivationCalls == activationBefore && focus.ReturnFocusCalls == returnBefore, "F-02-D: 切回游戏保持前台，不抢焦点/不激活");

            // E：对话框关闭（清 _dialogOpen/_activeDialog）后其他应用前台：隐藏面板，不再操作对话框。
            SetPrivateField(controller, "_dialogOpen", false);
            SetPrivateField(controller, "_activeDialog", null);
            focus.Foreground = otherHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(!ghost.IsVisible && !map.IsVisible, "F-02-E: 对话框关闭后其他应用前台隐藏面板");
            Check.True(GetPrivateFieldValue(controller, "_activeDialog") == null, "F-02-E: _activeDialog 已清空");

            // F：无游戏时托盘设置对话框：其他应用前台取消置顶并收起鬼魂面板，回到对话框恢复且不新建窗口。
            noGameController = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
            noGameController.TrackerPollOverrideForTest = _ => null;
            var noGameFocus = new FocusSimulator(noGameController, IntPtr.Zero);
            InvokeControllerPrivate(noGameController, "OpenGhostQueryFromTray");
            FlushDispatcher();
            GhostQueryWindow trayGhost = noGameController.CurrentGhostWindow
                ?? throw new InvalidOperationException("F-02-F: 无游戏托盘打开应创建鬼魂窗口");
            Check.True(trayGhost.IsVisible, "F-02-F: 无游戏托盘打开鬼魂窗可见");
            SetPrivateField(noGameController, "_dialogOpen", true);
            SetPrivateField(noGameController, "_activeDialog", settingsWindow);
            noGameFocus.Foreground = otherHwnd;
            InvokeControllerPrivate(noGameController, "Tick");
            FlushDispatcher();
            Check.True(!trayGhost.IsVisible, "F-02-F: 无游戏+对话框+其他应用前台隐藏鬼魂面板");
            Check.False(settingsWindow.Topmost, "F-02-F: 无游戏+其他应用前台取消对话框置顶");
            Check.True(settingsWindow.IsVisible && noGameController.IsDialogOpen && noGameController.Session.GhostPanelOpen, "F-02-F: 保留对话框与鬼魂打开状态");
            noGameFocus.Foreground = settingsHwnd;
            InvokeControllerPrivate(noGameController, "Tick");
            FlushDispatcher();
            Check.True(trayGhost.IsVisible, "F-02-F: 回到对话框恢复鬼魂面板可见");
            Check.True(settingsWindow.Topmost && !settingsWindow.ShowInTaskbar, "F-02-F: 回到对话框恢复 Topmost 与不占任务栏");
            Check.Equal(1, noGameController.GhostWindowCreateCount, "F-02-F: 恢复复用窗口不新建");
        }
        finally
        {
            if (noGameController != null)
            {
                SetPrivateField(noGameController, "_dialogOpen", false);
                SetPrivateField(noGameController, "_activeDialog", null);
                noGameController.Dispose();
            }

            if (controller != null)
            {
                SetPrivateField(controller, "_dialogOpen", false);
                SetPrivateField(controller, "_activeDialog", null);
                controller.Dispose();
            }

            settingsWindow?.Close();
            other?.Close();
            dummy?.Close();
        }
    }

    private static void TestAuditF03MinimizedOwnForeground(GameDataRepository repo)
    {
        Window? dummy = null;
        Window? other = null;
        OverlayController? controller = null;
        try
        {
            dummy = CreateDummyGameWindow("审计回归 F-03 模拟游戏窗口");
            ShowOffscreen(dummy);
            IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;
            Check.True(GameClientArea.TryGetBox(dummyHwnd) != null, "F-03: 初始游戏客户区有效");

            other = CreateDummyGameWindow("审计回归 F-03 模拟其他应用");
            ShowOffscreen(other);
            IntPtr otherHwnd = new WindowInteropHelper(other).Handle;

            controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
            controller.TrackerPollOverrideForTest = _ => PollRealGameWindow(dummyHwnd);
            var focus = new FocusSimulator(controller, dummyHwnd);
            focus.Foreground = dummyHwnd;

            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();

            controller.HandleAction(ShortcutAction.GhostQuery);
            FlushDispatcher();
            GhostQueryWindow ghost = controller.CurrentGhostWindow
                ?? throw new InvalidOperationException("F-03: F7 应创建鬼魂窗口");
            controller.Session.StartOrUpdateMap(repo.FindMap("6_tanglewood_drive")!);
            controller.Session.SetMapPanelOpen(false);
            controller.HandleAction(ShortcutAction.MapPanel);
            FlushDispatcher();
            MapQueryWindow map = controller.CurrentMapWindow
                ?? throw new InvalidOperationException("F-03: F6 应创建地图窗口");
            Check.True(ghost.IsVisible && map.IsVisible, "F-03: 双面板已打开");
            PanelDock.Box ghostBoxBefore = ReadWindowBox(ghost);
            PanelDock.Box mapBoxBefore = ReadWindowBox(map);
            int ghostHideBefore = controller.GhostHideCount;
            int mapHideBefore = controller.MapHideCount;
            int activationBefore = focus.ActivationCalls;
            int returnBefore = focus.ReturnFocusCalls;

            // 真实 Win32 最小化：IsIconic=true 且客户区无效（不重排、不写回异常尺寸）。
            dummy.WindowState = WindowState.Minimized;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            Check.True(NativeMethods.IsIconic(dummyHwnd), "F-03: 模拟游戏窗口已最小化（IsIconic）");
            Check.True(GameClientArea.TryGetBox(dummyHwnd) == null, "F-03: 最小化后游戏客户区无效");

            // 独占全屏失焦场景：游戏最小化但鬼魂面板在前台（本应用交互窗口）。
            IntPtr ghostHwnd = new WindowInteropHelper(ghost).Handle;
            focus.Foreground = ghostHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && map.IsVisible, "F-03: 游戏最小化且本应用面板前台 → Tick 保留双面板可见");
            Check.Equal(ghostHideBefore, controller.GhostHideCount, "F-03: 不隐藏鬼魂面板");
            Check.Equal(mapHideBefore, controller.MapHideCount, "F-03: 不隐藏地图面板");
            Check.Equal(ghostBoxBefore, ReadWindowBox(ghost), "F-03: 最小化期间不重排/不写回异常鬼魂面板尺寸位置");
            Check.Equal(mapBoxBefore, ReadWindowBox(map), "F-03: 最小化期间不重排/不写回异常地图面板尺寸位置");
            Check.True(controller.Session.GhostPanelOpen && controller.Session.MapPanelOpen && !controller.Session.IsPaused, "F-03: 保留双面板意图且未暂停");
            Check.True(focus.Foreground == ghostHwnd && focus.ActivationCalls == activationBefore && focus.ReturnFocusCalls == returnBefore, "F-03: 保留期间不抢焦点/不激活/不归还");
            Check.True(GetPrivateFieldValue(controller, "_inputNeedsSync") is true, "F-03: 最小化分支标记输入需同步");
            Check.True(GetPrivateFieldValue(controller, "_wasAllowedForeground") is false, "F-03: 最小化分支重置 _wasAllowedForeground");

            // 同样前台为地图窗口（F10 选图等）时也应保留双面板。
            focus.Foreground = new WindowInteropHelper(map).Handle;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && map.IsVisible && controller.GhostHideCount == ghostHideBefore && controller.MapHideCount == mapHideBefore, "F-03: 最小化且地图面板前台同样保留双面板");

            // 切到其他应用（最小化 + 其他应用前台）→ 隐藏双面板，保留状态。
            focus.Foreground = otherHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(!ghost.IsVisible && !map.IsVisible, "F-03: 游戏最小化且其他应用前台 → 隐藏双面板");
            Check.True(controller.Session.GhostPanelOpen && controller.Session.MapPanelOpen, "F-03: 其他应用前台仅隐藏保留意图");
            Check.True(focus.Foreground == otherHwnd && focus.ActivationCalls == activationBefore && focus.ReturnFocusCalls == returnBefore, "F-03: 其他应用前台时不抢焦点/不激活/不归还");

            // 游戏恢复有效客户区并回到前台 → 正常重排/显示，不自动抢焦点。
            dummy.WindowState = WindowState.Normal;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            PanelDock.Box restoredClient = GameClientArea.TryGetBox(dummyHwnd)
                ?? throw new InvalidOperationException("F-03: 游戏恢复后客户区应重新有效");
            focus.Foreground = dummyHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(ghost.IsVisible && map.IsVisible, "F-03: 游戏恢复客户区有效后正常布局显示双面板");
            Check.Equal(PanelDock.Arrange(restoredClient, 50, null, null).Query, ReadWindowBox(ghost), "F-03: 恢复后鬼魂按默认布局定位");
            Check.Equal(PanelDock.Arrange(restoredClient, 50, null, null).Map, ReadWindowBox(map), "F-03: 恢复后地图按默认布局定位");
            Check.True(focus.Foreground == dummyHwnd && focus.ActivationCalls == activationBefore, "F-03: 恢复布局不自动抢焦点/不激活");
            Check.True(controller.Session.GhostPanelOpen && controller.Session.MapPanelOpen, "F-03: 恢复后状态保持");
        }
        finally
        {
            controller?.Dispose();
            other?.Close();
            dummy?.Close();
        }
    }

    private static void TestAuditF04TrayOpenWhileMinimized(GameDataRepository repo)
    {
        Window? dummy = null;
        Window? other = null;
        OverlayController? controller = null;
        try
        {
            dummy = CreateDummyGameWindow("审计回归 F-04 模拟游戏窗口");
            ShowOffscreen(dummy);
            IntPtr dummyHwnd = new WindowInteropHelper(dummy).Handle;

            other = CreateDummyGameWindow("审计回归 F-04 模拟其他应用");
            ShowOffscreen(other);
            IntPtr otherHwnd = new WindowInteropHelper(other).Handle;

            controller = new OverlayController(repo, UserSettings.CreateDefault(), new AppLogger());
            controller.TrackerPollOverrideForTest = _ => PollRealGameWindow(dummyHwnd);
            var focus = new FocusSimulator(controller, dummyHwnd);
            focus.Foreground = dummyHwnd;

            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(GetPrivateFieldValue(controller, "_latestSnapshot") is GameWindowSnapshot, "F-04: 游戏运行已识别");

            // 游戏运行但最小化：快照仍存在，客户区无效。
            dummy.WindowState = WindowState.Minimized;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            Check.True(NativeMethods.IsIconic(dummyHwnd) && GameClientArea.TryGetBox(dummyHwnd) == null, "F-04: 游戏最小化且客户区无效");
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            Check.True(GetPrivateFieldValue(controller, "_latestSnapshot") is GameWindowSnapshot, "F-04: 最小化后仍识别游戏存在（区别于无游戏）");

            int createsBefore = controller.GhostWindowCreateCount;
            int showsBefore = controller.GhostShowCount;
            int hidesBefore = controller.GhostHideCount;
            int activationBefore = focus.ActivationCalls;
            int returnBefore = focus.ReturnFocusCalls;
            focus.Foreground = otherHwnd;

            // 游戏已运行但最小化时从托盘打开：保持 GhostPanelOpen 意图，不显示/不激活/不抢焦点/不闪现。
            InvokeControllerPrivate(controller, "OpenGhostQueryFromTray");
            FlushDispatcher();
            Check.True(controller.Session.GhostPanelOpen, "F-04: 最小化托盘打开保留 GhostPanelOpen 意图");
            Check.Equal(createsBefore, controller.GhostWindowCreateCount, "F-04: 最小化托盘打开不创建窗口");
            Check.Equal(showsBefore, controller.GhostShowCount, "F-04: 最小化托盘打开不显示（不闪现）");
            Check.Equal(hidesBefore, controller.GhostHideCount, "F-04: 最小化托盘打开不触发隐藏");
            Check.Equal(activationBefore, focus.ActivationCalls, "F-04: 最小化托盘打开不激活/不抢焦点");
            Check.Equal(returnBefore, focus.ReturnFocusCalls, "F-04: 最小化托盘打开不归还焦点");
            Check.True(focus.Foreground == otherHwnd, "F-04: 其他应用保持前台（模拟）");
            Check.True(controller.CurrentGhostWindow is null || !controller.CurrentGhostWindow.IsVisible, "F-04: 鬼魂窗口未显示");

            // 最小化期间后续 Tick 仍不显示；重复托盘点击仍只保留意图。
            InvokeControllerPrivate(controller, "Tick");
            InvokeControllerPrivate(controller, "OpenGhostQueryFromTray");
            FlushDispatcher();
            Check.True(!controller.CurrentGhostWindow?.IsVisible ?? true, "F-04: 最小化期间 Tick/重复托盘仍不显示");
            Check.Equal(showsBefore, controller.GhostShowCount, "F-04: 最小化期间显示次数保持 0 增量");
            Check.True(controller.Session.GhostPanelOpen, "F-04: 最小化期间保留打开意图");

            // 游戏恢复且前台许可：由可见性同步显示，不自动抢焦点、不新建多于 1 个。
            dummy.WindowState = WindowState.Normal;
            FlushDispatcher();
            dummy.UpdateLayout();
            FlushDispatcher();
            Check.True(GameClientArea.TryGetBox(dummyHwnd) != null, "F-04: 游戏恢复后客户区有效");
            focus.Foreground = dummyHwnd;
            InvokeControllerPrivate(controller, "Tick");
            FlushDispatcher();
            GhostQueryWindow restored = controller.CurrentGhostWindow
                ?? throw new InvalidOperationException("F-04: 游戏恢复后应按保留意图显示鬼魂窗口");
            Check.True(restored.IsVisible, "F-04: 游戏恢复后鬼魂窗口可见");
            Check.Equal(createsBefore + 1, controller.GhostWindowCreateCount, "F-04: 恢复后按需创建窗口 1 次");
            Check.Equal(showsBefore + 1, controller.GhostShowCount, "F-04: 恢复后显示窗口 1 次");
            Check.Equal(activationBefore, focus.ActivationCalls, "F-04: 恢复显示不自动激活/不抢焦点");
            Check.True(focus.Foreground == dummyHwnd, "F-04: 游戏保持前台（模拟）");
            Check.True(controller.Session.GhostPanelOpen && !controller.Session.IsPaused, "F-04: 恢复后保持打开意图与未暂停");
        }
        finally
        {
            controller?.Dispose();
            other?.Close();
            dummy?.Close();
        }
    }

    private static GameWindowSnapshot? PollRealGameWindow(IntPtr gameHwnd)
    {
        if (gameHwnd == IntPtr.Zero || !NativeMethods.IsWindow(gameHwnd) || !NativeMethods.IsWindowVisible(gameHwnd))
        {
            return null;
        }

        bool minimized = NativeMethods.IsIconic(gameHwnd);
        PanelDock.Box? box = minimized ? null : GameClientArea.TryGetBox(gameHwnd);
        PixelRect area = box is PanelDock.Box b ? new PixelRect(b.X, b.Y, b.Width, b.Height) : default;
        return new GameWindowSnapshot(gameHwnd, area, IsForeground: false, IsMinimized: minimized, HasClientArea: box != null);
    }

    private static void InvokeControllerPrivate(object controller, string methodName)
    {
        MethodInfo method = controller.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("未找到控制器私有方法：" + methodName);
        method.Invoke(controller, null);
    }

    private static object? GetPrivateFieldValue(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);

    [DllImport("user32.dll", EntryPoint = "GetTopWindow")]
    private static extern IntPtr CorrectnessGetTopWindow(IntPtr hWnd);

    [DllImport("user32.dll", EntryPoint = "GetWindow")]
    private static extern IntPtr CorrectnessGetWindow(IntPtr hWnd, uint uCmd);

    private static int CorrectnessZOrderIndex(IntPtr target)
    {
        int index = 0;
        for (IntPtr h = CorrectnessGetTopWindow(IntPtr.Zero); h != IntPtr.Zero && index < 4000; h = CorrectnessGetWindow(h, 2), index++)
        {
            if (h == target)
            {
                return index;
            }
        }

        return -1;
    }
}
