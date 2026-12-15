using System.Text.Json;
using QuickActionMenu.Core.Placement;

namespace QuickActionMenu.Infrastructure;

/// <summary>
/// Remembers where the launcher was in <c>window-state.json</c>. Displays differ between PCs, so this file always lives in
/// the machine-local folder, never in a shared configuration folder.
/// </summary>
public static class WindowStateStore
{
    public const string FileName = "window-state.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>The saved placement, or <see langword="null"/> when there is none or it cannot be read.</summary>
    public static async Task<SavedPlacement?> LoadAsync(string localDirectory, CancellationToken cancellationToken)
    {
        try
        {
            var path = Path.Combine(localDirectory, FileName);
            if (!File.Exists(path))
            {
                return null;
            }

            var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<WindowState>(bytes, JsonOptions) is { DisplayId.Length: > 0 } state
                ? new SavedPlacement(state.DisplayId, state.OffsetX, state.OffsetY, state.Width, state.Height)
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Saves the placement. Failures are ignored: the launcher then opens at its default place.</summary>
    public static async Task SaveAsync(string localDirectory, SavedPlacement placement, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(placement);
        var path = Path.Combine(localDirectory, FileName);
        var temporary = path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(localDirectory);
            var state = new WindowState(1, placement.DisplayId, placement.OffsetX, placement.OffsetY, placement.Width, placement.Height);
            await File.WriteAllBytesAsync(temporary, JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions), cancellationToken)
                .ConfigureAwait(false);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Not worth interrupting the user for.
        }
        finally
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Best effort.
            }
        }
    }

    private sealed record WindowState(int SchemaVersion, string DisplayId, int OffsetX, int OffsetY, int Width, int Height);
}
