using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.App.Views;

public sealed partial class ShortcutTile : ToggleButton
{
    private int _version;

    public ShortcutTile()
    {
        InitializeComponent();
    }

    internal async Task ShowActionAsync(ActionDefinition action, int iconSize, double width, double height, Task<ImageSource?> icon)
    {
        ResetIcon();
        var version = _version;
        Width = width;
        Height = height;
        Label.Text = action.EffectiveName;
        IconSlot.Width = IconSlot.Height = iconSize;
        FallbackSymbol.Symbol = action.Type switch
        {
            ActionType.Folder => Symbol.Folder,
            ActionType.File => Symbol.Document,
            ActionType.Application or ActionType.PackagedApplication => Symbol.AllApps,
            _ => Symbol.Link,
        };

        var image = await icon;
        if (_version == version && image is not null)
        {
            TileIcon.Source = image;
            FallbackIcon.Visibility = Visibility.Collapsed;
        }
    }

    internal void ResetIcon()
    {
        _version++;
        FallbackIcon.Visibility = Visibility.Visible;
        TileIcon.Source = null;
    }
}
