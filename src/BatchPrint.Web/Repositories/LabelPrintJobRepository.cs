using BatchPrint.Web.Models;
using BatchPrint.Web.Models.Entities;
using Dapper;

namespace BatchPrint.Web.Repositories;

/// <summary>A sent job with no final status yet.</summary>
public sealed class OutstandingJob
{
    public long JobId { get; set; }
    public long ItemId { get; set; }
    public int SequenceNo { get; set; }
    public string AckId { get; set; } = "";

    /// <summary>Seconds since SubmittedAtUtc, measured by the database clock.</summary>
    public int AgeSeconds { get; set; }
}

/// <summary>The job about to be POSTed and its Idempotency-Key.</summary>
public sealed record SendSlot(long JobId, Guid IdempotencyKey);

/// <summary>A new status for a job and its item (they always change together).</summary>
public sealed record JobStatusChange(
    long JobId, long ItemId, LabelPrintItemStatus Status,
    string? AckId = null, string? PrintApiStatus = null, string? Error = null);

public sealed class LabelPrintJobRepository(SqlConnectionFactory db)
{
    /// <summary>The run's Submitted jobs, lowest label first.</summary>
    public async Task<List<OutstandingJob>> GetOutstandingAsync(int runId)
    {
        await using var connection = await db.OpenAppAsync();
        return (await connection.QueryAsync<OutstandingJob>("""
            SELECT j.JobId, j.ItemId, i.SequenceNo, j.AckId, DATEDIFF(second, j.SubmittedAtUtc, SYSUTCDATETIME()) AS AgeSeconds
            FROM dbo.LabelPrintJob j
            JOIN dbo.LabelPrintItem i ON i.ItemId = j.ItemId
            WHERE j.RunId = @RunId AND j.Status = 'Submitted'
            ORDER BY i.SequenceNo;
            """, new { RunId = runId })).AsList();
    }

    /// <summary>
    /// Saves the job and its key BEFORE the POST, in one transaction: item Pending -> Submitting, and
    /// either the same job again (item was NotAcknowledged: same key, SendCount + 1) or a new job with a
    /// new key. Returns null if the item is no longer Pending.
    /// </summary>
    public async Task<SendSlot?> StartSendAsync(LabelPrintItem item)
    {
        await using var connection = await db.OpenAppAsync();
        return await connection.QuerySingleOrDefaultAsync<SendSlot>("""
            SET NOCOUNT ON;
            SET XACT_ABORT ON;
            BEGIN TRAN;

            DECLARE @JobId bigint, @Key uniqueidentifier;

            UPDATE dbo.LabelPrintItem SET Status = 'Submitting', UpdatedAtUtc = SYSUTCDATETIME()
            WHERE ItemId = @ItemId AND Status = 'Pending';

            IF @@ROWCOUNT = 1
            BEGIN
                SELECT @JobId = j.JobId, @Key = j.IdempotencyKey
                FROM dbo.LabelPrintItem i
                JOIN dbo.LabelPrintJob j ON j.JobId = i.CurrentJobId
                WHERE i.ItemId = @ItemId AND j.Status = 'NotAcknowledged';

                IF @JobId IS NOT NULL
                    UPDATE dbo.LabelPrintJob SET Status = 'Submitting', SendCount = SendCount + 1, Error = NULL
                    WHERE JobId = @JobId;
                ELSE
                BEGIN
                    DECLARE @JobNo int = (SELECT ISNULL(MAX(JobNo), 0) + 1 FROM dbo.LabelPrintJob WHERE ItemId = @ItemId);
                    SET @Key = NEWID();

                    INSERT dbo.LabelPrintJob (RunId, ItemId, JobNo, Reason, IdempotencyKey, Status)
                    VALUES (@RunId, @ItemId, @JobNo, CASE WHEN @JobNo = 1 THEN 'Initial' ELSE 'Reprint' END, @Key, 'Submitting');

                    SET @JobId = SCOPE_IDENTITY();
                    UPDATE dbo.LabelPrintItem SET CurrentJobId = @JobId WHERE ItemId = @ItemId;
                END
            END

            COMMIT;
            SELECT @JobId AS JobId, @Key AS IdempotencyKey WHERE @JobId IS NOT NULL;
            """, new { item.RunId, item.ItemId });
    }

    /// <summary>
    /// Sets the job and its item to the same status. Failed / Unknown / NotAcknowledged also write an
    /// event line with the error.
    /// </summary>
    public async Task SetStatusAsync(JobStatusChange change)
    {
        await using var connection = await db.OpenAppAsync();
        await connection.ExecuteAsync("""
            SET XACT_ABORT ON;
            BEGIN TRAN;

            UPDATE dbo.LabelPrintJob
            SET Status = @Status,
                AckId = COALESCE(@AckId, AckId),
                PrintApiStatus = COALESCE(LEFT(@PrintApiStatus, 50), PrintApiStatus),
                Error = LEFT(@Error, 2000),
                SubmittedAtUtc = CASE WHEN @Status = 'Submitted' THEN SYSUTCDATETIME() ELSE SubmittedAtUtc END,
                CompletedAtUtc = CASE WHEN @Status IN ('Completed', 'Failed', 'Unknown') THEN SYSUTCDATETIME() END
            WHERE JobId = @JobId;

            UPDATE dbo.LabelPrintItem SET Status = @Status, UpdatedAtUtc = SYSUTCDATETIME()
            WHERE ItemId = @ItemId AND CurrentJobId = @JobId;

            IF @Status IN ('Failed', 'Unknown', 'NotAcknowledged')
                INSERT dbo.LabelPrintRunEvent (RunId, Level, SequenceNo, Message)
                SELECT RunId, CASE WHEN @Status = 'Failed' THEN 'Error' ELSE 'Warning' END, SequenceNo,
                       LEFT(CONCAT(@Status, N': ', @Error), 1000)
                FROM dbo.LabelPrintItem WHERE ItemId = @ItemId;

            COMMIT;
            """, new
        {
            change.JobId,
            change.ItemId,
            Status = change.Status.ToString(),
            change.AckId,
            change.PrintApiStatus,
            change.Error,
        });
    }
}
