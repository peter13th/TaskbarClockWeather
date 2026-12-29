using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TaskbarClockWeather.Controls;
using TaskbarClockWeather.Models;
using TaskbarClockWeather.Services;

namespace TaskbarClockWeather.Windows;

public partial class WeatherPopupWindow : Window
{
    private readonly WeatherService _weatherService;
    private readonly DispatcherTimer _searchDebounceTimer;

    private TaskbarThemePalette _palette;
    private AppSettings _settings;
    private WeatherSnapshot? _weather;
    private bool _isRefreshing;
    private string? _errorText;
    private bool _isClosingOrClosed;
    private CancellationTokenSource? _searchCts;

    public event Action<CityInfo>? CitySelected;
    public event Action<CityInfo>? CityRemoved;
    public event Action? RefreshRequested;
    public event Action? SettingsRequested;

    public WeatherPopupWindow(
        WeatherService weatherService,
        TaskbarThemePalette palette,
        AppSettings settings,
        WeatherSnapshot? weather,
        bool isRefreshing)
    {
        InitializeComponent();

        _weatherService = weatherService;
        _palette = palette;
        _settings = settings;
        _weather = weather;
        _isRefreshing = isRefreshing;

        _searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _searchDebounceTimer.Tick += async (_, _) =>
        {
            _searchDebounceTimer.Stop();
            await ExecuteSearchAsync(SearchBox.Text);
        };

        Closing += (_, _) => _isClosingOrClosed = true;
        Closed += (_, _) =>
        {
            _isClosingOrClosed = true;
            _searchDebounceTimer.Stop();
            _searchCts?.Cancel();
            _searchCts?.Dispose();
        };

        ApplyTheme(_palette);
        RenderState();
    }

    public void ApplyTheme(TaskbarThemePalette palette)
    {
        _palette = palette;

        RootBorder.Background = palette.PopupBackground;
        RootBorder.BorderBrush = palette.PopupBorder;
        ShadowEffect.Color = palette.ShadowColor;

        CityNameText.Foreground = palette.PrimaryText;
        CityMetaText.Foreground = palette.SecondaryText;
        ClockDateText.Foreground = palette.AccentText;
        RefreshButton.Foreground = palette.PrimaryText;
        SettingsButton.Foreground = palette.PrimaryText;

        CurrentCard.Background = palette.CardBackground;
        ForecastCard.Background = palette.CardBackground;

        TempText.Foreground = palette.PrimaryText;
        DescriptionText.Foreground = palette.SecondaryText;
        FeelsLabel.Foreground = palette.SecondaryText;
        FeelsValue.Foreground = palette.PrimaryText;
        WindLabel.Foreground = palette.SecondaryText;
        WindValue.Foreground = palette.PrimaryText;
        HumidityLabel.Foreground = palette.SecondaryText;
        HumidityValue.Foreground = palette.PrimaryText;
        StatusText.Foreground = palette.SecondaryText;

        SavedCitiesHeader.Foreground = palette.SecondaryText;
        SearchBox.Background = palette.InputBackground;
        SearchBox.BorderBrush = palette.InputBorder;
        SearchBox.Foreground = palette.PrimaryText;
        SearchBox.CaretBrush = palette.PrimaryText;
        SearchPlaceholder.Foreground = palette.SecondaryText;
        SearchStatusText.Foreground = palette.SecondaryText;
        SearchResultsBorder.Background = palette.CardBackground;

        RenderForecast();
        RenderSavedCities();
    }

    public void UpdateState(AppSettings settings, WeatherSnapshot? weather, bool isRefreshing, string? errorText)
    {
        _settings = settings;
        _weather = weather;
        _isRefreshing = isRefreshing;
        _errorText = errorText;
        RenderState();
    }

    public void UpdateClock()
    {
        var localTime = CityTimeService.GetLocalTime(_settings.SelectedCity, _weather?.UtcOffsetSeconds);
        ClockDateText.Text = $"{CityTimeService.FormatTime(localTime)} · {CityTimeService.FormatDateShort(localTime)}";
    }

