namespace BatchPrint.Web.Models.ViewModels;

public sealed class StatusPanelViewModel
{
    public required int RunId { get; init; }
    public required LabelPrintRunStatus Status { get; init; }

    /// <summary>False once the run is no longer the open run: the page then goes back to the start screen.</summary>
    public required bool IsOpen { get; init; }

    public required int TotalItems { get; init; }
    public int Completed { get; init; }
    public int Failed { get; init; }
    public int Unknown { get; init; }
    public int NotAcknowledged { get; init; }
    public int Pending { get; init; }

    /// <summary>Sent and not finished yet (Submitting + Submitted).</summary>
    public int Outstanding { get; init; }

    public PauseReason? PausedReason { get; init; }
    public int? PausedAtSequenceNo { get; init; }
    public string? PauseError { get; init; }

    /// <summary>Load data warnings (e.g. duplicate IDs).</summary>
    public string? Warnings { get; init; }

    public ItemRow? LastCompleted { get; init; }
    public IReadOnlyList<ItemRow> Problems { get; init; } = [];

    public int Percent => TotalItems == 0 ? 0 : Completed * 100 / TotalItems;
    public int ProblemCount => Failed + Unknown + NotAcknowledged;
    public bool CanReprint => Status is LabelPrintRunStatus.Running or LabelPrintRunStatus.Paused or LabelPrintRunStatus.Finished;

    public string? Notice => Status switch
    {
        LabelPrintRunStatus.Created => $"{TotalItems:N0} labels loaded. Press Start to print them.",
        LabelPrintRunStatus.Paused => PausedReason switch
        {
            PauseReason.Auto => $"Paused automatically at label #{PausedAtSequenceNo}: {PauseError}",
            PauseReason.Restart => "Paused because the app restarted. Check the printer, then press Resume.",
            _ => "Paused by the operator.",
        } + (Outstanding > 0 ? $" Pausing… {Outstanding} still printing." : ""),
        LabelPrintRunStatus.Finished => "Every label has been sent. Check the printer, reprint anything missing, then close the run.",
        LabelPrintRunStatus.Cancelled => Outstanding > 0 ? $"Cancelling… {Outstanding} still printing." : "Run cancelled.",
        _ => null,
    };
}
