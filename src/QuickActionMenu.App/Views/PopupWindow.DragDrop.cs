using System.Text.Json;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Sorting;
using QuickActionMenu.Infrastructure;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace QuickActionMenu.App.Views;

/// <summary>Drag to rearrange tiles in manual order, and drop files, folders or links to add actions (spec QAM-008).</summary>
public sealed partial class PopupWindow
{
    private async void StartTileDrag(ActionTile tile, PointerPoint point)
    {
        var index = ActionTiles.GetElementIndex(tile);
        if (_session is not { } session || index < 0 || index >= session.Projection.Items.Length)
        {
            return;
        }

        _draggedActionId = session.Projection.Items[index].Id;
        UpdateSession(session.WithSelectedIndex(index));
        try
        {
            await tile.StartDragAsync(point);
        }
        finally
        {
            _draggedActionId = null;
        }
    }

    private void OnTileDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        if (_draggedActionId is null)
        {
            args.Cancel = true;
            return;
        }

        args.AllowedOperations = DataPackageOperation.Move;
        args.Data.RequestedOperation = DataPackageOperation.Move;
    }

    private void OnTileDropCompleted(UIElement sender, DropCompletedEventArgs args) => _draggedActionId = null;

    private void OnGridDragOver(object sender, DragEventArgs args)
    {
        args.AcceptedOperation = DataPackageOperation.None;
        if (_editing || _configuration is null || _session is not { } session)
        {
            return;
        }

        if (_draggedActionId is not null)
        {
            if (CanReorder && TileIndexAt(args) is var target and >= 0)
            {
                args.AcceptedOperation = DataPackageOperation.Move;
                args.DragUIOverride.Caption = "Move here";
                UpdateSession(session.WithSelectedIndex(target));
            }

            return;
        }

        var view = args.DataView;
        if (view.Contains(StandardDataFormats.StorageItems) || view.Contains(StandardDataFormats.WebLink)
            || view.Contains(StandardDataFormats.Uri) || view.Contains(StandardDataFormats.Text))
        {
            args.AcceptedOperation = DataPackageOperation.Link;
            args.DragUIOverride.Caption = "Add action";
        }
    }

    private async void OnGridDrop(object sender, DragEventArgs args)
    {
        if (_editing || _session is not { } session)
        {
            return;
        }

        if (_draggedActionId is { } movedId)
        {
            var target = TileIndexAt(args);
            _draggedActionId = null;
            if (CanReorder && target >= 0)
            {
                var targetId = session.Projection.Items[target].Id;
                var from = session.Projection.Items.Select(static item => item.Id).ToList().IndexOf(movedId);
                await ReorderAsync(movedId, targetId, placeAfter: from < target);
            }

            return;
        }

        // Read the dropped data before releasing the source, then edit outside the drop operation.
        var deferral = args.GetDeferral();
        List<ActionDraft> drafts;
        try
        {
            drafts = await ReadDraftsAsync(args.DataView);
        }
        finally
        {
            deferral.Complete();
        }

        foreach (var draft in drafts)
        {
            if (!await EditActionAsync(null, draft))
            {
                break;
            }
        }
    }

    private static async Task<List<ActionDraft>> ReadDraftsAsync(DataPackageView view)
    {
        var drafts = new List<ActionDraft>();
        try
        {
            if (view.Contains(StandardDataFormats.StorageItems))
            {
                foreach (var item in await view.GetStorageItemsAsync())
                {
                    if (!string.IsNullOrEmpty(item.Path))
                    {
                        drafts.Add(ActionInference.FromPath(item.Path, item is IStorageFolder));
                    }
                }
            }
            else if (view.Contains(StandardDataFormats.WebLink))
            {
                AddUri(drafts, (await view.GetWebLinkAsync()).OriginalString);
            }
            else if (view.Contains(StandardDataFormats.Uri))
            {
                AddUri(drafts, (await view.GetUriAsync()).OriginalString);
            }
            else if (view.Contains(StandardDataFormats.Text))
            {
                AddUri(drafts, await view.GetTextAsync());
            }
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            // The source withdrew or refused its data; nothing to add.
        }

        return drafts;

        static void AddUri(List<ActionDraft> drafts, string text)
        {
            if (ActionInference.FromUri(text) is { } draft)
            {
                drafts.Add(draft);
            }
        }
    }

    /// <summary>The tile under the pointer, or the last tile when past the end; -1 when there are no tiles.</summary>
    private int TileIndexAt(DragEventArgs args)
    {
        var count = _session?.Projection.Items.Length ?? 0;
        if (count == 0)
        {
            return -1;
        }

        var position = args.GetPosition(ActionTiles);
        var columns = ColumnCount;
        var column = Math.Clamp((int)(position.X / (TileLayout.MinItemWidth + TileLayout.MinColumnSpacing)), 0, columns - 1);
        var row = Math.Max(0, (int)(position.Y / (TileLayout.MinItemHeight + TileLayout.MinRowSpacing)));
        return Math.Min(row * columns + column, count - 1);
    }

    private async Task ReorderAsync(Guid movedId, Guid targetId, bool placeAfter)
    {
        string? error = null;
        ConfigurationChangedException? conflict = null;
        // A second drag can end while the first is still saving; it waits, then moves within the saved order.
        await _writeGate.WaitAsync();
        try
        {
            if (_closed || _configuration is not { } configuration)
            {
                return;
            }

            var changed = ManualArrangement.Move(configuration.Catalog, movedId, targetId, placeAfter);
            if (changed.IsEmpty)
            {
                return;
            }

            var directory = _configurationDirectory;
            var (catalog, revision) = await Task.Run(() =>
                ConfigurationDocuments.UpdateActionsAsync(directory, configuration, changed, CancellationToken.None));
            // Only a change to the actions makes this result stale. A theme save may have replaced the configuration
            // meanwhile; keep its settings and take the saved actions, or the next edit would see actions.json as changed.
            if (_closed || _configuration is not { } current || !current.HasSameActionsAs(configuration) || _session is not { } session)
            {
                return;
            }

            _configuration = current with { Catalog = catalog, ActionsRevision = revision };
            var updated = session.WithCatalog(catalog, session.Options);
            var movedIndex = updated.Projection.Items.Select(static item => item.Id).ToList().IndexOf(movedId);
            UpdateSession(updated.WithSelectedIndex(movedIndex));
        }
        catch (ConfigurationChangedException exception)
        {
            conflict = exception;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            error = exception is InvalidDataException
                ? exception.Message
                : "Could not save the new order. Check that actions.json is writable and try again.";
        }
        finally
        {
            _writeGate.Release();
        }

        if (conflict is not null)
        {
            await ReloadAfterConflictAsync(conflict);
        }
        else if (error is not null && !_closed)
        {
            _launchError = error;
            UpdateStatus();
        }
    }
}
