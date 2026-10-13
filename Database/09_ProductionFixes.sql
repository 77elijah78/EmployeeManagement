-- ═══════════════════════════════════════════════════════════════
--  STEP 9: Production repair / upgrade — run this ONCE on the LIVE database
--  (and safely again any time; every statement is idempotent and no data is deleted)
--
--  Why: a database created with an older/incomplete script set connects and logs in
--  fine, but data entry then fails on SQL Server with errors such as
--      Invalid column name 'Education' / 'IsRoot' / ...
--      Cannot insert the value NULL into column ...
--      String or binary data would be truncated
--  The demo (in-memory) mode can never produce these, which is why the app
--  "worked in demo but cannot save on SQL Server".
--
--  Run order for a damaged/old database:  07 → 08 → 09   (09 alone is enough:
--  it includes everything 07 and 08 add.)
-- ═══════════════════════════════════════════════════════════════

USE [EmployeeManagementDB];
GO

-- ─── Fail loudly if the base tables were never created ───────
IF OBJECT_ID('dbo.Users','U') IS NULL OR OBJECT_ID('dbo.Employees','U') IS NULL
   OR OBJECT_ID('dbo.Departments','U') IS NULL OR OBJECT_ID('dbo.Orders','U') IS NULL
   OR OBJECT_ID('dbo.TimeLogs','U') IS NULL
BEGIN
    RAISERROR('Base tables are missing. Run 01_CreateDatabase.sql and 02_CreateTables.sql first, then run this script again.', 16, 1);
    RETURN;
END
GO

-- ═══ Users: root / permissions / department scopes (from 08) ═══
IF COL_LENGTH('dbo.Users', 'IsRoot') IS NULL
    ALTER TABLE dbo.Users ADD IsRoot BIT NOT NULL CONSTRAINT DF_Users_IsRoot DEFAULT 0;
GO
IF COL_LENGTH('dbo.Users', 'Permissions') IS NULL
    ALTER TABLE dbo.Users ADD Permissions NVARCHAR(MAX) NOT NULL CONSTRAINT DF_Users_Permissions DEFAULT '';
GO
IF COL_LENGTH('dbo.Users', 'DepartmentScopes') IS NULL
    ALTER TABLE dbo.Users ADD DepartmentScopes NVARCHAR(MAX) NOT NULL CONSTRAINT DF_Users_DepartmentScopes DEFAULT '[]';
GO

UPDATE dbo.Users
SET IsRoot = 1, Role = 'Root', Permissions = 'All', DepartmentScopes = '[]'
WHERE LOWER(Username) = 'admin';
GO

UPDATE dbo.Users
SET IsRoot = 0,
    Permissions = 'ViewDashboard,ViewEmployees,ManageEmployees,DeleteEmployees,ViewDepartments,ManageDepartments,CreateOrders,ViewOrders,ManageAttendance,ImportData,ExportData,ManageTemplates,ManageBackup,UseExcelMerge,ManageSettings',
    DepartmentScopes = '["*"]'
WHERE LOWER(ISNULL(Role, '')) = 'admin'
  AND LOWER(Username) <> 'admin'
  AND (Permissions IS NULL OR LTRIM(RTRIM(Permissions)) = '');
GO

UPDATE dbo.Users SET DepartmentScopes = '[]'
WHERE DepartmentScopes IS NULL OR LTRIM(RTRIM(DepartmentScopes)) = '';
GO

-- ═══ Departments: leadership columns ══════════════════════════
IF COL_LENGTH('dbo.Departments', 'ColorHex') IS NULL
    ALTER TABLE dbo.Departments ADD ColorHex NVARCHAR(10) NOT NULL CONSTRAINT DF_Departments_ColorHex DEFAULT '#3778DC';
GO
IF COL_LENGTH('dbo.Departments', 'HeadName') IS NULL
    ALTER TABLE dbo.Departments ADD HeadName NVARCHAR(200) NOT NULL CONSTRAINT DF_Departments_HeadName DEFAULT '';
GO
IF COL_LENGTH('dbo.Departments', 'DeputyName') IS NULL
    ALTER TABLE dbo.Departments ADD DeputyName NVARCHAR(200) NOT NULL CONSTRAINT DF_Departments_DeputyName DEFAULT '';
