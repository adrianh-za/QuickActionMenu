using System.Text.Json;
using System.Text.Json.Nodes;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;

namespace QuickActionMenu.Infrastructure;

public static partial class ConfigurationDocuments
{
    /// <summary>Saves one new or edited action and returns the updated catalog and its revision.</summary>
    public static async Task<(ActionCatalog Catalog, string Revision)> SaveActionAsync(
        string directory, PopupConfiguration configuration, ActionDefinition action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(action);
        var actions = configuration.Catalog.Actions;
        var existing = actions.FirstOrDefault(candidate => candidate.Id == action.Id);
        var index = existing is null ? -1 : actions.IndexOf(existing);
        if (index < 0)
        {
            var highestOrder = actions.Select(candidate => candidate.ManualOrder).DefaultIfEmpty(-1).Max();
            if (highestOrder == int.MaxValue)
            {
                throw new InvalidDataException("No manual order values are available for a new action.");
            }

            action = action with { ManualOrder = highestOrder + 1, Cell = null };
        }

        var catalog = new ActionCatalog(index < 0 ? actions.Add(action) : actions.SetItem(index, action));
        var revision = await WriteActionsAsync(directory, configuration, catalog, [action], cancellationToken).ConfigureAwait(false);
        return (catalog, revision);
    }

    /// <summary>
    /// Saves edits to existing actions, for example a drag-and-drop reorder, and returns the updated catalog and its
    /// revision. Only changed fields are written, so unrelated hand edits in the document are kept.
    /// </summary>
    public static async Task<(ActionCatalog Catalog, string Revision)> UpdateActionsAsync(
        string directory, PopupConfiguration configuration, IReadOnlyCollection<ActionDefinition> updated,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(updated);
        var byId = updated.ToDictionary(static action => action.Id);
        if (byId.Count != updated.Count || byId.Keys.Any(id => configuration.Catalog.Actions.All(action => action.Id != id)))
        {
            throw new InvalidDataException("Only existing actions can be updated.");
        }

        var catalog = new ActionCatalog(configuration.Catalog.Actions.Select(action => byId.GetValueOrDefault(action.Id, action)));
        var revision = await WriteActionsAsync(directory, configuration, catalog, updated, cancellationToken).ConfigureAwait(false);
        return (catalog, revision);
    }

    /// <summary>Deletes one action and returns the updated catalog and its revision.</summary>
    public static async Task<(ActionCatalog Catalog, string Revision)> DeleteActionAsync(
        string directory, PopupConfiguration configuration, Guid actionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var actions = configuration.Catalog.Actions;
        var index = actions.Select(static action => action.Id).ToList().IndexOf(actionId);
        if (index < 0)
        {
            throw new InvalidDataException("The action no longer exists.");
        }

        var catalog = new ActionCatalog(actions.RemoveAt(index));
        var revision = await WriteActionsAsync(directory, configuration, catalog, [], cancellationToken, removedIndex: index)
            .ConfigureAwait(false);
        return (catalog, revision);
    }

    private static async Task<string> WriteActionsAsync(string directory, PopupConfiguration configuration, ActionCatalog catalog,
        IEnumerable<ActionDefinition> written, CancellationToken cancellationToken, int removedIndex = -1)
    {
        var issues = CatalogValidator.Validate(catalog);
        if (!issues.IsEmpty)
        {
            throw new InvalidDataException($"The action could not be saved ({issues[0].Kind}).");
        }

        var path = Path.Combine(directory, ActionsFile);
        await using var saveLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        var original = await ReadAtRevisionAsync(path, configuration.ActionsRevision, ActionsFile, cancellationToken).ConfigureAwait(false);
        var bytes = EditDocument(original, ActionsFile, root => ApplyActions(root, configuration, written, removedIndex));
        return await ReplaceAtRevisionAsync(path, bytes, configuration.ActionsRevision, ActionsFile, cancellationToken)
            .ConfigureAwait(false);
    }

    private static void ApplyActions(JsonObject root, PopupConfiguration configuration, IEnumerable<ActionDefinition> written, int removedIndex)
    {
        var entries = root["actions"]!.AsArray();
        // Groups and the per-action enabled flag were retired; drop what earlier builds wrote.
        root.Remove("groups");
        foreach (var stored in entries)
        {
            (stored as JsonObject)?.Remove("groupId");
            (stored as JsonObject)?.Remove("enabled");
        }

        if (removedIndex >= 0)
        {
            entries.RemoveAt(removedIndex);
        }

        var previousActions = configuration.Catalog.Actions;
        var indexById = previousActions.Select(static (action, index) => (action.Id, index))
            .DistinctBy(static pair => pair.Id).ToDictionary(static pair => pair.Id, static pair => pair.index);
        foreach (var action in written)
        {
            var entry = JsonSerializer.SerializeToNode(action, JsonOptions)!.AsObject();
            var index = indexById.GetValueOrDefault(action.Id, -1);
            if (index < 0)
            {
                entries.Add(entry);
            }
            else
            {
                var previous = JsonSerializer.SerializeToNode(previousActions[index], JsonOptions)!.AsObject();
                ApplyChangedFields(entries[index]!.AsObject(), previous, entry);
            }
        }
    }

    private static void ApplyChangedFields(JsonObject stored, JsonObject previous, JsonObject updated)
    {
        foreach (var (name, value) in updated)
        {
            if (JsonNode.DeepEquals(previous[name], value))
            {
                continue;
            }

            if (stored[name] is JsonObject storedObject && previous[name] is JsonObject previousObject && value is JsonObject updatedObject)
            {
                ApplyChangedFields(storedObject, previousObject, updatedObject);
            }
            else
            {
                stored[name] = value?.DeepClone();
            }
        }
    }
}
