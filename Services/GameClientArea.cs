using GhostOverlay.Interop;

namespace GhostOverlay.Services;

/// <summary>
/// 游戏客户区（屏幕物理像素）：由 GetClientRect + ClientToScreen 计算，支持副屏负坐标与混合 DPI。
/// 最小化、窗口无效或客户区为空时返回 null，调用方只能隐藏面板，不得写回异常尺寸/位置。
/// </summary>
internal static class GameClientArea
{
    public static PixelRect? TryGet(IntPtr gameHwnd)
    {
        if (gameHwnd == IntPtr.Zero || !NativeMethods.IsWindow(gameHwnd) || NativeMethods.IsIconic(gameHwnd))
        {
            return null;
        }

        if (!NativeMethods.GetClientRect(gameHwnd, out NativeMethods.Rect client))
        {
            return null;
        }

        if (client.Width <= 0 || client.Height <= 0)
        {
            return null;
        }

        var origin = new NativeMethods.Point { X = 0, Y = 0 };
        if (!NativeMethods.ClientToScreen(gameHwnd, ref origin))
        {
            return null;
        }

        return new PixelRect(origin.X, origin.Y, client.Width, client.Height);
    }

    public static PanelDock.Box? TryGetBox(IntPtr gameHwnd)
    {
        PixelRect? rect = TryGet(gameHwnd);
        return rect is PixelRect r ? new PanelDock.Box(r.X, r.Y, r.Width, r.Height) : null;
    }
}
