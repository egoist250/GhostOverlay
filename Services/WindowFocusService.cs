using System.Windows;
using System.Windows.Interop;
using GhostOverlay.Interop;

namespace GhostOverlay.Services;

/// <summary>
/// 标准 Windows 窗口焦点管理（不模拟键鼠、不注入、不挂钩）：
/// - 显式打开 F7 鬼魂查询窗口时，将其带到前台并取得键盘/鼠标焦点，同时解除游戏可能留下的光标裁剪；
/// - 显式关闭/隐藏/暂停/结束调查时，把前台焦点归还游戏窗口；
/// - 通过 AttachThreadInput 兼容前台锁限制，操作完成后立即分离线程输入队列。
/// </summary>
internal static class WindowFocusService
{
    public static bool TryActivateWindow(Window window, bool releaseCursorClip)
    {
        ArgumentNullException.ThrowIfNull(window);
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
        {
            return false;
        }

        try
        {
            window.Activate();
        }
        catch
        {
            // 继续用 Win32 标准前台切换兜底。
        }

        return TryBringToForeground(hwnd, releaseCursorClip);
    }

    public static bool TryReturnFocusToGame(IntPtr gameHwnd)
    {
        if (gameHwnd == IntPtr.Zero || !NativeMethods.IsWindow(gameHwnd))
        {
            return false;
        }

        // 独占全屏/部分窗口模式在失焦时会把游戏最小化；归还焦点时先恢复再置前。
        if (NativeMethods.IsIconic(gameHwnd))
        {
            NativeMethods.ShowWindow(gameHwnd, NativeMethods.SwRestore);
        }

        return TryBringToForeground(gameHwnd, releaseCursorClip: false);
    }

    public static bool TryBringToForeground(IntPtr hwnd, bool releaseCursorClip)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
        {
            return false;
        }

        IntPtr foreground = NativeMethods.GetForegroundWindow();
        if (foreground == hwnd)
        {
            if (releaseCursorClip)
            {
                NativeMethods.ClipCursor(IntPtr.Zero);
            }

            return true;
        }

        uint currentThread = NativeMethods.GetCurrentThreadId();
        uint targetThread = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        uint foregroundThread = foreground != IntPtr.Zero
            ? NativeMethods.GetWindowThreadProcessId(foreground, out _)
            : 0;

        var attached = new List<uint>();
        try
        {
            if (foregroundThread != 0 && foregroundThread != currentThread &&
                NativeMethods.AttachThreadInput(currentThread, foregroundThread, true))
            {
                attached.Add(foregroundThread);
            }

            if (targetThread != 0 && targetThread != currentThread && targetThread != foregroundThread &&
                NativeMethods.AttachThreadInput(currentThread, targetThread, true))
            {
                attached.Add(targetThread);
            }

            NativeMethods.ShowWindow(hwnd, NativeMethods.SwShow);
            NativeMethods.BringWindowToTop(hwnd);
            NativeMethods.SetForegroundWindow(hwnd);
            NativeMethods.SetFocus(hwnd);
        }
        finally
        {
            foreach (uint threadId in attached)
            {
                NativeMethods.AttachThreadInput(currentThread, threadId, false);
            }
        }

        bool active = NativeMethods.GetForegroundWindow() == hwnd;
        if (active && releaseCursorClip)
        {
            // 仅在本插件确实取得前台后解除系统光标裁剪；失败时不强行解锁系统鼠标。
            NativeMethods.ClipCursor(IntPtr.Zero);
        }

        return active;
    }
}
