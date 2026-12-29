namespace TaskbarClockWeather.Models;

public enum WeatherIconKind
{
    Unknown,
    ClearDay,
    ClearNight,
    PartlyCloudyDay,
    PartlyCloudyNight,
    Cloudy,
    Fog,
    Drizzle,
    Rain,
    Snow,
    Thunderstorm
}

public sealed class DailyForecastItem
{
    public DateOnly Date { get; init; }
    public int WeatherCode { get; init; }
    public double MinTemp { get; init; }
    public double MaxTemp { get; init; }
    public WeatherIconKind Icon { get; init; }
    public string Description { get; init; } = string.Empty;
}

public sealed class WeatherSnapshot
{
    public double Temperature { get; init; }
    public double ApparentTemperature { get; init; }
    public int Humidity { get; init; }
    public double WindSpeedMs { get; init; }
    public int WeatherCode { get; init; }
    public bool IsDay { get; init; }
    public string Description { get; init; } = string.Empty;
    public WeatherIconKind Icon { get; init; }
    public int UtcOffsetSeconds { get; init; }
    public string Timezone { get; init; } = string.Empty;
    public DateTime FetchedAtUtc { get; init; }
    public List<DailyForecastItem> DailyForecast { get; init; } = [];
}
