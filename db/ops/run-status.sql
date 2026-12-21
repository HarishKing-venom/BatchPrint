-- Hand-run, read-only check of a run: the run row, items per status, outstanding jobs,
-- last completed labels and the latest events. Uses the open run unless you set @RunId.

SET NOCOUNT ON;

DECLARE @RunId int = (SELECT RunId FROM dbo.LabelPrintRun WHERE ActiveKey = 0);
-- SET @RunId = 123;   -- uncomment to look at an older run

SELECT * FROM dbo.LabelPrintRun WHERE RunId = @RunId;

SELECT Status, COUNT(*) AS Items
FROM dbo.LabelPrintItem
WHERE RunId = @RunId
GROUP BY Status
ORDER BY Status;

-- Outstanding jobs (sent, no final status yet)
SELECT j.JobId, i.SequenceNo, i.InProcessGreenTagId, j.AckId, j.Status, j.PrintApiStatus, j.SendCount,
       j.SubmittedAtUtc, DATEDIFF(second, j.SubmittedAtUtc, SYSUTCDATETIME()) AS AgeSeconds
FROM dbo.LabelPrintJob j
JOIN dbo.LabelPrintItem i ON i.ItemId = j.ItemId
WHERE j.RunId = @RunId AND j.Status IN ('Submitting', 'Submitted')
ORDER BY i.SequenceNo;

-- Last completed labels
SELECT TOP (10) i.SequenceNo, i.InProcessGreenTagId, i.PartNumber, i.JobNumber, j.CompletedAtUtc
FROM dbo.LabelPrintJob j
JOIN dbo.LabelPrintItem i ON i.ItemId = j.ItemId
WHERE j.RunId = @RunId AND j.Status = 'Completed'
ORDER BY j.CompletedAtUtc DESC;

-- Latest events
SELECT TOP (50) OccurredAtUtc, Level, SequenceNo, Message
FROM dbo.LabelPrintRunEvent
WHERE RunId = @RunId
ORDER BY EventId DESC;
