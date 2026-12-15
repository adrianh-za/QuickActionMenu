using Microsoft.UI.Xaml.Media;

namespace QuickActionMenu.App.Views;

/// <summary>The loaded image for an action tile and whether its local target has gone missing.</summary>
internal sealed record TileIcon(ImageSource? Image, bool IsTargetMissing);
