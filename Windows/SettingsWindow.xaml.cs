using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TaskbarClockWeather.Models;
using TaskbarClockWeather.Services;

namespace TaskbarClockWeather.Windows;

public partial class SettingsWindow : Window
{
    private readonly WeatherService _weatherService;
    private TaskbarThemePalette _palette;
    private AppSettings _settings;
    private bool _suppressControlEvents;
    private CityInfo? _editingCity;
    private CancellationTokenSource? _searchCts;

    public event Action<CityInfo>? CitySelected;
    public event Action<CityInfo>? CityRemoved;
    public event Action<CityInfo, string>? CityRenamed;
    public event Action<AppSettings>? SettingsChanged;

    public SettingsWindow(WeatherService weatherService, TaskbarThemePalette palette, AppSettings settings)
    {
        InitializeComponent();

        _weatherService = weatherService;
        _palette = palette;
        _settings = CloneSettings(settings);

        Closed += (_, _) =>
        {
            _searchCts?.Cancel();
            _searchCts?.Dispose();
        };

        ApplyTheme(_palette);
        SyncFromSettings(settings);
    }

    public void ApplyTheme(TaskbarThemePalette palette)
    {
        _palette = palette;
        Background = palette.WindowBackground;

        SearchSectionTitle.Foreground = palette.PrimaryText;
        SavedSectionTitle.Foreground = palette.PrimaryText;
        GeneralSectionTitle.Foreground = palette.PrimaryText;
        IntervalLabel.Foreground = palette.PrimaryText;
        OffsetLabel.Foreground = palette.PrimaryText;
        OffsetValueText.Foreground = palette.PrimaryText;
        AllMonitorsCheckBox.Foreground = palette.PrimaryText;
        AutostartCheckBox.Foreground = palette.PrimaryText;
        SearchStatusText.Foreground = palette.SecondaryText;
        HintText.Foreground = palette.SecondaryText;

        SearchBox.Background = palette.InputBackground;
        SearchBox.BorderBrush = palette.InputBorder;
        SearchBox.Foreground = palette.PrimaryText;
        SearchBox.CaretBrush = palette.PrimaryText;

        SearchResultsCard.Background = palette.CardBackground;
        SearchResultsCard.BorderBrush = palette.PopupBorder;
        SavedCard.Background = palette.CardBackground;
        SavedCard.BorderBrush = palette.PopupBorder;
        GeneralCard.Background = palette.CardBackground;
        GeneralCard.BorderBrush = palette.PopupBorder;

        RenderSavedCities();
    }

    public void SyncFromSettings(AppSettings settings)
    {
        _settings = CloneSettings(settings);
        _suppressControlEvents = true;

        var selectedTag = _settings.RefreshIntervalMinutes.ToString();
        var matched = false;
        foreach (ComboBoxItem item in IntervalComboBox.Items)
        {
            if (string.Equals(item.Tag?.ToString(), selectedTag, StringComparison.Ordinal))
            {
                IntervalComboBox.SelectedItem = item;
                matched = true;
                break;
            }
        }
        if (!matched)
            IntervalComboBox.SelectedIndex = 1; // 30 minutes default

        OffsetSlider.Value = Math.Clamp(_settings.OffsetX, OffsetSlider.Minimum, OffsetSlider.Maximum);
        OffsetValueText.Text = $"{(int)Math.Round(_settings.OffsetX)}";
        AllMonitorsCheckBox.IsChecked = _settings.ShowOnAllMonitors;
        AutostartCheckBox.IsChecked = AutostartService.IsEnabled();

        _suppressControlEvents = false;
        RenderSavedCities();
    }

