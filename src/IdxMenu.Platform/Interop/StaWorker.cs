using System.Collections.Concurrent;

namespace IdxMenu.Platform.Interop;

/// <summary>
/// A single background STA thread that executes queued work. Shell COM objects (shortcuts, icons,
/// AppsFolder enumeration) must be used from an STA thread; doing it here keeps the UI responsive.
/// </summary>
public sealed class StaWorker : IDisposable
{
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _thread;

    public StaWorker(string name)
    {
        _thread = new Thread(Run) { IsBackground = true, Name = name, Priority = ThreadPriority.BelowNormal };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public Task<T> Invoke<T>(Func<T> work, CancellationToken cancellationToken = default)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (cancellationToken.IsCancellationRequested)
        {
            tcs.SetCanceled(cancellationToken);
            return tcs.Task;
        }
        try
        {
            _queue.Add(() =>
            {
                if (cancellationToken.IsCancellationRequested) { tcs.TrySetCanceled(cancellationToken); return; }
                try { tcs.TrySetResult(work()); }
                catch (Exception ex) { tcs.TrySetException(ex); }
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException or OperationCanceledException)
        {
            tcs.TrySetCanceled(cancellationToken);
        }
        return tcs.Task;
    }

    private void Run()
    {
        try
        {
            foreach (var action in _queue.GetConsumingEnumerable()) action();
        }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
    }
}
