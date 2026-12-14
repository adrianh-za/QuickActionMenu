using QuickActionMenu.Core.Sorting;

namespace QuickActionMenu.Core.Projection;

/// <summary>
/// Filter textbox visibility (spec QAM-010).
/// </summary>
public enum FilterVisibility
{
    Always,
    RevealOnTyping,
    Disabled,
}

/// <summary>
/// Settings that shape how the popup presents a catalog.
/// </summary>
/// <param name="Sort">Arrangement of the actions.</param>
/// <param name="FilterVisibility">Filter visibility; <see cref="FilterVisibility.Disabled"/> prevents filtering.</param>
/// <param name="FuzzyEnabled">Whether fuzzy matches are included after exact, prefix and substring matches.</param>
public sealed record PopupOptions(
    SortOptions Sort,
    FilterVisibility FilterVisibility = FilterVisibility.Always,
    bool FuzzyEnabled = true)
{
    public static PopupOptions Default { get; } = new(SortOptions.Default);

    public bool IsFilterEnabled => FilterVisibility != FilterVisibility.Disabled;
}
