using Microsoft.UI.Xaml;
using QuickActionMenu.App.Views;
using QuickActionMenu.Infrastructure;
using QuickActionMenu.Windows;

namespace QuickActionMenu.App;

public partial class App : Application
{
    // Per-session name: a second launch signals the running instance instead of starting another (spec QAM-016).
    private const string SummonSignalName = @"Local\QuickActionMenu.Summon";

    private PopupWindow? _popup;

    // Process-lifetime handles, released when the launcher window closes.
    private static EventWaitHandle? s_summonSignal;
    private static RegisteredWaitHandle? s_summonWait;

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    /// <summary>
    /// Keeps the launcher running after an unexpected error in an event handler, rather than vanishing from the notification
    /// area with the global shortcut. The exception text is not shown, as it can hold paths or command arguments.
    /// </summary>
    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        if (args.Exception is OutOfMemoryException or InsufficientExecutionStackException)
        {
            return;
        }

        args.Handled = true;
        _popup?.ShowUnexpectedError();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        var summonSignal = new EventWaitHandle(false, EventResetMode.AutoReset, SummonSignalName, out var createdNew);
        if (!createdNew)
        {
            NativeWindow.AllowAnyProcessToTakeForeground();
            summonSignal.Set();
            summonSignal.Dispose();
            Exit();
            return;
        }

        s_summonSignal = summonSignal;

        // Started by the Run entry at sign-in: stay in the notification area until summoned.
        var background = StartupRegistration.IsBackgroundStart(Environment.GetCommandLineArgs().Skip(1));
        var localDirectory = ConfigurationLocation.LocalDirectory;
        var directory = ConfigurationLocation.Resolve(localDirectory);
        var popup = new PopupWindow(localDirectory, directory);
        _popup = popup;
        s_summonWait = ThreadPool.RegisterWaitForSingleObject(summonSignal,
            (_, _) => popup.DispatcherQueue.TryEnqueue(popup.Summon), null, Timeout.Infinite, executeOnlyOnce: false);
        using var cancellation = new CancellationTokenSource();
        void CancelLoad(object sender, WindowEventArgs eventArgs) => cancellation.Cancel();

        popup.Closed += CancelLoad;
        popup.Closed += (_, _) =>
        {
            s_summonWait?.Unregister(null);
            s_summonSignal?.Dispose();
        };
        try
        {
            var placement = Task.Run(() => WindowStateStore.LoadAsync(localDirectory, cancellation.Token), cancellation.Token);
            var configuration = await Task.Run(() => ConfigurationDocuments.LoadAsync(directory, localDirectory, cancellation.Token),
                cancellation.Token);
            popup.ShowConfiguration(configuration, await placement);
            // Without a tray icon or global shortcut, a hidden launcher could not be reached, so show it anyway.
            if (!background || !popup.KeepsRunningWhenHidden)
            {
                popup.ShowLauncher();
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // The popup was closed while loading.
        }
        finally
        {
            popup.Closed -= CancelLoad;
        }
    }
}
