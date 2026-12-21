namespace BatchPrint.Web.Worker;

/// <summary>A one-slot signal that wakes the worker loop (Start, Resume, Cancel, Reprint, app start).</summary>
public sealed class PrintWorkerWakeUp
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void WakeUp()
    {
        try { _signal.Release(); }
        catch (SemaphoreFullException) { /* already signalled */ }
    }

    public Task WaitAsync(CancellationToken ct) => _signal.WaitAsync(ct);

    public Task WaitAsync(TimeSpan timeout, CancellationToken ct) => _signal.WaitAsync(timeout, ct);
}
