using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace QuickActionMenu.App.Views;

/// <summary>The launcher's root panel; exposes the pointer cursor so the borderless window can show resize cursors.</summary>
public sealed partial class LauncherRoot : Grid
{
    private InputSystemCursorShape? _cursor;

    /// <summary>Shows a system cursor over the panel, or the default cursor when <see langword="null"/>.</summary>
    internal void SetCursor(InputSystemCursorShape? shape)
    {
        if (_cursor == shape)
        {
            return;
        }

        _cursor = shape;
        ProtectedCursor = shape is { } value ? InputSystemCursor.Create(value) : null;
    }
}
