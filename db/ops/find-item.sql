-- Hand-run, read-only lookup of labels by InProcessGreenTagId, PartNumber or JobNumber,
-- with every job sent for them. Searches the open run unless you set @RunId.

SET NOCOUNT ON;

DECLARE @Search nvarchar(50) = N'<ID, PartNumber or JobNumber>';
DECLARE @RunId int = (SELECT RunId FROM dbo.LabelPrintRun WHERE ActiveKey = 0);
-- SET @RunId = 123;   -- uncomment to search an older run

DECLARE @Id int = TRY_CAST(@Search AS int);

SELECT i.ItemId, i.SequenceNo, i.InProcessGreenTagId, i.JobNumber, i.PartNumber, i.Section,
       i.GreenTagDescription, i.PICommandCenter, i.Status, i.UpdatedAtUtc
FROM dbo.LabelPrintItem i
WHERE i.RunId = @RunId
  AND (i.InProcessGreenTagId = @Id OR i.PartNumber = @Search OR i.JobNumber = @Search)
ORDER BY i.SequenceNo;

SELECT i.SequenceNo, j.JobNo, j.Reason, j.IdempotencyKey, j.SendCount, j.AckId, j.Status,
       j.PrintApiStatus, j.Error, j.CreatedAtUtc, j.SubmittedAtUtc, j.CompletedAtUtc
FROM dbo.LabelPrintItem i
JOIN dbo.LabelPrintJob j ON j.ItemId = i.ItemId
WHERE i.RunId = @RunId
  AND (i.InProcessGreenTagId = @Id OR i.PartNumber = @Search OR i.JobNumber = @Search)
ORDER BY i.SequenceNo, j.JobNo;
