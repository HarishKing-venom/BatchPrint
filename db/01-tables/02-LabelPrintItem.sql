-- LabelPrintItem: the query's rows, one per label, plus the label's current status.
-- Indexes: rows are stored in (RunId, SequenceNo) order (the clustered unique key), so every
-- per-run read (next Pending label, counts, problems, reprint from #N, find label) reads only
-- that run's rows. The primary key on ItemId is non-clustered; LabelPrintJob references it.
-- The link CurrentJobId -> LabelPrintJob is added in 02-constraints (the tables reference each other).
--
-- Column types of the six query columns are to be confirmed with:
--   EXEC sp_describe_first_result_set N'<the source query>'

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.LabelPrintItem', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LabelPrintItem
    (
        ItemId               bigint        IDENTITY(1,1) NOT NULL,
        RunId                int           NOT NULL,
        SequenceNo           int           NOT NULL,
        InProcessGreenTagId  int           NOT NULL,
        JobNumber            nvarchar(50)  NULL,
        PartNumber           nvarchar(50)  NULL,
        Section              nvarchar(50)  NULL,
        GreenTagDescription  nvarchar(2)   NULL,
        PICommandCenter      nvarchar(100) NULL,
        Status               varchar(20)   NOT NULL,
        CurrentJobId         bigint        NULL,
        UpdatedAtUtc         datetime2(3)  NOT NULL CONSTRAINT DF_LabelPrintItem_UpdatedAtUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_LabelPrintItem PRIMARY KEY NONCLUSTERED (ItemId),
        CONSTRAINT UQ_LabelPrintItem_RunId_SequenceNo UNIQUE CLUSTERED (RunId, SequenceNo),
        CONSTRAINT FK_LabelPrintItem_LabelPrintRun FOREIGN KEY (RunId) REFERENCES dbo.LabelPrintRun (RunId),
        CONSTRAINT CK_LabelPrintItem_Status CHECK (Status IN
            ('Pending', 'Submitting', 'Submitted', 'Completed', 'Failed', 'Unknown', 'NotAcknowledged'))
    );
END
GO
