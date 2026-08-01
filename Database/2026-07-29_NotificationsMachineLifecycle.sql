SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID('dbo.ApprovedEmailDomains', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApprovedEmailDomains (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClientId INT NOT NULL,
        Domain VARCHAR(150) NOT NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_ApprovedEmailDomains_IsActive DEFAULT 1,
        CreatedOn DATETIME2 NOT NULL CONSTRAINT DF_ApprovedEmailDomains_CreatedOn DEFAULT GETDATE(),
        CONSTRAINT FK_ApprovedEmailDomains_ConfigureClients FOREIGN KEY (ClientId) REFERENCES dbo.ConfigureClients(Id),
        CONSTRAINT UQ_ApprovedEmailDomains_ClientDomain UNIQUE (ClientId, Domain)
    );
    CREATE INDEX IX_ApprovedEmailDomains_ClientId ON dbo.ApprovedEmailDomains(ClientId);
END;

INSERT INTO dbo.ApprovedEmailDomains (ClientId, Domain)
SELECT c.Id, 'kfshrc.edu.sa'
FROM dbo.ConfigureClients c
WHERE NOT EXISTS (SELECT 1 FROM dbo.ApprovedEmailDomains d WHERE d.ClientId = c.Id AND d.Domain = 'kfshrc.edu.sa');

IF COL_LENGTH('dbo.LocationMachineMasters', 'AgeClassification') IS NULL
    ALTER TABLE dbo.LocationMachineMasters ADD AgeClassification NVARCHAR(20) NOT NULL
        CONSTRAINT DF_LocationMachineMasters_AgeClassification DEFAULT 'New Machine';
IF COL_LENGTH('dbo.LocationMachineMasters', 'LifecycleStatus') IS NULL
    ALTER TABLE dbo.LocationMachineMasters ADD LifecycleStatus NVARCHAR(50) NOT NULL
        CONSTRAINT DF_LocationMachineMasters_LifecycleStatus DEFAULT 'Active';
IF COL_LENGTH('dbo.LocationMachineMasters', 'LifecycleStatusReason') IS NULL
    ALTER TABLE dbo.LocationMachineMasters ADD LifecycleStatusReason NVARCHAR(500) NULL;
IF COL_LENGTH('dbo.LocationMachineMasters', 'WarrantyExpirationDate') IS NULL
    ALTER TABLE dbo.LocationMachineMasters ADD WarrantyExpirationDate DATE NULL;

IF OBJECT_ID('dbo.MachineStatusHistories', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MachineStatusHistories (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClientId INT NOT NULL,
        LocationMachineMasterId INT NOT NULL,
        OldStatus NVARCHAR(50) NOT NULL,
        NewStatus NVARCHAR(50) NOT NULL,
        Reason NVARCHAR(500) NULL,
        ChangedByUserId INT NULL,
        ChangedOn DATETIME2 NOT NULL CONSTRAINT DF_MachineStatusHistories_ChangedOn DEFAULT GETDATE(),
        CONSTRAINT FK_MachineStatusHistories_Client FOREIGN KEY (ClientId) REFERENCES dbo.ConfigureClients(Id),
        CONSTRAINT FK_MachineStatusHistories_Machine FOREIGN KEY (LocationMachineMasterId) REFERENCES dbo.LocationMachineMasters(Id) ON DELETE CASCADE,
        CONSTRAINT FK_MachineStatusHistories_User FOREIGN KEY (ChangedByUserId) REFERENCES dbo.Users(UserId) ON DELETE SET NULL
    );
    CREATE INDEX IX_MachineStatusHistories_ClientId ON dbo.MachineStatusHistories(ClientId);
    CREATE INDEX IX_MachineStatusHistories_MachineId ON dbo.MachineStatusHistories(LocationMachineMasterId);
END;

IF OBJECT_ID('dbo.EmailDeliveryLogs', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmailDeliveryLogs (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClientId INT NOT NULL,
        NotificationType VARCHAR(100) NOT NULL,
        FromAddress VARCHAR(320) NOT NULL,
        ToAddress VARCHAR(320) NOT NULL,
        Subject NVARCHAR(500) NOT NULL,
        Body NVARCHAR(MAX) NOT NULL,
        DeliveryStatus VARCHAR(30) NOT NULL,
        FormResponseId INT NULL,
        LocationMachineMasterId INT NULL,
        CreatedOn DATETIME2 NOT NULL CONSTRAINT DF_EmailDeliveryLogs_CreatedOn DEFAULT GETDATE(),
        AttemptedOn DATETIME2 NULL,
        SentOn DATETIME2 NULL,
        AttemptCount INT NOT NULL CONSTRAINT DF_EmailDeliveryLogs_AttemptCount DEFAULT 0,
        ErrorMessage NVARCHAR(2000) NULL,
        CONSTRAINT FK_EmailDeliveryLogs_Client FOREIGN KEY (ClientId) REFERENCES dbo.ConfigureClients(Id),
        CONSTRAINT FK_EmailDeliveryLogs_FormResponse FOREIGN KEY (FormResponseId) REFERENCES dbo.FormResponses(Id) ON DELETE SET NULL,
        CONSTRAINT FK_EmailDeliveryLogs_Machine FOREIGN KEY (LocationMachineMasterId) REFERENCES dbo.LocationMachineMasters(Id) ON DELETE SET NULL
    );
    CREATE INDEX IX_EmailDeliveryLogs_ClientId_CreatedOn ON dbo.EmailDeliveryLogs(ClientId, CreatedOn);
    CREATE INDEX IX_EmailDeliveryLogs_DeliveryStatus ON dbo.EmailDeliveryLogs(DeliveryStatus);
END;

UPDATE dbo.FormResponses SET ResolvedStatus = 'New' WHERE ResolvedStatus IN ('pending', 'new');
UPDATE dbo.FormResponses SET ResolvedStatus = 'In Progress' WHERE ResolvedStatus = 'underprocess';
UPDATE dbo.FormResponses SET ResolvedStatus = 'Completed' WHERE ResolvedStatus = 'Resolved';

COMMIT TRANSACTION;
