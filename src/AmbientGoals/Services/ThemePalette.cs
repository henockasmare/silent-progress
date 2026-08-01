using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using MediaColorConverter = System.Windows.Media.ColorConverter;

namespace AmbientGoals.Services;

public sealed class ThemePalette
{
    public required MediaBrush WindowBackground { get; init; }
    public required MediaBrush PanelBackground { get; init; }
    public required MediaBrush CardBackground { get; init; }
    public required MediaBrush Border { get; init; }
    public required MediaBrush Text { get; init; }
    public required MediaBrush Muted { get; init; }
    public required MediaBrush Accent { get; init; }
    public required MediaBrush Track { get; init; }
    public required MediaBrush Button { get; init; }

    public static ThemePalette FromName(string name)
    {
        return string.Equals(name, "Light", StringComparison.OrdinalIgnoreCase)
            ? new ThemePalette
            {
                WindowBackground = MediaBrushes.Transparent,
                PanelBackground = Brush("#FFFFFFFF"),
                CardBackground = Brush("#00FFFFFF"),
                Border = Brush("#52000000"),
                Text = Brush("#FF050505"),
                Muted = Brush("#B3000000"),
                Accent = Brush("#FF050505"),
                Track = Brush("#26000000"),
                Button = Brush("#16000000")
            }
            : new ThemePalette
            {
                WindowBackground = MediaBrushes.Transparent,
                PanelBackground = Brush("#FF000000"),
                CardBackground = Brush("#00FFFFFF"),
                Border = Brush("#52FFFFFF"),
                Text = Brush("#FFFFFFFF"),
                Muted = Brush("#B3FFFFFF"),
                Accent = Brush("#FFFFFFFF"),
                Track = Brush("#24FFFFFF"),
                Button = Brush("#18FFFFFF")
            };
    }

    private static SolidColorBrush Brush(string value)
    {
        var brush = new SolidColorBrush((MediaColor)MediaColorConverter.ConvertFromString(value));
        brush.Freeze();
        return brush;
    }
}
