namespace BatchPrint.Web.Models.Entities;

public sealed class LabelPrintRun
{
    public int RunId { get; set; }
    public LabelPrintRunStatus Status { get; set; }
    public string ConfigSnapshot { get; set; } = "";
    public string? CheckResults { get; set; }
    public int TotalItems { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? PausedAtUtc { get; set; }
    public DateTime? ResumedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public PauseReason? PausedReason { get; set; }
    public int? PausedAtSequenceNo { get; set; }
    public string? PauseError { get; set; }
}
