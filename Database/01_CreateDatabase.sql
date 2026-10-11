-- ═══════════════════════════════════════════════════════════════
--  STEP 1: Create the database
--  Run this on your SQL Server instance (SSMS or Azure Data Studio)
-- ═══════════════════════════════════════════════════════════════

IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = 'EmployeeManagementDB')
BEGIN
    CREATE DATABASE [EmployeeManagementDB];
    PRINT 'Database [EmployeeManagementDB] created.';
END
ELSE
    PRINT 'Database [EmployeeManagementDB] already exists.';
GO
