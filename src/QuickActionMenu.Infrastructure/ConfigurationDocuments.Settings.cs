using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuickActionMenu.Core.Activation;

namespace QuickActionMenu.Infrastructure;

public static partial class ConfigurationDocuments
{
    /// <summary>Saves the editable popup settings and returns the new settings revision.</summary>
    public static async Task<string> SaveSettingsAsync(
        string directory, PopupConfiguration configuration, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (configuration.IconSizeDip is < PopupConfiguration.MinimumIconSizeDip or > PopupConfiguration.MaximumIconSizeDip)
        {
            throw new InvalidDataException($"Icon size must be between {PopupConfiguration.MinimumIconSizeDip} and {PopupConfiguration.MaximumIconSizeDip}.");
        }

        if (configuration.DoubleTapInterval < DoubleTapDetector.MinimumInterval || configuration.DoubleTapInterval > DoubleTapDetector.MaximumInterval)
        {
            throw new InvalidDataException($"Double-tap interval must be between {DoubleTapDetector.MinimumInterval.TotalMilliseconds:0} and "
                + $"{DoubleTapDetector.MaximumInterval.TotalMilliseconds:0} ms.");
        }

        var path = Path.Combine(directory, SettingsFile);
        // Coordinate app saves without keeping the document open during Windows replacement.
        await using var saveLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        var original = await ReadAtRevisionAsync(path, configuration.SettingsRevision, SettingsFile, cancellationToken).ConfigureAwait(false);
        var bytes = EditDocument(original, SettingsFile, root => ApplySettings(root, configuration));
        return await ReplaceAtRevisionAsync(path, bytes, configuration.SettingsRevision, SettingsFile, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Whether <c>actions.json</c> or <c>settings.json</c> in <paramref name="directory"/> no longer matches the revisions
    /// <paramref name="configuration"/> was loaded at, for example after a hand edit or a change synchronised from another
    /// computer. A missing or unreadable document counts as changed.
    /// </summary>
    public static async Task<bool> HasChangedOnDiskAsync(string directory, PopupConfiguration configuration, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        try
        {
            foreach (var (name, revision) in new[] { (ActionsFile, configuration.ActionsRevision), (SettingsFile, configuration.SettingsRevision) })
            {
                var bytes = await File.ReadAllBytesAsync(Path.Combine(directory, name), cancellationToken).ConfigureAwait(false);
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), revision, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>
    /// Parses a stored document, applies <paramref name="edit"/> and serialises the result. Members are matched without
    /// regard to case, so a hand-edited document holding the same member twice in different case is rejected here.
    /// </summary>
    private static byte[] EditDocument(byte[] original, string document, Action<JsonObject> edit)
    {
        try
        {
            var root = JsonNode.Parse(JsonContent(original), new JsonNodeOptions { PropertyNameCaseInsensitive = true })!.AsObject();
            edit(root);
            return JsonSerializer.SerializeToUtf8Bytes(root, JsonOptions);
        }
        catch (ArgumentException)
        {
            throw new InvalidDataException($"{document} has a field more than once, differing only in upper and lower case. "
                + "Remove the repeat by hand, then try again.");
        }
    }

    private static void ApplySettings(JsonObject root, PopupConfiguration configuration)
    {
        var options = configuration.Options;
        root["sorting"] ??= new JsonObject();
        root["sorting"]!["mode"] = JsonSerializer.SerializeToNode(options.Sort.Mode, JsonOptions);
        root["sorting"]!["nameSource"] = JsonSerializer.SerializeToNode(options.Sort.NameSource, JsonOptions);
        root["filter"] ??= new JsonObject();
        root["filter"]!["visibility"] = JsonSerializer.SerializeToNode(options.FilterVisibility, JsonOptions);
        root["filter"]!["fuzzyEnabled"] = options.FuzzyEnabled;
        root["grid"] ??= new JsonObject();
        root["grid"]!["iconSizeDip"] = configuration.IconSizeDip;
        root["appearance"] ??= new JsonObject();
        root["appearance"]!["theme"] = FormatTheme(configuration.Theme);
        RemoveRetiredSettings(root);
        root["activation"] ??= new JsonObject();
        root["activation"]!["trigger"] = configuration.Trigger?.ToString() ?? string.Empty;
        root["activation"]!["doubleTapIntervalMs"] = (int)configuration.DoubleTapInterval.TotalMilliseconds;
        root["window"] ??= new JsonObject();
        root["window"]!["monitor"] = JsonSerializer.SerializeToNode(configuration.Placement.Monitor, JsonOptions);
        root["window"]!["position"] = JsonSerializer.SerializeToNode(configuration.Placement.Position, JsonOptions);
        root["window"]!["alwaysOnTop"] = configuration.AlwaysOnTop;
        root["window"]!["showFooter"] = configuration.ShowFooter;
        root["window"]!["minimiseAfterLaunch"] = configuration.MinimiseAfterLaunch;
        root["startup"] ??= new JsonObject();
        root["startup"]!["startWithWindows"] = configuration.StartWithWindows;
    }

    /// <summary>Drops settings that earlier builds wrote and that no longer have any effect.</summary>
    private static void RemoveRetiredSettings(JsonObject root)
    {
        root.Remove("groups");
        (root["filter"] as JsonObject)?.Remove("searchAllGroups");
        (root["grid"] as JsonObject)?.Remove("columns");
        (root["window"] as JsonObject)?.Remove("minimiseWhenInactive");
        if (root["popup"] is JsonObject popup)
        {
            popup.Remove("minimiseToTray");
            popup.Remove("hideOnFocusLoss");
            if (popup.Count == 0)
            {
                root.Remove("popup");
            }
        }
    }

    private static async Task<string> ReplaceAtRevisionAsync(
        string path, byte[] bytes, string? revision, string document, CancellationToken cancellationToken)
    {
        var temporaryPath = path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllBytesAsync(temporaryPath, bytes, cancellationToken).ConfigureAwait(false);
            await ReadAtRevisionAsync(path, revision, document, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            ConfigurationBackups.CreateDaily(path, TimeProvider.System);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }

        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static async Task<byte[]> ReadAtRevisionAsync(
        string path, string? revision, string document, CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), revision, StringComparison.Ordinal))
        {
            throw ConfigurationChangedException.ForDocument(document);
        }

        return bytes;
    }

    private static ReadOnlySpan<byte> JsonContent(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith("\uFEFF"u8) ? bytes[3..] : bytes;
}
