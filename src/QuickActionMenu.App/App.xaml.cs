using Microsoft.UI.Xaml;
using QuickActionMenu.App.Views;

namespace QuickActionMenu.App;

/// <summary>
/// WinUI 3 application entry point. Skeleton only: composition root, single instance,
/// tray and hidden popup initialisation will be added in later milestones.
/// </summary>
public partial class App : Application
{
    private Window? _placeholderWindow;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // TODO(QAM-001/QAM-015/QAM-016): replace with hidden pre-initialised popup, tray icon and single-instance handling.
        _placeholderWindow = new PopupWindow();
        _placeholderWindow.Activate();
    }
}
