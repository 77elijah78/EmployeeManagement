-- ═══════════════════════════════════════════════════════════════
--  STEP 2: Create all tables
--  Run this AFTER 01_CreateDatabase.sql
-- ═══════════════════════════════════════════════════════════════

USE [EmployeeManagementDB];
GO

-- ─── Users (authentication) ─────────────────────────────────
IF OBJECT_ID('dbo.Users','U') IS NULL
CREATE TABLE dbo.Users (
    Id           INT IDENTITY(1,1) PRIMARY KEY,
    Username     NVARCHAR(100) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(500) NOT NULL,
    FullName     NVARCHAR(200) NOT NULL,
    Role         NVARCHAR(50)  NOT NULL DEFAULT 'User',   -- Root | Admin | User (role text does not grant permissions)
    IsRoot       BIT           NOT NULL DEFAULT 0,         -- only the original/main administrator
    Permissions  NVARCHAR(MAX) NOT NULL DEFAULT '',        -- comma-separated AppPermission names
    DepartmentScopes NVARCHAR(MAX) NOT NULL DEFAULT '[]',  -- JSON array of allowed department names
    CreatedAt    DATETIME2     NOT NULL DEFAULT GETDATE()
);
GO

-- ─── Departments ────────────────────────────────────────────
IF OBJECT_ID('dbo.Departments','U') IS NULL
CREATE TABLE dbo.Departments (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(200) NOT NULL UNIQUE,
    ColorHex    NVARCHAR(10)  NOT NULL DEFAULT '#3778DC',
    HeadName    NVARCHAR(200) NOT NULL DEFAULT '',    -- Head / President
    DeputyName  NVARCHAR(200) NOT NULL DEFAULT '',    -- Vice President / Deputy
    ManagerName NVARCHAR(200) NOT NULL DEFAULT ''     -- Manager / Supervisor
);
GO

-- ─── Employees (full detail) ────────────────────────────────
IF OBJECT_ID('dbo.Employees','U') IS NULL
CREATE TABLE dbo.Employees (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    EmployeeNumber  INT            NOT NULL DEFAULT 0,        -- شماره پرسنلی
    FirstName       NVARCHAR(100)  NOT NULL,                  -- نام
    LastName        NVARCHAR(100)  NOT NULL,                  -- نام خانوادگی
    FatherName      NVARCHAR(100)  NOT NULL DEFAULT '',       -- نام پدر
    NationalCode    NVARCHAR(20)   NOT NULL DEFAULT '',       -- کد ملی
    PassportNumber  NVARCHAR(30)   NOT NULL DEFAULT '',       -- شماره گذرنامه
    BirthDate       DATE           NOT NULL DEFAULT GETDATE(),-- تاریخ تولد
    Address         NVARCHAR(500)  NOT NULL DEFAULT '',       -- آدرس
    Phone           NVARCHAR(50)   NOT NULL DEFAULT '',       -- شماره تلفن
    Email           NVARCHAR(200)  NOT NULL DEFAULT '',       -- ایمیل
    Department      NVARCHAR(200)  NOT NULL DEFAULT '',       -- دپارتمان
    Position        NVARCHAR(200)  NOT NULL DEFAULT '',       -- سمت
    BankAccount     NVARCHAR(50)   NOT NULL DEFAULT '',       -- شماره حساب بانکی
    CompanyCode     NVARCHAR(30)   NOT NULL DEFAULT '',       -- کد شرکت
    HireDate        DATE           NULL,                      -- تاریخ شروع کار (اختیاری)
    ExitDate        DATE           NULL,                      -- تاریخ خروج از شرکت
    Education       NVARCHAR(500)  NOT NULL DEFAULT '',       -- آموزش / دوره‌های گذرانده‌شده
    AcademicDegree  NVARCHAR(200)  NOT NULL DEFAULT '',       -- مدرک تحصیلی
    MilitaryServiceStatus NVARCHAR(100) NOT NULL DEFAULT '',  -- وضعیت خدمت سربازی
    MilitaryExemptionType NVARCHAR(200) NOT NULL DEFAULT '',  -- نوع معافیت
    MilitaryServiceEndDate DATE    NULL,                      -- تاریخ پایان خدمت
    Salary          DECIMAL(18,2)  NOT NULL DEFAULT 0,
    IsActive        BIT            NOT NULL DEFAULT 1,
    IsDeleted       BIT            NOT NULL DEFAULT 0,        -- حذف نرم
    DeletedAt       DATETIME2      NULL,                      -- زمان انتقال به حذف‌شده‌ها
    AvatarColor     NVARCHAR(10)   NOT NULL DEFAULT '#3778DC'
);
GO

-- ─── Orders ─────────────────────────────────────────────────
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

-- ─── TimeLogs ───────────────────────────────────────────────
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

PRINT 'All tables created successfully.';
GO
