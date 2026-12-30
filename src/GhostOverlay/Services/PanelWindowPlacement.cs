using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using GhostOverlay.Interop;

namespace GhostOverlay.Services;

/// <summary>
/// 顶层面板窗口的物理像素定位与点击穿透查询：只定位/切换本应用窗口样式，
/// 不改变窗口层级（SWP_NOZORDER）、不激活窗口（SWP_NOACTIVATE）、不抢焦点。
/// </summary>
internal static class PanelWindowPlacement
{
    public const uint SwpNoMove = 0x0002;
    public const uint SwpFrameChanged = 0x0020;

    public static IntPtr EnsureHandle(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            hwnd = new WindowInteropHelper(window).EnsureHandle();
        }

        return hwnd;
    }

    public static void PlaceWindowBox(Window window, PanelDock.Box box)
    {
        IntPtr hwnd = EnsureHandle(window);
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        PlaceWindowBoxCallCount++;
        NativeMethods.SetWindowPos(
            hwnd,
            IntPtr.Zero,
            box.X,
            box.Y,
            Math.Max(1, box.Width),
            Math.Max(1, box.Height),
            NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate |
            NativeMethods.SwpNoOwnerZOrder | NativeMethods.SwpNoSendChanging);
    }

    public static PixelRect GetWindowBox(Window window)
    {
        IntPtr hwnd = EnsureHandle(window);
        if (hwnd != IntPtr.Zero && NativeMethods.GetWindowRect(hwnd, out NativeMethods.Rect rect))
        {
            return new PixelRect(rect.Left, rect.Top, rect.Width, rect.Height);
        }

        return default;
    }

    public static PanelDock.Box ToDockBox(PixelRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    public static PixelRect ToPixelRect(PanelDock.Box box) => new(box.X, box.Y, box.Width, box.Height);

    /// <summary>测试/性能核验：SetClickThrough 实际写入扩展样式的次数（仅样式变化时写入）。</summary>
    internal static int SetClickThroughStyleWriteCount { get; private set; }

    /// <summary>测试/性能核验：SetClickThrough 实际调用 SetWindowPos(SWP_FRAMECHANGED) 的次数（仅样式变化时调用）。</summary>
    internal static int SetClickThroughFrameUpdateCount { get; private set; }

    /// <summary>测试/性能核验：PlaceWindowBox 实际调用 SetWindowPos 的次数。</summary>
    internal static int PlaceWindowBoxCallCount { get; private set; }

    /// <summary>设置地图面板的鼠标穿透：穿透时同时禁止激活，不改变 Z 序。</summary>
    public static void SetClickThrough(Window window, bool clickThrough)
    {
        IntPtr hwnd = EnsureHandle(window);
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle).ToInt64();
        long mask = NativeMethods.WsExTransparent | NativeMethods.WsExNoActivate;
        long updated = clickThrough ? (style | mask) : (style & ~mask);
        if (updated == style)
        {
            // 扩展样式未变化时不重复写入样式、不重复触发框架更新（避免无意义的 SetWindowPos）。
            return;
        }

        IntPtr previous = NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlExStyle, new IntPtr(updated));
        if (previous == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            if (error != 0)
            {
                return;
            }
        }

        SetClickThroughStyleWriteCount++;
        if (NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                0,
                0,
                0,
                0,
                SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder |
                NativeMethods.SwpNoActivate | NativeMethods.SwpNoOwnerZOrder | SwpFrameChanged))
        {
            SetClickThroughFrameUpdateCount++;
        }
    }

    public static bool IsClickThrough(Window window)
    {
        IntPtr hwnd = EnsureHandle(window);
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle).ToInt64();
        return (style & NativeMethods.WsExTransparent) != 0;
    }
}
