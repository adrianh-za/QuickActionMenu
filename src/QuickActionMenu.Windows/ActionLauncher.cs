using System.ComponentModel;
using System.Diagnostics;
using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Windows;

/// <summary>Starts a target selected by the user. Call on a worker thread as shell and path resolution can block.</summary>
public static class ActionLauncher
{
    public static string? Launch(ActionDefinition action, string configurationDirectory)
    {
        ArgumentNullException.ThrowIfNull(action);

        try
        {
            if (action.Type == ActionType.PackagedApplication)
            {
                if (action.LaunchOptions.RunAsAdministrator || !action.Arguments.IsEmpty
                    || !string.IsNullOrWhiteSpace(action.WorkingDirectory))
                {
                    return "Windows app actions cannot use elevation, arguments or a working directory.";
                }

                InstalledApps.Launch(action.Target, action.LaunchOptions.WindowState switch
                {
                    LaunchWindowState.Minimized => 2,
                    LaunchWindowState.Maximized => 3,
                    _ => 1,
                });
            }
            else
            {
                using var process = Process.Start(CreateStartInfo(action, configurationDirectory));
            }

            return null;
        }
        catch (InvalidDataException exception)
        {
            return exception.Message;
        }
        catch (Win32Exception exception)
        {
            return exception.NativeErrorCode switch
            {
                2 or 3 => "Windows could not find the target or its associated application.",
                5 => "Windows denied access to the target.",
                1155 => "Windows has no application associated with this target.",
                _ => "Windows could not open the selected action.",
            };
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or InvalidOperationException
            or NotSupportedException or UnauthorizedAccessException)
        {
            return "The selected action could not be opened. Check its target and launch options.";
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> when a local file-system target no longer exists. URI and website targets are
    /// never reported as missing. Call on a worker thread as path probing can block on slow or offline drives.
    /// </summary>
    public static bool IsTargetMissing(ActionDefinition action, string configurationDirectory)
    {
        ArgumentNullException.ThrowIfNull(action);

        try
        {
            return action.Type switch
            {
                ActionType.Application or ActionType.Shortcut or ActionType.File
                    => !File.Exists(ResolvePath(action.Target, configurationDirectory)),
                ActionType.Folder => !Directory.Exists(ResolvePath(action.Target, configurationDirectory)),
                _ => false,
            };
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // A target that cannot even be resolved to a path cannot exist on disk.
            return true;
        }
    }

    internal static ProcessStartInfo CreateStartInfo(ActionDefinition action, string configurationDirectory)
    {
        if (action.LaunchOptions.RunAsAdministrator)
        {
            throw new InvalidDataException("This action requests elevation, which is not supported yet.");
        }

        var useShell = action.Type != ActionType.Application;
        var target = action.Type switch
        {
            ActionType.Application => ResolveExecutable(action.Target, configurationDirectory),
            ActionType.Shortcut => ResolveShortcut(action.Target, configurationDirectory),
            ActionType.File or ActionType.Folder => ResolvePath(action.Target, configurationDirectory),
            ActionType.Website => ValidateUri(action.Target, webOnly: true),
            ActionType.Uri => ValidateUri(action.Target, webOnly: false),
            _ => throw new InvalidDataException("This action type is not supported yet."),
        };

        if (useShell && !action.Arguments.IsEmpty)
        {
            throw new InvalidDataException("Only application actions support arguments.");
        }

        if ((action.Type == ActionType.File && !File.Exists(target))
            || (action.Type == ActionType.Folder && !Directory.Exists(target)))
        {
            throw new InvalidDataException("The file or folder does not exist or is unavailable.");
        }

        var start = new ProcessStartInfo(target)
        {
            UseShellExecute = useShell,
            WindowStyle = action.LaunchOptions.WindowState switch
            {
                LaunchWindowState.Minimized => ProcessWindowStyle.Minimized,
                LaunchWindowState.Maximized => ProcessWindowStyle.Maximized,
                _ => ProcessWindowStyle.Normal,
            },
        };

        if (!string.IsNullOrWhiteSpace(action.WorkingDirectory))
        {
            start.WorkingDirectory = ResolvePath(action.WorkingDirectory, configurationDirectory);
            if (!Directory.Exists(start.WorkingDirectory))
            {
                throw new InvalidDataException("The working directory does not exist or is unavailable.");
            }
        }

        foreach (var argument in action.Arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    private static string ResolveExecutable(string target, string directory)
    {
        var path = ResolvePath(target, directory);
        if (!string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
        {
            throw new InvalidDataException("The application target must be an available .exe file.");
        }

        return path;
    }

    private static string ResolvePath(string target, string directory) =>
        Path.GetFullPath(Environment.ExpandEnvironmentVariables(target), directory);

    private static string ResolveShortcut(string target, string directory)
    {
        var path = ResolvePath(target, directory);
        if (!string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
        {
            throw new InvalidDataException("The Windows shortcut must be an available .lnk file.");
        }

        return path;
    }

    private static string ValidateUri(string target, bool webOnly)
    {
        if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) || uri.IsFile
            || !target.StartsWith(uri.Scheme + ":", StringComparison.OrdinalIgnoreCase)
            || (webOnly && uri.Scheme is not ("http" or "https")))
        {
            throw new InvalidDataException(webOnly
                ? "The website target must be an absolute HTTP or HTTPS URL."
                : "The target must use a registered URI protocol.");
        }

        return target;
    }
}
