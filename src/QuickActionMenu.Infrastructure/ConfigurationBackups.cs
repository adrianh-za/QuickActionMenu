using System.Globalization;

namespace QuickActionMenu.Infrastructure;

/// <summary>
/// Daily backups of the configuration documents (spec §6.5). Before the first change of a day, the current document is
/// copied to <c>backups/&lt;name&gt;.&lt;yyyyMMdd&gt;.json</c> beside it, so each backup holds the state from before that
/// day's edits. The newest <see cref="RetainedPerDocument"/> backups of each document are kept.
/// </summary>
public static class ConfigurationBackups
{
    public const string FolderName = "backups";
    public const int RetainedPerDocument = 14;

    private const string DateFormat = "yyyyMMdd";

    /// <summary>The backups folder for a configuration folder.</summary>
    public static string GetFolder(string configurationDirectory) => Path.Combine(configurationDirectory, FolderName);

    /// <summary>
    /// Backs up <paramref name="documentPath"/> unless today's backup exists, then prunes old backups. Does nothing when
    /// the document does not exist yet. Backup failures never block saving, so I/O errors are ignored.
    /// </summary>
    public static void CreateDaily(string documentPath, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        try
        {
            if (!File.Exists(documentPath))
            {
                return;
            }

            var folder = GetFolder(Path.GetDirectoryName(documentPath)!);
            var name = Path.GetFileNameWithoutExtension(documentPath);
            var today = timeProvider.GetLocalNow().ToString(DateFormat, CultureInfo.InvariantCulture);
            var backup = Path.Combine(folder, $"{name}.{today}.json");
            if (!File.Exists(backup))
            {
                Directory.CreateDirectory(folder);
                File.Copy(documentPath, backup);
            }

            Prune(folder, name);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A missing backup must not stop the user's change being saved.
        }
    }

    /// <summary>Backs up a document now, named with the time, for example before an import replaces it.</summary>
    public static void CreateSnapshot(string documentPath, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (!File.Exists(documentPath))
        {
            return;
        }

        var folder = GetFolder(Path.GetDirectoryName(documentPath)!);
        var name = Path.GetFileNameWithoutExtension(documentPath);
        var stamp = timeProvider.GetLocalNow().ToString(DateFormat + "-HHmmss", CultureInfo.InvariantCulture);
        Directory.CreateDirectory(folder);
        File.Copy(documentPath, Path.Combine(folder, $"{name}.{stamp}.json"), overwrite: true);
        Prune(folder, name);
    }

    /// <summary>Backups of one document, newest first.</summary>
    public static IReadOnlyList<string> List(string configurationDirectory, string documentName)
    {
        var folder = GetFolder(configurationDirectory);
        var name = Path.GetFileNameWithoutExtension(documentName);
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, $"{name}.*.json").Order(StringComparer.OrdinalIgnoreCase).Reverse()]
            : [];
    }

    private static void Prune(string folder, string name)
    {
        // Date-stamped names sort chronologically.
        foreach (var expired in List(Path.GetDirectoryName(folder)!, name).Skip(RetainedPerDocument))
        {
            File.Delete(expired);
        }
    }
}
