-- ═══════════════════════════════════════════════════════════════
--  FULL SETUP — the ONLY file to run for a first-time installation.
--
--  Run the whole file once in SSMS (Ctrl+A, F5). It is idempotent, so
--  running it again on an existing database changes nothing and loses
--  no data. It replaces running 01–08 one by one:
--     01 database  +  02 tables (complete, incl. 07/08 columns)
--   + 03 indexes   +  04 admin   +  05 departments  +  06 optional app login grants
--
--  SECURITY: no default administrator or SQL-login password is embedded in this file.
--  Before running STEP 4, replace REPLACE_WITH_BCRYPT_HASH with a BCrypt hash generated
--  by a trusted local tool. Create any optional SQL login manually with your own password.
--  The app never replaces a password hash during login.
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

-- ─── STEP 4: Initial administrator (no built-in password) ───
-- Replace the placeholder with a real BCrypt hash generated by a trusted local tool.
DECLARE @InitialAdminPasswordHash NVARCHAR(500) = N'REPLACE_WITH_BCRYPT_HASH';
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Username = 'admin')
BEGIN
    IF @InitialAdminPasswordHash LIKE N'$2a$%'
       OR @InitialAdminPasswordHash LIKE N'$2b$%'
       OR @InitialAdminPasswordHash LIKE N'$2y$%'
    BEGIN
        INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role, IsRoot, Permissions, DepartmentScopes)
        VALUES ('admin', @InitialAdminPasswordHash, 'System Administrator', 'Root', 1, 'All', '[]');
        PRINT 'Initial administrator created with the supplied BCrypt hash.';
    END
    ELSE
        PRINT 'No administrator created. Replace REPLACE_WITH_BCRYPT_HASH first.';
END
ELSE
BEGIN
    IF @InitialAdminPasswordHash LIKE N'$2a$%'
       OR @InitialAdminPasswordHash LIKE N'$2b$%'
       OR @InitialAdminPasswordHash LIKE N'$2y$%'
        UPDATE dbo.Users SET PasswordHash = @InitialAdminPasswordHash
        WHERE Username = 'admin' AND PasswordHash LIKE N'%placeholder%';
    PRINT 'Administrator already exists; an existing real password was not overwritten.';
END
GO

-- Root is assigned explicitly during initial setup. Do not infer it from a username or
-- role name: those fields are descriptive and must not grant administrator privileges.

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

-- ─── STEP 6: Optional SQL login grants (no built-in password) ─
-- Create [EmpManagerApp] manually in SSMS with your own strong password, or use
-- Windows integrated security. This script never creates or resets a login password.
USE [master];
GO
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'EmpManagerApp')
    PRINT 'Optional: create login [EmpManagerApp] manually with your own strong password.';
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
END
GO

PRINT '===========================================================';
PRINT 'SETUP COMPLETE. Sign in with the password for the BCrypt hash';
PRINT 'you supplied in STEP 4. No default password is provided.';
PRINT 'Use local integrated security, or put SQL-auth credentials in';
PRINT 'EMPLOYEE_MANAGEMENT_CONNECTION_STRING (never in source control).';
PRINT '===========================================================';
GO
