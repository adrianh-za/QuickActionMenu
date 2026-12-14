using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Navigation;

namespace QuickActionMenu.Core.Projection;

/// <summary>
/// Immutable presentation state of an open popup: query, projected items and selection (spec QAM-010, QAM-011).
/// Each operation returns a new session; the window publishes it on the dispatcher.
/// </summary>
public sealed record PopupSession
{
    private PopupSession(ActionCatalog catalog, PopupOptions options, string query, ActionProjectionResult projection, int selectedIndex)
    {
        Catalog = catalog;
        Options = options;
        Query = query;
        Projection = projection;
        SelectedIndex = selectedIndex;
    }

    public ActionCatalog Catalog { get; }

    public PopupOptions Options { get; }

    /// <summary>The raw filter text, retained as typed.</summary>
    public string Query { get; }

    public ActionProjectionResult Projection { get; }

    /// <summary>Index into <see cref="ActionProjectionResult.Items"/>, or -1 when nothing is selected.</summary>
    public int SelectedIndex { get; }

    /// <summary>The action Enter would execute, if any.</summary>
    public ActionDefinition? SelectedAction =>
        SelectedIndex >= 0 && SelectedIndex < Projection.Items.Length ? Projection.Items[SelectedIndex] : null;

    /// <summary>Opens the popup with an empty query and the first action selected.</summary>
    public static PopupSession Open(ActionCatalog catalog, PopupOptions options)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(options);

        return Create(catalog, options, string.Empty, preferredActionId: null);
    }

    /// <summary>Applies new filter text and selects the first match. Ignored when the filter is disabled.</summary>
    public PopupSession WithQuery(string query)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!Options.IsFilterEnabled || query == Query)
        {
            return this;
        }

        return Create(Catalog, Options, query, preferredActionId: null);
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

        return new PopupSession(Catalog, Options, Query, Projection, index);
    }

    /// <summary>
    /// Applies an externally reloaded catalog or changed options, preserving the selected action when it remains
    /// visible and otherwise selecting the first item. Never executes anything.
    /// </summary>
    public PopupSession WithCatalog(ActionCatalog catalog, PopupOptions options)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(options);

        var query = options.IsFilterEnabled ? Query : string.Empty;
        return Create(catalog, options, query, SelectedAction?.Id);
    }

    private static PopupSession Create(ActionCatalog catalog, PopupOptions options, string query, Guid? preferredActionId)
    {
        var projection = ActionProjection.Project(catalog, options, query);

        var selectedIndex = projection.Items.IsEmpty ? -1 : 0;
        if (preferredActionId is { } actionId && IndexOf(projection, actionId) is var preserved and >= 0)
        {
            selectedIndex = preserved;
        }

        return new PopupSession(catalog, options, query, projection, selectedIndex);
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
