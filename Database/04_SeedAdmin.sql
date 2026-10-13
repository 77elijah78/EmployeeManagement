-- ═══════════════════════════════════════════════════════════════
--  STEP 4: Create the default admin user
--  Run this AFTER 02_CreateTables.sql
--
--  Default login:  admin / Admin@123
--  The password hash is set properly on first login from the app.
-- ═══════════════════════════════════════════════════════════════

USE [EmployeeManagementDB];
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Username = 'admin')
BEGIN
    -- New installations receive the permission columns from 02_CreateTables.sql. Keep the
    -- fallback branch so an old installation can still run this seed before 08_UserPermissions.
    IF COL_LENGTH('dbo.Users', 'IsRoot') IS NOT NULL
        INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role, IsRoot, Permissions, DepartmentScopes)
        VALUES ('admin', '$2a$11$placeholder_replaced_on_first_login', 'System Administrator', 'Root', 1, 'All', '[]');
    ELSE
        INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role)
        VALUES ('admin', '$2a$11$placeholder_replaced_on_first_login', 'System Administrator', 'Admin');
    PRINT 'Admin user created. Login: admin / Admin@123';
END
ELSE
    PRINT 'Admin user already exists.';
GO
