-- LabelPrintRunEvent: operator-meaningful events (pauses, failures, reprints, finished, closed).
-- Audit trail only: the app writes it and never reads it, so it needs no index beyond the PK.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.LabelPrintRunEvent', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LabelPrintRunEvent
    (
        EventId        bigint         IDENTITY(1,1) NOT NULL,
        RunId          int            NOT NULL,
        OccurredAtUtc  datetime2(3)   NOT NULL CONSTRAINT DF_LabelPrintRunEvent_OccurredAtUtc DEFAULT SYSUTCDATETIME(),
        Level          varchar(10)    NOT NULL,
        SequenceNo     int            NULL,
        Message        nvarchar(1000) NOT NULL,
        CONSTRAINT PK_LabelPrintRunEvent PRIMARY KEY CLUSTERED (EventId),
        CONSTRAINT FK_LabelPrintRunEvent_LabelPrintRun FOREIGN KEY (RunId) REFERENCES dbo.LabelPrintRun (RunId),
        CONSTRAINT CK_LabelPrintRunEvent_Level CHECK (Level IN ('Info', 'Warning', 'Error'))
    );
END
GO