    private void RenderSavedCities()
    {
        SavedCitiesPanel.Children.Clear();

        foreach (var city in _settings.SavedCities)
        {
            var isSelected = city.IsSameCity(_settings.SelectedCity);
            var isEditing = _editingCity is not null && city.IsSameCity(_editingCity);

            var rowBorder = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 7, 8, 7),
                Margin = new Thickness(0, 0, 0, 3),
                Background = isSelected ? _palette.AccentSoftBackground : Brushes.Transparent,
                BorderBrush = isSelected ? _palette.AccentBrush : Brushes.Transparent,
                BorderThickness = new Thickness(1)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (isEditing)
            {
                var renameBox = new TextBox
                {
                    Text = city.Name,
                    FontSize = 12.5,
                    Padding = new Thickness(6, 3, 6, 3),
                    Background = _palette.InputBackground,
                    BorderBrush = _palette.AccentBrush,
                    Foreground = _palette.PrimaryText,
                    CaretBrush = _palette.PrimaryText,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var capturedEdit = city;
                void CommitRename()
                {
                    var trimmed = renameBox.Text.Trim();
                    _editingCity = null;
                    if (!string.IsNullOrWhiteSpace(trimmed) && !string.Equals(trimmed, capturedEdit.Name, StringComparison.Ordinal))
                        CityRenamed?.Invoke(capturedEdit, trimmed);
                    else
                        RenderSavedCities();
                }

                renameBox.KeyDown += (_, args) =>
                {
                    if (args.Key == Key.Enter)
                    {
                        args.Handled = true;
                        CommitRename();
                    }
                    else if (args.Key == Key.Escape)
                    {
                        args.Handled = true;
                        _editingCity = null;
                        RenderSavedCities();
                    }
                };
                renameBox.Loaded += (_, _) =>
                {
                    renameBox.Focus();
                    renameBox.SelectAll();
                };
                Grid.SetColumn(renameBox, 0);
                grid.Children.Add(renameBox);

                var okBtn = new Button
                {
                    Content = "OK",
                    Padding = new Thickness(10, 4, 10, 4),
                    Margin = new Thickness(6, 0, 0, 0),
                    FontSize = 12,
                    Cursor = Cursors.Hand
                };
                okBtn.Click += (_, _) => CommitRename();
                Grid.SetColumn(okBtn, 1);
                grid.Children.Add(okBtn);

                var cancelBtn = new Button
                {
                    Content = "Cancel",
                    Padding = new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(4, 0, 0, 0),
                    FontSize = 11.5,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = _palette.SecondaryText,
                    Cursor = Cursors.Hand
                };
                cancelBtn.Click += (_, _) =>
                {
                    _editingCity = null;
                    RenderSavedCities();
                };
                Grid.SetColumn(cancelBtn, 2);
                grid.Children.Add(cancelBtn);

                rowBorder.Child = grid;
                SavedCitiesPanel.Children.Add(rowBorder);
                continue;
            }

            var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            infoStack.Children.Add(new TextBlock
            {
                Text = city.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = isSelected ? _palette.AccentText : _palette.PrimaryText
            });
            infoStack.Children.Add(new TextBlock
            {
                Text = $"{city.DisplayLocation} · {city.Timezone}",
                FontSize = 11,
                Foreground = _palette.SecondaryText,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(infoStack, 0);
            grid.Children.Add(infoStack);

            if (!isSelected)
            {
                var selectBtn = new Button
                {
                    Content = "Select",
                    Padding = new Thickness(10, 4, 10, 4),
                    Margin = new Thickness(8, 0, 0, 0),
                    FontSize = 12,
                    Cursor = Cursors.Hand
                };
                var captured = city;
                selectBtn.Click += (_, _) => CitySelected?.Invoke(captured);
                Grid.SetColumn(selectBtn, 1);
                grid.Children.Add(selectBtn);
            }
            else
            {
                var activeBadge = new TextBlock
                {
                    Text = "Active",
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _palette.AccentText,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 4, 0)
                };
                Grid.SetColumn(activeBadge, 1);
                grid.Children.Add(activeBadge);
            }

            var renameBtn = new Button
            {
                Content = "Rename",
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(4, 0, 0, 0),
                FontSize = 11.5,
                Foreground = _palette.SecondaryText,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = "Rename city"
            };
            var capturedRename = city;
            renameBtn.Click += (_, _) =>
            {
                _editingCity = capturedRename.Clone();
                RenderSavedCities();
            };
            Grid.SetColumn(renameBtn, 2);
            grid.Children.Add(renameBtn);

            if (_settings.SavedCities.Count > 1)
            {
                var removeBtn = new Button
                {
                    Content = "Remove",
                    Padding = new Thickness(6, 4, 6, 4),
                    Margin = new Thickness(2, 0, 0, 0),
                    FontSize = 11.5,
                    Foreground = _palette.DangerText,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                var captured = city;
                removeBtn.Click += (_, _) => CityRemoved?.Invoke(captured);
                Grid.SetColumn(removeBtn, 3);
                grid.Children.Add(removeBtn);
            }

            rowBorder.Child = grid;
            SavedCitiesPanel.Children.Add(rowBorder);
        }
    }

    private async void SearchButton_Click(object sender, RoutedEventArgs e) => await RunSearchAsync();

    private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await RunSearchAsync();
        }
    }

