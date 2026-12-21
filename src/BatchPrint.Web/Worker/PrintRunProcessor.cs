using BatchPrint.Web.Clients;
using BatchPrint.Web.Models;
using BatchPrint.Web.Models.Entities;
using BatchPrint.Web.Options;
using BatchPrint.Web.Repositories;

namespace BatchPrint.Web.Worker;

/// <summary>One worker pass (design section 5).</summary>
public sealed class PrintRunProcessor(
    ActiveRunState state,
    LabelPrintRunRepository runs,
    LabelPrintItemRepository items,
    LabelPrintJobRepository jobs,
    ILabelPrintApiClient api,
    ILogger<PrintRunProcessor> log)
{
    /// <summary>Returns true while the worker should come back after StatusCheckIntervalMs.</summary>
    public async Task<bool> RunPassAsync(ActiveRun run, CancellationToken ct)
    {
        var settings = run.Settings;
        (int SequenceNo, string Error)? pause = null;

        // Steps 1 + 2: ask about every outstanding job; time out the ones with no final status in time.
        var outstanding = 0;
        foreach (var job in await jobs.GetOutstandingAsync(run.RunId))
        {
            var check = await api.GetStatusAsync(job.AckId, ct);

            if (check.State is JobCheckState.Completed or JobCheckState.Failed)
            {
                var failed = check.State == JobCheckState.Failed;
                await jobs.SetStatusAsync(new(job.JobId, job.ItemId,
                    failed ? LabelPrintItemStatus.Failed : LabelPrintItemStatus.Completed,
                    PrintApiStatus: check.ApiStatus, Error: check.Error));

                if (failed && settings.PauseWhenJobFails)
                    pause ??= (job.SequenceNo, $"Failed: {check.Error}");   // jobs come lowest label first
            }
            else if (job.AgeSeconds >= settings.JobStatusTimeoutMinutes * 60)
            {
                var error = $"No final status after {settings.JobStatusTimeoutMinutes} minutes (Print API status: {check.ApiStatus ?? "no answer"}).";
                await jobs.SetStatusAsync(new(job.JobId, job.ItemId, LabelPrintItemStatus.Unknown,
                    PrintApiStatus: check.ApiStatus, Error: error));

                if (settings.PauseWhenJobTimesOut)
                    pause ??= (job.SequenceNo, error);
            }
            else
            {
                outstanding++;   // still in progress, or the GET failed: ask again next pass
            }
        }

        if (pause is { } p)
            await AutoPauseAsync(run.RunId, p.SequenceNo, p.Error);

        // Step 3: fill free slots, one at a time, while the run is Running.
        var nothingPending = false;
        while (outstanding < settings.MaxOutstandingPrintJobs && IsRunning(run.RunId))
        {
            var item = await items.GetNextPendingAsync(run.RunId);
            if (item is null)
            {
                nothingPending = true;
                break;
            }

            var slot = await jobs.StartSendAsync(item);
            if (slot is null) continue;   // the item changed meanwhile; take the next one

            var result = await api.SubmitAsync(ToRequest(settings, item), slot.IdempotencyKey, ct);
            var status = result.Outcome switch
            {
                SubmitOutcome.Accepted => LabelPrintItemStatus.Submitted,
                SubmitOutcome.NotAcknowledged => LabelPrintItemStatus.NotAcknowledged,
                _ => LabelPrintItemStatus.Failed,
            };
            await jobs.SetStatusAsync(new(slot.JobId, item.ItemId, status, result.AckId, result.ApiStatus, result.Error));

            if (status == LabelPrintItemStatus.Submitted)
            {
                outstanding++;
                continue;
            }

            log.LogWarning("Label #{SequenceNo} of run {RunId}: {Outcome}. {Error}", item.SequenceNo, run.RunId, result.Outcome, result.Error);
            var shouldPause = status == LabelPrintItemStatus.NotAcknowledged ? settings.PauseWhenNotAcknowledged : settings.PauseWhenJobFails;
            if (shouldPause)
            {
                var kind = status == LabelPrintItemStatus.NotAcknowledged ? "Not acknowledged" : "Rejected";
                await AutoPauseAsync(run.RunId, item.SequenceNo, $"{kind}: {result.Error}");
                break;
            }
        }

        // Step 4: nothing Pending, Submitting or Submitted -> Finished.
        if (nothingPending && outstanding == 0)
            await FinishIfDoneAsync(run.RunId);

        // A cancelled run leaves memory once its last job is final.
        if (outstanding == 0 && state.Current is { Status: LabelPrintRunStatus.Cancelled } cancelled && cancelled.RunId == run.RunId)
            await state.ChangeAsync(c => Task.FromResult(c == cancelled ? null : c));

        return outstanding > 0 || IsRunning(run.RunId);
    }

    private bool IsRunning(int runId) => state.Current is { Status: LabelPrintRunStatus.Running } c && c.RunId == runId;

    private Task AutoPauseAsync(int runId, int sequenceNo, string error) => state.ChangeAsync(async current =>
    {
        if (current is not { Status: LabelPrintRunStatus.Running } || current.RunId != runId) return current;
        await runs.PauseAsync(runId, PauseReason.Auto, sequenceNo, error);
        log.LogWarning("Run {RunId} paused automatically at #{SequenceNo}: {Error}", runId, sequenceNo, error);
        return current with { Status = LabelPrintRunStatus.Paused };
    });

    private Task FinishIfDoneAsync(int runId) => state.ChangeAsync(async current =>
    {
        if (current is not { Status: LabelPrintRunStatus.Running } || current.RunId != runId) return current;
        if (await items.HasUnfinishedAsync(runId)) return current;   // re-checked under the lock (a reprint may have just added work)
        await runs.FinishAsync(runId);
        return current with { Status = LabelPrintRunStatus.Finished };
    });

    private static LabelPrintJobRequest ToRequest(BatchPrintOptions settings, LabelPrintItem item) => new(
        settings.PrinterName,
        settings.Template,
        settings.Copies,
        settings.Username,
        new Dictionary<string, object?>
        {
            [nameof(LabelPrintItem.InProcessGreenTagId)] = item.InProcessGreenTagId,
            [nameof(LabelPrintItem.JobNumber)] = item.JobNumber,
            [nameof(LabelPrintItem.PartNumber)] = item.PartNumber,
            [nameof(LabelPrintItem.Section)] = item.Section,
            [nameof(LabelPrintItem.GreenTagDescription)] = item.GreenTagDescription,
            [nameof(LabelPrintItem.PICommandCenter)] = item.PICommandCenter,
        });
}
