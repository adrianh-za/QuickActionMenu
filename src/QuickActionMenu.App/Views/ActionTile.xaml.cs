using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.App.Views;

public sealed partial class ActionTile : ToggleButton
{
    private const double MissingIconOpacity = 0.45;

    private int _version;

    public ActionTile()
    {
        InitializeComponent();
    }

    internal async Task ShowActionAsync(ActionDefinition action, int iconSize, double width, double height, Task<TileIcon> icon)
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
            ActionType.Website => Symbol.World,
            _ => Symbol.Link,
        };

        var result = await icon;
        if (_version != version)
        {
            return;
        }

        if (result.Image is not null)
        {
            TileIcon.Source = result.Image;
            FallbackIcon.Visibility = Visibility.Collapsed;
        }

        if (result.IsTargetMissing)
        {
            var description = $"{action.EffectiveName} (target not found)";
            IconContent.Opacity = MissingIconOpacity;
            MissingBadge.Visibility = Visibility.Visible;
            ToolTipService.SetToolTip(this, description);
            AutomationProperties.SetName(this, description);
        }
    }

    internal void ResetIcon()
    {
        _version++;
        FallbackIcon.Visibility = Visibility.Visible;
        TileIcon.Source = null;
        IconContent.Opacity = 1;
        MissingBadge.Visibility = Visibility.Collapsed;
    }
}
