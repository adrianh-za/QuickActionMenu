using System.IO.Compression;

namespace QuickActionMenu.Infrastructure;

/// <summary>Exports and imports <c>actions.json</c> and <c>settings.json</c> as one zip file (spec QAM-012).</summary>
public static class ConfigurationArchive
{
    public const string FileExtension = ".zip";

    /// <summary>Writes the configuration documents in <paramref name="directory"/> to a zip file.</summary>
    public static async Task ExportAsync(string directory, string archivePath, CancellationToken cancellationToken)
    {
        var temporary = archivePath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var name in ConfigurationLocation.DocumentNames)
                {
                    var path = Path.Combine(directory, name);
                    if (File.Exists(path))
                    {
                        await archive.CreateEntryFromFileAsync(path, name, CompressionLevel.Optimal, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            File.Move(temporary, archivePath, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>
    /// Largest document accepted from an export. Real documents are a few kilobytes; the limit stops a crafted archive from
    /// filling the disk when it is extracted (spec §9, decompression bombs).
    /// </summary>
    public const long MaximumDocumentBytes = 16 * 1024 * 1024;

    private const string ActionsDocument = "actions.json";
    private const string SettingsDocument = "settings.json";

    /// <summary>
    /// Replaces the configuration documents in <paramref name="directory"/> with those in a zip file. The archive must
    /// hold a valid <c>actions.json</c>; its <c>settings.json</c> is optional, and without one the current settings are
    /// kept. The documents are checked by loading them before anything is replaced, and the current documents are backed
    /// up first. When replacing the second document fails, the first is put back, so the folder never holds a mix.
    /// </summary>
    /// <exception cref="InvalidDataException">The archive is not a valid configuration export.</exception>
    public static async Task ImportAsync(string archivePath, string directory, CancellationToken cancellationToken)
    {
        var staging = Directory.CreateTempSubdirectory("qam-import-");
        try
        {
            var imported = await ExtractAsync(archivePath, staging.FullName, cancellationToken).ConfigureAwait(false);
            if (!imported.Contains(ActionsDocument))
            {
                throw new InvalidDataException("The file is not a Quick Action Menu export: it has no actions.json.");
            }

            // Without settings in the export, validate against the current settings, which are kept.
            var currentSettings = Path.Combine(directory, SettingsDocument);
            if (!imported.Contains(SettingsDocument) && File.Exists(currentSettings))
            {
                File.Copy(currentSettings, Path.Combine(staging.FullName, SettingsDocument));
            }

            var loaded = await ConfigurationDocuments.LoadAsync(staging.FullName, cancellationToken).ConfigureAwait(false);
            if (loaded.Error is { } error)
            {
                throw new InvalidDataException($"The export cannot be imported. {error}");
            }

            Directory.CreateDirectory(directory);
            await ReplaceDocumentsAsync(staging.FullName, directory, imported, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            staging.Delete(recursive: true);
        }
    }

    /// <summary>Extracts the known documents, refusing oversized ones, and returns the names found.</summary>
    private static async Task<HashSet<string>> ExtractAsync(string archivePath, string staging, CancellationToken cancellationToken)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        string? oversized = null;
        try
        {
            await using var archive = await ZipFile.OpenReadAsync(archivePath, cancellationToken).ConfigureAwait(false);
            foreach (var name in ConfigurationLocation.DocumentNames)
            {
                if (archive.GetEntry(name) is not { } entry)
                {
                    continue;
                }

                if (entry.Length > MaximumDocumentBytes)
                {
                    oversized = name;
                    break;
                }

                // The declared size can lie, so count what is actually decompressed as well.
                await using var source = await entry.OpenAsync(cancellationToken).ConfigureAwait(false);
                await using var target = new FileStream(Path.Combine(staging, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > MaximumDocumentBytes)
                    {
                        oversized = name;
                        break;
                    }

                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }

                if (oversized is not null)
                {
                    break;
                }

                found.Add(name);
            }
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("The file is not a Quick Action Menu export.");
        }

        return oversized is null ? found : throw new InvalidDataException($"The export cannot be imported: its {oversized} is too large.");
    }

    /// <summary>
    /// Copies the staged documents beside their targets first, the step most likely to fail, then swaps them in. When a
    /// swap fails, documents already replaced are restored from their previous contents.
    /// </summary>
    private static async Task ReplaceDocumentsAsync(string staging, string directory, IReadOnlySet<string> names,
        CancellationToken cancellationToken)
    {
        var prepared = new List<(string Target, string Temporary, byte[]? Previous)>();
        try
        {
            foreach (var name in ConfigurationLocation.DocumentNames.Where(names.Contains))
            {
                var target = Path.Combine(directory, name);
                var temporary = target + $".{Guid.NewGuid():N}.tmp";
                var previous = File.Exists(target) ? await File.ReadAllBytesAsync(target, cancellationToken).ConfigureAwait(false) : null;
                prepared.Add((target, temporary, previous));
                File.Copy(Path.Combine(staging, name), temporary);
            }

            cancellationToken.ThrowIfCancellationRequested();
            foreach (var (target, _, _) in prepared)
            {
                ConfigurationBackups.CreateSnapshot(target, TimeProvider.System);
            }

            var replaced = new List<(string Target, byte[]? Previous)>();
            try
            {
                foreach (var (target, temporary, previous) in prepared)
                {
                    File.Move(temporary, target, overwrite: true);
                    replaced.Add((target, previous));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Restore(replaced);
                throw;
            }
        }
        finally
        {
            foreach (var (_, temporary, _) in prepared)
            {
                File.Delete(temporary);
            }
        }
    }

    private static void Restore(List<(string Target, byte[]? Previous)> replaced)
    {
        foreach (var (target, previous) in replaced)
        {
            try
            {
                if (previous is null)
                {
                    File.Delete(target);
                }
                else
                {
                    File.WriteAllBytes(target, previous);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The snapshot taken before the swap still holds the previous document.
            }
        }
    }
}
