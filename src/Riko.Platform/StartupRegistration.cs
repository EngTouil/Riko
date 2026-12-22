using Microsoft.Win32;

namespace Riko.Platform;

/// <summary>
/// "Start with Windows" for the current user only: one value under
/// HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run. No admin rights needed.
/// You can also see and turn it off in Windows: Settings → Apps → Startup.
/// </summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Riko";

    private static bool IsDevBuild(string? exePath) =>
        exePath is not null && (exePath.Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase) ||
                                exePath.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase));

    /// <summary>Adds or removes Riko from the startup list. Returns false if Windows refused.</summary>
    public static bool Apply(bool enabled, string? exePath)
    {
        // Started from the source code (run.bat): leave the installed Riko's startup entry alone.
        if (enabled && IsDevBuild(exePath)) return true;
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (enabled && !string.IsNullOrEmpty(exePath))
                key.SetValue(ValueName, $"\"{exePath}\"");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return false;
        }
    }
}