GO
IF COL_LENGTH('dbo.Departments', 'ManagerName') IS NULL
    ALTER TABLE dbo.Departments ADD ManagerName NVARCHAR(200) NOT NULL CONSTRAINT DF_Departments_ManagerName DEFAULT '';
GO

-- ═══ Employees: every column the app writes (from 02 + 07) ════
IF COL_LENGTH('dbo.Employees', 'EmployeeNumber') IS NULL
    ALTER TABLE dbo.Employees ADD EmployeeNumber INT NOT NULL CONSTRAINT DF_Employees_EmployeeNumber DEFAULT 0;
GO
IF COL_LENGTH('dbo.Employees', 'FatherName') IS NULL
    ALTER TABLE dbo.Employees ADD FatherName NVARCHAR(100) NOT NULL CONSTRAINT DF_Employees_FatherName DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'NationalCode') IS NULL
    ALTER TABLE dbo.Employees ADD NationalCode NVARCHAR(20) NOT NULL CONSTRAINT DF_Employees_NationalCode DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'PassportNumber') IS NULL
    ALTER TABLE dbo.Employees ADD PassportNumber NVARCHAR(30) NOT NULL CONSTRAINT DF_Employees_PassportNumber DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'BirthDate') IS NULL
    ALTER TABLE dbo.Employees ADD BirthDate DATE NOT NULL CONSTRAINT DF_Employees_BirthDate DEFAULT '1990-01-01';
GO
IF COL_LENGTH('dbo.Employees', 'Address') IS NULL
    ALTER TABLE dbo.Employees ADD Address NVARCHAR(500) NOT NULL CONSTRAINT DF_Employees_Address DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'Phone') IS NULL
    ALTER TABLE dbo.Employees ADD Phone NVARCHAR(50) NOT NULL CONSTRAINT DF_Employees_Phone DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'Email') IS NULL
    ALTER TABLE dbo.Employees ADD Email NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_Email DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'Department') IS NULL
    ALTER TABLE dbo.Employees ADD Department NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_Department DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'Position') IS NULL
    ALTER TABLE dbo.Employees ADD Position NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_Position DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'BankAccount') IS NULL
    ALTER TABLE dbo.Employees ADD BankAccount NVARCHAR(50) NOT NULL CONSTRAINT DF_Employees_BankAccount DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'CompanyCode') IS NULL
    ALTER TABLE dbo.Employees ADD CompanyCode NVARCHAR(30) NOT NULL CONSTRAINT DF_Employees_CompanyCode DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'HireDate') IS NULL
    ALTER TABLE dbo.Employees ADD HireDate DATE NULL;
GO
IF COL_LENGTH('dbo.Employees', 'ExitDate') IS NULL
    ALTER TABLE dbo.Employees ADD ExitDate DATE NULL;
GO
IF COL_LENGTH('dbo.Employees', 'Education') IS NULL
    ALTER TABLE dbo.Employees ADD Education NVARCHAR(500) NOT NULL CONSTRAINT DF_Employees_Education DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'AcademicDegree') IS NULL
    ALTER TABLE dbo.Employees ADD AcademicDegree NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_AcademicDegree DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'MilitaryServiceStatus') IS NULL
    ALTER TABLE dbo.Employees ADD MilitaryServiceStatus NVARCHAR(100) NOT NULL CONSTRAINT DF_Employees_MilitaryServiceStatus DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'MilitaryExemptionType') IS NULL
    ALTER TABLE dbo.Employees ADD MilitaryExemptionType NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_MilitaryExemptionType DEFAULT '';
GO
IF COL_LENGTH('dbo.Employees', 'MilitaryServiceEndDate') IS NULL
    ALTER TABLE dbo.Employees ADD MilitaryServiceEndDate DATE NULL;
GO
IF COL_LENGTH('dbo.Employees', 'Salary') IS NULL
    ALTER TABLE dbo.Employees ADD Salary DECIMAL(18,2) NOT NULL CONSTRAINT DF_Employees_Salary DEFAULT 0;
