-- ═══════════════════════════════
--  STEP 6: Optional dedicated SQL Server login for the app
--
--  This script intentionally does NOT create a login with a built-in/sample password.
--  In SSMS, create [EmpManagerApp] yourself with a strong, unique password, then run this
--  file to create the database user and grant only the required local data permissions.
--  Alternatively, use Windows integrated security and leave this step unused.
-- ═══════════════════════════════

USE [master];
GO

IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'EmpManagerApp')
    PRINT 'Create login [EmpManagerApp] manually with your own strong password before running the grants below.';
ELSE
    PRINT 'Login [EmpManagerApp] already exists; its password was not changed.';
GO

USE [EmployeeManagementDB];
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'EmpManagerApp')
BEGIN
    IF EXISTS (SELECT 1 FROM master.sys.server_principals WHERE name = 'EmpManagerApp')
    BEGIN
        CREATE USER [EmpManagerApp] FOR LOGIN [EmpManagerApp];
        PRINT 'Database user [EmpManagerApp] created.';
    END
    ELSE
        PRINT 'Database user was not created because the server login does not exist.';
END
GO

IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'EmpManagerApp')
BEGIN
    IF IS_ROLEMEMBER('db_datareader', 'EmpManagerApp') = 0
        ALTER ROLE db_datareader ADD MEMBER [EmpManagerApp];
    IF IS_ROLEMEMBER('db_datawriter', 'EmpManagerApp') = 0
        ALTER ROLE db_datawriter ADD MEMBER [EmpManagerApp];
    GRANT EXECUTE TO [EmpManagerApp];
    PRINT 'Local read/write/execute permissions granted to [EmpManagerApp].';
END
GO

-- Put SQL-auth credentials in EMPLOYEE_MANAGEMENT_CONNECTION_STRING or another secret
-- store, never in source control. A local integrated-security connection needs no password.
