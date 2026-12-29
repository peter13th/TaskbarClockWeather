using System.Globalization;
using TaskbarClockWeather.Models;

namespace TaskbarClockWeather.Services;

public static class CityTimeService
{
    public static DateTime GetLocalTime(CityInfo city, int? fallbackUtcOffsetSeconds = null)
    {
        if (!string.IsNullOrWhiteSpace(city.Timezone))
        {
            if (TryResolveTimeZone(city.Timezone, out var tz))
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        }

        if (fallbackUtcOffsetSeconds.HasValue)
            return DateTime.UtcNow.AddSeconds(fallbackUtcOffsetSeconds.Value);

        return DateTime.Now;
    }

    public static string FormatTime(DateTime localTime) =>
        localTime.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string FormatDateShort(DateTime localTime) =>
        localTime.ToString("ddd, MMM d", CultureInfo.InvariantCulture);

    public static string FormatForecastDayLabel(DateOnly date, DateOnly cityToday) =>
        date == cityToday
            ? "Today"
            : date.ToString("ddd", CultureInfo.InvariantCulture);

    private static bool TryResolveTimeZone(string id, out TimeZoneInfo tz)
    {
        try
        {
            tz = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch
        {
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var winId))
            {
                try
                {
                    tz = TimeZoneInfo.FindSystemTimeZoneById(winId);
                    return true;
                }
                catch
                {
                    // Fall through.
                }
            }
        }

        tz = TimeZoneInfo.Local;
        return false;
    }
}
