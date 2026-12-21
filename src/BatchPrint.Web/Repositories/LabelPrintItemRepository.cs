using BatchPrint.Web.Models;
using BatchPrint.Web.Models.Entities;
using BatchPrint.Web.Models.ViewModels;
using Dapper;

namespace BatchPrint.Web.Repositories;

public sealed class LabelPrintItemRepository(SqlConnectionFactory db)
{
    /// <summary>Items a reprint may select: never ones being sent or waiting to be sent.</summary>
    private const string Reprintable = "RunId = @RunId AND Status NOT IN ('Pending', 'Submitting', 'Submitted')";

    /// <summary>The lowest-SequenceNo Pending item, or null.</summary>
    public async Task<LabelPrintItem?> GetNextPendingAsync(int runId)
    {
        await using var connection = await db.OpenAppAsync();
        return await connection.QuerySingleOrDefaultAsync<LabelPrintItem>("""
            SELECT TOP (1) * FROM dbo.LabelPrintItem
            WHERE RunId = @RunId AND Status = 'Pending'
            ORDER BY SequenceNo;
            """, new { RunId = runId });
    }

    /// <summary>Any item still Pending, Submitting or Submitted?</summary>
    public async Task<bool> HasUnfinishedAsync(int runId)
    {
        await using var connection = await db.OpenAppAsync();
        return await connection.ExecuteScalarAsync<bool>("""
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM dbo.LabelPrintItem
                WHERE RunId = @RunId AND Status IN ('Pending', 'Submitting', 'Submitted')
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """, new { RunId = runId });
    }

    /// <summary>Find label: by InProcessGreenTagId, PartNumber or JobNumber (exact match).</summary>
    public async Task<List<ItemRow>> FindAsync(int runId, string search)
    {
        await using var connection = await db.OpenAppAsync();
        return (await connection.QueryAsync<ItemRow>("""
            SELECT TOP (100) i.SequenceNo, i.InProcessGreenTagId, i.PartNumber, i.JobNumber, i.Status, j.Error, j.CompletedAtUtc AS Time
            FROM dbo.LabelPrintItem i
            LEFT JOIN dbo.LabelPrintJob j ON j.JobId = i.CurrentJobId
            WHERE i.RunId = @RunId AND (i.InProcessGreenTagId = @Id OR i.PartNumber = @Search OR i.JobNumber = @Search)
            ORDER BY i.SequenceNo;
            """, new { RunId = runId, Search = search, Id = int.TryParse(search, out var id) ? id : (int?)null })).AsList();
    }

    public async Task<ReprintCount> CountForReprintAsync(int runId, ReprintRequest request)
    {
        if (Filter(request) is not { } filter) return new ReprintCount(0, 0);

        await using var connection = await db.OpenAppAsync();
        return await connection.QuerySingleAsync<ReprintCount>($"""
            SELECT COUNT(*) AS Count, COUNT(CASE WHEN Status = 'Completed' THEN 1 END) AS AlreadyCompleted
            FROM dbo.LabelPrintItem
            WHERE {Reprintable} AND ({filter});
            """, Parameters(runId, request));
    }

    /// <summary>
    /// Selected items -> Pending (their next send is a new job with a new key). Reopens a Finished
    /// run (-> Running) when anything was selected. Returns how many items were selected.
    /// </summary>
    public async Task<int> MarkForReprintAsync(int runId, ReprintRequest request)
    {
        if (Filter(request) is not { } filter) return 0;

        await using var connection = await db.OpenAppAsync();
        return await connection.ExecuteScalarAsync<int>($"""
            SET NOCOUNT ON;
            SET XACT_ABORT ON;
            BEGIN TRAN;

            UPDATE dbo.LabelPrintItem SET Status = 'Pending', UpdatedAtUtc = SYSUTCDATETIME()
            WHERE {Reprintable} AND ({filter});

            DECLARE @Count int = @@ROWCOUNT;
            IF @Count > 0
            BEGIN
                UPDATE dbo.LabelPrintRun SET Status = 'Running', ResumedAtUtc = SYSUTCDATETIME()
                WHERE RunId = @RunId AND Status = 'Finished';

                INSERT dbo.LabelPrintRunEvent (RunId, Level, SequenceNo, Message)
                VALUES (@RunId, 'Info', COALESCE(@SequenceNo, @FromSequenceNo), CONCAT(N'Reprint ', @What, N': ', @Count, N' label(s).'));
            END

            COMMIT;
            SELECT @Count;
            """, Parameters(runId, request));
    }

    private static string? Filter(ReprintRequest request) =>
        request.SequenceNo is not null ? "SequenceNo = @SequenceNo"
        : request.FromSequenceNo is not null ? "SequenceNo >= @FromSequenceNo"
        : request.AllFailed ? "Status = 'Failed'"
        : null;

    private static object Parameters(int runId, ReprintRequest request) => new
    {
        RunId = runId,
        request.SequenceNo,
        request.FromSequenceNo,
        What = request.SequenceNo is not null ? $"label #{request.SequenceNo}"
            : request.FromSequenceNo is not null ? $"from label #{request.FromSequenceNo}"
            : "all failed labels",
    };
}
