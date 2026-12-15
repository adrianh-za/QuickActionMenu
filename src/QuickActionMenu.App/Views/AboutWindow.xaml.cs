using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;

namespace QuickActionMenu.App.Views;

/// <summary>Product name, version, links to releases and source, licence and runtime.</summary>
public sealed partial class AboutWindow : Window
{
    private readonly TaskCompletionSource _closed = new();

    internal AboutWindow(Window owner)
    {
        InitializeComponent();
        OwnedWindow.Configure(this, owner, Root, new DialogSize(460, 520));
        ProductName.Text = AppInfo.ProductName;
        VersionText.Text = $"Version {AppInfo.Version}";
        CopyrightText.Text = $"{AppInfo.Copyright}. MIT licence.";
        RuntimeText.Text = $"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSArchitecture}";
        ReleasesLink.NavigateUri = new Uri(AppInfo.ReleasesUrl);
        RepositoryLink.NavigateUri = new Uri(AppInfo.RepositoryUrl);
        IssuesLink.NavigateUri = new Uri(AppInfo.IssuesUrl);
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "QuickActionMenu-256.png");
        if (File.Exists(icon))
        {
            AppIcon.Source = new BitmapImage(new Uri(icon)) { DecodePixelWidth = 256 };
        }

        Closed += (_, _) => _closed.TrySetResult();
        Root.Loaded += (_, _) => CloseButton.Focus(FocusState.Programmatic);
        Root.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Escape)
            {
                args.Handled = true;
                Close();
            }
        };
    }

    /// <summary>Shows the window and completes when it closes.</summary>
    internal Task ShowAsync()
    {
        OwnedWindow.Show(this);
        return _closed.Task;
    }

    private void OnClose(object sender, RoutedEventArgs args) => Close();
}
