using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using TaskbarClockWeather.Models;
using TaskbarClockWeather.Windows;

namespace TaskbarClockWeather.Services;

public sealed class WidgetManager : IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly WeatherService _weatherService;
    private readonly uint _currentProcessId;

    private readonly Dictionary<IntPtr, TaskbarChildHost> _widgets = [];
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _weatherTimer;
    private readonly DispatcherTimer _syncTimer;

    private readonly Window _menuHostWindow;
    private readonly ContextMenu _contextMenu;
    private readonly MenuItem _autostartMenuItem;

    private AppSettings _settings;
    private WeatherSnapshot? _currentWeather;
    private TaskbarThemePalette _palette;
    private bool _isLightTheme;
    private bool _isRefreshing;
    private string? _lastErrorText;
    private DateTime _popupDeactivatedUtc = DateTime.MinValue;
    private CancellationTokenSource? _weatherCts;
    private TaskbarInterop.WinEventDelegate? _foregroundHookCallback;
    private IntPtr _foregroundHook;
    private bool _disposed;

    private WeatherPopupWindow? _popupWindow;
    private TaskbarChildHost? _popupOwnerWidget;
    private SettingsWindow? _settingsWindow;

    public WidgetManager(SettingsService settingsService, WeatherService weatherService)
    {
        _settingsService = settingsService;
        _weatherService = weatherService;
        _currentProcessId = (uint)Process.GetCurrentProcess().Id;

        _settings = _settingsService.Load();
        _isLightTheme = ThemeService.IsSystemLightTheme();
        _palette = ThemeService.GetPalette(_isLightTheme);

        _menuHostWindow = new Window
        {
            Width = 1,
            Height = 1,
            Left = -32000,
            Top = -32000,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            AllowsTransparency = true,
            Opacity = 0
        };
        _menuHostWindow.Show();

        _autostartMenuItem = new MenuItem { Header = "Start with Windows", IsCheckable = true };
        _autostartMenuItem.Click += (_, _) =>
        {
            AutostartService.SetEnabled(_autostartMenuItem.IsChecked);
            _settingsWindow?.SyncFromSettings(_settings);
        };

        var settingsItem = new MenuItem { Header = "Settings" };
        settingsItem.Click += (_, _) => OpenSettingsWindow();

        var refreshItem = new MenuItem { Header = "Refresh weather" };
        refreshItem.Click += async (_, _) => await RefreshWeatherAsync();

        var exitItem = new MenuItem { Header = "Exit" };
        exitItem.Click += (_, _) => Application.Current.Shutdown();

        _contextMenu = new ContextMenu();
        _contextMenu.Items.Add(settingsItem);
        _contextMenu.Items.Add(refreshItem);
        _contextMenu.Items.Add(_autostartMenuItem);
        _contextMenu.Items.Add(new Separator());
        _contextMenu.Items.Add(exitItem);
        _contextMenu.Opened += (_, _) => _autostartMenuItem.IsChecked = AutostartService.IsEnabled();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => OnClockTick();

        _weatherTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(_settings.RefreshIntervalMinutes)
        };
        _weatherTimer.Tick += async (_, _) => await RefreshWeatherAsync();

        _syncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _syncTimer.Tick += (_, _) => SyncTaskbars();
    }

    public void Start()
    {
        SyncTaskbars();
        _clockTimer.Start();
        _weatherTimer.Start();
        _syncTimer.Start();

        _foregroundHookCallback = OnForegroundChanged;
        _foregroundHook = TaskbarInterop.SetWinEventHook(
            TaskbarInterop.EVENT_SYSTEM_FOREGROUND,
            TaskbarInterop.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _foregroundHookCallback,
            0,
            0,
            TaskbarInterop.WINEVENT_OUTOFCONTEXT | TaskbarInterop.WINEVENT_SKIPOWNPROCESS);

        _ = RefreshWeatherAsync();
    }

    private void OnForegroundChanged(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (_disposed)
            return;

        SyncTaskbars();
        _ = DelayedSyncAsync();
    }

    private async Task DelayedSyncAsync()
    {
        await Task.Delay(120);
        if (!_disposed)
            Application.Current?.Dispatcher.BeginInvoke(SyncTaskbars);
    }

    private void OnClockTick()
    {
        foreach (var widget in _widgets.Values)
            widget.UpdateClock(_settings, _currentWeather);

        _popupWindow?.UpdateClock();
    }

    private void UpdateAllDisplays(string? errorText = null)
    {
        _lastErrorText = errorText;

        foreach (var widget in _widgets.Values)
            widget.UpdateDisplay(_settings, _currentWeather, _isRefreshing, _lastErrorText);

        _popupWindow?.UpdateState(_settings, _currentWeather, _isRefreshing, _lastErrorText);
    }

    private void SyncTaskbars()
    {
        var currentLight = ThemeService.IsSystemLightTheme();
        if (currentLight != _isLightTheme)
        {
            _isLightTheme = currentLight;
            _palette = ThemeService.GetPalette(_isLightTheme);
            foreach (var widget in _widgets.Values)
                widget.ApplyTheme(_palette);

            _popupWindow?.ApplyTheme(_palette);
            _settingsWindow?.ApplyTheme(_palette);
        }

        var taskbars = TaskbarInterop.GetAllTaskbars();
        var activeList = _settings.ShowOnAllMonitors
            ? taskbars
            : taskbars.Where(tb => tb.IsPrimary).ToList();

        var activeHandles = new HashSet<IntPtr>(activeList.Select(tb => tb.Hwnd));

        var staleHandles = _widgets
            .Where(kvp => !activeHandles.Contains(kvp.Key) || !kvp.Value.IsAlive)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var staleHwnd in staleHandles)
        {
            var widget = _widgets[staleHwnd];
            _widgets.Remove(staleHwnd);

            if (ReferenceEquals(_popupOwnerWidget, widget))
            {
                _popupWindow?.SafeClose();
                _popupOwnerWidget = null;
            }

            widget.Dispose();
        }

        foreach (var tb in activeList)
        {
            if (!_widgets.TryGetValue(tb.Hwnd, out var widget))
            {
                widget = CreateWidgetHost(tb);
                if (!widget.IsAlive)
                {
                    widget.Dispose();
                    continue;
                }
                _widgets[tb.Hwnd] = widget;
            }

            var isFullscreen = TaskbarInterop.IsFullscreenAppActiveOnTaskbarMonitor(tb.Hwnd, _currentProcessId);
            widget.SyncWithTaskbar(tb, _settings.OffsetX, isFullscreen);
        }
    }

    private TaskbarChildHost CreateWidgetHost(TaskbarInterop.TaskbarInfo tb)
    {
        var host = new TaskbarChildHost(_palette, tb, _settings.OffsetX);
        host.UpdateDisplay(_settings, _currentWeather, _isRefreshing, _lastErrorText);
        host.LeftClicked += source => OpenPopupForWidget(source);
        host.RightClicked += _ => ShowContextMenu();
        return host;
    }

    private void ShowContextMenu()
    {
        var menuHwnd = new WindowInteropHelper(_menuHostWindow).Handle;
        if (menuHwnd != IntPtr.Zero)
            TaskbarInterop.SetForegroundWindow(menuHwnd);

        _autostartMenuItem.IsChecked = AutostartService.IsEnabled();
        _contextMenu.Placement = PlacementMode.MousePoint;
        _contextMenu.IsOpen = true;
    }

    private async Task RefreshWeatherAsync()
    {
        _weatherCts?.Cancel();
        _weatherCts?.Dispose();
        var cts = new CancellationTokenSource();
        _weatherCts = cts;

        _isRefreshing = true;
        UpdateAllDisplays(errorText: null);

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
            UpdateAllDisplays(errorText: null);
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
            UpdateAllDisplays(_currentWeather is null ? "Offline" : "Update failed");
        }
    }

    private void OpenPopupForWidget(TaskbarChildHost sourceWidget)
    {
        if ((DateTime.UtcNow - _popupDeactivatedUtc).TotalMilliseconds < 250)
            return;

        if (_popupWindow is not null && _popupWindow.IsVisible)
        {
            var wasSameOwner = ReferenceEquals(_popupOwnerWidget, sourceWidget);
            _popupWindow.SafeClose();
            if (wasSameOwner)
                return;
        }

        var popup = new WeatherPopupWindow(_weatherService, _palette, _settings, _currentWeather, _isRefreshing);
        popup.CitySelected += async city => await SelectCityAsync(city, addToSaved: true);
        popup.CityRemoved += city => RemoveSavedCity(city);
        popup.RefreshRequested += async () => await RefreshWeatherAsync();
        popup.SettingsRequested += () =>
        {
            popup.SafeClose();
            Application.Current.Dispatcher.BeginInvoke(OpenSettingsWindow);
        };
        popup.Deactivated += (_, _) =>
        {
            _popupDeactivatedUtc = DateTime.UtcNow;
            popup.SafeClose();
        };
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_popupWindow, popup))
            {
                _popupWindow = null;
                var prevOwner = _popupOwnerWidget;
                _popupOwnerWidget = null;
                prevOwner?.SetPopupOpen(false);
            }
        };

        _popupWindow = popup;
        _popupOwnerWidget = sourceWidget;
        foreach (var w in _widgets.Values)
            w.SetPopupOpen(ReferenceEquals(w, sourceWidget));

        PositionAndShowPopup(popup, sourceWidget.LastTaskbarInfo);
    }

    private void PositionAndShowPopup(WeatherPopupWindow popup, TaskbarInterop.TaskbarInfo tb)
    {
        var pillLeftPhys = tb.Rect.Left + (int)Math.Round(_settings.OffsetX * tb.DpiScale);

        popup.Show();
        var popupHwnd = new WindowInteropHelper(popup).Handle;
        var flags = TaskbarInterop.SWP_NOSIZE | TaskbarInterop.SWP_NOOWNERZORDER;

        // First move onto target monitor so WPF processes WM_DPICHANGED before measuring final rect.
        TaskbarInterop.SetWindowPos(
            popupHwnd,
            TaskbarInterop.HWND_TOPMOST,
            pillLeftPhys,
            tb.Rect.Top - 500,
            0,
            0,
            flags);

        popup.UpdateLayout();

        if (!TaskbarInterop.GetWindowRect(popupHwnd, out var popupRect))
        {
            popup.Activate();
            return;
        }

        var marginPx = (int)Math.Round(8 * tb.DpiScale);
        int xPhys;
        int yPhys;

        if (TaskbarInterop.TryGetMonitorRect(tb.Hwnd, out var monRect))
        {
            var maxX = Math.Max(monRect.Left + marginPx, monRect.Right - popupRect.Width - marginPx);
            xPhys = Math.Clamp(pillLeftPhys, monRect.Left + marginPx, maxX);
            yPhys = Math.Max(monRect.Top + marginPx, tb.Rect.Top - popupRect.Height - marginPx);
        }
        else
        {
            xPhys = pillLeftPhys;
            yPhys = Math.Max(0, tb.Rect.Top - popupRect.Height - marginPx);
        }

        TaskbarInterop.SetWindowPos(
            popupHwnd,
            TaskbarInterop.HWND_TOPMOST,
            xPhys,
            yPhys,
            0,
            0,
            flags);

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

        UpdateAllDisplays(errorText: null);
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
        UpdateAllDisplays(errorText: null);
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
        UpdateAllDisplays(_lastErrorText);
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
            _settings.ShowOnAllMonitors = updated.ShowOnAllMonitors;
            _settings.EnsureValid();
            _settingsService.Save(_settings);

            _weatherTimer.Interval = TimeSpan.FromMinutes(_settings.RefreshIntervalMinutes);
            SyncTaskbars();
        };
        win.Closed += (_, _) => _settingsWindow = null;

        _settingsWindow = win;
        win.Show();
        win.Activate();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_foregroundHook != IntPtr.Zero)
        {
            TaskbarInterop.UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }
        _clockTimer.Stop();
        _weatherTimer.Stop();
        _syncTimer.Stop();
        _weatherCts?.Cancel();
        _weatherCts?.Dispose();
        _popupWindow?.SafeClose();
        _settingsWindow?.Close();

        foreach (var widget in _widgets.Values.ToList())
            widget.Dispose();

        _widgets.Clear();
        _menuHostWindow.Close();
    }
}
