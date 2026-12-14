using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Core.Sorting;

/// <summary>
/// Arrangement mode, applied independently within each group (spec QAM-009).
/// </summary>
public enum SortMode
{
    Manual,
    Ascending,
    Descending,
}

/// <summary>
/// Which name automatic sorting uses as its primary key.
/// </summary>
public enum SortNameSource
{
    /// <summary>The effective (custom, falling back to original) display name.</summary>
    Display,

    /// <summary>The original name.</summary>
    Original,
}

/// <param name="Mode">Arrangement mode.</param>
/// <param name="NameSource">Primary name used for automatic sorting.</param>
public sealed record SortOptions(SortMode Mode = SortMode.Manual, SortNameSource NameSource = SortNameSource.Display)
{
    public static SortOptions Default { get; } = new();
}

/// <summary>
/// Orders actions within a group. Never mutates <see cref="ActionDefinition.ManualOrder"/>, so switching from an
/// automatic mode back to <see cref="SortMode.Manual"/> restores the manual arrangement.
/// </summary>
public static class ActionOrdering
{
    /// <summary>
    /// Returns a comparer implementing the configured arrangement.
    /// Manual: manual order, then ID. Automatic: selected name (reversed when descending), then
    /// effective name, original name and ID as ascending tie-breakers.
    /// </summary>
    public static IComparer<ActionDefinition> CreateComparer(SortOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Mode == SortMode.Manual ? ManualComparer.Instance : new AutomaticComparer(options);
    }

    public static IEnumerable<ActionDefinition> Order(IEnumerable<ActionDefinition> actions, SortOptions options)
    {
        ArgumentNullException.ThrowIfNull(actions);
        return actions.Order(CreateComparer(options));
    }

    private sealed class ManualComparer : IComparer<ActionDefinition>
    {
        public static ManualComparer Instance { get; } = new();

        public int Compare(ActionDefinition? x, ActionDefinition? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            var result = x.ManualOrder.CompareTo(y.ManualOrder);
            return result != 0 ? result : x.Id.CompareTo(y.Id);
        }
    }

    private sealed class AutomaticComparer(SortOptions options) : IComparer<ActionDefinition>
    {
        public int Compare(ActionDefinition? x, ActionDefinition? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            var names = NaturalStringComparer.Instance;

            var primary = options.NameSource == SortNameSource.Original
                ? names.Compare(x.OriginalName, y.OriginalName)
                : names.Compare(x.EffectiveName, y.EffectiveName);

            if (primary != 0)
            {
                return options.Mode == SortMode.Descending ? -primary : primary;
            }

            var result = names.Compare(x.EffectiveName, y.EffectiveName);
            if (result != 0)
            {
                return result;
            }

            result = names.Compare(x.OriginalName, y.OriginalName);
            return result != 0 ? result : x.Id.CompareTo(y.Id);
        }
    }
}
