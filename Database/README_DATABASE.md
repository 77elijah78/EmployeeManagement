# Database Setup Guide — Client/Server Architecture

```
┌──────────────────┐          Network          ┌──────────────────────┐
│  WinForms App    │ ◄──── TCP 1433 ────────► │  SQL Server          │
│  (Client PC 1)   │                           │  (Server Machine)    │
├──────────────────┤                           │                      │
│  WinForms App    │ ◄──── TCP 1433 ────────► │  EmployeeManagement  │
│  (Client PC 2)   │                           │  DB                  │
├──────────────────┤                           │                      │
│  WinForms App    │ ◄──── TCP 1433 ────────► │                      │
│  (Client PC 3)   │                           └──────────────────────┘
└──────────────────┘
```

## Step 1: Install SQL Server on the Server

Download and install one of these on the **server machine**:
- [SQL Server 2022 Express](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) (free)
- [SQL Server 2022 Developer](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) (free for dev)

During setup, enable:
- ✅ **SQL Server Authentication** (Mixed Mode)
- ✅ Set a **sa** password

## Step 2: Configure SQL Server for Network Access

1. Open **SQL Server Configuration Manager**
2. Go to **SQL Server Network Configuration → Protocols**
3. Enable **TCP/IP**
4. Double-click TCP/IP → **IP Addresses** tab → scroll to **IPAll**
5. Set **TCP Port** = `1433`
6. **Restart** the SQL Server service

## Step 3: Open Firewall Port

On the **server machine**, open port 1433:

```powershell
# Run in PowerShell as Administrator
New-NetFirewallRule -DisplayName "SQL Server" -Direction Inbound -Protocol TCP -LocalPort 1433 -Action Allow
```

## Step 4: Run the SQL Scripts

Open **SSMS** on the server and run the scripts **in order**:

```
00_FullSetup.sql           → ★ FIRST-TIME INSTALL: this ONE file does everything below (01–06 + current schema). Run it alone.
99_WipeAllData.sql         → ⚠ Deletes ALL data (keeps tables + admin). Backup first — no undo!
01_CreateDatabase.sql      → Creates the database
02_CreateTables.sql        → Creates all tables
03_CreateIndexes.sql       → Creates search indexes
04_SeedAdmin.sql           → Creates the admin user
05_SeedDepartments.sql     → Seeds default departments
06_CreateAppLogin.sql      → Grants permissions to an optional, manually created SQL login
07_EmployeeEnhancements.sql → Upgrades existing employee data: optional hire date, education, military fields and recycle bin
08_UserPermissions.sql     → Adds root administrator, granular permissions and department scopes
09_ProductionFixes.sql     → Repairs/upgrades an existing live database (missing columns, permissions) — run on every pre-existing production database
```

> If the database was created before the employee enhancements, run `07_EmployeeEnhancements.sql` once before launching the updated app. Run `08_UserPermissions.sql` on every existing database before using Settings user management; it makes the seeded `admin` account the sole root administrator. New installations already receive these columns from `02_CreateTables.sql`, and both migrations remain safe to run.


## Step 5: Configure the App

> **Existing production database?** If the app signs in but cannot save/import data, run
> `09_ProductionFixes.sql` once in SSMS against `EmployeeManagementDB`. A database built with
> older scripts can be missing columns the app writes (`Education`, `IsRoot`, …), and SQL Server
> then rejects every INSERT while demo mode works fine. The login screen now also reports
> missing tables/columns by name.
>
> **Changing the local server/instance needs no code change:** the login screen offers local
> instances such as `.`, `localhost`, `.\SQLEXPRESS`, and `(localdb)\MSSQLLocalDB`.
> The choice is saved per Windows user under `%LocalAppData%\EmployeeManagement` and reused on
> the next start. The application intentionally rejects remote SQL Server hosts.

On the **local computer**, use Windows integrated security for the simplest configuration:

```powershell
setx EMPLOYEE_MANAGEMENT_CONNECTION_STRING "Server=localhost;Database=EmployeeManagementDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=True;"
```

Restart the application after changing the environment. SQL-auth credentials, when required,
must be supplied through the environment or an approved secret store; never put them in source
control or `DatabaseHelper.cs`. The application defaults to `UseMockData = false`; mock data
should only be turned on explicitly for a local development test.

## Step 6: Test the Connection

Run the app → sign in with the initial `admin` password corresponding to the BCrypt hash you supplied in `04_SeedAdmin.sql`. No default password is embedded in the app or setup scripts. For local mock/testing mode only, the documented credentials are `admin` / `demo`.

If it connects, you're done. Remote SQL Server connections are rejected; use a local instance.

## Connection String Examples

```
-- Same machine (localhost), Windows Authentication
Server=localhost;Database=EmployeeManagementDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=True;

-- Named instance on the same machine, Windows Authentication
Server=.\SQLEXPRESS;Database=EmployeeManagementDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=True;

-- LocalDB on the same machine, Windows Authentication
Server=(localdb)\MSSQLLocalDB;Database=EmployeeManagementDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=True;
```

Do not add a password to these examples or commit credentials to the repository.

## Troubleshooting

| Problem | Solution |
|---------|----------|
| Can't connect | Check that the SQL Server service is running on this computer and that the selected local instance name is correct |
| Login failed | Check the application username and the BCrypt password; do not use a default password |
| Remote host rejected | Select a SQL Server instance on the local computer; remote connections are not supported |
| Named instance | Use a local name such as `.\SQLEXPRESS` or `(localdb)\MSSQLLocalDB` |
| Timeout | Check the local SQL Server service and instance configuration |
| Signs in but saving/importing fails ("Invalid column name", "would be truncated", NULL errors) | Run `09_ProductionFixes.sql` on the live database, then restart the app |
| Backup fails on SQL Server Express | Fixed in code (compressed backups are not supported by Express and are no longer requested) |
