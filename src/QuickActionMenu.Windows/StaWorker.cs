using System.Collections.Concurrent;
using System.Runtime.Versioning;

namespace QuickActionMenu.Windows;

/// <summary>
/// Runs work on long-lived background threads in single-threaded COM apartments. Shell extensions, such as icon handlers,
/// are often written for STA callers and can fail or misbehave when called from the multithreaded thread pool.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class StaWorker
{
    private readonly BlockingCollection<Action> _queue = [];

    public StaWorker(int threadCount, string name)
    {
        for (var index = 0; index < threadCount; index++)
        {
            var thread = new Thread(Run) { IsBackground = true, Name = name };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }
    }

    /// <summary>Queues <paramref name="work"/> and completes with its result, or its exception, once a worker has run it.</summary>
    public Task<T> RunAsync<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Add(() =>
        {
            try
            {
                completion.SetResult(work());
            }
#pragma warning disable CA1031 // Any failure belongs to the caller, who observes it through the returned task.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                completion.SetException(exception);
            }
        });
        return completion.Task;
    }

    private void Run()
    {
        foreach (var work in _queue.GetConsumingEnumerable())
        {
            work();
        }
    }
}
