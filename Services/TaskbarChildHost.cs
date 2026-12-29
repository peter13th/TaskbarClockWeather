using System.Runtime.InteropServices;
using TaskbarClockWeather.Controls;
using TaskbarClockWeather.Models;

namespace TaskbarClockWeather.Services;

internal sealed class TaskbarChildHost : IDisposable
{
    public const string WindowClassName = "TaskbarClockWeather_ChildPill";

    private static readonly object ClassLock = new();
    private static bool _classRegistered;
    private static readonly TaskbarInterop.WndProcDelegate StaticWndProc = WndProc;
    private static readonly Dictionary<IntPtr, TaskbarChildHost> Instances = [];

    private readonly TaskbarPillVisual _visual;
    private readonly bool _isChildMode;
    private TaskbarThemePalette _palette;
    private TaskbarInterop.TaskbarInfo _lastTaskbarInfo;
    private double _offsetX;
    private bool _isHovered;
    private bool _isPressed;
    private bool _isPopupOpen;
    private bool _isHiddenForFullscreen;
    private bool _trackingMouseLeave;
    private DateTime _lastTopmostResetUtc = DateTime.MinValue;
    private bool _disposed;

    private string _lastTimeText = "00:00";
    private string _lastPrimaryWeather = "—°C · Mensk";
    private string _lastSecondaryWeather = "Loading...";
    private WeatherIconKind _lastIcon = WeatherIconKind.Cloudy;

    private int _lastWidthPx;
    private int _lastHeightPx;
    private double _lastRenderedDpi;
    private int _lastRenderedTbLeft = int.MinValue;
    private int _lastRenderedTbTop = int.MinValue;
    private int _lastRenderedTbHeight;
    private double _lastRenderedOffsetX = double.NaN;

    public IntPtr Hwnd { get; private set; }
    public TaskbarInterop.TaskbarInfo LastTaskbarInfo => _lastTaskbarInfo;
    public bool IsAlive => Hwnd != IntPtr.Zero && TaskbarInterop.IsWindow(Hwnd);
    public bool IsChildMode => _isChildMode;

    public event Action<TaskbarChildHost>? LeftClicked;
    public event Action<TaskbarChildHost>? RightClicked;

    public TaskbarChildHost(TaskbarThemePalette palette, TaskbarInterop.TaskbarInfo taskbarInfo, double offsetX)
    {
        _palette = palette;
        _lastTaskbarInfo = taskbarInfo;
        _offsetX = offsetX;
        _visual = new TaskbarPillVisual(palette);

        EnsureWindowClassRegistered();

        var hInstance = TaskbarInterop.GetModuleHandle(null);
        var xRel = (int)Math.Round(offsetX * taskbarInfo.DpiScale);
        var initHeight = Math.Max(32, taskbarInfo.Rect.Height - (int)Math.Round(8 * taskbarInfo.DpiScale));
        var yRel = Math.Max(0, (taskbarInfo.Rect.Height - initHeight) / 2);

        // First try WS_CHILD directly inside the taskbar (works on Shell_SecondaryTrayWnd).
        Hwnd = TaskbarInterop.CreateWindowEx(
            TaskbarInterop.WS_EX_LAYERED | (uint)TaskbarInterop.WS_EX_TOOLWINDOW | (uint)TaskbarInterop.WS_EX_NOACTIVATE,
            WindowClassName,
            string.Empty,
            TaskbarInterop.WS_CHILD | TaskbarInterop.WS_VISIBLE | TaskbarInterop.WS_CLIPSIBLINGS,
            xRel,
            yRel,
            160,
            initHeight,
            taskbarInfo.Hwnd,
            IntPtr.Zero,
            hInstance,
            IntPtr.Zero);

        if (Hwnd != IntPtr.Zero)
        {
            _isChildMode = true;
            Instances[Hwnd] = this;
            TaskbarInterop.SetWindowPos(
                Hwnd,
                TaskbarInterop.HWND_TOP,
                0,
                0,
                0,
                0,
                TaskbarInterop.SWP_NOMOVE | TaskbarInterop.SWP_NOSIZE | TaskbarInterop.SWP_NOACTIVATE);
            RenderAndPresent();
            return;
        }

        // Fallback for protected Shell_TrayWnd (ERROR_ACCESS_DENIED on Windows 11 Build 26300):
        // top-level layered popup window kept above the taskbar with HWND_TOP.
        _isChildMode = false;
        Hwnd = TaskbarInterop.CreateWindowEx(
            TaskbarInterop.WS_EX_TOPMOST | TaskbarInterop.WS_EX_LAYERED | (uint)TaskbarInterop.WS_EX_TOOLWINDOW | (uint)TaskbarInterop.WS_EX_NOACTIVATE,
            WindowClassName,
            string.Empty,
            TaskbarInterop.WS_POPUP | TaskbarInterop.WS_VISIBLE,
            taskbarInfo.Rect.Left + xRel,
            taskbarInfo.Rect.Top + yRel,
            160,
            initHeight,
            IntPtr.Zero,
            IntPtr.Zero,
            hInstance,
            IntPtr.Zero);

        if (Hwnd != IntPtr.Zero)
        {
            Instances[Hwnd] = this;
            RenderAndPresent();
            TaskbarInterop.BringAboveTaskbar(
                Hwnd,
                taskbarInfo.Hwnd,
                taskbarInfo.Rect.Left + xRel,
                taskbarInfo.Rect.Top + yRel,
                allowTopmostReset: true);
        }
    }

