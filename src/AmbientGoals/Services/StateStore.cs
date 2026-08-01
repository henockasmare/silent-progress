using System.IO;
using System.Text.Json;
using AmbientGoals.Models;

namespace AmbientGoals.Services;

public sealed class StateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string AppDirectory { get; }
    public string StatePath { get; }

    public StateStore()
    {
        AppDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "AmbientGoals");
        StatePath = Path.Combine(AppDirectory, "state.json");
    }

    public AppState Load()
    {
        Directory.CreateDirectory(AppDirectory);

        if (!File.Exists(StatePath))
        {
            return CreateDefaultState();
        }

        try
        {
            var json = File.ReadAllText(StatePath);
            var state = JsonSerializer.Deserialize<AppState>(json, JsonOptions);
            if (state is null)
            {
                return CreateDefaultState();
            }

            state.Settings ??= new AppSettings();
            state.Goals ??= [];
            if (state.Settings.SettingsVersion < 1)
            {
                state.Settings.AlwaysOnTop = false;
                state.Settings.SettingsVersion = 1;
            }

            if (state.Settings.SettingsVersion < 2)
            {
                state.Settings.BackgroundOpacity = 0.14;
                state.Settings.SettingsVersion = 2;
            }

            if (IsLegacySeedState(state.Goals))
            {
                state.Goals.Clear();
            }

            return state;
        }
        catch
        {
            return CreateDefaultState();
        }
    }

    public void Save(AppState state)
    {
        Directory.CreateDirectory(AppDirectory);
        var json = JsonSerializer.Serialize(state, JsonOptions);
        File.WriteAllText(StatePath, json);
    }

    private static AppState CreateDefaultState()
    {
        return new AppState
        {
            Settings = new AppSettings(),
            Goals = []
        };
    }

    private static bool IsLegacySeedState(IReadOnlyCollection<GoalItem> goals)
    {
        if (goals.Count is 0 or > 2)
        {
            return false;
        }

        var titles = goals.Select(goal => goal.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return titles.Contains("Choose today's quiet win")
            || titles.Contains("Move one important thing forward");
    }
}
