-- ═══════════════════════════════════════════════════════════════
--  STEP 9 (v2): Production repair / upgrade — run this ONCE on the LIVE database
--  in SSMS (select the whole file, press F5). It is idempotent: running it again
--  is harmless and prints what is already in place. NO data is deleted.
--
--  Why v2: the previous script failed on real servers with
--      Invalid column name 'IsRoot' / 'Permissions' / 'DepartmentScopes'
--      Incorrect syntax near 'QUOTENAME'
--      Column name 'IsDeleted' does not exist in the target table or view
--  Causes fixed here:
--   * EXEC(N'...' + QUOTENAME(...)) is not valid T-SQL (EXEC accepts only string
--     literals/variables), which broke the whole batch that contained it.
--   * A batch that both ADDs a column and statically references it fails at
--     compile time. Therefore EVERY statement below that names a column which
--     this script may have just created runs through dynamic SQL, so the name
--     is only resolved at execution time — after the column exists.
--   * Indexes are created only when their columns exist AND the index does
--     not exist yet (checked per-table, not just by name).
--
--  This script includes everything steps 07 and 08 add; on an old database
--  running ONLY this file is enough.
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

-- ═══ Add every missing column (one dynamic ALTER per column) ══
DECLARE @Columns TABLE (TableName SYSNAME, ColumnName SYSNAME, Definition NVARCHAR(500));
INSERT INTO @Columns (TableName, ColumnName, Definition) VALUES
    -- Users (root / permissions / department scopes, from step 08)
    ('Users', 'IsRoot',           'BIT NOT NULL CONSTRAINT DF_Users_IsRoot DEFAULT 0'),
    ('Users', 'Permissions',      'NVARCHAR(MAX) NOT NULL CONSTRAINT DF_Users_Permissions DEFAULT '''''),
    ('Users', 'DepartmentScopes', 'NVARCHAR(MAX) NOT NULL CONSTRAINT DF_Users_DepartmentScopes DEFAULT ''[]'''),
    -- Departments (leadership)
    ('Departments', 'ColorHex',    'NVARCHAR(10) NOT NULL CONSTRAINT DF_Departments_ColorHex DEFAULT ''#3778DC'''),
    ('Departments', 'HeadName',    'NVARCHAR(200) NOT NULL CONSTRAINT DF_Departments_HeadName DEFAULT '''''),
    ('Departments', 'DeputyName',  'NVARCHAR(200) NOT NULL CONSTRAINT DF_Departments_DeputyName DEFAULT '''''),
    ('Departments', 'ManagerName', 'NVARCHAR(200) NOT NULL CONSTRAINT DF_Departments_ManagerName DEFAULT '''''),
    -- Employees (full detail, from steps 02 + 07)
    ('Employees', 'EmployeeNumber',        'INT NOT NULL CONSTRAINT DF_Employees_EmployeeNumber DEFAULT 0'),
    ('Employees', 'FatherName',            'NVARCHAR(100) NOT NULL CONSTRAINT DF_Employees_FatherName DEFAULT '''''),
    ('Employees', 'NationalCode',          'NVARCHAR(20) NOT NULL CONSTRAINT DF_Employees_NationalCode DEFAULT '''''),
    ('Employees', 'PassportNumber',        'NVARCHAR(30) NOT NULL CONSTRAINT DF_Employees_PassportNumber DEFAULT '''''),
    ('Employees', 'BirthDate',             'DATE NOT NULL CONSTRAINT DF_Employees_BirthDate DEFAULT ''1990-01-01'''),
    ('Employees', 'Address',               'NVARCHAR(500) NOT NULL CONSTRAINT DF_Employees_Address DEFAULT '''''),
    ('Employees', 'Phone',                 'NVARCHAR(50) NOT NULL CONSTRAINT DF_Employees_Phone DEFAULT '''''),
    ('Employees', 'Email',                 'NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_Email DEFAULT '''''),
    ('Employees', 'Department',            'NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_Department DEFAULT '''''),
    ('Employees', 'Position',              'NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_Position DEFAULT '''''),
    ('Employees', 'BankAccount',           'NVARCHAR(50) NOT NULL CONSTRAINT DF_Employees_BankAccount DEFAULT '''''),
    ('Employees', 'CompanyCode',           'NVARCHAR(30) NOT NULL CONSTRAINT DF_Employees_CompanyCode DEFAULT '''''),
    ('Employees', 'HireDate',              'DATE NULL'),
    ('Employees', 'ExitDate',              'DATE NULL'),
    ('Employees', 'Education',             'NVARCHAR(500) NOT NULL CONSTRAINT DF_Employees_Education DEFAULT '''''),
    ('Employees', 'AcademicDegree',        'NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_AcademicDegree DEFAULT '''''),
    ('Employees', 'MilitaryServiceStatus', 'NVARCHAR(100) NOT NULL CONSTRAINT DF_Employees_MilitaryServiceStatus DEFAULT '''''),
    ('Employees', 'MilitaryExemptionType', 'NVARCHAR(200) NOT NULL CONSTRAINT DF_Employees_MilitaryExemptionType DEFAULT '''''),
    ('Employees', 'MilitaryServiceEndDate','DATE NULL'),
    ('Employees', 'Salary',                'DECIMAL(18,2) NOT NULL CONSTRAINT DF_Employees_Salary DEFAULT 0'),
    ('Employees', 'IsActive',              'BIT NOT NULL CONSTRAINT DF_Employees_IsActive DEFAULT 1'),
    ('Employees', 'IsDeleted',             'BIT NOT NULL CONSTRAINT DF_Employees_IsDeleted DEFAULT 0'),
    ('Employees', 'DeletedAt',             'DATETIME2 NULL'),
    ('Employees', 'AvatarColor',           'NVARCHAR(10) NOT NULL CONSTRAINT DF_Employees_AvatarColor DEFAULT ''#3778DC'''),
    -- Orders / TimeLogs (columns the app writes)
    ('Orders', 'CreatedByUserId', 'INT NOT NULL CONSTRAINT DF_Orders_CreatedByUserId DEFAULT 1'),
    ('Orders', 'DueDate',         'DATETIME2 NULL'),
    ('Orders', 'CompletedAt',     'DATETIME2 NULL'),
    ('TimeLogs', 'Notes',         'NVARCHAR(MAX) NULL');

