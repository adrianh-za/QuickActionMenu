using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Activation;
using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Projection;
using QuickActionMenu.Core.Sorting;

namespace QuickActionMenu.Infrastructure;

/// <summary>Colour theme choice; persisted as <c>auto</c>, <c>light</c> or <c>dark</c>.</summary>
public enum ThemePreference
{
    /// <summary>Follow the Windows app colour mode, including live changes.</summary>
    Auto,
    Light,
    Dark,
}

public sealed record PopupConfiguration(ActionCatalog Catalog, PopupOptions Options, string? Error)
{
    public static PopupConfiguration Default { get; } = new(ActionCatalog.Empty, PopupOptions.Default, null);

    public const int DefaultIconSizeDip = 48;
    public const int MinimumIconSizeDip = 16;
    public const int MaximumIconSizeDip = 128;

    public string? SettingsRevision { get; init; }
    public string? ActionsRevision { get; init; }
    public int IconSizeDip { get; init; } = DefaultIconSizeDip;

    /// <summary>Colour theme of the launcher and its windows.</summary>
    public ThemePreference Theme { get; init; } = ThemePreference.Auto;

    /// <summary>Global trigger that brings the launcher to the front; <see langword="null"/> when disabled.</summary>
    public ActivationTrigger? Trigger { get; init; } = ActivationTrigger.Default;

    /// <summary>
    /// Whether <paramref name="other"/> holds the same <c>actions.json</c> snapshot. Settings may differ: a theme or
    /// settings save replaces the configuration object without touching the actions, so object identity is not a
    /// test for stale actions.
    /// </summary>
    public bool HasSameActionsAs(PopupConfiguration other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ReferenceEquals(Catalog, other.Catalog) && string.Equals(ActionsRevision, other.ActionsRevision, StringComparison.Ordinal);
    }
}

/// <summary>Reads the local popup configuration and creates missing starter documents.</summary>
public static partial class ConfigurationDocuments
{
    private const string ActionsFile = "actions.json";
    private const string SettingsFile = "settings.json";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict,
        RespectNullableAnnotations = true,
        IgnoreReadOnlyProperties = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static async Task<PopupConfiguration> LoadAsync(string directory, CancellationToken cancellationToken)
    {
        var document = ActionsFile;
        try
        {
            Directory.CreateDirectory(directory);
            var actionsBytes = await ReadAsync(directory, document, """
                {
                  "schemaVersion": 2,
                  "actions": []
                }
                """, cancellationToken).ConfigureAwait(false);
            var actions = Deserialize<ActionsDocument>(actionsBytes);

            if (actions.SchemaVersion != 2)
            {
                throw new InvalidDataException("Expected actions schema version 2.");
            }

            if (actions.Actions.Any(action => action is null || action.Id == Guid.Empty || action.Arguments.Any(argument => argument is null)))
            {
                throw new InvalidDataException("Each action needs a valid ID and complete fields.");
            }

            // Grouped builds allowed the same cell in different groups; release repeats instead of rejecting the catalog.
            var catalog = new ActionCatalog(actions.Actions).WithoutDuplicateCells();
            var issues = CatalogValidator.Validate(catalog);
            if (!issues.IsEmpty)
            {
                var issue = issues[0];
                throw new InvalidDataException(issue.SubjectId is { } id ? $"{issue.Kind} ({id})." : $"{issue.Kind}.");
            }

            document = SettingsFile;
            var settingsBytes = await ReadAsync(directory, document, """
                {
                  "schemaVersion": 1,
                  "sorting": { "mode": "manual", "nameSource": "display" },
                  "filter": { "visibility": "always", "fuzzyEnabled": true },
                  "grid": { "iconSizeDip": 48 },
                  "appearance": { "theme": "auto" }
                }
                """, cancellationToken).ConfigureAwait(false);
            var settings = Deserialize<SettingsDocument>(settingsBytes);

            if (settings.SchemaVersion != 1)
            {
                throw new InvalidDataException("Expected settings schema version 1.");
            }

            var options = new PopupOptions(settings.Sorting, settings.Filter.Visibility, settings.Filter.FuzzyEnabled);
            return new PopupConfiguration(catalog, options, null)
            {
                IconSizeDip = Math.Clamp(settings.Grid.IconSizeDip, PopupConfiguration.MinimumIconSizeDip, PopupConfiguration.MaximumIconSizeDip),
                Theme = ParseTheme(settings.Appearance.Theme),
                // An unreadable trigger disables activation rather than failing the whole configuration.
                Trigger = ActivationTrigger.TryParse(settings.Activation.Trigger, out var trigger) ? trigger : null,
                SettingsRevision = Convert.ToHexString(SHA256.HashData(settingsBytes)),
                ActionsRevision = Convert.ToHexString(SHA256.HashData(actionsBytes)),
            };
        }
        catch (JsonException exception)
        {
            // JSON exception messages can contain configuration values.
            return Failed(document, $"Check JSON syntax and field types near line {exception.LineNumber.GetValueOrDefault() + 1}.");
        }
        catch (InvalidDataException exception)
        {
            return Failed(document, exception.Message);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(document, "The local configuration could not be read or created.");
        }
    }

    /// <summary>Unknown or missing values follow Windows; <c>system</c> is accepted as an alias of <c>auto</c>.</summary>
    private static ThemePreference ParseTheme(string? text) => text?.Trim().ToUpperInvariant() switch
    {
        "LIGHT" => ThemePreference.Light,
        "DARK" => ThemePreference.Dark,
        _ => ThemePreference.Auto,
    };

    private static string FormatTheme(ThemePreference theme) => theme switch
    {
        ThemePreference.Light => "light",
        ThemePreference.Dark => "dark",
        _ => "auto",
    };

    private static PopupConfiguration Failed(string document, string message) =>
        PopupConfiguration.Default with { Error = $"{document}: {message}" };

    private static T Deserialize<T>(byte[] content) where T : class =>
        JsonSerializer.Deserialize<T>(JsonContent(content), JsonOptions) ?? throw new InvalidDataException("Expected a JSON object.");

    private static async Task<byte[]> ReadAsync(string directory, string name, string starter, CancellationToken cancellationToken)
    {
        var path = Path.Combine(directory, name);
        if (!File.Exists(path))
        {
            var temporaryPath = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
            try
            {
                await File.WriteAllTextAsync(temporaryPath, starter, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporaryPath, path);
            }
            catch (IOException) when (File.Exists(path))
            {
                // Another instance created the starter first.
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }

        return await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Unknown members, such as the groups of earlier builds, are ignored.</summary>
    private sealed record ActionsDocument
    {
        public required int SchemaVersion { get; init; }
        public required ActionDefinition[] Actions { get; init; }
    }

    private sealed record SettingsDocument
    {
        public required int SchemaVersion { get; init; }
        public SortOptions Sorting { get; init; } = SortOptions.Default;
        public FilterSettings Filter { get; init; } = new();
        public GridSettings Grid { get; init; } = new();
        public AppearanceSettings Appearance { get; init; } = new();
        public ActivationSettings Activation { get; init; } = new();
    }

    private sealed record FilterSettings(FilterVisibility Visibility = FilterVisibility.Always, bool FuzzyEnabled = true);

    private sealed record GridSettings(int IconSizeDip = PopupConfiguration.DefaultIconSizeDip);

    private sealed record AppearanceSettings(string? Theme = "auto");

    /// <summary>An empty or null trigger disables global activation.</summary>
    private sealed record ActivationSettings(string? Trigger = "Alt+Alt");
}
