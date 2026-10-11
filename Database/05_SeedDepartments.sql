-- ═══════════════════════════════════════════════════════════════
--  STEP 5: Seed departments (optional — you can add your own)
--  Run this AFTER 02_CreateTables.sql
-- ═══════════════════════════════════════════════════════════════

USE [EmployeeManagementDB];
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Departments)
BEGIN
    INSERT INTO dbo.Departments (Name, ColorHex) VALUES
    ('Engineering',  '#3C8CFA'),
    ('Design',       '#825ADB'),
    ('Marketing',    '#28B964'),
    ('Sales',        '#E68C32'),
    ('HR',           '#C8468C'),
    ('Finance',      '#28BED2');
    PRINT 'Default departments seeded.';
END
ELSE
    PRINT 'Departments already exist.';
GO
