namespace BatchPrint.Web.Clients;

/// <summary>The Print API (our proxy in front of BarTender Cloud). Kept behind an interface so it can be replaced if the API changes.</summary>
public interface ILabelPrintApiClient
{
    Task<LabelPrintSubmitResult> SubmitAsync(LabelPrintJobRequest job, Guid idempotencyKey, CancellationToken ct);

    Task<LabelPrintStatusResult> GetStatusAsync(string ackId, CancellationToken ct);
}
