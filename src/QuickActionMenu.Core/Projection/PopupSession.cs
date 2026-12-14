using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Navigation;

namespace QuickActionMenu.Core.Projection;

/// <summary>
/// Immutable presentation state of an open popup: active group, query, search scope, projected items and
/// selection (spec QAM-010, QAM-011, QAM-017, §4.3). Each operation returns a new session; the WinUI view model
/// publishes it on the dispatcher.
/// </summary>
public sealed record PopupSession
{
    private PopupSession(
        ActionCatalog catalog,
        PopupOptions options,
        string query,
        bool searchAllGroups,
        ActionProjectionResult projection,
        int selectedIndex)
    {
        Catalog = catalog;
        Options = options;
        Query = query;
        SearchAllGroups = searchAllGroups;
        Projection = projection;
        SelectedIndex = selectedIndex;
    }

    public ActionCatalog Catalog { get; }

    public PopupOptions Options { get; }

    /// <summary>The raw filter text, retained as typed.</summary>
    public string Query { get; }

    /// <summary>The All groups checkbox preference; retained even while the filter is disabled.</summary>
    public bool SearchAllGroups { get; }

    public ActionProjectionResult Projection { get; }

    /// <summary>Index into <see cref="ActionProjectionResult.Items"/>, or -1 when nothing is selected.</summary>
    public int SelectedIndex { get; }

    public Guid? ActiveGroupId => Projection.ActiveGroupId;

    public bool IsCombinedSearch => Projection.IsCombinedSearch;

    public bool ShowTabs => Projection.ShowTabs;

    /// <summary>Whether Alt+digit and Ctrl+Tab group navigation is available (inactive while tabs are hidden by combined search).</summary>
    public bool CanSwitchGroups => !IsCombinedSearch && Catalog.Groups.Length > 1;

    /// <summary>The action Enter would execute, if any.</summary>
    public ActionDefinition? SelectedAction =>
        SelectedIndex >= 0 && SelectedIndex < Projection.Items.Length ? Projection.Items[SelectedIndex] : null;

    /// <summary>
    /// Opens the popup with an empty query on the preferred group (falling back to the default, then first group).
    /// </summary>
    /// <param name="catalog">Current catalog snapshot.</param>
    /// <param name="options">Presentation options.</param>
    /// <param name="preferredGroupId">Remembered last group, if remembering is enabled.</param>
    /// <param name="searchAllGroups">Remembered All groups preference.</param>
    public static PopupSession Open(ActionCatalog catalog, PopupOptions options, Guid? preferredGroupId, bool searchAllGroups)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(options);

        return Create(catalog, options, preferredGroupId, string.Empty, searchAllGroups, preferredActionId: null);
    }

    /// <summary>Applies new filter text and selects the first match. Ignored when the filter is disabled.</summary>
    public PopupSession WithQuery(string query)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!Options.IsFilterEnabled || query == Query)
        {
            return this;
        }

        return Create(Catalog, Options, ActiveGroupId, query, SearchAllGroups, preferredActionId: null);
    }

    /// <summary>Changes the search scope, preserving the query, and selects the first match.</summary>
    public PopupSession WithSearchAllGroups(bool searchAllGroups)
    {
        if (searchAllGroups == SearchAllGroups)
        {
            return this;
        }

        return Create(Catalog, Options, ActiveGroupId, Query, searchAllGroups, preferredActionId: null);
    }

    /// <summary>Activates a group (tab click). Ignored during combined search or for unknown groups.</summary>
    public PopupSession SelectGroup(Guid groupId)
    {
        if (IsCombinedSearch || groupId == ActiveGroupId || Catalog.FindGroup(groupId) is null)
        {
            return this;
        }

        return Create(Catalog, Options, groupId, Query, SearchAllGroups, preferredActionId: null);
    }

    /// <summary>
    /// Activates the group at a one-based tab position (Alt+1 to Alt+9). Ignored when out of range or while
    /// group switching is unavailable.
    /// </summary>
    public PopupSession SelectGroupByNumber(int number)
    {
        if (!CanSwitchGroups || number < 1 || number > 9 || number > Catalog.Groups.Length)
        {
            return this;
        }

        return SelectGroup(Catalog.Groups[number - 1].Id);
    }

    /// <summary>Moves to the next (positive) or previous (negative) group with wrapping (Ctrl+Tab / Ctrl+Shift+Tab).</summary>
    public PopupSession CycleGroup(int delta)
    {
        if (!CanSwitchGroups || delta == 0 || ActiveGroupId is not { } activeGroupId)
        {
            return this;
        }

        var count = Catalog.Groups.Length;
        var index = Catalog.GetGroupIndex(activeGroupId);
        var next = ((index + delta) % count + count) % count;
        return SelectGroup(Catalog.Groups[next].Id);
    }

    /// <summary>Moves the selection through the grid.</summary>
    /// <param name="direction">Requested movement.</param>
    /// <param name="columns">Actual column count after layout.</param>
    /// <param name="pageRows">Visible rows, used for Page Up/Page Down.</param>
    public PopupSession Navigate(GridDirection direction, int columns, int pageRows = 1)
    {
        var index = GridNavigator.Move(SelectedIndex, direction, Projection.Items.Length, columns, pageRows);
        return WithSelectedIndex(index);
    }

    /// <summary>Selects an item directly, for example on mouse hover. Out-of-range indexes are ignored.</summary>
    public PopupSession WithSelectedIndex(int index)
    {
        if (index == SelectedIndex || index < -1 || index >= Projection.Items.Length)
        {
            return this;
        }

        return new PopupSession(Catalog, Options, Query, SearchAllGroups, Projection, index);
    }

    /// <summary>
    /// Applies an externally reloaded catalog or changed options, preserving the active group and selected action
    /// when they remain valid and otherwise falling back deterministically. Never executes anything.
    /// </summary>
    public PopupSession WithCatalog(ActionCatalog catalog, PopupOptions options)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(options);

        var query = options.IsFilterEnabled ? Query : string.Empty;
        return Create(catalog, options, ActiveGroupId, query, SearchAllGroups, SelectedAction?.Id);
    }

    private static PopupSession Create(
        ActionCatalog catalog,
        PopupOptions options,
        Guid? activeGroupId,
        string query,
        bool searchAllGroups,
        Guid? preferredActionId)
    {
        var projection = ActionProjection.Project(catalog, options, activeGroupId, query, searchAllGroups);

        var selectedIndex = projection.Items.IsEmpty ? -1 : 0;
        if (preferredActionId is { } actionId)
        {
            var preserved = IndexOf(projection, actionId);
            if (preserved >= 0)
            {
                selectedIndex = preserved;
            }
        }

        return new PopupSession(catalog, options, query, searchAllGroups, projection, selectedIndex);
    }

    private static int IndexOf(ActionProjectionResult projection, Guid actionId)
    {
        for (var i = 0; i < projection.Items.Length; i++)
        {
            if (projection.Items[i].Id == actionId)
            {
                return i;
            }
        }

        return -1;
    }
}
