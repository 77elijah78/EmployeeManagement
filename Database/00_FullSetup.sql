-- ═══════════════════════════════════════════════════════════════
--  FULL SETUP — the ONLY file to run for a first-time installation.
--
--  Run the whole file once in SSMS (Ctrl+A, F5). It is idempotent, so
--  running it again on an existing database changes nothing and loses
--  no data. It replaces running 01–08 one by one:
--     01 database  +  02 tables (complete, incl. 07/08 columns)
--   + 03 indexes   +  04 admin   +  05 departments  +  06 app login
--
--  ⚠ BEFORE RUNNING: change the app-login password in STEP 6 below
--    (search for  YourStrongPassword@2026 ) and use the SAME password
--    in the app's connection string.
--
--  Default app login after setup:   admin / Admin@123
--  (the app replaces the seed hash with a real one on first sign-in)
-- ═══════════════════════════════════════════════════════════════

-- ─── STEP 1: Database ────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = 'EmployeeManagementDB')
BEGIN
    CREATE DATABASE [EmployeeManagementDB];
    PRINT 'Database [EmployeeManagementDB] created.';
END
ELSE
    PRINT 'Database [EmployeeManagementDB] already exists.';
GO

USE [EmployeeManagementDB];
GO

-- ─── STEP 2: Tables (complete current schema) ────────────────
IF OBJECT_ID('dbo.Users','U') IS NULL
CREATE TABLE dbo.Users (
    Id           INT IDENTITY(1,1) PRIMARY KEY,
    Username     NVARCHAR(100) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(500) NOT NULL,
    FullName     NVARCHAR(200) NOT NULL,
    Role         NVARCHAR(50)  NOT NULL DEFAULT 'User',
    IsRoot       BIT           NOT NULL DEFAULT 0,
    Permissions  NVARCHAR(MAX) NOT NULL DEFAULT '',
    DepartmentScopes NVARCHAR(MAX) NOT NULL DEFAULT '[]',
    CreatedAt    DATETIME2     NOT NULL DEFAULT GETDATE()
);
GO

IF OBJECT_ID('dbo.Departments','U') IS NULL
CREATE TABLE dbo.Departments (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(200) NOT NULL UNIQUE,
    ColorHex    NVARCHAR(10)  NOT NULL DEFAULT '#3778DC',
    HeadName    NVARCHAR(200) NOT NULL DEFAULT '',
    DeputyName  NVARCHAR(200) NOT NULL DEFAULT '',
    ManagerName NVARCHAR(200) NOT NULL DEFAULT ''
);
GO

IF OBJECT_ID('dbo.Employees','U') IS NULL
CREATE TABLE dbo.Employees (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    EmployeeNumber  INT            NOT NULL DEFAULT 0,
    FirstName       NVARCHAR(100)  NOT NULL,
    LastName        NVARCHAR(100)  NOT NULL,
    FatherName      NVARCHAR(100)  NOT NULL DEFAULT '',
    NationalCode    NVARCHAR(20)   NOT NULL DEFAULT '',
    PassportNumber  NVARCHAR(30)   NOT NULL DEFAULT '',
    BirthDate       DATE           NOT NULL DEFAULT '1990-01-01',
    Address         NVARCHAR(500)  NOT NULL DEFAULT '',
    Phone           NVARCHAR(50)   NOT NULL DEFAULT '',
    Email           NVARCHAR(200)  NOT NULL DEFAULT '',
    Department      NVARCHAR(200)  NOT NULL DEFAULT '',
    Position        NVARCHAR(200)  NOT NULL DEFAULT '',
    BankAccount     NVARCHAR(50)   NOT NULL DEFAULT '',
    CompanyCode     NVARCHAR(30)   NOT NULL DEFAULT '',
    HireDate        DATE           NULL,
    ExitDate        DATE           NULL,
    Education       NVARCHAR(500)  NOT NULL DEFAULT '',
    AcademicDegree  NVARCHAR(200)  NOT NULL DEFAULT '',
    MilitaryServiceStatus NVARCHAR(100) NOT NULL DEFAULT '',
    MilitaryExemptionType NVARCHAR(200) NOT NULL DEFAULT '',
    MilitaryServiceEndDate DATE    NULL,
    Salary          DECIMAL(18,2)  NOT NULL DEFAULT 0,
    IsActive        BIT            NOT NULL DEFAULT 1,
    IsDeleted       BIT            NOT NULL DEFAULT 0,
    DeletedAt       DATETIME2      NULL,
    AvatarColor     NVARCHAR(10)   NOT NULL DEFAULT '#3778DC'
);
GO

IF OBJECT_ID('dbo.Orders','U') IS NULL
CREATE TABLE dbo.Orders (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    EmployeeId      INT            NOT NULL REFERENCES dbo.Employees(Id),
    OrderType       NVARCHAR(100)  NOT NULL,
    Title           NVARCHAR(300)  NOT NULL,
    Description     NVARCHAR(MAX),
    Priority        NVARCHAR(50)   NOT NULL DEFAULT 'Normal',
    Status          NVARCHAR(50)   NOT NULL DEFAULT 'Pending',
    CreatedAt       DATETIME2      NOT NULL DEFAULT GETDATE(),
    DueDate         DATETIME2,
    CompletedAt     DATETIME2,
    CreatedByUserId INT            NOT NULL REFERENCES dbo.Users(Id)
);
GO

