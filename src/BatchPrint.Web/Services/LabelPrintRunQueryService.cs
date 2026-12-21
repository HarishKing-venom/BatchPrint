using BatchPrint.Web.Models;
using BatchPrint.Web.Models.ViewModels;
using BatchPrint.Web.Options;
using BatchPrint.Web.Repositories;
using BatchPrint.Web.Worker;
using Microsoft.Extensions.Options;

namespace BatchPrint.Web.Services;

public sealed class LabelPrintRunQueryService(
    ActiveRunState state,
    LabelPrintRunRepository runs,
    LabelPrintItemRepository items,
    IOptionsMonitor<UiOptions> ui)
{
    private const int MaxProblemsShown = 200;

    /// <summary>The page: start screen (no open run) or run screen, plus Find label results when searched.</summary>
    public async Task<IndexViewModel> GetIndexAsync(string? query)
    {
        var model = new IndexViewModel { RefreshMs = ui.CurrentValue.StatusPanelRefreshMs };
        if (state.Current is not { } current) return model;

        model.Run = await GetStatusPanelAsync(current.RunId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            model.Query = query.Trim();
            model.FindResults = ToLocal(await items.FindAsync(current.RunId, model.Query));
        }
        return model;
    }

    public async Task<StatusPanelViewModel?> GetStatusPanelAsync(int runId)
    {
        if (await runs.GetStatusPanelAsync(runId, MaxProblemsShown) is not { } data) return null;

        int Count(LabelPrintItemStatus status) => data.Counts.GetValueOrDefault(status);
        var run = data.Run;

        return new StatusPanelViewModel
        {
            RunId = run.RunId,
            Status = run.Status,
            IsOpen = state.Current?.RunId == runId,
            TotalItems = run.TotalItems,
            Completed = Count(LabelPrintItemStatus.Completed),
            Failed = Count(LabelPrintItemStatus.Failed),
            Unknown = Count(LabelPrintItemStatus.Unknown),
            NotAcknowledged = Count(LabelPrintItemStatus.NotAcknowledged),
            Pending = Count(LabelPrintItemStatus.Pending),
            Outstanding = Count(LabelPrintItemStatus.Submitting) + Count(LabelPrintItemStatus.Submitted),
            PausedReason = run.PausedReason,
            PausedAtSequenceNo = run.PausedAtSequenceNo,
            PauseError = run.PauseError,
            Warnings = run.CheckResults,
            LastCompleted = data.LastCompleted is null ? null : ToLocal([data.LastCompleted])[0],
            Problems = ToLocal(data.Problems),
        };
    }

    private IReadOnlyList<ItemRow> ToLocal(IReadOnlyList<ItemRow> rows)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(ui.CurrentValue.TimeZone);
        foreach (var row in rows)
        {
            if (row.Time is { } utc)
                row.Time = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
        }
        return rows;
    }
}
