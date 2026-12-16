using System.Collections.Immutable;

namespace QuickActionMenu.Core.Actions;

/// <summary>
/// Converts the comma-separated alias text edited by the user to and from <see cref="ActionDefinition.Aliases"/>.
/// </summary>
public static class ActionAliases
{
    private const char Separator = ',';

    /// <summary>
    /// Splits text at commas, trims each name and drops empty names and case-insensitive repeats, keeping the first
    /// spelling of each.
    /// </summary>
    public static ImmutableArray<string> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return [.. text.Split(Separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Joins aliases for editing, the inverse of <see cref="Parse"/>.</summary>
    public static string Format(ImmutableArray<string> aliases) =>
        aliases.IsDefaultOrEmpty ? string.Empty : string.Join(Separator + " ", aliases);
}