GO
IF COL_LENGTH('dbo.Employees', 'IsActive') IS NULL
    ALTER TABLE dbo.Employees ADD IsActive BIT NOT NULL CONSTRAINT DF_Employees_IsActive DEFAULT 1;
GO
IF COL_LENGTH('dbo.Employees', 'IsDeleted') IS NULL
    ALTER TABLE dbo.Employees ADD IsDeleted BIT NOT NULL CONSTRAINT DF_Employees_IsDeleted DEFAULT 0;
GO
IF COL_LENGTH('dbo.Employees', 'DeletedAt') IS NULL
    ALTER TABLE dbo.Employees ADD DeletedAt DATETIME2 NULL;
GO
IF COL_LENGTH('dbo.Employees', 'AvatarColor') IS NULL
    ALTER TABLE dbo.Employees ADD AvatarColor NVARCHAR(10) NOT NULL CONSTRAINT DF_Employees_AvatarColor DEFAULT '#3778DC';
GO

-- HireDate must stay optional (an old schema made it NOT NULL with a GETDATE default,
-- which silently replaced blank import values with "today").
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Employees') AND name = 'HireDate' AND is_nullable = 0)
BEGIN
    DECLARE @HireDateDefault SYSNAME;
    SELECT @HireDateDefault = dc.name
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID('dbo.Employees') AND c.name = 'HireDate';
    IF @HireDateDefault IS NOT NULL
        EXEC(N'ALTER TABLE dbo.Employees DROP CONSTRAINT ' + QUOTENAME(@HireDateDefault));
    ALTER TABLE dbo.Employees ALTER COLUMN HireDate DATE NULL;
END
GO

-- Backfill employee numbers that the old two-step insert may have left at 0.
UPDATE dbo.Employees SET EmployeeNumber = 1000 + Id WHERE EmployeeNumber = 0;
GO

-- ═══ Orders / TimeLogs: columns the app writes ════════════════
IF COL_LENGTH('dbo.Orders', 'CreatedByUserId') IS NULL
    ALTER TABLE dbo.Orders ADD CreatedByUserId INT NOT NULL CONSTRAINT DF_Orders_CreatedByUserId DEFAULT 1;
GO
IF COL_LENGTH('dbo.Orders', 'DueDate') IS NULL
    ALTER TABLE dbo.Orders ADD DueDate DATETIME2 NULL;
GO
IF COL_LENGTH('dbo.Orders', 'CompletedAt') IS NULL
    ALTER TABLE dbo.Orders ADD CompletedAt DATETIME2 NULL;
GO
IF COL_LENGTH('dbo.TimeLogs', 'Notes') IS NULL
    ALTER TABLE dbo.TimeLogs ADD Notes NVARCHAR(MAX) NULL;
GO

-- ═══ Indexes used by the app's searches (from 03) ═════════════
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_NationalCode' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_NationalCode ON dbo.Employees(NationalCode);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_IsDeleted' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_IsDeleted ON dbo.Employees(IsDeleted, DeletedAt DESC);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_EmployeeId' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE NONCLUSTERED INDEX IX_Orders_EmployeeId ON dbo.Orders(EmployeeId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_TimeLogs_Employee_Date' AND object_id = OBJECT_ID('dbo.TimeLogs'))
    CREATE NONCLUSTERED INDEX IX_TimeLogs_Employee_Date ON dbo.TimeLogs(EmployeeId, LogDate DESC);
GO

-- ═══ App login must be able to INSERT (identity included) ═════
-- db_datawriter already covers INSERT/UPDATE/DELETE; this only re-asserts it when the
-- application login exists but was created with read-only rights.
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'EmpManagerApp')
   AND IS_ROLEMEMBER('db_datawriter', 'EmpManagerApp') = 0
BEGIN
    ALTER ROLE db_datareader ADD MEMBER [EmpManagerApp];
    ALTER ROLE db_datawriter ADD MEMBER [EmpManagerApp];
    PRINT 'EmpManagerApp was granted db_datareader + db_datawriter.';
END
GO

PRINT 'Production schema repair finished. Now start the app and sign in.';
GO