DECLARE @Table SYSNAME, @Column SYSNAME, @Definition NVARCHAR(500), @Sql NVARCHAR(MAX);
WHILE EXISTS (SELECT 1 FROM @Columns)
BEGIN
    SELECT TOP 1 @Table = TableName, @Column = ColumnName, @Definition = Definition
    FROM @Columns ORDER BY TableName, ColumnName;
    DELETE FROM @Columns WHERE TableName = @Table AND ColumnName = @Column;

    IF COL_LENGTH('dbo.' + @Table, @Column) IS NULL
    BEGIN
        SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@Table) + N' ADD ' + QUOTENAME(@Column) + N' ' + @Definition + N';';
        EXEC (@Sql);
        PRINT 'Added column dbo.' + @Table + '.' + @Column;
    END
    ELSE
        PRINT 'Column already exists: dbo.' + @Table + '.' + @Column;
END
GO

-- ═══ HireDate must stay optional (old schema: NOT NULL + GETDATE default) ══
-- Runs in dynamic SQL end-to-end (the v1 EXEC + QUOTENAME form was invalid syntax).
IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('dbo.Employees') AND name = 'HireDate' AND is_nullable = 0)
BEGIN
    DECLARE @DropDefault NVARCHAR(MAX), @ConstraintName SYSNAME;
    SELECT @ConstraintName = dc.name
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID('dbo.Employees') AND c.name = 'HireDate';

    IF @ConstraintName IS NOT NULL
    BEGIN
        SET @DropDefault = N'ALTER TABLE dbo.Employees DROP CONSTRAINT ' + QUOTENAME(@ConstraintName) + N';';
        EXEC (@DropDefault);
    END
    EXEC sys.sp_executesql N'ALTER TABLE dbo.Employees ALTER COLUMN HireDate DATE NULL';
    PRINT 'HireDate is now nullable.';
END
GO

