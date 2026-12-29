using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TaskbarClockWeather.Models;
using TaskbarClockWeather.Services;

namespace TaskbarClockWeather.Windows;

public partial class TaskbarWidgetWindow : Window
{
    private TaskbarThemePalette _palette;
    private TaskbarInterop.TaskbarInfo _lastTaskbarInfo;
    private bool _isHovered;
    private bool _isPressed;
    private bool _isPopupOpen;
    private bool _hiddenForFullscreen;
    private IntPtr _hwnd;
    private int _lastTargetX = int.MinValue;
    private int _lastTargetY = int.MinValue;
    private DateTime _lastTopmostResetUtc = DateTime.MinValue;

    internal TaskbarInterop.TaskbarInfo LastTaskbarInfo => _lastTaskbarInfo;

    public event Action<TaskbarWidgetWindow>? LeftClicked;
    public event Action? SettingsRequested;
    public event Action? RefreshRequested;
    public event Action<bool>? AutostartToggled;
    public event Action? ExitRequested;

    internal TaskbarWidgetWindow(TaskbarThemePalette palette, TaskbarInterop.TaskbarInfo initialTaskbarInfo)
    {
        InitializeComponent();

        _palette = palette;
        _lastTaskbarInfo = initialTaskbarInfo;
        ApplyTheme(_palette);

        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        TaskbarInterop.ApplyTaskbarOverlayStyles(_hwnd);
    }

    public void ApplyTheme(TaskbarThemePalette palette)
    {
        _palette = palette;
        TimeText.Foreground = palette.PrimaryText;
        PrimaryWeatherText.Foreground = palette.PrimaryText;
        SecondaryWeatherText.Foreground = palette.SecondaryText;
        DividerBorder.Background = palette.Divider;
        UpdatePillVisualState();
    }

    public void SetPopupOpen(bool isOpen)
    {
        _isPopupOpen = isOpen;
        UpdatePillVisualState();
    }

    public void UpdateClock(AppSettings settings, WeatherSnapshot? weather)
    {
        var fallbackOffset = weather?.UtcOffsetSeconds;
        var localTime = CityTimeService.GetLocalTime(settings.SelectedCity, fallbackOffset);
        TimeText.Text = CityTimeService.FormatTime(localTime);

        var tooltipText = weather is not null
            ? $"{settings.SelectedCity.Name} ({settings.SelectedCity.DisplayLocation})\n" +
              $"{CityTimeService.FormatTime(localTime)} · {CityTimeService.FormatDateShort(localTime)}\n" +
              $"{Math.Round(weather.Temperature)}°C, {weather.Description}"
            : $"{settings.SelectedCity.Name} ({settings.SelectedCity.DisplayLocation})\n" +
              $"{CityTimeService.FormatTime(localTime)} · {CityTimeService.FormatDateShort(localTime)}";
        PillBorder.ToolTip = tooltipText;
    }

    public void UpdateDisplay(AppSettings settings, WeatherSnapshot? weather, bool isRefreshing, string? errorText)
    {
        var cityName = settings.SelectedCity.Name;

        if (weather is not null)
        {
            var temp = (int)Math.Round(weather.Temperature);
            PrimaryWeatherText.Text = $"{temp}°C · {cityName}";
            SecondaryWeatherText.Text = errorText is not null
                ? $"{weather.Description} · offline"
                : weather.Description;
            WeatherIcon.IconKind = weather.Icon;
        }
        else
        {
            PrimaryWeatherText.Text = $"—°C · {cityName}";
            SecondaryWeatherText.Text = errorText ?? (isRefreshing ? "Loading..." : "No data");
            WeatherIcon.IconKind = WeatherIconKind.Cloudy;
        }

        UpdateClock(settings, weather);
    }