IF OBJECT_ID('dbo.TimeLogs','U') IS NULL
CREATE TABLE dbo.TimeLogs (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    EmployeeId  INT            NOT NULL REFERENCES dbo.Employees(Id),
    Category    NVARCHAR(100)  NOT NULL,
    LogDate     DATE           NOT NULL DEFAULT GETDATE(),
    Hours       FLOAT          NOT NULL DEFAULT 0,
    Notes       NVARCHAR(MAX)
);
GO

PRINT 'Tables are ready.';
GO

-- ─── STEP 3: Indexes (guarded per table) ─────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_NationalCode' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_NationalCode ON dbo.Employees(NationalCode);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_Name' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_Name ON dbo.Employees(FirstName, LastName);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_Department' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_Department ON dbo.Employees(Department);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_CompanyCode' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_CompanyCode ON dbo.Employees(CompanyCode);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_IsDeleted' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_IsDeleted ON dbo.Employees(IsDeleted, DeletedAt DESC);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_EmployeeId' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE NONCLUSTERED INDEX IX_Orders_EmployeeId ON dbo.Orders(EmployeeId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_CreatedAt' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE NONCLUSTERED INDEX IX_Orders_CreatedAt ON dbo.Orders(CreatedAt DESC);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_TimeLogs_Employee_Date' AND object_id = OBJECT_ID('dbo.TimeLogs'))
    CREATE NONCLUSTERED INDEX IX_TimeLogs_Employee_Date ON dbo.TimeLogs(EmployeeId, LogDate DESC);
GO

PRINT 'Indexes are ready.';
GO

-- ─── STEP 4: Default admin (admin / Admin@123) ───────────────
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Username = 'admin')
BEGIN
    INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role, IsRoot, Permissions, DepartmentScopes)
    VALUES ('admin', '$2a$11$placeholder_replaced_on_first_login', 'System Administrator', 'Root', 1, 'All', '[]');
    PRINT 'Admin user created. Login: admin / Admin@123';
END
ELSE
    PRINT 'Admin user already exists.';
GO

-- An existing admin from an older setup becomes the root account.
EXEC sys.sp_executesql N'UPDATE dbo.Users
    SET IsRoot = 1, Role = ''Root'', Permissions = ''All'', DepartmentScopes = ''[]''
    WHERE LOWER(Username) = ''admin'';';
GO

-- ─── STEP 5: Sample departments (only when the table is empty) ─
IF NOT EXISTS (SELECT 1 FROM dbo.Departments)
BEGIN
    INSERT INTO dbo.Departments (Name, ColorHex) VALUES
    ('Engineering',  '#3C8CFA'),
    ('Design',       '#825ADB'),
    ('Marketing',    '#28B964'),
    ('Sales',        '#E68C32'),
    ('HR',           '#C8468C'),
    ('Finance',      '#28BED2');
    PRINT 'Default departments seeded (deletable from the app).';
END
ELSE
    PRINT 'Departments already exist; nothing seeded.';
GO

-- ─── STEP 6: Dedicated SQL login for the app ─────────────────
-- ⚠ CHANGE THE PASSWORD BELOW before running on a real server!
USE [master];
GO

IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'EmpManagerApp')
BEGIN
    CREATE LOGIN [EmpManagerApp]
    WITH PASSWORD = 'YourStrongPassword@2026',   -- ← CHANGE THIS
         DEFAULT_DATABASE = [EmployeeManagementDB],
         CHECK_POLICY = ON;
    PRINT 'Login [EmpManagerApp] created.';
END
ELSE
    PRINT 'Login [EmpManagerApp] already exists (password unchanged).';
GO

USE [EmployeeManagementDB];
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'EmpManagerApp')
BEGIN
    CREATE USER [EmpManagerApp] FOR LOGIN [EmpManagerApp];
    PRINT 'User [EmpManagerApp] created.';
END
GO

IF IS_ROLEMEMBER('db_datareader', 'EmpManagerApp') = 0
    ALTER ROLE db_datareader ADD MEMBER [EmpManagerApp];
GO
IF IS_ROLEMEMBER('db_datawriter', 'EmpManagerApp') = 0
    ALTER ROLE db_datawriter ADD MEMBER [EmpManagerApp];
GO

PRINT '===========================================================';
PRINT 'SETUP COMPLETE. Start the app, pick your instance on the';
PRINT 'login screen (e.g. .\SQLEXPRESS) and sign in:';
PRINT '    admin / Admin@123';
PRINT 'Connection string for other PCs:';
PRINT '    Server=<SERVER-OR-INSTANCE>;Database=EmployeeManagementDB;';
PRINT '    User Id=EmpManagerApp;Password=<the password from STEP 6>;';
PRINT '    TrustServerCertificate=True;';
PRINT '===========================================================';
GO
