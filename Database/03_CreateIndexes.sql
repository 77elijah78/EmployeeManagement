-- ═══════════════════════════════════════════════════════════════
--  STEP 3: Create indexes for fast search
--  Run this AFTER 02_CreateTables.sql
-- ═══════════════════════════════════════════════════════════════

USE [EmployeeManagementDB];
GO

-- Search by national code (primary search field)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_NationalCode' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_NationalCode 
    ON dbo.Employees(NationalCode);
GO

-- Search by first name + last name
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_Name' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_Name 
    ON dbo.Employees(FirstName, LastName);
GO

-- Filter by department
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_Department' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_Department 
    ON dbo.Employees(Department);
GO

-- Filter by company code
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_CompanyCode' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_CompanyCode 
    ON dbo.Employees(CompanyCode);
GO

-- Active/recycle-bin employee lists
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_IsDeleted' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_IsDeleted
    ON dbo.Employees(IsDeleted, DeletedAt DESC);
GO

-- Orders by employee
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_EmployeeId' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE NONCLUSTERED INDEX IX_Orders_EmployeeId 
    ON dbo.Orders(EmployeeId);
GO

-- Orders by date
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_CreatedAt' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE NONCLUSTERED INDEX IX_Orders_CreatedAt 
    ON dbo.Orders(CreatedAt DESC);
GO

-- TimeLogs by employee + date
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_TimeLogs_Employee_Date' AND object_id = OBJECT_ID('dbo.TimeLogs'))
    CREATE NONCLUSTERED INDEX IX_TimeLogs_Employee_Date 
    ON dbo.TimeLogs(EmployeeId, LogDate DESC);
GO

PRINT 'All indexes created successfully.';
GO
