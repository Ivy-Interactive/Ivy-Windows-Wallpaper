using System.Runtime.InteropServices;

namespace Ivy.Windows.Wallpaper;

/// <summary>
/// Win32 interop for embedding a window behind desktop icons.
/// Uses the Progman/WorkerW technique:
/// 1. Send undocumented 0x052C to Progman to spawn a WorkerW
/// 2. Find the WorkerW behind SHELLDLL_DefView (desktop icons)
/// 3. Parent our window to it so it renders behind icons
/// </summary>
public static class DesktopInterop
{
    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindowEx(
        IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, IntPtr lpszWindow);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern long GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter,
        int x, int y, int cx, int cy, uint uFlags);

    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;

    private const int WS_CHILD = 0x40000000;
    private const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_APPWINDOW = 0x00040000;

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;

    public enum EmbedMode { Classic, Progman24H2 }

    public struct DesktopTarget
    {
        public IntPtr ParentHwnd;
        public IntPtr ShellViewHwnd;
        public EmbedMode Mode;
    }

    public static DesktopTarget GetDesktopTarget()
    {
        var result = new DesktopTarget();

        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
            return result;

        // Spawn WorkerW via undocumented message
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(0x1),
            0x0000, 1000, out _);

        // Windows 11 24H2+: Progman has WS_EX_NOREDIRECTIONBITMAP
        var progmanExStyle = GetWindowLongPtr(progman, GWL_EXSTYLE);
        if ((progmanExStyle & WS_EX_NOREDIRECTIONBITMAP) != 0)
        {
            var shellView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", IntPtr.Zero);
            if (shellView != IntPtr.Zero)
            {
                result.ParentHwnd = progman;
                result.ShellViewHwnd = shellView;
                result.Mode = EmbedMode.Progman24H2;
                return result;
            }
        }

        // Classic: SHELLDLL_DefView is inside a WorkerW, find its sibling
        IntPtr targetWorkerW = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            var shellView = FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", IntPtr.Zero);
            if (shellView != IntPtr.Zero)
                targetWorkerW = FindWindowEx(IntPtr.Zero, hwnd, "WorkerW", IntPtr.Zero);
            return true;
        }, IntPtr.Zero);

        // Fallback: SHELLDLL_DefView still inside Progman (no WorkerW migration)
        if (targetWorkerW == IntPtr.Zero)
        {
            var shellView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", IntPtr.Zero);
            if (shellView != IntPtr.Zero)
            {
                result.ParentHwnd = progman;
                result.ShellViewHwnd = shellView;
                result.Mode = EmbedMode.Progman24H2;
                return result;
            }
        }

        if (targetWorkerW != IntPtr.Zero)
        {
            result.ParentHwnd = targetWorkerW;
            result.Mode = EmbedMode.Classic;
        }

        return result;
    }

    public static bool EmbedInDesktop(IntPtr childHwnd, DesktopTarget target)
    {
        if (target.ParentHwnd == IntPtr.Zero || childHwnd == IntPtr.Zero)
            return false;

        // Click-through + hidden from Alt-Tab
        int exStyle = GetWindowLong(childHwnd, GWL_EXSTYLE);
        exStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW;
        exStyle &= ~WS_EX_APPWINDOW;
        SetWindowLong(childHwnd, GWL_EXSTYLE, exStyle);

        // Set as child window
        int style = GetWindowLong(childHwnd, GWL_STYLE);
        style |= WS_CHILD;
        SetWindowLong(childHwnd, GWL_STYLE, style);

        SetParent(childHwnd, target.ParentHwnd);

        if (target.Mode == EmbedMode.Progman24H2 && target.ShellViewHwnd != IntPtr.Zero)
        {
            // Z-order: place behind SHELLDLL_DefView
            SetWindowPos(childHwnd, target.ShellViewHwnd,
                0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        return true;
    }
}
