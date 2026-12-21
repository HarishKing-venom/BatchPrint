namespace BatchPrint.Web.Models.Entities;

/// <summary>
/// One label. The six source columns are named after the query's output names; those names are
/// also the field names sent to the Print API.
/// </summary>
public sealed class LabelPrintItem
{
    public long ItemId { get; set; }
    public int RunId { get; set; }
    public int SequenceNo { get; set; }

    public int InProcessGreenTagId { get; set; }
    public string? JobNumber { get; set; }
    public string? PartNumber { get; set; }
    public string? Section { get; set; }
    public string? GreenTagDescription { get; set; }
    public string? PICommandCenter { get; set; }

    public LabelPrintItemStatus Status { get; set; }
    public long? CurrentJobId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
