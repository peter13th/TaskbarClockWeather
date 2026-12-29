using System.IO;
using System.Text.Json;
using TaskbarClockWeather.Models;

namespace TaskbarClockWeather.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string SettingsPath { get; }

    public SettingsService()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskbarClockWeather");
        SettingsPath = Path.Combine(folder, "settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings is not null)
                {
                    settings.EnsureValid();
                    return settings;
                }
            }
        }
        catch
        {
            // Fallback to defaults if file is unreadable or corrupted.
        }

        var defaults = new AppSettings();
        defaults.EnsureValid();
        Save(defaults);
        return defaults;
    }

    public void Save(AppSettings settings)
    {
        try
        {
            settings.EnsureValid();
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Ignore write errors gracefully so widget stays responsive.
        }
    }
}
