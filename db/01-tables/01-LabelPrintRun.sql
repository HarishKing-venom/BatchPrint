-- LabelPrintRun: one row per run.
-- Indexes: PK on RunId, and UQ_LabelPrintRun_ActiveKey. ActiveKey is 0 for an open run
-- (Created, Running, Paused, Finished) and RunId otherwise, so the unique key allows only
-- one open run at a time.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.LabelPrintRun', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LabelPrintRun
    (
        RunId               int            IDENTITY(1,1) NOT NULL,
        Status              varchar(20)    NOT NULL,
        ConfigSnapshot      nvarchar(max)  NOT NULL,
        CheckResults        nvarchar(max)  NULL,
        TotalItems          int            NOT NULL,
        CreatedAtUtc        datetime2(3)   NOT NULL CONSTRAINT DF_LabelPrintRun_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        StartedAtUtc        datetime2(3)   NULL,
        PausedAtUtc         datetime2(3)   NULL,
        ResumedAtUtc        datetime2(3)   NULL,
        FinishedAtUtc       datetime2(3)   NULL,
        ClosedAtUtc         datetime2(3)   NULL,
        CancelledAtUtc      datetime2(3)   NULL,
        PausedReason        varchar(20)    NULL,
        PausedAtSequenceNo  int            NULL,
        PauseError          nvarchar(2000) NULL,
        ActiveKey AS (CASE WHEN Status IN ('Created', 'Running', 'Paused', 'Finished') THEN 0 ELSE RunId END) PERSISTED,
        CONSTRAINT PK_LabelPrintRun PRIMARY KEY CLUSTERED (RunId),
        CONSTRAINT UQ_LabelPrintRun_ActiveKey UNIQUE (ActiveKey),
        CONSTRAINT CK_LabelPrintRun_Status CHECK (Status IN ('Created', 'Running', 'Paused', 'Finished', 'Closed', 'Cancelled')),
        CONSTRAINT CK_LabelPrintRun_PausedReason CHECK (PausedReason IS NULL OR PausedReason IN ('Operator', 'Auto', 'Restart')),
        CONSTRAINT CK_LabelPrintRun_ConfigSnapshot CHECK (ISJSON(ConfigSnapshot) = 1)
    );
END
GO
