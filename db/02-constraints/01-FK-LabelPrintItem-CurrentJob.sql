-- LabelPrintItem.CurrentJobId -> LabelPrintJob.JobId.
-- Added after both tables exist, because LabelPrintJob also references LabelPrintItem.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys
               WHERE name = N'FK_LabelPrintItem_LabelPrintJob'
                 AND parent_object_id = OBJECT_ID(N'dbo.LabelPrintItem'))
BEGIN
    ALTER TABLE dbo.LabelPrintItem ADD CONSTRAINT FK_LabelPrintItem_LabelPrintJob
        FOREIGN KEY (CurrentJobId) REFERENCES dbo.LabelPrintJob (JobId);
END
GO
