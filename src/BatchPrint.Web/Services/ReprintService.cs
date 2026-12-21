using BatchPrint.Web.Models;
using BatchPrint.Web.Repositories;
using BatchPrint.Web.Worker;

namespace BatchPrint.Web.Services;

public sealed class ReprintService(ActiveRunState state, LabelPrintItemRepository items, PrintWorkerWakeUp wakeUp)
{
    /// <summary>For the confirm prompt: how many labels would be reprinted, and how many of them already completed.</summary>
    public Task<ReprintCount> CountAsync(int runId, ReprintRequest request) => items.CountForReprintAsync(runId, request);

    /// <summary>One label, every label from #N, or every Failed label -> Pending. Allowed while Running, Paused or Finished; reopens a Finished run.</summary>
    public async Task ReprintAsync(int runId, ReprintRequest request)
    {
        await state.ChangeAsync(async run =>
        {
            if (run is null || run.RunId != runId
                || run.Status is not (LabelPrintRunStatus.Running or LabelPrintRunStatus.Paused or LabelPrintRunStatus.Finished))
                return run;

            var count = await items.MarkForReprintAsync(runId, request);
            return count > 0 && run.Status == LabelPrintRunStatus.Finished ? run with { Status = LabelPrintRunStatus.Running } : run;
        });
        wakeUp.WakeUp();
    }
}
