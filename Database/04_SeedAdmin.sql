-- ═══════════════════════════════
--  STEP 4: Create the initial administrator
--  Run this AFTER 02_CreateTables.sql
--
--  There is deliberately NO default password in this script. Generate a BCrypt hash
--  with a trusted local tool and replace REPLACE_WITH_BCRYPT_HASH below before running.
--  If the placeholder is left unchanged, no administrator is created and the app cannot
--  authenticate with a built-in password.
-- ═══════════════════════════════

USE [EmployeeManagementDB];
GO

DECLARE @InitialAdminPasswordHash NVARCHAR(500) = N'REPLACE_WITH_BCRYPT_HASH';

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Username = 'admin')
BEGIN
    IF @InitialAdminPasswordHash LIKE N'$2a$%'
       OR @InitialAdminPasswordHash LIKE N'$2b$%'
       OR @InitialAdminPasswordHash LIKE N'$2y$%'
    BEGIN
        -- New installations receive the permission columns from 02_CreateTables.sql. Keep
        -- the fallback branch so an old installation can still run this seed before 08.
        IF COL_LENGTH('dbo.Users', 'IsRoot') IS NOT NULL
            INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role, IsRoot, Permissions, DepartmentScopes)
            VALUES ('admin', @InitialAdminPasswordHash, 'System Administrator', 'Root', 1, 'All', '[]');
        ELSE
            INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role)
            VALUES ('admin', @InitialAdminPasswordHash, 'System Administrator', 'Admin');
        PRINT 'Initial administrator created with the supplied BCrypt hash.';
    END
    ELSE
        PRINT 'No administrator created. Replace REPLACE_WITH_BCRYPT_HASH with a real BCrypt hash first.';
END
ELSE
BEGIN
    -- Migrate only the old placeholder account; never overwrite an existing real password.
    IF @InitialAdminPasswordHash LIKE N'$2a$%'
       OR @InitialAdminPasswordHash LIKE N'$2b$%'
       OR @InitialAdminPasswordHash LIKE N'$2y$%'
        UPDATE dbo.Users
        SET PasswordHash = @InitialAdminPasswordHash
        WHERE Username = 'admin' AND PasswordHash LIKE N'%placeholder%';
    PRINT 'Administrator already exists; its existing password was left unchanged unless it was the old placeholder.';
END
GO
