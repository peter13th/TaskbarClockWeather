using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TaskbarClockWeather.Models;
using TaskbarClockWeather.Services;

namespace TaskbarClockWeather.Controls;

public sealed class TaskbarPillVisual
{
    private static readonly SolidColorBrush HitTestTransparentBrush = Freeze(Color.FromArgb(1, 0, 0, 0));

    private readonly Border _rootBorder;
    private readonly TextBlock _timeText;
    private readonly Border _dividerBorder;
    private readonly WeatherIconView _weatherIcon;
    private readonly TextBlock _primaryWeatherText;
    private readonly TextBlock _secondaryWeatherText;

    private TaskbarThemePalette _palette;

    public TaskbarPillVisual(TaskbarThemePalette palette)
    {
        _palette = palette;

        _timeText = new TextBlock
        {
            Text = "00:00",
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"),
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        Typography.SetNumeralAlignment(_timeText, FontNumeralAlignment.Tabular);

        _dividerBorder = new Border
        {
            Width = 1,
            Height = 20,
            Margin = new Thickness(9, 0, 9, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        _weatherIcon = new WeatherIconView
        {
            IconKind = WeatherIconKind.Cloudy,
            IconSize = 22,
            VerticalAlignment = VerticalAlignment.Center
        };

        _primaryWeatherText = new TextBlock
        {
            Text = "—°C · Mensk",
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            LineHeight = 14,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            MaxWidth = 190,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        _secondaryWeatherText = new TextBlock
        {
            Text = "Loading...",
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
            FontSize = 11,
            LineHeight = 13,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            MaxWidth = 190,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var textStack = new StackPanel
        {
            Margin = new Thickness(7, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Orientation = Orientation.Vertical
        };
        textStack.Children.Add(_primaryWeatherText);
        textStack.Children.Add(_secondaryWeatherText);

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(_timeText);
        row.Children.Add(_dividerBorder);
        row.Children.Add(_weatherIcon);
        row.Children.Add(textStack);

        _rootBorder = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 2, 12, 2),
            Background = HitTestTransparentBrush,
            VerticalAlignment = VerticalAlignment.Stretch,
            UseLayoutRounding = true,
            SnapsToDevicePixels = true,
            Child = row
        };
        TextOptions.SetTextFormattingMode(_rootBorder, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(_rootBorder, TextRenderingMode.ClearType);

        ApplyTheme(palette, isHovered: false, isPressed: false, isPopupOpen: false);
    }

    public void ApplyTheme(TaskbarThemePalette palette, bool isHovered, bool isPressed, bool isPopupOpen)
    {
        _palette = palette;
        _timeText.Foreground = palette.PrimaryText;
        _primaryWeatherText.Foreground = palette.PrimaryText;
        _secondaryWeatherText.Foreground = palette.SecondaryText;
        _dividerBorder.Background = palette.Divider;
        UpdateVisualState(isHovered, isPressed, isPopupOpen);
    }

    public void UpdateVisualState(bool isHovered, bool isPressed, bool isPopupOpen)
    {
        if (isPressed)
            _rootBorder.Background = _palette.PressedBackground;
        else if (isHovered || isPopupOpen)
            _rootBorder.Background = _palette.HoverBackground;
        else
            _rootBorder.Background = HitTestTransparentBrush;
    }

    public void UpdateContent(string timeText, string primaryWeather, string secondaryWeather, WeatherIconKind icon)
    {
        _timeText.Text = timeText;
        _primaryWeatherText.Text = primaryWeather;
        _secondaryWeatherText.Text = secondaryWeather;
        _weatherIcon.IconKind = icon;
    }

    public byte[] RenderPbgra32(double dpiScale, double heightDip, out int widthPx, out int heightPx)
    {
        _rootBorder.Height = heightDip;
        _rootBorder.Measure(new Size(double.PositiveInfinity, heightDip));
        var desiredWidth = Math.Ceiling(Math.Max(60.0, _rootBorder.DesiredSize.Width));
        _rootBorder.Arrange(new Rect(0, 0, desiredWidth, heightDip));
        _rootBorder.UpdateLayout();

        var dpi = Math.Max(1.0, dpiScale) * 96.0;
        widthPx = Math.Max(1, (int)Math.Ceiling(desiredWidth * dpiScale));
        heightPx = Math.Max(1, (int)Math.Ceiling(heightDip * dpiScale));

        var rtb = new RenderTargetBitmap(widthPx, heightPx, dpi, dpi, PixelFormats.Pbgra32);
        rtb.Render(_rootBorder);

        var stride = widthPx * 4;
        var pixels = new byte[stride * heightPx];
        rtb.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
