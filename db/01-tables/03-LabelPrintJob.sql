-- LabelPrintJob: one row per send to the Print API (a reprint adds a row; a resend after
-- Resume reuses the row with SendCount + 1 and the same IdempotencyKey).
-- Indexes: rows are stored in (RunId, JobId) order (clustered), so the worker's "outstanding
-- jobs" read and the panel's "last completed" read touch only the current run's jobs.
-- UQ_LabelPrintJob_ItemId_JobNo also serves lookups by item. The primary key is non-clustered.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.LabelPrintJob', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LabelPrintJob
    (
        JobId           bigint           IDENTITY(1,1) NOT NULL,
        RunId           int              NOT NULL,
        ItemId          bigint           NOT NULL,
        JobNo           int              NOT NULL,
        Reason          varchar(20)      NOT NULL,
        IdempotencyKey  uniqueidentifier NOT NULL,
        SendCount       int              NOT NULL CONSTRAINT DF_LabelPrintJob_SendCount DEFAULT 1,
        AckId           nvarchar(100)    NULL,
        Status          varchar(20)      NOT NULL,
        PrintApiStatus  nvarchar(50)     NULL,
        Error           nvarchar(2000)   NULL,
        CreatedAtUtc    datetime2(3)     NOT NULL CONSTRAINT DF_LabelPrintJob_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        SubmittedAtUtc  datetime2(3)     NULL,
        CompletedAtUtc  datetime2(3)     NULL,
        CONSTRAINT PK_LabelPrintJob PRIMARY KEY NONCLUSTERED (JobId),
        CONSTRAINT UQ_LabelPrintJob_RunId_JobId UNIQUE CLUSTERED (RunId, JobId),
        CONSTRAINT UQ_LabelPrintJob_IdempotencyKey UNIQUE (IdempotencyKey),
        CONSTRAINT UQ_LabelPrintJob_ItemId_JobNo UNIQUE (ItemId, JobNo),
        CONSTRAINT FK_LabelPrintJob_LabelPrintRun  FOREIGN KEY (RunId)  REFERENCES dbo.LabelPrintRun (RunId),
        CONSTRAINT FK_LabelPrintJob_LabelPrintItem FOREIGN KEY (ItemId) REFERENCES dbo.LabelPrintItem (ItemId),
        CONSTRAINT CK_LabelPrintJob_Reason CHECK (Reason IN ('Initial', 'Reprint')),
        CONSTRAINT CK_LabelPrintJob_Status CHECK (Status IN
            ('Submitting', 'Submitted', 'Completed', 'Failed', 'Unknown', 'NotAcknowledged'))
    );
END
GO
