using Microsoft.Win32;
using Windows.ApplicationModel;

namespace AmbientGoals.Services;

public sealed class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "Silent Progress";
    private const string LegacyAppName = "AmbientGoals";
    private const string StartupTaskId = "SilentProgressStartup";

    public async Task<bool> IsEnabledAsync()
    {
        return IsPackaged()
            ? await GetPackagedEnabledAsync()
            : IsRegistryEnabled();
    }

    public async Task<bool> SetEnabledAsync(bool enabled)
    {
        if (IsPackaged())
        {
            return await SetPackagedEnabledAsync(enabled);
        }

        try
        {
            SetRegistryEnabled(enabled);
        }
        catch
        {
            // Re-read the registry below so the UI reflects the actual state.
        }

        return IsRegistryEnabled();
    }

    private static bool IsPackaged()
    {
        try
        {
            return Package.Current is not null;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> GetPackagedEnabledAsync()
    {
        try
        {
            var startupTask = await StartupTask.GetAsync(StartupTaskId);
            return IsEnabledState(startupTask.State);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> SetPackagedEnabledAsync(bool enabled)
    {
        try
        {
            var startupTask = await StartupTask.GetAsync(StartupTaskId);

            if (enabled)
            {
                var resultingState = await startupTask.RequestEnableAsync();
                return IsEnabledState(resultingState);
            }

            startupTask.Disable();
            return IsEnabledState(startupTask.State);
        }
        catch
        {
            return await GetPackagedEnabledAsync();
        }
    }

    private static bool IsEnabledState(StartupTaskState state)
    {
        return state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
    }

    private static bool IsRegistryEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
        return HasValue(key, AppName) || HasValue(key, LegacyAppName);
    }

    private static void SetRegistryEnabled(bool enabled)
    {
        if (enabled)
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
            key.SetValue(AppName, $"\"{Environment.ProcessPath}\"");
            key.DeleteValue(LegacyAppName, false);
            return;
        }

        using var existingKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
        existingKey?.DeleteValue(AppName, false);
        existingKey?.DeleteValue(LegacyAppName, false);
    }

    private static bool HasValue(RegistryKey? key, string name)
    {
        return key?.GetValue(name) is string value && !string.IsNullOrWhiteSpace(value);
    }
}
