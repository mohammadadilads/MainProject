SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH('dbo.LocationMachineMasters', 'DeviceDropdownMasterId') IS NULL
BEGIN
    ALTER TABLE dbo.LocationMachineMasters ADD DeviceDropdownMasterId INT NULL;
END;

-- Existing location/machine records are Echo inventory. Ensure every client that
-- owns inventory has an Echo device master before applying the relationship.
INSERT INTO dbo.DropdownMasters (ClientId, Category, Name, IsActive, SortOrder)
SELECT DISTINCT machine.ClientId, 'Device', 'Echo', 1, 1
FROM dbo.LocationMachineMasters AS machine
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.DropdownMasters AS device
    WHERE device.ClientId = machine.ClientId
      AND device.Category = 'Device'
      AND device.Name = 'Echo'
);

UPDATE machine
SET DeviceDropdownMasterId = device.Id
FROM dbo.LocationMachineMasters AS machine
INNER JOIN dbo.DropdownMasters AS device
    ON device.ClientId = machine.ClientId
   AND device.Category = 'Device'
   AND device.Name = 'Echo'
WHERE machine.DeviceDropdownMasterId IS NULL;

IF EXISTS (SELECT 1 FROM dbo.LocationMachineMasters WHERE DeviceDropdownMasterId IS NULL)
    THROW 50001, 'Every location/machine must be mapped to a device before completing this migration.', 1;

ALTER TABLE dbo.LocationMachineMasters ALTER COLUMN DeviceDropdownMasterId INT NOT NULL;

IF NOT EXISTS
(
    SELECT 1 FROM sys.foreign_keys
    WHERE name = 'FK_LocationMachineMasters_DropdownMasters_DeviceDropdownMasterId'
)
BEGIN
    ALTER TABLE dbo.LocationMachineMasters
    ADD CONSTRAINT FK_LocationMachineMasters_DropdownMasters_DeviceDropdownMasterId
        FOREIGN KEY (DeviceDropdownMasterId) REFERENCES dbo.DropdownMasters(Id);
END;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID('dbo.LocationMachineMasters')
      AND name = 'IX_LocationMachineMasters_DeviceDropdownMasterId'
)
BEGIN
    CREATE INDEX IX_LocationMachineMasters_DeviceDropdownMasterId
        ON dbo.LocationMachineMasters(DeviceDropdownMasterId);
END;

COMMIT TRANSACTION;
GO
