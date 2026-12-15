using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickActionMenu.Infrastructure;

/// <summary>
/// Where <c>actions.json</c> and <c>settings.json</c> live (spec QAM-012). The machine-local folder
/// (<c>%LOCALAPPDATA%\QuickActionMenu</c>) holds <c>bootstrap.json</c>, which may point to another folder, for example a
/// synchronised cloud folder. Machine-specific state, such as the window position, always stays in the local folder.
/// </summary>
public static class ConfigurationLocation
{
    public const string BootstrapFile = "bootstrap.json";

    /// <summary>The documents that make up a configuration and are copied when the folder changes.</summary>
    public static IReadOnlyList<string> DocumentNames { get; } = ["actions.json", "settings.json"];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The default local folder.</summary>
    public static string LocalDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickActionMenu");

    /// <summary>
    /// The configuration folder named by <c>bootstrap.json</c> in <paramref name="localDirectory"/>, or the local folder
    /// itself when there is no bootstrap file or it cannot be read.
    /// </summary>
    public static string Resolve(string localDirectory)
    {
        try
        {
            var path = Path.Combine(localDirectory, BootstrapFile);
            if (File.Exists(path)
                && JsonSerializer.Deserialize<Bootstrap>(File.ReadAllBytes(path), JsonOptions) is { ConfigurationDirectory: { Length: > 0 } custom }
                && Path.IsPathFullyQualified(custom))
            {
                return Path.GetFullPath(custom);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException
            or NotSupportedException)
        {
            // An unreadable bootstrap file falls back to the local folder.
        }

        return localDirectory;
    }

    /// <summary>Whether <paramref name="directory"/> already holds any configuration document.</summary>
    public static bool HasConfiguration(string directory) =>
        DocumentNames.Any(name => File.Exists(Path.Combine(directory, name)));

    /// <summary>Whether two folder paths name the same folder.</summary>
    public static bool IsSameDirectory(string first, string second) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Switches the configuration folder. When <paramref name="copyDocuments"/> is set, the current documents are copied
    /// into the new folder first, replacing documents there (which are backed up). Otherwise the new folder's own documents
    /// are used, or starter documents are created on the next load. Choosing the local folder removes the bootstrap file.
    /// </summary>
    public static async Task ChangeAsync(string localDirectory, string currentDirectory, string newDirectory, bool copyDocuments,
        CancellationToken cancellationToken)
    {
        if (!Path.IsPathFullyQualified(newDirectory))
        {
            throw new ArgumentException("Choose a full folder path.", nameof(newDirectory));
        }

        newDirectory = Path.GetFullPath(newDirectory);
        Directory.CreateDirectory(newDirectory);
        if (copyDocuments && !IsSameDirectory(currentDirectory, newDirectory))
        {
            foreach (var name in DocumentNames)
            {
                var source = Path.Combine(currentDirectory, name);
                if (!File.Exists(source))
                {
                    continue;
                }

                var target = Path.Combine(newDirectory, name);
                ConfigurationBackups.CreateSnapshot(target, TimeProvider.System);
                var temporary = target + $".{Guid.NewGuid():N}.tmp";
                try
                {
                    File.Copy(source, temporary);
                    File.Move(temporary, target, overwrite: true);
                }
                finally
                {
                    File.Delete(temporary);
                }
            }
        }

        Directory.CreateDirectory(localDirectory);
        var bootstrap = Path.Combine(localDirectory, BootstrapFile);
        if (IsSameDirectory(localDirectory, newDirectory))
        {
            File.Delete(bootstrap);
            return;
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Bootstrap(1, newDirectory), JsonOptions);
        var temporaryBootstrap = bootstrap + $".{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllBytesAsync(temporaryBootstrap, bytes, cancellationToken).ConfigureAwait(false);
            File.Move(temporaryBootstrap, bootstrap, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryBootstrap);
        }
    }

    private sealed record Bootstrap(int SchemaVersion, string? ConfigurationDirectory);
}
