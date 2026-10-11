-- ═══════════════════════════════════════════════════════════════
--  STEP 6: Create a dedicated SQL Server login for the app
--  
--  This creates a login + user so the WinForms app connects
--  with SQL Authentication instead of Windows Authentication.
--  Use this when the SQL Server is on a different machine.
--
--  ⚠ CHANGE THE PASSWORD BELOW before running!
-- ═══════════════════════════════════════════════════════════════

USE [master];
GO

-- Create the login (server-level)
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'EmpManagerApp')
BEGIN
    CREATE LOGIN [EmpManagerApp] 
    WITH PASSWORD = 'YourStrongPassword@2026',   -- ← CHANGE THIS
         DEFAULT_DATABASE = [EmployeeManagementDB],
         CHECK_POLICY = ON;
    PRINT 'Login [EmpManagerApp] created.';
END
GO

-- Create the user in the database
USE [EmployeeManagementDB];
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'EmpManagerApp')
BEGIN
    CREATE USER [EmpManagerApp] FOR LOGIN [EmpManagerApp];
    
    -- Grant permissions
    ALTER ROLE db_datareader ADD MEMBER [EmpManagerApp];
    ALTER ROLE db_datawriter ADD MEMBER [EmpManagerApp];
    GRANT EXECUTE TO [EmpManagerApp];
    
    PRINT 'User [EmpManagerApp] created with read/write/execute permissions.';
END
GO

-- ═══════════════════════════════════════════════════════════════
--  Connection string for the app (put this in DatabaseHelper.cs):
--
--  "Server=YOUR_SERVER_IP;Database=EmployeeManagementDB;User Id=EmpManagerApp;Password=YourStrongPassword@2026;TrustServerCertificate=True;"
--
-- ═══════════════════════════════════════════════════════════════
