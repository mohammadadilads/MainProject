USE HospitalDB;
GO

IF COL_LENGTH('dbo.ConfigureClients', 'LogoPath') IS NULL
BEGIN
    ALTER TABLE dbo.ConfigureClients ADD LogoPath VARCHAR(500) NULL;
END
GO
