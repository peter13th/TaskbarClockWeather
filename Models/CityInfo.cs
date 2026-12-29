namespace TaskbarClockWeather.Models;

public sealed class CityInfo
{
    public string Name { get; set; } = string.Empty;
    public string? Admin1 { get; set; }
    public string? Country { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Timezone { get; set; } = "UTC";

    public string DisplayLocation
    {
        get
        {
            var hasAdmin = !string.IsNullOrWhiteSpace(Admin1)
                && !string.Equals(Admin1, Name, StringComparison.OrdinalIgnoreCase);
            var hasCountry = !string.IsNullOrWhiteSpace(Country);

            if (hasAdmin && hasCountry)
                return $"{Admin1}, {Country}";
            if (hasCountry)
                return Country!;
            if (hasAdmin)
                return Admin1!;
            return Timezone;
        }
    }

    public bool IsSameCity(CityInfo? other)
    {
        if (other is null)
            return false;

        return string.Equals(Name.Trim(), other.Name.Trim(), StringComparison.OrdinalIgnoreCase)
            && Math.Abs(Latitude - other.Latitude) < 0.05
            && Math.Abs(Longitude - other.Longitude) < 0.05;
    }

    public CityInfo Clone() => new()
    {
        Name = Name,
        Admin1 = Admin1,
        Country = Country,
        Latitude = Latitude,
        Longitude = Longitude,
        Timezone = Timezone
    };
}