    private void RenderState()
    {
        CityNameText.Text = _settings.SelectedCity.Name;
        CityMetaText.Text = _settings.SelectedCity.DisplayLocation;
        UpdateClock();

        if (_weather is not null)
        {
            BigWeatherIcon.IconKind = _weather.Icon;
            TempText.Text = $"{Math.Round(_weather.Temperature):0}°C";
            DescriptionText.Text = _weather.Description;
            FeelsValue.Text = $"{Math.Round(_weather.ApparentTemperature):0}°C";
            WindValue.Text = $"{_weather.WindSpeedMs.ToString("0.0", CultureInfo.InvariantCulture)} m/s";
            HumidityValue.Text = $"{_weather.Humidity}%";

            var updatedCityTime = CityTimeService.ConvertUtcToCityTime(
                _weather.FetchedAtUtc, _settings.SelectedCity, _weather.UtcOffsetSeconds);
            var updatedText = CityTimeService.FormatTime(updatedCityTime);
            if (_isRefreshing)
            {
                StatusText.Text = "Updating...";
                StatusText.Visibility = Visibility.Visible;
            }
            else if (!string.IsNullOrWhiteSpace(_errorText))
            {
                StatusText.Text = $"{_errorText} (as of {updatedText})";
                StatusText.Visibility = Visibility.Visible;
            }
            else
            {
                StatusText.Text = $"Updated at {updatedText}";
                StatusText.Visibility = Visibility.Visible;
            }
        }
        else
        {
            BigWeatherIcon.IconKind = WeatherIconKind.Cloudy;
            TempText.Text = "—°C";
            DescriptionText.Text = _isRefreshing ? "Loading..." : (_errorText ?? "No data");
            FeelsValue.Text = "—";
            WindValue.Text = "—";
            HumidityValue.Text = "—";
            StatusText.Visibility = Visibility.Collapsed;
        }

        RenderForecast();
        RenderSavedCities();
    }

    private void RenderForecast()
    {
        ForecastGrid.Children.Clear();
        if (_weather is null || _weather.DailyForecast.Count == 0)
        {
            ForecastCard.Visibility = Visibility.Collapsed;
            return;
        }

        ForecastCard.Visibility = Visibility.Visible;
        var cityToday = DateOnly.FromDateTime(
            CityTimeService.GetLocalTime(_settings.SelectedCity, _weather.UtcOffsetSeconds));

        foreach (var item in _weather.DailyForecast.Take(5))
        {
            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(2, 0, 2, 0),
                ToolTip = item.Description
            };

            stack.Children.Add(new TextBlock
            {
                Text = CityTimeService.FormatForecastDayLabel(item.Date, cityToday),
                FontSize = 11,
                Foreground = _palette.SecondaryText,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            stack.Children.Add(new WeatherIconView
            {
                IconKind = item.Icon,
                IconSize = 22,
                Margin = new Thickness(0, 4, 0, 4),
                HorizontalAlignment = HorizontalAlignment.Center
            });

            var temps = new TextBlock
            {
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Typography = { NumeralAlignment = FontNumeralAlignment.Tabular }
            };
            temps.Inlines.Add(new System.Windows.Documents.Run($"{Math.Round(item.MaxTemp):0}°")
            {
                Foreground = _palette.PrimaryText,
                FontWeight = FontWeights.SemiBold
            });
            temps.Inlines.Add(new System.Windows.Documents.Run($" / {Math.Round(item.MinTemp):0}°")
            {
                Foreground = _palette.SecondaryText
            });

            stack.Children.Add(temps);
            ForecastGrid.Children.Add(stack);
        }
    }

    private void RenderSavedCities()
    {
        SavedCitiesPanel.Children.Clear();

        foreach (var city in _settings.SavedCities)
        {
            var isSelected = city.IsSameCity(_settings.SelectedCity);
            var chip = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 4, _settings.SavedCities.Count > 1 ? 6 : 10, 4),
                Margin = new Thickness(0, 0, 6, 6),
                BorderThickness = new Thickness(1),
                Background = isSelected ? _palette.AccentSoftBackground : _palette.CardBackground,
                BorderBrush = isSelected ? _palette.AccentBrush : _palette.PopupBorder,
                Cursor = Cursors.Hand,
                ToolTip = city.DisplayLocation
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new TextBlock
            {
                Text = city.Name,
                FontSize = 12,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isSelected ? _palette.AccentText : _palette.PrimaryText,
                VerticalAlignment = VerticalAlignment.Center
            });

            if (_settings.SavedCities.Count > 1)
            {
                var removeText = new TextBlock
                {
                    Text = "×",
                    FontSize = 13,
                    Margin = new Thickness(6, -1, 2, 0),
                    Foreground = _palette.SecondaryText,
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = "Remove city"
                };
                var captured = city;
                removeText.MouseLeftButtonUp += (_, args) =>
                {
                    args.Handled = true;
                    CityRemoved?.Invoke(captured);
                };
                row.Children.Add(removeText);
            }

            chip.Child = row;
            var selectedCity = city;
            chip.MouseLeftButtonUp += (_, _) =>
            {
                ClearSearch();
                CitySelected?.Invoke(selectedCity);
            };
            chip.MouseEnter += (_, _) =>
            {
                if (!isSelected)
                    chip.Background = _palette.CardHoverBackground;
            };
            chip.MouseLeave += (_, _) =>
            {
                if (!isSelected)
                    chip.Background = _palette.CardBackground;
            };

            SavedCitiesPanel.Children.Add(chip);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var query = SearchBox.Text.Trim();
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;

        if (query.Length < 2)
        {
            _searchDebounceTimer.Stop();
            _searchCts?.Cancel();
            SearchResultsBorder.Visibility = Visibility.Collapsed;
            SearchStatusText.Visibility = Visibility.Collapsed;
            SearchResultsPanel.Children.Clear();
            return;
        }

        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
    }

