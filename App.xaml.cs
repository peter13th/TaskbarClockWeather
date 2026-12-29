using System.Threading;
using System.Windows;
using TaskbarClockWeather.Services;
using TaskbarClockWeather.Windows;

namespace TaskbarClockWeather;

public partial class App : Application
{
    private const string MutexName = @"Local\TaskbarClockWeather_SingleInstance";
    private Mutex? _singleInstanceMutex;
    private TaskbarWidgetWindow? _widgetWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        var settingsService = new SettingsService();
        var weatherService = new WeatherService();

        _widgetWindow = new TaskbarWidgetWindow(settingsService, weatherService);
        _widgetWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
