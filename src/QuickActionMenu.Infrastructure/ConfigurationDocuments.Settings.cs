using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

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

        var path = Path.Combine(directory, SettingsFile);
        // Coordinate app saves without keeping the document open during Windows replacement.
        await using var saveLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        var original = await ReadAtRevisionAsync(path, configuration.SettingsRevision, "Settings", cancellationToken).ConfigureAwait(false);

        var root = JsonNode.Parse(JsonContent(original),
            new JsonNodeOptions { PropertyNameCaseInsensitive = true })!.AsObject();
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

        var bytes = JsonSerializer.SerializeToUtf8Bytes(root, JsonOptions);
        return await ReplaceAtRevisionAsync(path, bytes, configuration.SettingsRevision, "Settings", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Drops settings that earlier builds wrote and that no longer have any effect.</summary>
    private static void RemoveRetiredSettings(JsonObject root)
    {
        root.Remove("groups");
        (root["filter"] as JsonObject)?.Remove("searchAllGroups");
        (root["grid"] as JsonObject)?.Remove("columns");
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
            throw new InvalidDataException($"{document} changed on disk. Reopen Quick Action Menu before applying changes.");
        }

        return bytes;
    }

    private static ReadOnlySpan<byte> JsonContent(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith("\uFEFF"u8) ? bytes[3..] : bytes;
}
