namespace BatchPrint.Web.Models;

/// <summary>Exactly one of: one label, every label from #N, or every Failed label.</summary>
public sealed class ReprintRequest
{
    public int? SequenceNo { get; set; }
    public int? FromSequenceNo { get; set; }
    public bool AllFailed { get; set; }
}

/// <summary>For the confirm prompt: "Reprint 1,769 labels? 0 already completed".</summary>
public sealed record ReprintCount(int Count, int AlreadyCompleted);
