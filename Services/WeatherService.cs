using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using TaskbarClockWeather.Models;

namespace TaskbarClockWeather.Services;

public sealed class WeatherService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("TaskbarClockWeather/1.0");
        return client;
    }

    public async Task<List<CityInfo>> SearchCitiesAsync(string query, CancellationToken ct = default)
    {
        var trimmed = query.Trim();
        if (trimmed.Length < 2)
            return [];

        var localMatches = BelarusianCityNames.FindLocalMatches(trimmed);
        var merged = new List<CityInfo>(localMatches);

        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(trimmed)}&count=8&language=en&format=json";
        List<GeocodingResult>? remoteResults = null;
        try
        {
            using var response = await Http.GetAsync(url, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var payload = await JsonSerializer.DeserializeAsync<GeocodingResponse>(stream, cancellationToken: ct)
                .ConfigureAwait(false);
            remoteResults = payload?.Results;
        }
        catch when (localMatches.Count > 0 && !ct.IsCancellationRequested)
        {
            return localMatches;
        }

        if (remoteResults is not null)
        {
            foreach (var r in remoteResults)
            {
                if (string.IsNullOrWhiteSpace(r.Name))
                    continue;

                var candidate = new CityInfo
                {
                    Name = r.Name!,
                    Admin1 = r.Admin1,
                    Country = r.Country,
                    Latitude = r.Latitude,
                    Longitude = r.Longitude,
                    Timezone = string.IsNullOrWhiteSpace(r.Timezone) ? "UTC" : r.Timezone!
                };

                candidate = BelarusianCityNames.NormalizeIfBelarusian(candidate, r.CountryCode);

                var duplicate = merged.Any(existing =>
                    existing.IsSameCity(candidate)
                    || (Math.Abs(existing.Latitude - candidate.Latitude) < 0.08
                        && Math.Abs(existing.Longitude - candidate.Longitude) < 0.08));

                if (!duplicate)
                    merged.Add(candidate);

                if (merged.Count >= 8)
                    break;
            }
        }

        return merged;
    }

    public async Task<WeatherSnapshot> GetWeatherAsync(CityInfo city, CancellationToken ct = default)
    {
        var lat = city.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
        var lon = city.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
        var url =
            $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}" +
            "&current=temperature_2m,apparent_temperature,relative_humidity_2m,is_day,weather_code,wind_speed_10m" +
            "&daily=weather_code,temperature_2m_max,temperature_2m_min" +
            "&wind_speed_unit=ms&timezone=auto&forecast_days=5";

        using var response = await Http.GetAsync(url, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var payload = await JsonSerializer.DeserializeAsync<ForecastResponse>(stream, cancellationToken: ct)
            .ConfigureAwait(false) ?? throw new InvalidOperationException("Empty weather response");

        if (payload.Current is null)
            throw new InvalidOperationException("Current weather missing in response");

        var isDay = payload.Current.IsDay != 0;
        var (description, icon) = WeatherCodeMapper.Map(payload.Current.WeatherCode, isDay);

        var forecast = new List<DailyForecastItem>();
        if (payload.Daily?.Time is not null
            && payload.Daily.WeatherCode is not null
            && payload.Daily.Temperature2mMin is not null
            && payload.Daily.Temperature2mMax is not null)
        {
            var count = new[]
            {
                payload.Daily.Time.Count,
                payload.Daily.WeatherCode.Count,
                payload.Daily.Temperature2mMin.Count,
                payload.Daily.Temperature2mMax.Count
            }.Min();

            for (var i = 0; i < count; i++)
            {
                if (!DateOnly.TryParseExact(
                        payload.Daily.Time[i],
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var date))
                {
                    continue;
                }

                var dayCode = payload.Daily.WeatherCode[i];
                var (dayDesc, dayIcon) = WeatherCodeMapper.Map(dayCode, isDay: true);
                forecast.Add(new DailyForecastItem
                {
                    Date = date,
                    WeatherCode = dayCode,
                    MinTemp = payload.Daily.Temperature2mMin[i],
                    MaxTemp = payload.Daily.Temperature2mMax[i],
                    Icon = dayIcon,
                    Description = dayDesc
                });
            }
        }

        return new WeatherSnapshot
        {
            Temperature = payload.Current.Temperature2m,
            ApparentTemperature = payload.Current.ApparentTemperature,
            Humidity = payload.Current.RelativeHumidity2m,
            WindSpeedMs = payload.Current.WindSpeed10m,
            WeatherCode = payload.Current.WeatherCode,
            IsDay = isDay,
            Description = description,
            Icon = icon,
            UtcOffsetSeconds = payload.UtcOffsetSeconds,
            Timezone = payload.Timezone ?? city.Timezone,
            FetchedAtUtc = DateTime.UtcNow,
            DailyForecast = forecast
        };
    }

    private sealed class GeocodingResponse
    {
        [JsonPropertyName("results")]
        public List<GeocodingResult>? Results { get; set; }
    }

    private sealed class GeocodingResult
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("admin1")]
        public string? Admin1 { get; set; }

        [JsonPropertyName("country")]
        public string? Country { get; set; }

        [JsonPropertyName("country_code")]
        public string? CountryCode { get; set; }

        [JsonPropertyName("latitude")]
        public double Latitude { get; set; }

        [JsonPropertyName("longitude")]
        public double Longitude { get; set; }

        [JsonPropertyName("timezone")]
        public string? Timezone { get; set; }
    }

    private sealed class ForecastResponse
    {
        [JsonPropertyName("utc_offset_seconds")]
        public int UtcOffsetSeconds { get; set; }

        [JsonPropertyName("timezone")]
        public string? Timezone { get; set; }

        [JsonPropertyName("current")]
        public CurrentWeatherDto? Current { get; set; }

        [JsonPropertyName("daily")]
        public DailyWeatherDto? Daily { get; set; }
    }

    private sealed class CurrentWeatherDto
    {
        [JsonPropertyName("temperature_2m")]
        public double Temperature2m { get; set; }

        [JsonPropertyName("apparent_temperature")]
        public double ApparentTemperature { get; set; }

        [JsonPropertyName("relative_humidity_2m")]
        public int RelativeHumidity2m { get; set; }

        [JsonPropertyName("is_day")]
        public int IsDay { get; set; }

        [JsonPropertyName("weather_code")]
        public int WeatherCode { get; set; }

        [JsonPropertyName("wind_speed_10m")]
        public double WindSpeed10m { get; set; }
    }

    private sealed class DailyWeatherDto
    {
        [JsonPropertyName("time")]
        public List<string>? Time { get; set; }

        [JsonPropertyName("weather_code")]
        public List<int>? WeatherCode { get; set; }

        [JsonPropertyName("temperature_2m_min")]
        public List<double>? Temperature2mMin { get; set; }

        [JsonPropertyName("temperature_2m_max")]
        public List<double>? Temperature2mMax { get; set; }
    }
}
