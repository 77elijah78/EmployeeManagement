-- ═══════════════════════════════════════════════════════════════
--  STEP 7: Upgrade existing employee records
--  Run this once after updating the application.
--
--  Adds optional education/military data, makes HireDate optional,
--  and creates the soft-delete recycle bin columns.
-- ═══════════════════════════════════════════════════════════════

USE [EmployeeManagementDB];
GO

IF OBJECT_ID('dbo.Employees','U') IS NULL
BEGIN
    RAISERROR('dbo.Employees does not exist. Run 02_CreateTables.sql first.', 16, 1);
    RETURN;
END
GO

-- An old schema had a NOT NULL HireDate with a GETDATE default. Remove that default and make
-- the value nullable so a blank cell in an import stays blank rather than being replaced by today.
IF COL_LENGTH('dbo.Employees', 'HireDate') IS NOT NULL
BEGIN
    DECLARE @HireDateDefault SYSNAME;
    SELECT @HireDateDefault = dc.name
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c
        ON c.object_id = dc.parent_object_id
       AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID('dbo.Employees')
      AND c.name = 'HireDate';

    -- EXEC accepts only string literals/variables, so QUOTENAME(...) cannot be called
    -- inside EXEC(...) — build the statement in a variable first (that invalid form was
    -- what produced "Incorrect syntax near 'QUOTENAME'" on real servers).
    IF @HireDateDefault IS NOT NULL
    BEGIN
        DECLARE @DropHireDateDefault NVARCHAR(MAX) =
            N'ALTER TABLE dbo.Employees DROP CONSTRAINT ' + QUOTENAME(@HireDateDefault) + N';';
        EXEC (@DropHireDateDefault);
    END

    ALTER TABLE dbo.Employees ALTER COLUMN HireDate DATE NULL;
END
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

IF COL_LENGTH('dbo.Employees', 'IsDeleted') IS NULL
    ALTER TABLE dbo.Employees ADD IsDeleted BIT NOT NULL CONSTRAINT DF_Employees_IsDeleted DEFAULT 0;
GO

IF COL_LENGTH('dbo.Employees', 'DeletedAt') IS NULL
    ALTER TABLE dbo.Employees ADD DeletedAt DATETIME2 NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_IsDeleted' AND object_id = OBJECT_ID('dbo.Employees'))
    CREATE NONCLUSTERED INDEX IX_Employees_IsDeleted ON dbo.Employees(IsDeleted, DeletedAt DESC);
GO

PRINT 'Employee enhancements were applied successfully.';
GO
