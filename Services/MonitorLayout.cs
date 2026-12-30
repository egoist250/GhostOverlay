using GhostOverlay.Interop;

namespace GhostOverlay.Services;

/// <summary>
/// 读取窗口所在显示器的工作区（物理像素）与 DPI。
/// V1.2.1 起已移除旧版左右固定定位算法（ComputeWindowRect/PlaceWindowAt），V1.2.2 保留精简实现：面板定位统一由 Integration\PanelDock.cs 负责；
/// 本类仅保留托盘在无游戏时打开独立鬼魂查询所需的工作区查询。
/// </summary>
internal static class MonitorLayout
{
    public static bool TryGetWorkArea(IntPtr windowHandle, out PixelRect workArea, out uint dpi)
    {
        workArea = default;
        dpi = 96;

        NativeMethods.MonitorInfo info = NativeMethods.MonitorInfo.Create();
        IntPtr monitor = windowHandle != IntPtr.Zero
            ? NativeMethods.MonitorFromWindow(windowHandle, NativeMethods.MonitorDefaultToNearest)
            : NativeMethods.MonitorFromWindow(IntPtr.Zero, NativeMethods.MonitorDefaultToPrimary);
        if (monitor == IntPtr.Zero || !NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            return false;
        }

        workArea = new PixelRect(
            info.Work.Left,
            info.Work.Top,
            info.Work.Right - info.Work.Left,
            info.Work.Bottom - info.Work.Top);
        if (workArea.Width <= 0 || workArea.Height <= 0)
        {
            return false;
        }

        if (windowHandle != IntPtr.Zero)
        {
            uint windowDpi = NativeMethods.GetDpiForWindow(windowHandle);
            if (windowDpi >= 48)
            {
                dpi = windowDpi;
            }
        }
        else
        {
            uint systemDpi = NativeMethods.GetDpiForSystem();
            if (systemDpi >= 48)
            {
                dpi = systemDpi;
            }
        }

        return true;
    }
}
