using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TaskbarClockWeather.Models;

namespace TaskbarClockWeather.Controls;

public sealed class WeatherIconView : ContentControl
{
    public static readonly DependencyProperty IconKindProperty =
        DependencyProperty.Register(
            nameof(IconKind),
            typeof(WeatherIconKind),
            typeof(WeatherIconView),
            new PropertyMetadata(WeatherIconKind.Unknown, OnVisualPropertyChanged));

    public static readonly DependencyProperty IconSizeProperty =
        DependencyProperty.Register(
            nameof(IconSize),
            typeof(double),
            typeof(WeatherIconView),
            new PropertyMetadata(22.0, OnVisualPropertyChanged));

    public WeatherIconKind IconKind
    {
        get => (WeatherIconKind)GetValue(IconKindProperty);
        set => SetValue(IconKindProperty, value);
    }

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public WeatherIconView()
    {
        IsHitTestVisible = false;
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Center;
        RebuildIcon();
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WeatherIconView view)
            view.RebuildIcon();
    }

    private void RebuildIcon()
    {
        Width = IconSize;
        Height = IconSize;

        var canvas = new Canvas
        {
            Width = 24,
            Height = 24
        };

        switch (IconKind)
        {
            case WeatherIconKind.ClearDay:
                AddSun(canvas, 12, 12, 5.2, rays: true);
                break;

            case WeatherIconKind.ClearNight:
                AddMoon(canvas, 12, 12, 1.0);
                break;

            case WeatherIconKind.PartlyCloudyDay:
                AddSun(canvas, 9.2, 8.8, 4.1, rays: false);
                AddCloud(canvas, offsetX: 1.5, offsetY: 2.2, scale: 0.92, dark: false);
                break;

            case WeatherIconKind.PartlyCloudyNight:
                AddMoon(canvas, 8.8, 8.2, 0.68);
                AddCloud(canvas, offsetX: 1.5, offsetY: 2.5, scale: 0.92, dark: false);
                break;

            case WeatherIconKind.Cloudy:
                AddCloud(canvas, offsetX: 2.5, offsetY: -2.0, scale: 0.75, dark: true);
                AddCloud(canvas, offsetX: 0.0, offsetY: 1.8, scale: 0.96, dark: false);
                break;

            case WeatherIconKind.Fog:
                AddCloud(canvas, offsetX: 0.0, offsetY: -1.8, scale: 0.88, dark: true);
                AddFogBar(canvas, 4.5, 16.5, 15.0);
                AddFogBar(canvas, 6.5, 19.8, 11.0);
                break;

            case WeatherIconKind.Drizzle:
                AddCloud(canvas, offsetX: 0.0, offsetY: -2.2, scale: 0.92, dark: true);
                AddDrop(canvas, 8.5, 17.5, 1.8, "#6BCBFF");
                AddDrop(canvas, 12.5, 19.0, 1.8, "#6BCBFF");
                AddDrop(canvas, 16.2, 17.2, 1.8, "#6BCBFF");
                break;

            case WeatherIconKind.Rain:
                AddCloud(canvas, offsetX: 0.0, offsetY: -2.4, scale: 0.94, dark: true);
                AddRainStreak(canvas, 8.2, 16.6, 6.8, 20.6);
                AddRainStreak(canvas, 12.4, 16.6, 11.0, 20.6);
                AddRainStreak(canvas, 16.4, 16.6, 15.0, 20.6);
                break;

            case WeatherIconKind.Snow:
                AddCloud(canvas, offsetX: 0.0, offsetY: -2.4, scale: 0.94, dark: false);
                AddSnowDot(canvas, 8.2, 18.2, 2.3);
                AddSnowDot(canvas, 12.2, 20.0, 2.5);
                AddSnowDot(canvas, 16.2, 18.0, 2.3);
                break;

            case WeatherIconKind.Thunderstorm:
                AddCloud(canvas, offsetX: 0.0, offsetY: -2.8, scale: 0.95, dark: true);
                AddBolt(canvas);
                AddRainStreak(canvas, 7.6, 17.4, 6.6, 20.4);
                AddRainStreak(canvas, 17.2, 17.4, 16.2, 20.4);
                break;

            default:
                AddCloud(canvas, offsetX: 0.0, offsetY: 0.5, scale: 0.92, dark: false);
                break;
        }

        Content = new Viewbox
        {
            Stretch = Stretch.Uniform,
            Child = canvas
        };
    }

    private static void AddSun(Canvas canvas, double cx, double cy, double radius, bool rays)
    {
        if (rays)
        {
            var glow = new Ellipse
            {
                Width = radius * 3.1,
                Height = radius * 3.1,
                Fill = new RadialGradientBrush
                {
                    GradientStops =
                    [
                        new GradientStop(Color.FromArgb(110, 255, 205, 65), 0.0),
                        new GradientStop(Color.FromArgb(0, 255, 190, 40), 1.0)
                    ]
                }
            };
            Canvas.SetLeft(glow, cx - radius * 1.55);
            Canvas.SetTop(glow, cy - radius * 1.55);
            canvas.Children.Add(glow);

            var rayBrush = BrushFromHex("#FFB930");
            for (var i = 0; i < 8; i++)
            {
                var angle = i * Math.PI / 4.0;
                var line = new Line
                {
                    X1 = cx + Math.Cos(angle) * (radius + 2.0),
                    Y1 = cy + Math.Sin(angle) * (radius + 2.0),
                    X2 = cx + Math.Cos(angle) * (radius + 4.3),
                    Y2 = cy + Math.Sin(angle) * (radius + 4.3),
                    Stroke = rayBrush,
                    StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                canvas.Children.Add(line);
            }
        }

        var sun = new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Fill = new LinearGradientBrush(
                Color.FromRgb(255, 224, 92),
                Color.FromRgb(255, 154, 24),
                new Point(0.15, 0.05),
                new Point(0.85, 0.95))
        };
        Canvas.SetLeft(sun, cx - radius);
        Canvas.SetTop(sun, cy - radius);
        canvas.Children.Add(sun);
    }

    private static void AddMoon(Canvas canvas, double cx, double cy, double scale)
    {
        var geometry = Geometry.Parse(
            "M 14.5,4.2 A 8.2,8.2 0 1 0 19.6,15.5 A 6.4,6.4 0 1 1 14.5,4.2 Z");

        var transform = new TransformGroup();
        transform.Children.Add(new TranslateTransform(-12, -12));
        transform.Children.Add(new ScaleTransform(scale, scale));
        transform.Children.Add(new TranslateTransform(cx, cy));

        var path = new Path
        {
            Data = geometry,
            RenderTransform = transform,
            Fill = new LinearGradientBrush(
                Color.FromRgb(255, 236, 170),
                Color.FromRgb(220, 190, 120),
                new Point(0, 0),
                new Point(1, 1))
        };
        canvas.Children.Add(path);
    }

    private static void AddCloud(Canvas canvas, double offsetX, double offsetY, double scale, bool dark)
    {
        var geometry = Geometry.Parse(
            "M 6.2,17.2 L 17.6,17.2 C 19.8,17.2 21.4,15.5 21.4,13.4 C 21.4,11.5 20.0,9.9 18.2,9.7 C 17.6,6.8 15.1,4.8 12.1,4.8 C 8.8,4.8 6.1,7.3 5.8,10.5 C 4.0,10.8 2.6,12.2 2.6,14.0 C 2.6,15.8 4.2,17.2 6.2,17.2 Z");

        var transform = new TransformGroup();
        transform.Children.Add(new TranslateTransform(-12, -12));
        transform.Children.Add(new ScaleTransform(scale, scale));
        transform.Children.Add(new TranslateTransform(12 + offsetX, 12 + offsetY));

        var fill = dark
            ? new LinearGradientBrush(
                Color.FromRgb(198, 210, 224),
                Color.FromRgb(138, 155, 176),
                new Point(0.2, 0),
                new Point(0.8, 1))
            : new LinearGradientBrush(
                Color.FromRgb(255, 255, 255),
                Color.FromRgb(208, 224, 240),
                new Point(0.2, 0),
                new Point(0.8, 1));

        var path = new Path
        {
            Data = geometry,
            RenderTransform = transform,
            Fill = fill,
            Stroke = new SolidColorBrush(Color.FromArgb(40, 80, 105, 135)),
            StrokeThickness = 0.5
        };
        canvas.Children.Add(path);
    }

    private static void AddFogBar(Canvas canvas, double x, double y, double width)
    {
        var rect = new Rectangle
        {
            Width = width,
            Height = 1.9,
            RadiusX = 0.95,
            RadiusY = 0.95,
            Fill = BrushFromHex("#BFCBD9")
        };
        Canvas.SetLeft(rect, x);
        Canvas.SetTop(rect, y);
        canvas.Children.Add(rect);
    }

    private static void AddRainStreak(Canvas canvas, double x1, double y1, double x2, double y2)
    {
        canvas.Children.Add(new Line
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = BrushFromHex("#4BB8FF"),
            StrokeThickness = 1.8,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
    }

    private static void AddDrop(Canvas canvas, double x, double y, double size, string hex)
    {
        var dot = new Ellipse
        {
            Width = size,
            Height = size * 1.35,
            Fill = BrushFromHex(hex)
        };
        Canvas.SetLeft(dot, x - size / 2);
        Canvas.SetTop(dot, y - size / 2);
        canvas.Children.Add(dot);
    }

    private static void AddSnowDot(Canvas canvas, double x, double y, double size)
    {
        var dot = new Ellipse
        {
            Width = size,
            Height = size,
            Fill = BrushFromHex("#D6F1FF"),
            Stroke = BrushFromHex("#79C7F5"),
            StrokeThickness = 0.5
        };
        Canvas.SetLeft(dot, x - size / 2);
        Canvas.SetTop(dot, y - size / 2);
        canvas.Children.Add(dot);
    }

    private static void AddBolt(Canvas canvas)
    {
        var path = new Path
        {
            Data = Geometry.Parse("M 13.0,13.0 L 10.2,17.8 L 12.6,17.8 L 11.4,22.0 L 15.6,16.4 L 13.0,16.4 Z"),
            Fill = BrushFromHex("#FFD43B"),
            Stroke = BrushFromHex("#F59F00"),
            StrokeThickness = 0.4
        };
        canvas.Children.Add(path);
    }

    private static SolidColorBrush BrushFromHex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
