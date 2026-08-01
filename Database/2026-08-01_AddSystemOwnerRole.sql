/*
    Add the organization-level System Owner role.

    The oldest active Super Admin is promoted for each organization that does
    not already have an owner. A filtered unique index then guarantees that an
    organization can never contain more than one System Owner.
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID('dbo.Users', 'U') IS NULL
        THROW 50000, 'The dbo.Users table does not exist.', 1;

    IF COL_LENGTH('dbo.Users', 'ClientId') IS NULL
        THROW 50001, 'The dbo.Users.ClientId column does not exist.', 1;

    ;WITH DuplicateOwners AS
    (
        SELECT UserId,
               ROW_NUMBER() OVER (PARTITION BY ClientId ORDER BY IsActive DESC, UserId) AS OwnerNumber
        FROM dbo.Users
        WHERE UserType = 'SystemOwner'
    )
    UPDATE users
    SET UserType = 'SuperAdmin'
    FROM dbo.Users users
    INNER JOIN DuplicateOwners duplicate ON duplicate.UserId = users.UserId
    WHERE duplicate.OwnerNumber > 1;

    ;WITH OwnerCandidates AS
    (
        SELECT UserId,
               ROW_NUMBER() OVER (PARTITION BY ClientId ORDER BY UserId) AS CandidateNumber
        FROM dbo.Users candidate
        WHERE candidate.UserType = 'SuperAdmin'
          AND candidate.IsActive = 1
          AND NOT EXISTS
          (
              SELECT 1
              FROM dbo.Users owner
              WHERE owner.ClientId = candidate.ClientId
                AND owner.UserType = 'SystemOwner'
          )
    )
    UPDATE users
    SET UserType = 'SystemOwner'
    FROM dbo.Users users
    INNER JOIN OwnerCandidates candidate ON candidate.UserId = users.UserId
    WHERE candidate.CandidateNumber = 1;

    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID('dbo.Users')
          AND name = 'UX_Users_OneSystemOwnerPerClient'
    )
    BEGIN
        CREATE UNIQUE INDEX UX_Users_OneSystemOwnerPerClient
            ON dbo.Users (ClientId)
            WHERE UserType = 'SystemOwner';
    END;

    COMMIT TRANSACTION;

    SELECT UserId, Username, Email, UserType, IsActive, ClientId
    FROM dbo.Users
    WHERE UserType = 'SystemOwner'
    ORDER BY ClientId;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
