-- ═══════════════════════════════════════════════════════════════
--  ⚠⚠  WIPE ALL DATA  —  read this before running!  ⚠⚠
--
--  This IRREVERSIBLY deletes ALL business data from the database:
--      • all employees (active AND recycle bin) + their numbers
--      • all orders / order history
--      • all attendance records (TimeLogs)
--      • all departments (including the seeded ones)
--      • all application users EXCEPT the 'admin' account, so you
--        can still sign in afterwards (admin / your current password)
--
--  Identity counters are reset, so new employees start again from
--  EmployeeNumber 1001. Tables, indexes and the admin account stay.
--
--  👉 Take a backup FIRST (app: Backup screen, or it asks on exit).
--  There is NO undo. Run the whole file in SSMS (Ctrl+A, F5) only
--  when you are 100% sure. To drop the database itself instead,
--  use the commented block at the very bottom.
-- ═══════════════════════════════════════════════════════════════

USE [EmployeeManagementDB];
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

    -- Children first, so foreign keys (Orders/TimeLogs → Employees,
    -- Orders → Users) can never block the wipe.
    DELETE FROM dbo.TimeLogs;
    PRINT 'Attendance records deleted: ' + CAST(@@ROWCOUNT AS NVARCHAR(20));

    DELETE FROM dbo.Orders;
    PRINT 'Orders deleted: ' + CAST(@@ROWCOUNT AS NVARCHAR(20));

    DELETE FROM dbo.Employees;
    PRINT 'Employees deleted: ' + CAST(@@ROWCOUNT AS NVARCHAR(20));

    DELETE FROM dbo.Departments;
    PRINT 'Departments deleted: ' + CAST(@@ROWCOUNT AS NVARCHAR(20));

    DELETE FROM dbo.Users WHERE LOWER(Username) <> 'admin';
    PRINT 'Extra users deleted: ' + CAST(@@ROWCOUNT AS NVARCHAR(20));

COMMIT TRANSACTION;
GO

-- Restart numbering from scratch (next employee gets number 1001 again).
DBCC CHECKIDENT ('dbo.TimeLogs',    RESEED, 0);
DBCC CHECKIDENT ('dbo.Orders',      RESEED, 0);
DBCC CHECKIDENT ('dbo.Employees',   RESEED, 0);
DBCC CHECKIDENT ('dbo.Departments', RESEED, 0);
GO

-- Make sure the admin account is a healthy root after the wipe.
EXEC sys.sp_executesql N'UPDATE dbo.Users
    SET IsRoot = 1, Role = ''Root'', Permissions = ''All'', DepartmentScopes = ''[]''
    WHERE LOWER(Username) = ''admin'';';
GO

PRINT '===========================================================';
PRINT 'WIPE COMPLETE. The database is empty; sign in with admin.';
PRINT '===========================================================';
GO

-- ───────────────────────────────────────────────────────────────
--  Optional: delete the WHOLE database instead of just its data.
--  Disconnect the app first, then uncomment and run:
--
--  USE [master];
--  GO
--  ALTER DATABASE [EmployeeManagementDB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
--  DROP DATABASE [EmployeeManagementDB];
--  PRINT 'Database dropped. Re-run 00_FullSetup.sql to recreate it.';
--  GO
-- ───────────────────────────────────────────────────────────────
