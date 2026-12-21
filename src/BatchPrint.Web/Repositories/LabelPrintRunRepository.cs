using System.Data;
using System.Text.Json;
using BatchPrint.Web.Models;
using BatchPrint.Web.Models.Entities;
using BatchPrint.Web.Models.ViewModels;
using BatchPrint.Web.Options;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BatchPrint.Web.Repositories;

public sealed record StatusPanelData(
    LabelPrintRun Run,
    IReadOnlyDictionary<LabelPrintItemStatus, int> Counts,
    ItemRow? LastCompleted,
    IReadOnlyList<ItemRow> Problems);

/// <summary>
/// Run status changes. Each one is a single transaction that also writes its LabelPrintRunEvent line.
/// Callers go through ActiveRunState.ChangeAsync, which checks the current status first.
/// </summary>
public sealed class LabelPrintRunRepository(SqlConnectionFactory db)
{
    private const string AddEvent =
        "INSERT dbo.LabelPrintRunEvent (RunId, Level, SequenceNo, Message) VALUES (@RunId, @Level, @SequenceNo, LEFT(@Message, 1000));";

    /// <summary>
    /// Restart recovery, then the open run (null if none): Running -> Paused (reason Restart),
    /// Submitting -> NotAcknowledged (Resume resends them with the same key).
    /// </summary>
    public async Task<LabelPrintRun?> RecoverAndGetOpenRunAsync()
    {
        await using var connection = await db.OpenAppAsync();
        return await connection.QuerySingleOrDefaultAsync<LabelPrintRun>("""
            SET NOCOUNT ON;
            SET XACT_ABORT ON;
            BEGIN TRAN;

            DECLARE @RunId int = (SELECT RunId FROM dbo.LabelPrintRun WITH (UPDLOCK) WHERE ActiveKey = 0);

            UPDATE dbo.LabelPrintRun
            SET Status = 'Paused', PausedAtUtc = SYSUTCDATETIME(), PausedReason = 'Restart', PausedAtSequenceNo = NULL, PauseError = NULL
            WHERE RunId = @RunId AND Status = 'Running';

            IF @@ROWCOUNT = 1
                INSERT dbo.LabelPrintRunEvent (RunId, Level, Message) VALUES (@RunId, 'Warning', N'App restarted: run paused.');

            UPDATE dbo.LabelPrintJob
            SET Status = 'NotAcknowledged', Error = N'App restarted while this job was being sent.'
            WHERE RunId = @RunId AND Status = 'Submitting';

            UPDATE dbo.LabelPrintItem
            SET Status = 'NotAcknowledged', UpdatedAtUtc = SYSUTCDATETIME()
            WHERE RunId = @RunId AND Status = 'Submitting';

            COMMIT;

            SELECT * FROM dbo.LabelPrintRun WHERE RunId = @RunId;
            """);
    }

