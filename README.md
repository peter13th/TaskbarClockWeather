# Taskbar Clock & Weather

Lightweight Windows 11 taskbar widget (C# / WPF, .NET 11, zero NuGet dependencies) displaying the selected city's local 24-hour clock and current weather on the left side of the taskbar.

## Features

- **Taskbar pill**: `HH:mm | [icon] Temp°C · City` / `Weather description`, aligned to `Shell_TrayWnd` with `PerMonitorV2` DPI, automatic light/dark Windows theme sync, and fullscreen auto-hide.
- **Selected city timezone**: Clock follows the selected city's real IANA timezone via `TimeZoneInfo`.
- **Weather & forecast**: Live conditions and 5-day forecast from [Open-Meteo](https://open-meteo.com/) (no API key required), vector weather icons, configurable refresh interval (`15 / 30 / 60` min).
- **Belarusian Latin support**: Built-in catalog and search aliases for Belarusian cities in classic Łacinka (`Mensk`, `Polacak`, `Baranavicy`, `Harodnia`, `Bierascie`, `Viciebsk`, `Homiel`, `Mahilou`, etc.), plus inline city renaming in Settings.
- **Interactions**:
  - **Left click**: Compact weather flyout with 5-day forecast, quick city switcher chips, and live city search.
  - **Right click**: Context menu (`Settings`, `Refresh weather`, `Start with Windows`, `Exit`).

## Build

Requires Windows 10/11 and .NET 11 SDK.

```powershell
dotnet build -c Release
```

Output executable:

```text
bin\Release\net11.0-windows\TaskbarClockWeather.exe
```

User settings are stored in `%LocalAppData%\TaskbarClockWeather\settings.json`.
