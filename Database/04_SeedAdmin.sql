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
    INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role)
    VALUES ('admin', '$2a$11$placeholder_replaced_on_first_login', 'System Administrator', 'Admin');
    PRINT 'Admin user created. Login: admin / Admin@123';
END
ELSE
    PRINT 'Admin user already exists.';
GO
