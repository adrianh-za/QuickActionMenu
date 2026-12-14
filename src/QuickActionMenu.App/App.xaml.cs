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

        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickActionMenu");
        var popup = new PopupWindow(directory);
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
        popup.Activate();
        try
        {
            var configuration = await Task.Run(() => ConfigurationDocuments.LoadAsync(directory, cancellation.Token), cancellation.Token);
            popup.ShowConfiguration(configuration);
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
