using System.Windows.Media;
using Microsoft.Win32;

namespace TaskbarClockWeather.Services;

public sealed class TaskbarThemePalette
{
    public bool IsLight { get; init; }
    public SolidColorBrush PrimaryText { get; init; } = null!;
    public SolidColorBrush SecondaryText { get; init; } = null!;
    public SolidColorBrush Divider { get; init; } = null!;
    public SolidColorBrush HoverBackground { get; init; } = null!;
    public SolidColorBrush PressedBackground { get; init; } = null!;
    public SolidColorBrush PopupBackground { get; init; } = null!;
    public SolidColorBrush PopupBorder { get; init; } = null!;
    public SolidColorBrush CardBackground { get; init; } = null!;
    public SolidColorBrush CardHoverBackground { get; init; } = null!;
    public SolidColorBrush InputBackground { get; init; } = null!;
    public SolidColorBrush InputBorder { get; init; } = null!;
    public SolidColorBrush AccentBrush { get; init; } = null!;
    public SolidColorBrush AccentSoftBackground { get; init; } = null!;
    public SolidColorBrush AccentText { get; init; } = null!;
    public SolidColorBrush DangerText { get; init; } = null!;
    public SolidColorBrush WindowBackground { get; init; } = null!;
    public Color ShadowColor { get; init; }
}

public static class ThemeService
{
    public static bool IsSystemLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var val = key?.GetValue("SystemUsesLightTheme");
            return val is int intVal && intVal == 1;
        }
        catch
        {
            return false;
        }
    }

    public static TaskbarThemePalette GetPalette(bool isLight)
    {
        if (isLight)
        {
            return new TaskbarThemePalette
            {
                IsLight = true,
                PrimaryText = Freeze(Color.FromRgb(26, 26, 26)),
                SecondaryText = Freeze(Color.FromRgb(92, 92, 92)),
                Divider = Freeze(Color.FromArgb(46, 0, 0, 0)),
                HoverBackground = Freeze(Color.FromArgb(145, 255, 255, 255)),
                PressedBackground = Freeze(Color.FromArgb(105, 235, 235, 235)),
                PopupBackground = Freeze(Color.FromArgb(245, 246, 247, 250)),
                PopupBorder = Freeze(Color.FromArgb(40, 0, 0, 0)),
                CardBackground = Freeze(Color.FromArgb(215, 255, 255, 255)),
                CardHoverBackground = Freeze(Color.FromArgb(255, 235, 241, 249)),
                InputBackground = Freeze(Color.FromRgb(255, 255, 255)),
                InputBorder = Freeze(Color.FromArgb(52, 0, 0, 0)),
                AccentBrush = Freeze(Color.FromRgb(0, 103, 192)),
                AccentSoftBackground = Freeze(Color.FromArgb(28, 0, 103, 192)),
                AccentText = Freeze(Color.FromRgb(0, 90, 170)),
                DangerText = Freeze(Color.FromRgb(196, 43, 28)),
                WindowBackground = Freeze(Color.FromRgb(243, 245, 248)),
                ShadowColor = Color.FromArgb(55, 0, 0, 0)
            };
        }

        return new TaskbarThemePalette
        {
            IsLight = false,
            PrimaryText = Freeze(Color.FromRgb(250, 250, 250)),
            SecondaryText = Freeze(Color.FromArgb(200, 224, 228, 235)),
            Divider = Freeze(Color.FromArgb(52, 255, 255, 255)),
            HoverBackground = Freeze(Color.FromArgb(28, 255, 255, 255)),
            PressedBackground = Freeze(Color.FromArgb(18, 255, 255, 255)),
            PopupBackground = Freeze(Color.FromArgb(244, 34, 36, 42)),
            PopupBorder = Freeze(Color.FromArgb(46, 255, 255, 255)),
            CardBackground = Freeze(Color.FromArgb(30, 255, 255, 255)),
            CardHoverBackground = Freeze(Color.FromArgb(48, 255, 255, 255)),
            InputBackground = Freeze(Color.FromArgb(36, 255, 255, 255)),
            InputBorder = Freeze(Color.FromArgb(62, 255, 255, 255)),
            AccentBrush = Freeze(Color.FromRgb(96, 205, 255)),
            AccentSoftBackground = Freeze(Color.FromArgb(42, 96, 205, 255)),
            AccentText = Freeze(Color.FromRgb(138, 220, 255)),
            DangerText = Freeze(Color.FromRgb(255, 130, 120)),
            WindowBackground = Freeze(Color.FromRgb(30, 32, 38)),
            ShadowColor = Color.FromArgb(120, 0, 0, 0)
        };
    }

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
