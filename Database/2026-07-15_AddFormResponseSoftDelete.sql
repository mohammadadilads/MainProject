/*
    Retain removed reports for audit/history while hiding them from operational panels.
    Safe to run more than once.
*/
IF COL_LENGTH('dbo.FormResponses', 'IsDeleted') IS NULL
BEGIN
    ALTER TABLE dbo.FormResponses
    ADD IsDeleted BIT NOT NULL
        CONSTRAINT DF_FormResponses_IsDeleted DEFAULT 0 WITH VALUES;
END
GO
