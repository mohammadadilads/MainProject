/* Add soft-delete support for the Admin Activity Audit page. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID('dbo.AuditLogs', 'U') IS NOT NULL
   AND COL_LENGTH('dbo.AuditLogs', 'IsDeleted') IS NULL
BEGIN
    ALTER TABLE dbo.AuditLogs
        ADD IsDeleted BIT NOT NULL
            CONSTRAINT DF_AuditLogs_IsDeleted DEFAULT (0) WITH VALUES;
END;

COMMIT TRANSACTION;
