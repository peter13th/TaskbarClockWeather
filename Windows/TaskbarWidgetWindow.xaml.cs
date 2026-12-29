using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TaskbarClockWeather.Models;
using TaskbarClockWeather.Services;

namespace TaskbarClockWeather.Windows;

public partial class TaskbarWidgetWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly WeatherService _weatherService;
    private readonly uint _currentProcessId;

    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _weatherTimer;
    private readonly DispatcherTimer _taskbarSyncTimer;

    private AppSettings _settings;
    private WeatherSnapshot? _currentWeather;
    private TaskbarThemePalette _palette;
    private bool _isLightTheme;
    private bool _isHovered;
    private bool _isPressed;
    private bool _isRefreshing;
    private bool _hiddenForFullscreen;
    private DateTime _popupDeactivatedUtc = DateTime.MinValue;
    private CancellationTokenSource? _weatherCts;

    private IntPtr _hwnd;
    private IntPtr _lastTaskbarHwnd;
    private TaskbarInterop.RECT _lastTaskbarRect;
    private double _lastDpiScale = 1.0;

    private WeatherPopupWindow? _popupWindow;
    private SettingsWindow? _settingsWindow;

    public TaskbarWidgetWindow(SettingsService settingsService, WeatherService weatherService)
    {
        InitializeComponent();

        _settingsService = settingsService;
        _weatherService = weatherService;
        _currentProcessId = (uint)Process.GetCurrentProcess().Id;

        _settings = _settingsService.Load();
        _isLightTheme = ThemeService.IsSystemLightTheme();
        _palette = ThemeService.GetPalette(_isLightTheme);
        ApplyTheme();

        UpdateClockDisplay();
        UpdateWeatherDisplay();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => OnClockTick();

        _weatherTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(_settings.RefreshIntervalMinutes)
        };
        _weatherTimer.Tick += async (_, _) => await RefreshWeatherAsync();

        _taskbarSyncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _taskbarSyncTimer.Tick += (_, _) => SyncWithTaskbar();

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        TaskbarInterop.ApplyTaskbarOverlayStyles(_hwnd);
        SyncWithTaskbar();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _clockTimer.Start();
        _weatherTimer.Start();
        _taskbarSyncTimer.Start();
        SyncWithTaskbar();
        await RefreshWeatherAsync();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _clockTimer.Stop();
        _weatherTimer.Stop();
        _taskbarSyncTimer.Stop();
        _weatherCts?.Cancel();
        _weatherCts?.Dispose();
        _popupWindow?.SafeClose();
        _settingsWindow?.Close();
    }

    private void OnClockTick()
    {
        UpdateClockDisplay();
        _popupWindow?.UpdateClock();
    }

    private void UpdateClockDisplay()
    {
        var fallbackOffset = _currentWeather?.UtcOffsetSeconds;
        var localTime = CityTimeService.GetLocalTime(_settings.SelectedCity, fallbackOffset);
        TimeText.Text = CityTimeService.FormatTime(localTime);

        var tooltipText = _currentWeather is not null
            ? $"{_settings.SelectedCity.Name} ({_settings.SelectedCity.DisplayLocation})\n" +
              $"{CityTimeService.FormatTime(localTime)} · {CityTimeService.FormatDateShort(localTime)}\n" +
              $"{Math.Round(_currentWeather.Temperature)}°C, {_currentWeather.Description}"
            : $"{_settings.SelectedCity.Name} ({_settings.SelectedCity.DisplayLocation})\n" +
              $"{CityTimeService.FormatTime(localTime)} · {CityTimeService.FormatDateShort(localTime)}";
        PillBorder.ToolTip = tooltipText;
    }

    private void UpdateWeatherDisplay(string? errorText = null)
    {
        var cityName = _settings.SelectedCity.Name;

        if (_currentWeather is not null)
        {
            var temp = (int)Math.Round(_currentWeather.Temperature);
            PrimaryWeatherText.Text = $"{temp}°C · {cityName}";
            SecondaryWeatherText.Text = errorText is not null
                ? $"{_currentWeather.Description} · offline"
                : _currentWeather.Description;
            WeatherIcon.IconKind = _currentWeather.Icon;
        }
        else
        {
            PrimaryWeatherText.Text = $"—°C · {cityName}";
            SecondaryWeatherText.Text = errorText ?? (_isRefreshing ? "Loading..." : "No data");
            WeatherIcon.IconKind = WeatherIconKind.Cloudy;
        }

        UpdateClockDisplay();
        _popupWindow?.UpdateState(_settings, _currentWeather, _isRefreshing, errorText);
    }

    private async Task RefreshWeatherAsync()
    {
        _weatherCts?.Cancel();
        _weatherCts?.Dispose();
        var cts = new CancellationTokenSource();
        _weatherCts = cts;

        _isRefreshing = true;
        if (_currentWeather is null)
            SecondaryWeatherText.Text = "Loading...";
        _popupWindow?.UpdateState(_settings, _currentWeather, isRefreshing: true, errorText: null);

        var targetCity = _settings.SelectedCity.Clone();

        try
        {
            var snapshot = await _weatherService.GetWeatherAsync(targetCity, cts.Token);
            if (cts.IsCancellationRequested || !targetCity.IsSameCity(_settings.SelectedCity))
                return;

            _currentWeather = snapshot;

            if (!string.IsNullOrWhiteSpace(snapshot.Timezone)
                && string.Equals(_settings.SelectedCity.Timezone, "UTC", StringComparison.OrdinalIgnoreCase))
            {
                _settings.SelectedCity.Timezone = snapshot.Timezone;
                _settingsService.Save(_settings);
            }

            _isRefreshing = false;
            UpdateWeatherDisplay();
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer request.
        }
        catch
        {
            if (cts.IsCancellationRequested)
                return;

            _isRefreshing = false;
            UpdateWeatherDisplay(_currentWeather is null ? "Offline" : "Update failed");
        }
    }

    private void SyncWithTaskbar()
    {
        // Sync Windows dark/light theme changes automatically.
        var currentLight = ThemeService.IsSystemLightTheme();
        if (currentLight != _isLightTheme)
        {
            _isLightTheme = currentLight;
            _palette = ThemeService.GetPalette(_isLightTheme);
            ApplyTheme();
            _popupWindow?.ApplyTheme(_palette);
            _settingsWindow?.ApplyTheme(_palette);
        }

        if (_hwnd == IntPtr.Zero)
            return;

        if (!TaskbarInterop.TryGetPrimaryTaskbarState(out var tbHwnd, out var tbRect, out var dpiScale, out var tbVisible))
        {
            if (Visibility == Visibility.Visible)
                Visibility = Visibility.Hidden;
            return;
        }

        _lastTaskbarHwnd = tbHwnd;
        _lastTaskbarRect = tbRect;
        _lastDpiScale = dpiScale;

        var isFullscreen = TaskbarInterop.IsFullscreenAppActiveOnTaskbarMonitor(tbHwnd, _currentProcessId);
        var shouldHide = !tbVisible || isFullscreen;

        if (shouldHide)
        {
            _hiddenForFullscreen = true;
            if (Visibility == Visibility.Visible)
                Visibility = Visibility.Hidden;
            return;
        }

        if (_hiddenForFullscreen || Visibility != Visibility.Visible)
        {
            _hiddenForFullscreen = false;
            Visibility = Visibility.Visible;
        }

        var tbHeightDip = tbRect.Height / dpiScale;
        var targetHeightDip = Math.Max(32.0, tbHeightDip - 8.0);
        if (Math.Abs(Height - targetHeightDip) > 0.5)
            Height = targetHeightDip;

        var heightPx = (int)Math.Round(targetHeightDip * dpiScale);
        var offsetXPx = (int)Math.Round(_settings.OffsetX * dpiScale);
        var targetX = tbRect.Left + offsetXPx;
        var targetY = tbRect.Top + Math.Max(0, (tbRect.Height - heightPx) / 2);

        var flags = TaskbarInterop.SWP_NOSIZE | TaskbarInterop.SWP_NOACTIVATE | TaskbarInterop.SWP_NOOWNERZORDER;

        // Only re-assert HWND_TOPMOST if taskbar or another window rose above us, to avoid flicker.
        if (TaskbarInterop.IsWindowAbove(_hwnd, tbHwnd))
        {
            TaskbarInterop.SetWindowPos(_hwnd, IntPtr.Zero, targetX, targetY, 0, 0, flags | TaskbarInterop.SWP_NOZORDER);
        }
        else
        {
            TaskbarInterop.SetWindowPos(_hwnd, TaskbarInterop.HWND_TOPMOST, targetX, targetY, 0, 0, flags);
        }
    }

    private void ApplyTheme()
    {
        TimeText.Foreground = _palette.PrimaryText;
        PrimaryWeatherText.Foreground = _palette.PrimaryText;
        SecondaryWeatherText.Foreground = _palette.SecondaryText;
        DividerBorder.Background = _palette.Divider;
        UpdatePillVisualState();
    }

    private void UpdatePillVisualState()
    {
        if (_isPressed)
            PillBorder.Background = _palette.PressedBackground;
        else if (_isHovered || (_popupWindow is not null && _popupWindow.IsVisible))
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

        // Prevent immediate reopen when the click itself deactivated the open popup.
        if ((DateTime.UtcNow - _popupDeactivatedUtc).TotalMilliseconds < 250)
            return;

        if (_popupWindow is not null && _popupWindow.IsVisible)
        {
            _popupWindow.SafeClose();
            return;
        }

        OpenPopup();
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

    private void OpenPopup()
    {
        if (_popupWindow is not null)
        {
            _popupWindow.SafeClose();
            _popupWindow = null;
        }

        var popup = new WeatherPopupWindow(_weatherService, _palette, _settings, _currentWeather, _isRefreshing);
        popup.CitySelected += async city => await SelectCityAsync(city, addToSaved: true);
        popup.CityRemoved += city => RemoveSavedCity(city);
        popup.RefreshRequested += async () => await RefreshWeatherAsync();
        popup.SettingsRequested += () =>
        {
            popup.SafeClose();
            Dispatcher.BeginInvoke(OpenSettingsWindow);
        };
        popup.Deactivated += (_, _) =>
        {
            _popupDeactivatedUtc = DateTime.UtcNow;
            popup.SafeClose();
        };
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_popupWindow, popup))
                _popupWindow = null;
            UpdatePillVisualState();
        };

        _popupWindow = popup;
        PositionAndShowPopup(popup);
        UpdatePillVisualState();
    }

    private void PositionAndShowPopup(WeatherPopupWindow popup)
    {
        var dpi = _lastDpiScale > 0 ? _lastDpiScale : 1.0;
        var pillLeftDip = _lastTaskbarRect.Left / dpi + _settings.OffsetX;
        var tbTopDip = _lastTaskbarRect.Top / dpi;

        if (_lastTaskbarHwnd != IntPtr.Zero && TaskbarInterop.TryGetMonitorRect(_lastTaskbarHwnd, out var monRect))
        {
            var monLeftDip = monRect.Left / dpi;
            var monRightDip = monRect.Right / dpi;
            popup.Left = Math.Clamp(pillLeftDip, monLeftDip + 6, Math.Max(monLeftDip + 6, monRightDip - popup.Width - 6));
        }
        else
        {
            popup.Left = Math.Max(6, pillLeftDip);
        }

        // Initial position off-screen vertically, then snap directly above taskbar once measured.
        popup.Top = Math.Max(6, tbTopDip - 420);
        popup.Show();
        popup.UpdateLayout();

        var snappedTop = tbTopDip - popup.ActualHeight - 8;
        if (_lastTaskbarHwnd != IntPtr.Zero && TaskbarInterop.TryGetMonitorRect(_lastTaskbarHwnd, out var mon))
        {
            var monTopDip = mon.Top / dpi;
            popup.Top = Math.Max(monTopDip + 6, snappedTop);
        }
        else
        {
            popup.Top = Math.Max(6, snappedTop);
        }

        popup.Activate();
    }

    private async Task SelectCityAsync(CityInfo city, bool addToSaved)
    {
        var isSame = city.IsSameCity(_settings.SelectedCity);

        if (addToSaved && !_settings.SavedCities.Any(c => c.IsSameCity(city)))
            _settings.SavedCities.Add(city.Clone());

        _settings.SelectedCity = city.Clone();
        _settingsService.Save(_settings);

        if (!isSame)
            _currentWeather = null;

        UpdateWeatherDisplay();
        _settingsWindow?.SyncFromSettings(_settings);

        await RefreshWeatherAsync();
    }

    private void RemoveSavedCity(CityInfo city)
    {
        if (_settings.SavedCities.Count <= 1)
            return;

        var removedSelected = city.IsSameCity(_settings.SelectedCity);
        _settings.SavedCities.RemoveAll(c => c.IsSameCity(city));
        _settings.EnsureValid();

        if (removedSelected)
        {
            _settings.SelectedCity = _settings.SavedCities[0].Clone();
            _currentWeather = null;
        }

        _settingsService.Save(_settings);
        UpdateWeatherDisplay();
        _settingsWindow?.SyncFromSettings(_settings);

        if (removedSelected)
            _ = RefreshWeatherAsync();
    }

    private void RenameSavedCity(CityInfo city, string newName)
    {
        var trimmed = newName.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return;

        foreach (var saved in _settings.SavedCities)
        {
            if (saved.IsSameCity(city))
                saved.Name = trimmed;
        }

        if (_settings.SelectedCity.IsSameCity(city))
            _settings.SelectedCity.Name = trimmed;

        _settingsService.Save(_settings);
        UpdateWeatherDisplay();
        _settingsWindow?.SyncFromSettings(_settings);
    }

    private void OpenSettingsWindow()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var win = new SettingsWindow(_weatherService, _palette, _settings);
        win.CitySelected += async city => await SelectCityAsync(city, addToSaved: true);
        win.CityRemoved += city => RemoveSavedCity(city);
        win.CityRenamed += (city, newName) => RenameSavedCity(city, newName);
        win.SettingsChanged += updated =>
        {
            _settings.RefreshIntervalMinutes = updated.RefreshIntervalMinutes;
            _settings.OffsetX = updated.OffsetX;
            _settings.EnsureValid();
            _settingsService.Save(_settings);

            _weatherTimer.Interval = TimeSpan.FromMinutes(_settings.RefreshIntervalMinutes);
            SyncWithTaskbar();
        };
        win.Closed += (_, _) => _settingsWindow = null;

        _settingsWindow = win;
        win.Show();
        win.Activate();
    }

    private void SettingsMenuItem_Click(object sender, RoutedEventArgs e) => OpenSettingsWindow();

    private async void RefreshMenuItem_Click(object sender, RoutedEventArgs e) => await RefreshWeatherAsync();

    private void AutostartMenuItem_Click(object sender, RoutedEventArgs e)
    {
        AutostartService.SetEnabled(AutostartMenuItem.IsChecked);
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }
}
