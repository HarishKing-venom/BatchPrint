namespace BatchPrint.Web.Clients;

/// <summary>
/// POST body. Data keys are the query's output names, which should match the BarTender template fields.
/// Shape assumed until the Print API team confirms it.
/// </summary>
public sealed record LabelPrintJobRequest(string Printer, string Template, int Copies, string Username, IReadOnlyDictionary<string, object?> Data);

public sealed record LabelPrintJobSubmitResponse(string? AckId, string? Status, string? StatusUrl);

public sealed record LabelPrintJobStatusResponse(string? Status, string? Error);

public enum SubmitOutcome
{
    /// <summary>Got an ackId: the job exists at the Print API.</summary>
    Accepted,
    /// <summary>No ackId (timeout, connection error, 5xx, 429, 2xx without ackId). Resume resends with the same key.</summary>
    NotAcknowledged,
    /// <summary>Any other 4xx: the Print API refused the job.</summary>
    Rejected,
}

public sealed record LabelPrintSubmitResult(SubmitOutcome Outcome, string? AckId, string? ApiStatus, string? Error);

public enum JobCheckState { InProgress, Completed, Failed, NoAnswer }

public sealed record LabelPrintStatusResult(JobCheckState State, string? ApiStatus, string? Error);