    private async Task RunSearchAsync()
    {
        var query = SearchBox.Text.Trim();
        if (query.Length < 2)
        {
            SearchStatusText.Text = "Enter at least 2 characters";
            SearchStatusText.Visibility = Visibility.Visible;
            SearchResultsCard.Visibility = Visibility.Collapsed;
            return;
        }

        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = new CancellationTokenSource();
        _searchCts = cts;

        SearchStatusText.Text = "Searching...";
        SearchStatusText.Visibility = Visibility.Visible;
        SearchResultsPanel.Children.Clear();
        SearchResultsCard.Visibility = Visibility.Collapsed;

        try
        {
            var results = await _weatherService.SearchCitiesAsync(query, cts.Token);
            if (cts.IsCancellationRequested)
                return;

            if (results.Count == 0)
            {
                SearchStatusText.Text = "No cities found";
                return;
            }

            SearchStatusText.Visibility = Visibility.Collapsed;
            foreach (var city in results)
            {
                var row = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 6, 8, 6),
                    Background = Brushes.Transparent
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                textStack.Children.Add(new TextBlock
                {
                    Text = city.Name,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _palette.PrimaryText
                });
                textStack.Children.Add(new TextBlock
                {
                    Text = $"{city.DisplayLocation} · {city.Timezone}",
                    FontSize = 11,
                    Foreground = _palette.SecondaryText
                });
                Grid.SetColumn(textStack, 0);
                grid.Children.Add(textStack);

                var chooseBtn = new Button
                {
                    Content = "Select",
                    Padding = new Thickness(10, 4, 10, 4),
                    FontSize = 12,
                    Margin = new Thickness(8, 0, 0, 0),
                    Cursor = Cursors.Hand
                };
                var captured = city;
                chooseBtn.Click += (_, _) =>
                {
                    SearchBox.Text = string.Empty;
                    SearchResultsPanel.Children.Clear();
                    SearchResultsCard.Visibility = Visibility.Collapsed;
                    SearchStatusText.Visibility = Visibility.Collapsed;
                    CitySelected?.Invoke(captured);
                };
                Grid.SetColumn(chooseBtn, 1);
                grid.Children.Add(chooseBtn);

                row.Child = grid;
                SearchResultsPanel.Children.Add(row);
            }

            SearchResultsCard.Visibility = Visibility.Visible;
        }
        catch (OperationCanceledException)
        {
            // Ignore.
        }
        catch
        {
            if (cts.IsCancellationRequested)
                return;
            SearchStatusText.Text = "Network error while searching";
        }
    }

    private void IntervalComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressControlEvents)
            return;

        if (IntervalComboBox.SelectedItem is ComboBoxItem item
            && int.TryParse(item.Tag?.ToString(), out var minutes))
        {
            _settings.RefreshIntervalMinutes = minutes;
            SettingsChanged?.Invoke(_settings);
        }
    }

    private void OffsetSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressControlEvents)
            return;

        _settings.OffsetX = Math.Round(e.NewValue);
        OffsetValueText.Text = $"{(int)_settings.OffsetX}";
        SettingsChanged?.Invoke(_settings);
    }

    private void AllMonitorsCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_suppressControlEvents)
            return;

        _settings.ShowOnAllMonitors = AllMonitorsCheckBox.IsChecked == true;
        SettingsChanged?.Invoke(_settings);
    }

    private void AutostartCheckBox_Click(object sender, RoutedEventArgs e)
    {
        AutostartService.SetEnabled(AutostartCheckBox.IsChecked == true);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private static AppSettings CloneSettings(AppSettings source) => new()
    {
        SelectedCity = source.SelectedCity.Clone(),
        SavedCities = source.SavedCities.Select(c => c.Clone()).ToList(),
        RefreshIntervalMinutes = source.RefreshIntervalMinutes,
        OffsetX = source.OffsetX,
        ShowOnAllMonitors = source.ShowOnAllMonitors
    };
}
