using System.ComponentModel;
using System.Diagnostics;
using GhostOverlay.Interop;

namespace GhostOverlay.Services;

/// <summary>以屏幕物理像素表示的矩形。</summary>
internal readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;
}

/// <summary>某一时刻游戏窗口的只读快照。</summary>
internal readonly record struct GameWindowSnapshot(
    IntPtr Handle,
    PixelRect ClientArea,
    bool IsForeground,
    bool IsMinimized,
    bool HasClientArea);

/// <summary>
/// 仅通过进程名与 Win32 窗口信息定位 Phasmophobia 窗口并获取其客户区。
/// 不读取游戏内存、不修改游戏窗口、不访问游戏文件。
/// </summary>
internal sealed class GameWindowTracker
{
    public const string GameProcessName = "Phasmophobia";

    private IntPtr _gameWindow;
    private uint _gameProcessId;

    /// <summary>当前缓存到的游戏窗口句柄。</summary>
    public IntPtr GameWindowHandle => _gameWindow;

    /// <summary>
    /// 查询游戏窗口状态。<paramref name="rediscover"/> 为 true 时重新枚举进程与顶层窗口，
    /// 否则复用缓存句柄；缓存句柄失效或所属进程变化时立即重新发现（避免 HWND 复用误关联）。
    /// </summary>
    public GameWindowSnapshot? Poll(bool rediscover)
    {
        bool cachedValid = _gameWindow != IntPtr.Zero && NativeMethods.IsWindow(_gameWindow);
        if (cachedValid)
        {
            NativeMethods.GetWindowThreadProcessId(_gameWindow, out uint ownerProcessId);
            cachedValid = ownerProcessId != 0 && ownerProcessId == _gameProcessId;
        }

        if (rediscover || !cachedValid)
        {
            _gameWindow = FindGameWindow(out _gameProcessId);
            if (_gameWindow == IntPtr.Zero)
            {
                _gameProcessId = 0;
            }
        }

        if (_gameWindow == IntPtr.Zero)
        {
            return null;
        }

        bool visible = NativeMethods.IsWindowVisible(_gameWindow);
        bool minimized = NativeMethods.IsIconic(_gameWindow);
        bool foreground = visible && !minimized && IsGameForeground(_gameWindow);

        PixelRect clientArea = default;
        bool hasClientArea = false;
        if (visible && !minimized)
        {
            hasClientArea = TryGetClientArea(_gameWindow, out clientArea);
        }

        return new GameWindowSnapshot(_gameWindow, clientArea, foreground, minimized, hasClientArea);
    }

    /// <summary>
    /// 获取窗口客户区在屏幕上的位置与尺寸，单位为由 <see cref="ClientToScreen"/> 返回的屏幕物理像素。
    /// 结果会随窗口移动、缩放、跨显示器以及 DPI 变化自动改变，不依赖固定坐标。
    /// </summary>
    public static bool TryGetClientArea(IntPtr hwnd, out PixelRect clientArea)
    {
        clientArea = default;

        if (hwnd == IntPtr.Zero ||
            !NativeMethods.GetClientRect(hwnd, out NativeMethods.Rect clientRect) ||
            clientRect.Width <= 0 ||
            clientRect.Height <= 0)
        {
            return false;
        }

        var origin = new NativeMethods.Point
        {
            X = clientRect.Left,
            Y = clientRect.Top,
        };

        if (!NativeMethods.ClientToScreen(hwnd, ref origin))
        {
            return false;
        }

        clientArea = new PixelRect(origin.X, origin.Y, clientRect.Width, clientRect.Height);
        return true;
    }

    private static bool IsGameForeground(IntPtr gameWindow)
    {
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return false;
        }

        if (foreground == gameWindow)
        {
            return true;
        }

        // 某些情况下前台窗口是游戏拥有的弹出窗口，比较根窗口更稳妥。
        IntPtr rootForeground = NativeMethods.GetAncestor(foreground, NativeMethods.GaRoot);
        IntPtr rootGame = NativeMethods.GetAncestor(gameWindow, NativeMethods.GaRoot);
        return rootForeground != IntPtr.Zero && rootForeground == rootGame;
    }

    private static IntPtr FindGameWindow(out uint windowProcessId)
    {
        windowProcessId = 0;
        var processIds = new HashSet<uint>();

        Process[] processes;
        try
        {
            processes = Process.GetProcessesByName(GameProcessName);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            return IntPtr.Zero;
        }

        try
        {
            foreach (Process process in processes)
            {
                processIds.Add((uint)process.Id);
            }
        }
        finally
        {
            foreach (Process process in processes)
            {
                process.Dispose();
            }
        }

        if (processIds.Count == 0)
        {
            return IntPtr.Zero;
        }

        IntPtr bestWindow = IntPtr.Zero;
        long bestArea = -1;
        bool bestMinimized = false;
        uint bestProcessId = 0;

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hWnd, out uint processId);
            if (!processIds.Contains(processId))
            {
                return true;
            }

            if (!NativeMethods.IsWindowVisible(hWnd))
            {
                return true;
            }

            // 忽略辅助工具窗口（例如输入法候选、隐藏消息窗口），只保留游戏主窗口候选。
            long exStyle = NativeMethods.GetWindowLongPtr(hWnd, NativeMethods.GwlExStyle).ToInt64();
            if ((exStyle & NativeMethods.WsExToolWindow) != 0)
            {
                return true;
            }

            bool minimized = NativeMethods.IsIconic(hWnd);
            NativeMethods.GetWindowRect(hWnd, out NativeMethods.Rect windowRect);
            long area = (long)Math.Max(0, windowRect.Width) * Math.Max(0, windowRect.Height);

            bool better = bestWindow == IntPtr.Zero
                          || (bestMinimized && !minimized)
                          || (bestMinimized == minimized && area > bestArea);

            if (better)
            {
                bestWindow = hWnd;
                bestArea = area;
                bestMinimized = minimized;
                bestProcessId = processId;
            }

            return true;
        }, IntPtr.Zero);

        windowProcessId = bestProcessId;
        return bestWindow;
    }
}