    private static void EnsureWindowClassRegistered()
    {
        lock (ClassLock)
        {
            if (_classRegistered)
                return;

            var wc = new TaskbarInterop.WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<TaskbarInterop.WNDCLASSEX>(),
                lpfnWndProc = StaticWndProc,
                hInstance = TaskbarInterop.GetModuleHandle(null),
                hCursor = TaskbarInterop.LoadCursor(IntPtr.Zero, TaskbarInterop.IDC_HAND),
                lpszClassName = WindowClassName
            };

            TaskbarInterop.RegisterClassEx(ref wc);
            _classRegistered = true;
        }
    }

    private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (Instances.TryGetValue(hWnd, out var host) && !host._disposed)
        {
            switch (msg)
            {
                case TaskbarInterop.WM_NCHITTEST:
                    return TaskbarInterop.HTCLIENT;

                case TaskbarInterop.WM_MOUSEMOVE:
                    host.OnMouseMove();
                    return IntPtr.Zero;

                case TaskbarInterop.WM_MOUSELEAVE:
                    host.OnMouseLeave();
                    return IntPtr.Zero;

                case TaskbarInterop.WM_LBUTTONDOWN:
                    host.OnLeftButtonDown();
                    return IntPtr.Zero;

                case TaskbarInterop.WM_LBUTTONUP:
                    host.OnLeftButtonUp();
                    return IntPtr.Zero;

                case TaskbarInterop.WM_RBUTTONUP:
                    host.RightClicked?.Invoke(host);
                    return IntPtr.Zero;
            }
        }

        return TaskbarInterop.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void OnMouseMove()
    {
        if (!_trackingMouseLeave && Hwnd != IntPtr.Zero)
        {
            var tme = new TaskbarInterop.TRACKMOUSEEVENT
            {
                cbSize = (uint)Marshal.SizeOf<TaskbarInterop.TRACKMOUSEEVENT>(),
                dwFlags = TaskbarInterop.TME_LEAVE,
                hwndTrack = Hwnd,
                dwHoverTime = 0
            };
            if (TaskbarInterop.TrackMouseEvent(ref tme))
                _trackingMouseLeave = true;
        }

        if (!_isHovered)
        {
            _isHovered = true;
            _visual.UpdateVisualState(_isHovered, _isPressed, _isPopupOpen);
            RenderAndPresent();
        }
    }

    private void OnMouseLeave()
    {
        _trackingMouseLeave = false;
        if (_isHovered || _isPressed)
        {
            _isHovered = false;
            _isPressed = false;
            _visual.UpdateVisualState(_isHovered, _isPressed, _isPopupOpen);
            RenderAndPresent();
        }
    }

    private void OnLeftButtonDown()
    {
        if (!_isPressed)
        {
            _isPressed = true;
            _visual.UpdateVisualState(_isHovered, _isPressed, _isPopupOpen);
            RenderAndPresent();
        }
    }

    private void OnLeftButtonUp()
    {
        if (_isPressed)
        {
            _isPressed = false;
            _visual.UpdateVisualState(_isHovered, _isPressed, _isPopupOpen);
            RenderAndPresent();
        }

        LeftClicked?.Invoke(this);
    }

    public void ApplyTheme(TaskbarThemePalette palette)
    {
        _palette = palette;
        _visual.ApplyTheme(palette, _isHovered, _isPressed, _isPopupOpen);
        RenderAndPresent();
    }

    public void SetPopupOpen(bool isOpen)
    {
        if (_isPopupOpen == isOpen)
            return;

        _isPopupOpen = isOpen;
        _visual.UpdateVisualState(_isHovered, _isPressed, _isPopupOpen);
        RenderAndPresent();
    }

    public void UpdateClock(AppSettings settings, WeatherSnapshot? weather)
    {
        var localTime = CityTimeService.GetLocalTime(settings.SelectedCity, weather?.UtcOffsetSeconds);
        var formatted = CityTimeService.FormatTime(localTime);
        if (string.Equals(formatted, _lastTimeText, StringComparison.Ordinal))
            return;

        _lastTimeText = formatted;
        _visual.UpdateContent(_lastTimeText, _lastPrimaryWeather, _lastSecondaryWeather, _lastIcon);
        RenderAndPresent();
    }

    public void UpdateDisplay(AppSettings settings, WeatherSnapshot? weather, bool isRefreshing, string? errorText)
    {
        var cityName = settings.SelectedCity.Name;
        var localTime = CityTimeService.GetLocalTime(settings.SelectedCity, weather?.UtcOffsetSeconds);
        var timeText = CityTimeService.FormatTime(localTime);

        string primary;
        string secondary;
        WeatherIconKind icon;

        if (weather is not null)
        {
            var temp = (int)Math.Round(weather.Temperature);
            primary = $"{temp}°C · {cityName}";
            secondary = errorText is not null
                ? $"{weather.Description} · offline"
                : weather.Description;
            icon = weather.Icon;
        }
        else
        {
            primary = $"—°C · {cityName}";
            secondary = errorText ?? (isRefreshing ? "Loading..." : "No data");
            icon = WeatherIconKind.Cloudy;
        }

        if (string.Equals(timeText, _lastTimeText, StringComparison.Ordinal)
            && string.Equals(primary, _lastPrimaryWeather, StringComparison.Ordinal)
            && string.Equals(secondary, _lastSecondaryWeather, StringComparison.Ordinal)
            && icon == _lastIcon)
        {
            return;
        }

        _lastTimeText = timeText;
        _lastPrimaryWeather = primary;
        _lastSecondaryWeather = secondary;
        _lastIcon = icon;

        _visual.UpdateContent(_lastTimeText, _lastPrimaryWeather, _lastSecondaryWeather, _lastIcon);
        RenderAndPresent();
    }

    public void SyncWithTaskbar(TaskbarInterop.TaskbarInfo tb, double offsetX, bool isFullscreen)
    {
        _lastTaskbarInfo = tb;
        _offsetX = offsetX;

        if (!IsAlive)
            return;

        if (_isChildMode)
        {
            var needsChildRender = Math.Abs(tb.DpiScale - _lastRenderedDpi) > 0.01
                || tb.Rect.Height != _lastRenderedTbHeight
                || Math.Abs(offsetX - _lastRenderedOffsetX) > 0.5;

            if (needsChildRender)
                RenderAndPresent();

            if (TaskbarInterop.GetWindowPrev(Hwnd) != IntPtr.Zero)
            {
                TaskbarInterop.SetWindowPos(
                    Hwnd,
                    TaskbarInterop.HWND_TOP,
                    0,
                    0,
                    0,
                    0,
                    TaskbarInterop.SWP_NOMOVE | TaskbarInterop.SWP_NOSIZE | TaskbarInterop.SWP_NOACTIVATE);
            }
            return;
        }

        // Top-level fallback mode (primary Shell_TrayWnd).
        if (!tb.IsVisible || isFullscreen)
        {
            if (!_isHiddenForFullscreen)
            {
                _isHiddenForFullscreen = true;
                TaskbarInterop.ShowWindow(Hwnd, TaskbarInterop.SW_HIDE);
            }
            return;
        }

        var restored = false;
        if (_isHiddenForFullscreen)
        {
            _isHiddenForFullscreen = false;
            TaskbarInterop.ShowWindow(Hwnd, TaskbarInterop.SW_SHOWNOACTIVATE);
            restored = true;
        }

        var needsRender = Math.Abs(tb.DpiScale - _lastRenderedDpi) > 0.01
            || tb.Rect.Left != _lastRenderedTbLeft
            || tb.Rect.Top != _lastRenderedTbTop
            || tb.Rect.Height != _lastRenderedTbHeight
            || Math.Abs(offsetX - _lastRenderedOffsetX) > 0.5;

        if (needsRender)
            RenderAndPresent();

        if (!TaskbarInterop.IsWindowAbove(Hwnd, tb.Hwnd) || restored)
        {
            var dpiScale = tb.DpiScale > 0 ? tb.DpiScale : 1.0;
            var targetX = tb.Rect.Left + (int)Math.Round(offsetX * dpiScale);
            var targetY = tb.Rect.Top + Math.Max(0, (tb.Rect.Height - _lastHeightPx) / 2);
            var allowReset = (DateTime.UtcNow - _lastTopmostResetUtc).TotalMilliseconds >= 500;
            TaskbarInterop.BringAboveTaskbar(Hwnd, tb.Hwnd, targetX, targetY, allowReset);
            if (allowReset && !TaskbarInterop.IsWindowAbove(Hwnd, tb.Hwnd))
                _lastTopmostResetUtc = DateTime.UtcNow;
        }
    }

    private void RenderAndPresent()
    {
        if (_disposed || !IsAlive)
            return;

        var dpiScale = _lastTaskbarInfo.DpiScale > 0 ? _lastTaskbarInfo.DpiScale : 1.0;
        var tbHeightPx = _lastTaskbarInfo.Rect.Height > 0 ? _lastTaskbarInfo.Rect.Height : (int)Math.Round(48 * dpiScale);
        var tbHeightDip = tbHeightPx / dpiScale;
        var heightDip = Math.Max(32.0, tbHeightDip - 8.0);

        var pixels = _visual.RenderPbgra32(dpiScale, heightDip, out var widthPx, out var heightPx);
        var xRel = (int)Math.Round(_offsetX * dpiScale);
        var yRel = Math.Max(0, (tbHeightPx - heightPx) / 2);
        var dstX = _isChildMode ? xRel : _lastTaskbarInfo.Rect.Left + xRel;
        var dstY = _isChildMode ? yRel : _lastTaskbarInfo.Rect.Top + yRel;

        PresentBitmap(pixels, widthPx, heightPx, dstX, dstY);

        _lastWidthPx = widthPx;
        _lastHeightPx = heightPx;
        _lastRenderedDpi = dpiScale;
        _lastRenderedTbLeft = _lastTaskbarInfo.Rect.Left;
        _lastRenderedTbTop = _lastTaskbarInfo.Rect.Top;
        _lastRenderedTbHeight = tbHeightPx;
        _lastRenderedOffsetX = _offsetX;
    }

    private void PresentBitmap(byte[] pixels, int widthPx, int heightPx, int dstX, int dstY)
    {
        var screenDc = TaskbarInterop.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
            return;

        var memDc = IntPtr.Zero;
        var hBitmap = IntPtr.Zero;
        var oldBitmap = IntPtr.Zero;

        try
        {
            memDc = TaskbarInterop.CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero)
                return;

            var bmi = new TaskbarInterop.BITMAPINFO
            {
                bmiHeader = new TaskbarInterop.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<TaskbarInterop.BITMAPINFOHEADER>(),
                    biWidth = widthPx,
                    biHeight = -heightPx, // top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = TaskbarInterop.BI_RGB,
                    biSizeImage = (uint)pixels.Length
                }
            };

            hBitmap = TaskbarInterop.CreateDIBSection(
                memDc,
                ref bmi,
                TaskbarInterop.DIB_RGB_COLORS,
                out var bitsPtr,
                IntPtr.Zero,
                0);

            if (hBitmap == IntPtr.Zero || bitsPtr == IntPtr.Zero)
                return;

            Marshal.Copy(pixels, 0, bitsPtr, pixels.Length);
            oldBitmap = TaskbarInterop.SelectObject(memDc, hBitmap);

            var dstPt = new TaskbarInterop.POINT { X = dstX, Y = dstY };
            var size = new TaskbarInterop.SIZE { cx = widthPx, cy = heightPx };
            var srcPt = new TaskbarInterop.POINT { X = 0, Y = 0 };
            var blend = new TaskbarInterop.BLENDFUNCTION
            {
                BlendOp = TaskbarInterop.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = TaskbarInterop.AC_SRC_ALPHA
            };

            TaskbarInterop.UpdateLayeredWindow(
                Hwnd,
                screenDc,
                ref dstPt,
                ref size,
                memDc,
                ref srcPt,
                0,
                ref blend,
                TaskbarInterop.ULW_ALPHA);
        }
        finally
        {
            if (oldBitmap != IntPtr.Zero && memDc != IntPtr.Zero)
                TaskbarInterop.SelectObject(memDc, oldBitmap);
            if (hBitmap != IntPtr.Zero)
                TaskbarInterop.DeleteObject(hBitmap);
            if (memDc != IntPtr.Zero)
                TaskbarInterop.DeleteDC(memDc);
            TaskbarInterop.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public int WidthPx => _lastWidthPx;
    public int HeightPx => _lastHeightPx;

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (Hwnd != IntPtr.Zero)
        {
            Instances.Remove(Hwnd);
            if (TaskbarInterop.IsWindow(Hwnd))
                TaskbarInterop.DestroyWindow(Hwnd);
            Hwnd = IntPtr.Zero;
        }
    }
}
