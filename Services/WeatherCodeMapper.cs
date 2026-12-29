using TaskbarClockWeather.Models;

namespace TaskbarClockWeather.Services;

public static class WeatherCodeMapper
{
    public static (string Description, WeatherIconKind Icon) Map(int code, bool isDay) => code switch
    {
        0 => ("Clear", isDay ? WeatherIconKind.ClearDay : WeatherIconKind.ClearNight),
        1 => ("Mostly clear", isDay ? WeatherIconKind.ClearDay : WeatherIconKind.ClearNight),
        2 => ("Partly cloudy", isDay ? WeatherIconKind.PartlyCloudyDay : WeatherIconKind.PartlyCloudyNight),
        3 => ("Cloudy", WeatherIconKind.Cloudy),
        45 or 48 => ("Fog", WeatherIconKind.Fog),
        51 or 53 or 55 => ("Drizzle", WeatherIconKind.Drizzle),
        56 or 57 => ("Freezing drizzle", WeatherIconKind.Drizzle),
        61 => ("Light rain", WeatherIconKind.Rain),
        63 => ("Rain", WeatherIconKind.Rain),
        65 => ("Heavy rain", WeatherIconKind.Rain),
        66 or 67 => ("Freezing rain", WeatherIconKind.Rain),
        71 => ("Light snow", WeatherIconKind.Snow),
        73 => ("Snow", WeatherIconKind.Snow),
        75 => ("Heavy snow", WeatherIconKind.Snow),
        77 => ("Snow grains", WeatherIconKind.Snow),
        80 or 81 or 82 => ("Rain showers", WeatherIconKind.Rain),
        85 or 86 => ("Snow showers", WeatherIconKind.Snow),
        95 or 96 or 99 => ("Thunderstorm", WeatherIconKind.Thunderstorm),
        _ => ("No data", WeatherIconKind.Unknown)
    };
}
