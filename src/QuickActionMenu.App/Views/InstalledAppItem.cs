using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Windows;

namespace QuickActionMenu.App.Views;

/// <summary>Keeps an icon with its app while the picker reuses list rows.</summary>
internal sealed class InstalledAppItem(InstalledApp app) : INotifyPropertyChanged
{
    private bool _iconRequested;

    public InstalledApp App => app;
    public string Name => app.Name;
    public ImageSource? Icon { get; private set; }
    public Visibility PlaceholderVisibility => Icon is null ? Visibility.Visible : Visibility.Collapsed;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal async Task LoadIconAsync(string directory, double scale)
    {
        if (_iconRequested)
        {
            return;
        }

        _iconRequested = true;
        var pixelSize = (int)Math.Ceiling(24 * scale);
        Icon = await ActionIconLoader.LoadDefaultAsync(directory, app.Id, pixelSize, ActionType.PackagedApplication, CancellationToken.None);
        if (Icon is not null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlaceholderVisibility)));
        }
    }
}
