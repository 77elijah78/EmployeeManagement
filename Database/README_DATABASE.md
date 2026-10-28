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
06_CreateAppLogin.sql      → Creates a SQL login for the app (CHANGE THE PASSWORD!)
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
> **Changing the server/instance needs no code change:** the login screen has a
> *SQL Server instance* field (drop-down + free text: `host`, `host\INSTANCE`, `host,port`).
> The choice is saved per Windows user under `%LocalAppData%\EmployeeManagement` and reused on
> the next start. The environment variable below still takes precedence when set.

On each **client PC** (or in the deployment environment), set the production connection through
an environment variable; do not put the server password in `DatabaseHelper.cs` or source control:

```powershell
setx EMPLOYEE_MANAGEMENT_CONNECTION_STRING "Server=192.168.1.100;Database=EmployeeManagementDB;User Id=EmpManagerApp;Password=YourStrongPassword@2026;TrustServerCertificate=True;"
```

Replace `192.168.1.100` with your server's IP address, then restart the application so it receives
the new environment. The application defaults to `UseMockData = false`; mock data should only be
turned on explicitly for a local development test.

## Step 6: Test the Connection

Run the app → Sign in with `admin` / `Admin@123`

If it connects, you're done. All clients will share the same database.

## Connection String Examples

```
-- Same machine (localhost)
Server=localhost;Database=EmployeeManagementDB;User Id=EmpManagerApp;Password=YourPass;TrustServerCertificate=True;

-- Named instance on same machine
Server=.\SQLEXPRESS;Database=EmployeeManagementDB;User Id=EmpManagerApp;Password=YourPass;TrustServerCertificate=True;

-- Remote server by IP
Server=192.168.1.100;Database=EmployeeManagementDB;User Id=EmpManagerApp;Password=YourPass;TrustServerCertificate=True;

-- Remote server by hostname
Server=db-server.company.local;Database=EmployeeManagementDB;User Id=EmpManagerApp;Password=YourPass;TrustServerCertificate=True;

-- Windows Authentication (same domain)
Server=192.168.1.100;Database=EmployeeManagementDB;Integrated Security=True;TrustServerCertificate=True;
```

## Troubleshooting

| Problem | Solution |
|---------|----------|
| Can't connect | Check firewall port 1433 is open |
| Login failed | Check username/password in connection string matches 06_CreateAppLogin.sql |
| TCP/IP error | Enable TCP/IP in SQL Server Configuration Manager, restart service |
| Named instance | Use `Server=IP\INSTANCENAME` (e.g., `192.168.1.100\SQLEXPRESS`) |
| Timeout | Check the server IP is reachable: `ping 192.168.1.100` |
| Signs in but saving/importing fails ("Invalid column name", "would be truncated", NULL errors) | Run `09_ProductionFixes.sql` on the live database, then restart the app |
| Backup fails on SQL Server Express | Fixed in code (compressed backups are not supported by Express and are no longer requested) |