    private async Task ExecuteSearchAsync(string query)
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = new CancellationTokenSource();
        _searchCts = cts;

        SearchStatusText.Text = "Searching...";
        SearchStatusText.Visibility = Visibility.Visible;
        SearchResultsPanel.Children.Clear();
        SearchResultsBorder.Visibility = Visibility.Collapsed;

        try
        {
            var results = await _weatherService.SearchCitiesAsync(query, cts.Token);
            if (cts.IsCancellationRequested)
                return;

            if (results.Count == 0)
            {
                SearchStatusText.Text = "City not found";
                return;
            }

            SearchStatusText.Visibility = Visibility.Collapsed;
            foreach (var city in results)
            {
                var itemBorder = new Border
                {
                    Padding = new Thickness(9, 6, 9, 6),
                    CornerRadius = new CornerRadius(6),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand
                };

                var stack = new StackPanel();
                stack.Children.Add(new TextBlock
                {
                    Text = city.Name,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _palette.PrimaryText
                });
                stack.Children.Add(new TextBlock
                {
                    Text = $"{city.DisplayLocation} · {city.Timezone}",
                    FontSize = 10.5,
                    Foreground = _palette.SecondaryText
                });

                itemBorder.Child = stack;
                itemBorder.MouseEnter += (_, _) => itemBorder.Background = _palette.CardHoverBackground;
                itemBorder.MouseLeave += (_, _) => itemBorder.Background = Brushes.Transparent;
                var captured = city;
                itemBorder.MouseLeftButtonUp += (_, _) =>
                {
                    ClearSearch();
                    CitySelected?.Invoke(captured);
                };

                SearchResultsPanel.Children.Add(itemBorder);
            }

            SearchResultsBorder.Visibility = Visibility.Visible;
        }
        catch (OperationCanceledException)
        {
            // Ignore cancelled search.
        }
        catch
        {
            if (cts.IsCancellationRequested)
                return;
            SearchStatusText.Text = "Search failed (check internet)";
        }
    }

    private void ClearSearch()
    {
        _searchDebounceTimer.Stop();
        _searchCts?.Cancel();
        SearchBox.Text = string.Empty;
        SearchResultsPanel.Children.Clear();
        SearchResultsBorder.Visibility = Visibility.Collapsed;
        SearchStatusText.Visibility = Visibility.Collapsed;
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();

    private void SettingsButton_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    public void SafeClose()
    {
        if (_isClosingOrClosed)
            return;
        _isClosingOrClosed = true;
        Close();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            SafeClose();
    }
}
