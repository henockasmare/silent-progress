namespace AmbientGoals.Models;

public sealed class AppSettings
{
    public int SettingsVersion { get; set; }
    public string Theme { get; set; } = "Dark";
    public bool AlwaysOnTop { get; set; }
    public bool StartWithWindows { get; set; }
    public bool CompactMode { get; set; }
    public double BackgroundOpacity { get; set; } = 0.14;
    public double? Left { get; set; }
    public double? Top { get; set; }
}
