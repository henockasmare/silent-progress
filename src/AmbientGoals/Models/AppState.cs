namespace AmbientGoals.Models;

public sealed class AppState
{
    public AppSettings Settings { get; set; } = new();
    public List<GoalItem> Goals { get; set; } = [];
}
