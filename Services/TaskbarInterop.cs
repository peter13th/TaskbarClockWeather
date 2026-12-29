using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace TaskbarClockWeather.Services;

internal static class TaskbarInterop
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_APPWINDOW = 0x00040000;

    public static readonly IntPtr HWND_TOP = IntPtr.Zero;
    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new(-2);

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_NOOWNERZORDER = 0x0200;

    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    public const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

    private const int DWMWA_CLOAKED = 14;
    private const uint GW_HWNDPREV = 3;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    private static readonly HashSet<string> IgnoredFullscreenClasses = new(StringComparer.Ordinal)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "Windows.UI.Core.CoreWindow",
        "XamlExplorerHostIslandWindow",
        "Xaml_WindowedPopupClass",
        "Shell_InputSwitchTopLevelWindow",
        "MultitaskingViewFrame",
        "ForegroundStaging",
        "NotifyIconOverflowWindow"
    };

    private static readonly HashSet<string> IgnoredFullscreenProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer",
        "StartMenuExperienceHost",
        "SearchHost",
        "SearchApp",
        "ShellExperienceHost",
        "ShellHost",
        "TextInputHost",
        "ScreenClippingHost",
        "Widgets",
        "WidgetService"
    };

    public delegate void WinEventDelegate(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    public readonly record struct TaskbarInfo(
        IntPtr Hwnd,
        bool IsPrimary,
        RECT Rect,
        double DpiScale,
        bool IsVisible);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int X,
        int Y,
        int cx,
        int cy,
        uint uFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(
        uint eventMin,
        uint eventMax,
        IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(
        IntPtr hwnd,
        int dwAttribute,
        out int pvAttribute,
        int cbAttribute);

    private static bool IsWindowCloaked(IntPtr hwnd)
    {
        try
        {
            return DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0
                && cloaked != 0;
        }
        catch
        {
            return false;
        }
    }

    private static IntPtr GetWindowLongPtrCompat(IntPtr hWnd, int nIndex) =>
        IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : new IntPtr(GetWindowLong32(hWnd, nIndex));

    private static IntPtr SetWindowLongPtrCompat(IntPtr hWnd, int nIndex, IntPtr dwNewLong) =>
        IntPtr.Size == 8
            ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong)
            : new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));

    public static void ApplyTaskbarOverlayStyles(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return;

        var style = GetWindowLongPtrCompat(hwnd, GWL_EXSTYLE).ToInt64();
        style |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        style &= ~WS_EX_APPWINDOW;
        SetWindowLongPtrCompat(hwnd, GWL_EXSTYLE, new IntPtr(style));
    }

    public static List<TaskbarInfo> GetAllTaskbars()
    {
        var result = new List<TaskbarInfo>();
        var classBuilder = new StringBuilder(64);

        EnumWindows((hwnd, _) =>
        {
            classBuilder.Clear();
            var len = GetClassName(hwnd, classBuilder, classBuilder.Capacity);
            if (len <= 0)
                return true;

            var className = classBuilder.ToString();
            var isPrimary = className == "Shell_TrayWnd";
            var isSecondary = className == "Shell_SecondaryTrayWnd";
            if (!isPrimary && !isSecondary)
                return true;

            if (!GetWindowRect(hwnd, out var rect))
                return true;

            var dpi = GetDpiForWindow(hwnd);
            var dpiScale = dpi > 0 ? dpi / 96.0 : 1.0;
            var isVisible = IsWindowVisible(hwnd) && rect.Width > 0 && rect.Height > 0;
            result.Add(new TaskbarInfo(hwnd, isPrimary, rect, dpiScale, isVisible));
            return true;
        }, IntPtr.Zero);

        result.Sort((a, b) => b.IsPrimary.CompareTo(a.IsPrimary));
        return result;
    }

    public static bool TryGetPrimaryTaskbarState(out IntPtr taskbarHwnd, out RECT taskbarRect, out double dpiScale, out bool isVisible)
    {
        taskbarHwnd = FindWindow("Shell_TrayWnd", null);
        taskbarRect = default;
        dpiScale = 1.0;
        isVisible = false;

        if (taskbarHwnd == IntPtr.Zero)
            return false;

        if (!GetWindowRect(taskbarHwnd, out taskbarRect))
            return false;

        var dpi = GetDpiForWindow(taskbarHwnd);
        dpiScale = dpi > 0 ? dpi / 96.0 : 1.0;
        isVisible = IsWindowVisible(taskbarHwnd) && taskbarRect.Width > 0 && taskbarRect.Height > 0;
        return true;
    }

    public static bool TryGetMonitorRect(IntPtr hwnd, out RECT monitorRect)
    {
        monitorRect = default;
        var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero)
            return false;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info))
            return false;

        monitorRect = info.rcMonitor;
        return true;
    }

    public static void BringAboveTaskbar(IntPtr hwnd, IntPtr taskbarHwnd, int x, int y, bool allowTopmostReset)
    {
        if (hwnd == IntPtr.Zero || taskbarHwnd == IntPtr.Zero)
            return;

        const uint moveFlags = SWP_NOSIZE | SWP_NOACTIVATE;

        // First try HWND_TOP, which promotes an already-topmost window above sibling topmost windows.
        SetWindowPos(hwnd, HWND_TOP, x, y, 0, 0, moveFlags);
        if (IsWindowAbove(hwnd, taskbarHwnd))
            return;

        SetWindowPos(hwnd, HWND_TOPMOST, x, y, 0, 0, moveFlags);
        SetWindowPos(hwnd, HWND_TOP, x, y, 0, 0, moveFlags);
        if (IsWindowAbove(hwnd, taskbarHwnd) || !allowTopmostReset)
            return;

        // Fallback: cycle NOTOPMOST -> TOPMOST -> TOP to force Windows to re-insert at top of topmost band.
        SetWindowPos(hwnd, HWND_NOTOPMOST, x, y, 0, 0, moveFlags | SWP_NOMOVE);
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, 0, 0, moveFlags);
        SetWindowPos(hwnd, HWND_TOP, x, y, 0, 0, moveFlags);
    }

    public static bool IsWindowAbove(IntPtr target, IntPtr other)
    {
        if (target == IntPtr.Zero || other == IntPtr.Zero)
            return false;

        var current = GetWindow(other, GW_HWNDPREV);
        var guard = 0;
        while (current != IntPtr.Zero && guard++ < 512)
        {
            if (current == target)
                return true;

            current = GetWindow(current, GW_HWNDPREV);
        }

        return false;
    }

    public static bool IsFullscreenAppActiveOnTaskbarMonitor(IntPtr taskbarHwnd, uint currentProcessId)
    {
        if (taskbarHwnd == IntPtr.Zero)
            return false;

        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || !IsWindowVisible(fg) || IsWindowCloaked(fg))
            return false;

        GetWindowThreadProcessId(fg, out var fgPid);
        if (fgPid == currentProcessId)
            return false;

        var classBuilder = new StringBuilder(64);
        var len = GetClassName(fg, classBuilder, classBuilder.Capacity);
        if (len > 0 && IgnoredFullscreenClasses.Contains(classBuilder.ToString()))
            return false;

        try
        {
            using var proc = Process.GetProcessById((int)fgPid);
            if (IgnoredFullscreenProcesses.Contains(proc.ProcessName))
                return false;
        }
        catch
        {
            // Ignore process lookup errors (e.g., exited or restricted process).
        }

        if (!GetWindowRect(fg, out var fgRect))
            return false;

        var taskbarMonitor = MonitorFromWindow(taskbarHwnd, MONITOR_DEFAULTTONEAREST);
        var fgMonitor = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
        if (taskbarMonitor == IntPtr.Zero || taskbarMonitor != fgMonitor)
            return false;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(taskbarMonitor, ref info))
            return false;

        var mon = info.rcMonitor;
        return fgRect.Left <= mon.Left + 1
            && fgRect.Top <= mon.Top + 1
            && fgRect.Right >= mon.Right - 1
            && fgRect.Bottom >= mon.Bottom - 1;
    }
}
