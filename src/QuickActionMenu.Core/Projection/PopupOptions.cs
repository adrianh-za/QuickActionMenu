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
/// <param name="Sort">Arrangement within each group.</param>
/// <param name="FilterVisibility">Filter visibility; <see cref="FilterVisibility.Disabled"/> prevents filtering and combined search.</param>
/// <param name="FuzzyEnabled">Whether fuzzy matches are included after exact, prefix and substring matches.</param>
/// <param name="HideTabsWhenSingleGroup">Hide the tab strip when only one group exists.</param>
/// <param name="DefaultGroupId">Configured default group; falls back to the first group when missing.</param>
public sealed record PopupOptions(
    SortOptions Sort,
    FilterVisibility FilterVisibility = FilterVisibility.Always,
    bool FuzzyEnabled = true,
    bool HideTabsWhenSingleGroup = true,
    Guid? DefaultGroupId = null)
{
    public static PopupOptions Default { get; } = new(SortOptions.Default);

    public bool IsFilterEnabled => FilterVisibility != FilterVisibility.Disabled;
}