    internal void SyncWithTaskbar(TaskbarInterop.TaskbarInfo tb, double offsetX, bool isFullscreen)
    {
        _lastTaskbarInfo = tb;

        if (_hwnd == IntPtr.Zero)
            return;

        var shouldHide = !tb.IsVisible || isFullscreen;
        if (shouldHide)
        {
            _hiddenForFullscreen = true;
            if (Visibility == Visibility.Visible)
                Visibility = Visibility.Hidden;
            return;
        }

        var restored = false;
        if (_hiddenForFullscreen || Visibility != Visibility.Visible)
        {
            _hiddenForFullscreen = false;
            Visibility = Visibility.Visible;
            restored = true;
        }

        var tbHeightDip = tb.Rect.Height / tb.DpiScale;
        var targetHeightDip = Math.Max(32.0, tbHeightDip - 8.0);
        if (Math.Abs(Height - targetHeightDip) > 0.5)
            Height = targetHeightDip;

        var heightPx = (int)Math.Round(targetHeightDip * tb.DpiScale);
        var offsetXPx = (int)Math.Round(offsetX * tb.DpiScale);
        var targetX = tb.Rect.Left + offsetXPx;
        var targetY = tb.Rect.Top + Math.Max(0, (tb.Rect.Height - heightPx) / 2);

        var positionChanged = targetX != _lastTargetX || targetY != _lastTargetY;
        var isAbove = TaskbarInterop.IsWindowAbove(_hwnd, tb.Hwnd);

        if (!isAbove || restored)
        {
            _lastTargetX = targetX;
            _lastTargetY = targetY;
            var allowReset = (DateTime.UtcNow - _lastTopmostResetUtc).TotalMilliseconds >= 500;
            TaskbarInterop.BringAboveTaskbar(_hwnd, tb.Hwnd, targetX, targetY, allowReset);
            if (allowReset && !TaskbarInterop.IsWindowAbove(_hwnd, tb.Hwnd))
                _lastTopmostResetUtc = DateTime.UtcNow;
        }
        else if (positionChanged)
        {
            _lastTargetX = targetX;
            _lastTargetY = targetY;
            TaskbarInterop.SetWindowPos(
                _hwnd,
                IntPtr.Zero,
                targetX,
                targetY,
                0,
                0,
                TaskbarInterop.SWP_NOSIZE | TaskbarInterop.SWP_NOACTIVATE | TaskbarInterop.SWP_NOZORDER | TaskbarInterop.SWP_NOOWNERZORDER);
        }
    }

    private void UpdatePillVisualState()
    {
        if (_isPressed)
            PillBorder.Background = _palette.PressedBackground;
        else if (_isHovered || _isPopupOpen)
            PillBorder.Background = _palette.HoverBackground;
        else
            PillBorder.Background = Brushes.Transparent;
    }

    private void PillBorder_MouseEnter(object sender, MouseEventArgs e)
    {
        _isHovered = true;
        UpdatePillVisualState();
    }

    private void PillBorder_MouseLeave(object sender, MouseEventArgs e)
    {
        _isHovered = false;
        _isPressed = false;
        UpdatePillVisualState();
    }

    private void PillBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isPressed = true;
        UpdatePillVisualState();
        e.Handled = true;
    }

    private void PillBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isPressed = false;
        UpdatePillVisualState();
        e.Handled = true;
        LeftClicked?.Invoke(this);
    }

    private void PillBorder_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_hwnd != IntPtr.Zero)
            TaskbarInterop.SetForegroundWindow(_hwnd);

        AutostartMenuItem.IsChecked = AutostartService.IsEnabled();
        WidgetContextMenu.PlacementTarget = PillBorder;
        WidgetContextMenu.IsOpen = true;
    }

    private void WidgetContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        AutostartMenuItem.IsChecked = AutostartService.IsEnabled();
    }

    private void SettingsMenuItem_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void RefreshMenuItem_Click(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();

    private void AutostartMenuItem_Click(object sender, RoutedEventArgs e) =>
        AutostartToggled?.Invoke(AutostartMenuItem.IsChecked);

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();
}
