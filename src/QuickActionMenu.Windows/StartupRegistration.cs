using Microsoft.Win32;

namespace QuickActionMenu.Windows;

/// <summary>
/// Start with Windows for the unpackaged app (spec QAM-016): a value under
/// <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c> that starts the executable with <see cref="BackgroundArgument"/>.
/// Only the app's own value is touched.
/// </summary>
public sealed class StartupRegistration(string keyPath = StartupRegistration.RunKeyPath, string valueName = StartupRegistration.DefaultValueName)
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string DefaultValueName = "QuickActionMenu";

    /// <summary>Starts the app minimised to the notification area, without showing the launcher.</summary>
    public const string BackgroundArgument = "--background";

    /// <summary>The command line registered for <paramref name="executablePath"/>.</summary>
    public static string CommandFor(string executablePath) => $"\"{executablePath}\" {BackgroundArgument}";

    /// <summary>Whether Windows will start the app at sign-in, from any path.</summary>
    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath);
        return key?.GetValue(valueName) is string { Length: > 0 };
    }

    /// <summary>
    /// Registers or removes start at sign-in. Registering also refreshes a stale path after the app moved or was upgraded.
    /// </summary>
    public void Apply(bool enabled, string executablePath, bool preserveOtherExecutable = false)
    {
        using var key = enabled
            ? Registry.CurrentUser.CreateSubKey(keyPath, writable: true)
            : Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
        if (key is null)
        {
            return;
        }

        var command = CommandFor(executablePath);
        var existing = key.GetValue(valueName) as string;
        if (preserveOtherExecutable && !string.IsNullOrEmpty(existing)
            && !string.Equals(existing, command, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (enabled)
        {
            if (!string.Equals(existing, command, StringComparison.Ordinal))
            {
                key.SetValue(valueName, command, RegistryValueKind.String);
            }
        }
        else
        {
            key.DeleteValue(valueName, throwOnMissingValue: false);
        }
    }

    /// <summary>Whether the process was started by the Run entry, or otherwise asked to start in the background.</summary>
    public static bool IsBackgroundStart(IEnumerable<string> arguments) =>
        arguments.Any(static argument => string.Equals(argument, BackgroundArgument, StringComparison.OrdinalIgnoreCase)
            || string.Equals(argument, "/background", StringComparison.OrdinalIgnoreCase));
}
