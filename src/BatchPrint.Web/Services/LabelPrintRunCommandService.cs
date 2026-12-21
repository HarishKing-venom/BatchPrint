using BatchPrint.Web.Models;
using BatchPrint.Web.Repositories;
using BatchPrint.Web.Worker;
using static BatchPrint.Web.Models.LabelPrintRunStatus;

namespace BatchPrint.Web.Services;

/// <summary>
/// Operator commands. Each one checks the run's status in memory, saves the change (database first,
/// then memory) and wakes the worker. A command that doesn't apply to the current status does
/// nothing, so repeating one is harmless.
/// </summary>
public sealed class LabelPrintRunCommandService(ActiveRunState state, LabelPrintRunRepository runs, PrintWorkerWakeUp wakeUp)
{
    public Task StartAsync(int runId) => ChangeAsync(runId, [Created], Running, () => runs.StartAsync(runId));

    public Task PauseAsync(int runId) => ChangeAsync(runId, [Running], Paused, () => runs.PauseAsync(runId, PauseReason.Operator, null, null));

    public Task ResumeAsync(int runId) => ChangeAsync(runId, [Paused, Finished], Running, () => runs.ResumeAsync(runId));

    /// <summary>The run stays in memory as Cancelled until its outstanding jobs are final (the worker then drops it).</summary>
    public Task CancelAsync(int runId) => ChangeAsync(runId, [Created, Running, Paused], Cancelled, () => runs.CancelAsync(runId));

    /// <summary>Closed: no open run any more, so Load data is available again.</summary>
    public Task CloseAsync(int runId) => ChangeAsync(runId, [Finished], null, () => runs.CloseAsync(runId));

    private async Task ChangeAsync(int runId, LabelPrintRunStatus[] from, LabelPrintRunStatus? to, Func<Task> save)
    {
        await state.ChangeAsync(async run =>
        {
            if (run is null || run.RunId != runId || !from.Contains(run.Status)) return run;
            await save();
            return to is { } status ? run with { Status = status } : null;
        });
        wakeUp.WakeUp();
    }
}
