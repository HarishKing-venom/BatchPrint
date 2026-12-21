using System.Text.Json;
using BatchPrint.Web.Models;
using BatchPrint.Web.Options;
using BatchPrint.Web.Repositories;

namespace BatchPrint.Web.Worker;

/// <param name="Settings">The run's BatchPrint settings, from its ConfigSnapshot.</param>
public sealed record ActiveRun(int RunId, LabelPrintRunStatus Status, BatchPrintOptions Settings);

/// <summary>
/// The open run, kept in memory so the worker never polls LabelPrintRun. A Cancelled run stays here
/// until its outstanding jobs are final, so no new run starts while they are still printing.
/// Every change goes through <see cref="ChangeAsync"/>: one at a time, database first, then memory.
/// </summary>
public sealed class ActiveRunState(LabelPrintRunRepository runs, PrintWorkerWakeUp wakeUp)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile ActiveRun? _current;
    private volatile bool _loaded;

    public ActiveRun? Current => _current;

    /// <summary>Runs once, on the first request after the app starts: restart recovery, then load the open run.</summary>
    public async Task EnsureLoadedAsync(CancellationToken ct)
    {
        if (_loaded) return;

        await _gate.WaitAsync(ct);
        try
        {
            if (_loaded) return;
            var run = await runs.RecoverAndGetOpenRunAsync();
            _current = run is null
                ? null
                : new ActiveRun(run.RunId, run.Status, JsonSerializer.Deserialize<BatchPrintOptions>(run.ConfigSnapshot)!);
            _loaded = true;
        }
        finally
        {
            _gate.Release();
        }

        wakeUp.WakeUp();   // let the worker check jobs that were outstanding before the restart
    }

    /// <summary>
    /// <paramref name="change"/> gets the current run, writes to the database and returns the new
    /// in-memory value (the same value to change nothing). If it throws, memory is left as it was.
    /// </summary>
    public async Task ChangeAsync(Func<ActiveRun?, Task<ActiveRun?>> change)
    {
        await _gate.WaitAsync();
        try
        {
            _current = await change(_current);
        }
        finally
        {
            _gate.Release();
        }
    }
}
