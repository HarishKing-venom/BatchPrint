namespace BatchPrint.Web.Models.ViewModels;

/// <summary>One label in the problems list or the Find label results.</summary>
public sealed class ItemRow
{
    public int SequenceNo { get; set; }
    public int InProcessGreenTagId { get; set; }
    public string? PartNumber { get; set; }
    public string? JobNumber { get; set; }
    public LabelPrintItemStatus Status { get; set; }
    public string? Error { get; set; }

    /// <summary>Read as UTC; the query service converts it to Ui:TimeZone.</summary>
    public DateTime? Time { get; set; }

    /// <summary>Labels being sent or waiting to be sent are never reprinted.</summary>
    public bool CanReprint => Status is not (LabelPrintItemStatus.Pending or LabelPrintItemStatus.Submitting or LabelPrintItemStatus.Submitted);
}

public sealed record ItemTableViewModel(int RunId, bool CanReprint, IReadOnlyList<ItemRow> Rows, string? Query);
