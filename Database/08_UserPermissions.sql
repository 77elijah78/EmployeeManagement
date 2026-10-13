-- ═══════════════════════════════════════════════════════════════
--  STEP 8: Root administrator, granular permissions and department scopes
--
--  Run this once after 02_CreateTables.sql / when upgrading an existing database.
--  The seeded `admin` account becomes the only root account. Existing administrators
--  keep operational access but cannot create users until the root explicitly creates
--  a restricted account for them through Settings.
-- ═══════════════════════════════════════════════════════════════

USE [EmployeeManagementDB];
GO

IF OBJECT_ID('dbo.Users','U') IS NULL
BEGIN
    RAISERROR('dbo.Users does not exist. Run 02_CreateTables.sql first.', 16, 1);
    RETURN;
END
GO

IF COL_LENGTH('dbo.Users', 'IsRoot') IS NULL
    ALTER TABLE dbo.Users ADD IsRoot BIT NOT NULL CONSTRAINT DF_Users_IsRoot DEFAULT 0;
GO

IF COL_LENGTH('dbo.Users', 'Permissions') IS NULL
    ALTER TABLE dbo.Users ADD Permissions NVARCHAR(MAX) NOT NULL CONSTRAINT DF_Users_Permissions DEFAULT '';
GO

IF COL_LENGTH('dbo.Users', 'DepartmentScopes') IS NULL
    ALTER TABLE dbo.Users ADD DepartmentScopes NVARCHAR(MAX) NOT NULL CONSTRAINT DF_Users_DepartmentScopes DEFAULT '[]';
GO

-- The original, seeded main administrator is the only root. A root has all permissions in the
-- application and is the only account allowed to create limited Administrators or Users.
UPDATE dbo.Users
SET IsRoot = 1,
    Role = 'Root',
    Permissions = 'All',
    DepartmentScopes = '[]'
WHERE LOWER(Username) = 'admin';
GO

-- Preserve useful access for older Admin rows while intentionally excluding ManageUsers. The
-- wildcard scope is understood by the application as every department; new accounts created in
-- Settings save an explicit JSON list chosen by the root administrator instead.
UPDATE dbo.Users
SET IsRoot = 0,
    Permissions = 'ViewDashboard,ViewEmployees,ManageEmployees,DeleteEmployees,ViewDepartments,ManageDepartments,CreateOrders,ViewOrders,ManageAttendance,ImportData,ExportData,ManageTemplates,ManageBackup,UseExcelMerge,ManageSettings',
    DepartmentScopes = '["*"]'
WHERE LOWER(ISNULL(Role, '')) = 'admin'
  AND LOWER(Username) <> 'admin'
  AND (Permissions IS NULL OR LTRIM(RTRIM(Permissions)) = '');
GO

-- A user without a chosen department must not receive organisation-wide employee data by
-- accident. The root selects the departments explicitly in Settings for every new account.
UPDATE dbo.Users
SET DepartmentScopes = '[]'
WHERE DepartmentScopes IS NULL OR LTRIM(RTRIM(DepartmentScopes)) = '';
GO

PRINT 'Root administrator and granular user permissions were applied successfully.';
GO