-- ═══ Data fixes that reference just-added columns → dynamic SQL ══
EXEC sys.sp_executesql N'UPDATE dbo.Users
        SET IsRoot = 1, Role = ''Root'', Permissions = ''All'', DepartmentScopes = ''[]''
        WHERE LOWER(Username) = ''admin''';

EXEC sys.sp_executesql N'UPDATE dbo.Users
        SET IsRoot = 0,
            Permissions = ''ViewDashboard,ViewEmployees,ManageEmployees,DeleteEmployees,ViewDepartments,ManageDepartments,CreateOrders,ViewOrders,ManageAttendance,ImportData,ExportData,ManageTemplates,ManageBackup,UseExcelMerge,ManageSettings'',
            DepartmentScopes = ''["*"]''
        WHERE LOWER(ISNULL(Role, '''')) = ''admin''
          AND LOWER(Username) <> ''admin''
          AND (Permissions IS NULL OR LTRIM(RTRIM(Permissions)) = '''')';

EXEC sys.sp_executesql N'UPDATE dbo.Users SET DepartmentScopes = ''[]''
        WHERE DepartmentScopes IS NULL OR LTRIM(RTRIM(DepartmentScopes)) = ''''';

EXEC sys.sp_executesql N'UPDATE dbo.Employees SET EmployeeNumber = 1000 + Id WHERE EmployeeNumber = 0';
PRINT 'User roles/permissions and employee numbers were normalised.';
GO

-- ═══ Indexes: only when the column exists and the index does not ══
IF COL_LENGTH('dbo.Employees', 'NationalCode') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_NationalCode' AND object_id = OBJECT_ID('dbo.Employees'))
BEGIN
    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX IX_Employees_NationalCode ON dbo.Employees(NationalCode)';
END
GO

IF COL_LENGTH('dbo.Employees', 'IsDeleted') IS NOT NULL
   AND COL_LENGTH('dbo.Employees', 'DeletedAt') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_IsDeleted' AND object_id = OBJECT_ID('dbo.Employees'))
BEGIN
    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX IX_Employees_IsDeleted ON dbo.Employees(IsDeleted, DeletedAt DESC)';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_EmployeeId' AND object_id = OBJECT_ID('dbo.Orders'))
BEGIN
    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX IX_Orders_EmployeeId ON dbo.Orders(EmployeeId)';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_TimeLogs_Employee_Date' AND object_id = OBJECT_ID('dbo.TimeLogs'))
BEGIN
    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX IX_TimeLogs_Employee_Date ON dbo.TimeLogs(EmployeeId, LogDate DESC)';
END
GO

-- ═══ App login must be able to INSERT (identity included) ═════
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'EmpManagerApp')
   AND IS_ROLEMEMBER('db_datawriter', 'EmpManagerApp') = 0
BEGIN
    ALTER ROLE db_datareader ADD MEMBER [EmpManagerApp];
    ALTER ROLE db_datawriter ADD MEMBER [EmpManagerApp];
    PRINT 'EmpManagerApp was granted db_datareader + db_datawriter.';
END
GO

-- ═══ Verification: this must print an empty list before the app will save ══
DECLARE @Expected TABLE (TableName SYSNAME, ColumnName SYSNAME);
INSERT INTO @Expected VALUES
    ('Users','IsRoot'),('Users','Permissions'),('Users','DepartmentScopes'),
    ('Departments','HeadName'),('Departments','DeputyName'),('Departments','ManagerName'),
    ('Employees','Education'),('Employees','AcademicDegree'),('Employees','MilitaryServiceStatus'),
    ('Employees','MilitaryExemptionType'),('Employees','MilitaryServiceEndDate'),
    ('Employees','IsDeleted'),('Employees','DeletedAt'),('Employees','HireDate'),
    ('Orders','CreatedByUserId'),('TimeLogs','Notes');

DECLARE @Missing NVARCHAR(MAX) =
    (SELECT STRING_AGG(CONCAT(e.TableName, '.', e.ColumnName), ', ')
     FROM @Expected e
     WHERE COL_LENGTH('dbo.' + e.TableName, e.ColumnName) IS NULL);

IF @Missing IS NULL
    PRINT 'SUCCESS: schema is complete. Now start the app and sign in.';
ELSE
    RAISERROR('Schema is STILL incomplete. Missing: %s — send this message to support.', 16, 1, @Missing);
GO
