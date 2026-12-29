namespace TaskbarClockWeather.Models;

public sealed class AppSettings
{
    public CityInfo SelectedCity { get; set; } = CreateMinsk();
    public List<CityInfo> SavedCities { get; set; } = [CreateMinsk(), CreateBaranovichi(), CreatePolacak()];
    public int RefreshIntervalMinutes { get; set; } = 30;
    public double OffsetX { get; set; } = 10;
    public bool ShowOnAllMonitors { get; set; } = true;

    public static CityInfo CreateMinsk() => new()
    {
        Name = "Mensk",
        Admin1 = "Mensk",
        Country = "Belarus",
        Latitude = 53.9006,
        Longitude = 27.5590,
        Timezone = "Europe/Minsk"
    };

    public static CityInfo CreateBaranovichi() => new()
    {
        Name = "Baranavicy",
        Admin1 = "Bierasciejskaja vobl.",
        Country = "Belarus",
        Latitude = 53.1327,
        Longitude = 26.0139,
        Timezone = "Europe/Minsk"
    };

    public static CityInfo CreatePolacak() => new()
    {
        Name = "Polacak",
        Admin1 = "Viciebskaja vobl.",
        Country = "Belarus",
        Latitude = 55.4879,
        Longitude = 28.7856,
        Timezone = "Europe/Minsk"
    };

    public void EnsureValid()
    {
        SavedCities ??= [];
        if (SavedCities.Count == 0)
            SavedCities.Add(CreateMinsk());

        if (SelectedCity is null || string.IsNullOrWhiteSpace(SelectedCity.Name))
            SelectedCity = SavedCities[0].Clone();

        if (!SavedCities.Any(c => c.IsSameCity(SelectedCity)))
            SavedCities.Insert(0, SelectedCity.Clone());

        if (RefreshIntervalMinutes is not (15 or 30 or 60))
            RefreshIntervalMinutes = Math.Clamp(RefreshIntervalMinutes, 5, 180);

        OffsetX = Math.Clamp(OffsetX, 0, 1200);
    }
}