    /// <summary>Inserts the run (Created), bulk-copies its items and writes the event, in one transaction.</summary>
    public async Task<int> CreateWithItemsAsync(BatchPrintOptions settings, string? checkResults, IReadOnlyList<LabelPrintItem> items)
    {
        await using var connection = await db.OpenAppAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        var runId = await connection.ExecuteScalarAsync<int>("""
            INSERT dbo.LabelPrintRun (Status, ConfigSnapshot, CheckResults, TotalItems)
            OUTPUT INSERTED.RunId
            VALUES ('Created', @ConfigSnapshot, @CheckResults, @TotalItems);
            """,
            new { ConfigSnapshot = JsonSerializer.Serialize(settings), CheckResults = checkResults, TotalItems = items.Count },
            transaction);

        var table = new DataTable();
        table.Columns.Add(nameof(LabelPrintItem.RunId), typeof(int));
        table.Columns.Add(nameof(LabelPrintItem.SequenceNo), typeof(int));
        table.Columns.Add(nameof(LabelPrintItem.InProcessGreenTagId), typeof(int));
        table.Columns.Add(nameof(LabelPrintItem.JobNumber), typeof(string));
        table.Columns.Add(nameof(LabelPrintItem.PartNumber), typeof(string));
        table.Columns.Add(nameof(LabelPrintItem.Section), typeof(string));
        table.Columns.Add(nameof(LabelPrintItem.GreenTagDescription), typeof(string));
        table.Columns.Add(nameof(LabelPrintItem.PICommandCenter), typeof(string));
        table.Columns.Add(nameof(LabelPrintItem.Status), typeof(string));
        foreach (var item in items)
        {
            table.Rows.Add(runId, item.SequenceNo, item.InProcessGreenTagId,
                Db(item.JobNumber), Db(item.PartNumber), Db(item.Section), Db(item.GreenTagDescription), Db(item.PICommandCenter),
                nameof(LabelPrintItemStatus.Pending));
        }

        // CheckConstraints: keeps the foreign keys trusted, and the login needs no ALTER permission.
        using (var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, transaction))
        {
            bulk.DestinationTableName = "dbo.LabelPrintItem";
            bulk.BulkCopyTimeout = 300;
            foreach (DataColumn column in table.Columns)
                bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);
            await bulk.WriteToServerAsync(table);
        }

        await connection.ExecuteAsync(AddEvent,
            new { RunId = runId, Level = "Info", SequenceNo = (int?)null, Message = $"Loaded {items.Count} labels." },
            transaction);

        await transaction.CommitAsync();
        return runId;

        static object Db(string? value) => (object?)value ?? DBNull.Value;
    }

    public Task StartAsync(int runId) => ExecuteAsync("""
        UPDATE dbo.LabelPrintRun SET Status = 'Running', StartedAtUtc = SYSUTCDATETIME()
        WHERE RunId = @RunId AND Status = 'Created';
        """, runId, "Info", "Started.");

    public Task PauseAsync(int runId, PauseReason reason, int? sequenceNo, string? error) => ExecuteAsync("""
        UPDATE dbo.LabelPrintRun
        SET Status = 'Paused', PausedAtUtc = SYSUTCDATETIME(), PausedReason = @Reason,
            PausedAtSequenceNo = @SequenceNo, PauseError = LEFT(@Error, 2000)
        WHERE RunId = @RunId AND Status = 'Running';
        """,
        runId,
        reason == PauseReason.Auto ? "Warning" : "Info",
        reason == PauseReason.Auto ? $"Paused automatically at #{sequenceNo}: {error}" : "Paused by the operator.",
        sequenceNo,
        new { Reason = reason.ToString(), Error = error });

    /// <summary>Paused/Finished -> Running; NotAcknowledged items go back to Pending, keeping their job and key.</summary>
    public Task ResumeAsync(int runId) => ExecuteAsync("""
        UPDATE dbo.LabelPrintRun
        SET Status = 'Running', ResumedAtUtc = SYSUTCDATETIME(), PausedReason = NULL, PausedAtSequenceNo = NULL, PauseError = NULL
        WHERE RunId = @RunId AND Status IN ('Paused', 'Finished');

        UPDATE dbo.LabelPrintItem SET Status = 'Pending', UpdatedAtUtc = SYSUTCDATETIME()
        WHERE RunId = @RunId AND Status = 'NotAcknowledged';
        """, runId, "Info", "Resumed.");

    public Task CancelAsync(int runId) => ExecuteAsync("""
        UPDATE dbo.LabelPrintRun SET Status = 'Cancelled', CancelledAtUtc = SYSUTCDATETIME()
        WHERE RunId = @RunId AND Status IN ('Created', 'Running', 'Paused');
        """, runId, "Warning", "Cancelled by the operator.");

    public Task CloseAsync(int runId) => ExecuteAsync("""
        UPDATE dbo.LabelPrintRun SET Status = 'Closed', ClosedAtUtc = SYSUTCDATETIME()
        WHERE RunId = @RunId AND Status = 'Finished';
        """, runId, "Info", "Closed.");

    public Task FinishAsync(int runId) => ExecuteAsync("""
        UPDATE dbo.LabelPrintRun SET Status = 'Finished', FinishedAtUtc = SYSUTCDATETIME()
        WHERE RunId = @RunId AND Status = 'Running';
        """, runId, "Info", "Finished: nothing left to send.");

    /// <summary>Everything the status panel shows, in one round trip. Null if the run doesn't exist.</summary>
    public async Task<StatusPanelData?> GetStatusPanelAsync(int runId, int maxProblems)
    {
        await using var connection = await db.OpenAppAsync();
        using var results = await connection.QueryMultipleAsync("""
            SELECT * FROM dbo.LabelPrintRun WHERE RunId = @RunId;

            SELECT Status, COUNT(*) AS Count FROM dbo.LabelPrintItem WHERE RunId = @RunId GROUP BY Status;

            SELECT TOP (1) i.SequenceNo, i.InProcessGreenTagId, i.PartNumber, i.JobNumber, j.Status, j.Error, j.CompletedAtUtc AS Time
            FROM dbo.LabelPrintJob j
            JOIN dbo.LabelPrintItem i ON i.ItemId = j.ItemId
            WHERE j.RunId = @RunId AND j.Status = 'Completed'
            ORDER BY j.CompletedAtUtc DESC, j.JobId DESC;

            SELECT TOP (@MaxProblems) i.SequenceNo, i.InProcessGreenTagId, i.PartNumber, i.JobNumber, i.Status, j.Error, j.CompletedAtUtc AS Time
            FROM dbo.LabelPrintItem i
            LEFT JOIN dbo.LabelPrintJob j ON j.JobId = i.CurrentJobId
            WHERE i.RunId = @RunId AND i.Status IN ('Failed', 'Unknown', 'NotAcknowledged')
            ORDER BY i.SequenceNo;
            """, new { RunId = runId, MaxProblems = maxProblems });

        var run = await results.ReadSingleOrDefaultAsync<LabelPrintRun>();
        if (run is null) return null;

        var counts = (await results.ReadAsync<(string Status, int Count)>())
            .ToDictionary(c => Enum.Parse<LabelPrintItemStatus>(c.Status), c => c.Count);
        var lastCompleted = await results.ReadSingleOrDefaultAsync<ItemRow>();
        var problems = (await results.ReadAsync<ItemRow>()).AsList();
        return new StatusPanelData(run, counts, lastCompleted, problems);
    }

    private async Task ExecuteAsync(string update, int runId, string level, string message, int? sequenceNo = null, object? extra = null)
    {
        var parameters = new DynamicParameters(extra);
        parameters.AddDynamicParams(new { RunId = runId, Level = level, Message = message, SequenceNo = sequenceNo });

        await using var connection = await db.OpenAppAsync();
        await connection.ExecuteAsync($"""
            SET XACT_ABORT ON;
            BEGIN TRAN;
            {update}
            {AddEvent}
            COMMIT;
            """, parameters);
    }
}
