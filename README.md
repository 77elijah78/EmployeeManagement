# Nexus Corp — Employee Management System

Enterprise workforce management platform built with **.NET 10**, **C# WinForms**, and **SQL Server**.

![.NET 10](https://img.shields.io/badge/.NET-10.0-purple)
![C#](https://img.shields.io/badge/C%23-13-green)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2022-red)
![ClosedXML](https://img.shields.io/badge/Excel-ClosedXML-blue)

---

## Features

| Screen | Description |
|--------|-------------|
| **Sign In** | Secure BCrypt-hashed corporate login |
| **Dashboard** | KPI cards, department overview, operational summary |
| **Employees** | Card-based directory with search, department/status filters, right-click menu |
| **Create Order** | Assign Task / Project / Leave / Training / Equipment / Travel orders |
| **Order History** | Time-range tabs (Today, Week, Month, Year, Custom) with status filtering |
| **Time Tracking** | Category breakdown chart + log hours (Regular, Overtime, Remote, Meeting, Training, Break) |
| **Import / Add** | Single employee form + bulk Excel (.xlsx) import with preview & validation |
| **Right-Click** | Right-click any employee card → Create Order for that employee |

---

## Quick Start

### Prerequisites

- **Visual Studio 2022 v17.12+** with .NET 10 SDK
- **SQL Server** — *optional, app runs in Demo Mode without it*

### Run the application

1. Open `EmployeeManagement.sln` in Visual Studio
2. Press **F5**
3. Login credentials are pre-filled — click **Sign In**

The app ships in **Demo Mode** with 10 sample employees, 10 orders, and 26 time log entries — no database required.

### Switch to SQL Server

Open `Services/AppSettings.cs` and set:

```csharp
public static bool UseMockData { get; set; } = false;
```

Then configure `Data/DatabaseHelper.cs` with your connection string:

```csharp
// SQL Server Express
"Server=.\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True;"

// LocalDB
"Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True;"
```

On first launch the database and all tables are created automatically. Default login: **admin** / **Admin@123**.

---

## Company Branding

Open `Services/AppSettings.cs` to customise:

```csharp
public const string CompanyName     = "Nexus Corp";       // Your company name
public const string CompanyTagline  = "Enterprise Workforce Management";
public const string AppVersion      = "3.0";
public const string CopyrightYear   = "2026";
```

The logo initials in the sidebar are derived from `CompanyName`.

---

## Excel Import

### Importing employees from Excel

1. Navigate to **Import / Add** → **Import from Excel** tab
2. Click **Browse .xlsx File** and select your spreadsheet
3. The app parses the file, validates each row, and shows a preview grid
4. Click **Import All Valid Rows** to add employees to the system

### Required columns

| Column | Required | Description |
|--------|----------|-------------|
| `FirstName` | ✅ | Employee first name |
| `LastName` | ✅ | Employee last name |
| `Email` | Optional | Email address |
| `Phone` | Optional | Phone number |
| `Department` | Optional | Defaults to Engineering |
| `Position` | Optional | Job title |
| `HireDate` | Optional | yyyy-MM-dd format |
| `Salary` | Optional | Annual salary (numeric) |
| `IsActive` | Optional | TRUE/FALSE/1/0/yes/no |

### Download template

Click **Download Template** on either tab to generate a pre-formatted `.xlsx` file with sample data.

---

## Project Structure

```
EmployeeManagement/
├── Program.cs
├── EmployeeManagement.csproj          # .NET 10 + ClosedXML + Dapper + BCrypt
├── EmployeeManagement.sln
│
├── Assets/
│   └── app.ico                        # Application icon
│
├── Data/
│   └── DatabaseHelper.cs              # SQL Server connection + auto-init
│
├── Database/
│   └── SetupDatabase.sql              # Manual SQL setup + sample data
│
├── Models/
│   └── Models.cs                      # Employee, Order, TimeLog, Department, DashboardStats
│
├── Services/
│   ├── AppSettings.cs                 # Company branding + UseMockData toggle
│   ├── MockDataStore.cs               # In-memory demo data
│   ├── AuthService.cs                 # Login / Register (Mock + SQL)
│   ├── EmployeeService.cs             # CRUD employees (Mock + SQL)
│   ├── OrderService.cs                # CRUD orders + stats (Mock + SQL)
│   └── TimeLogService.cs              # Time logs + category summaries (Mock + SQL)
│
├── Forms/
│   ├── LoginForm.cs                   # Corporate sign-in screen
│   ├── MainForm.cs                    # Shell: sidebar + header + content
│   ├── DashboardView.cs               # KPI cards + department overview
│   ├── EmployeesView.cs               # Employee cards + search + context menu
│   ├── EmployeeDialog.cs              # Add / Edit employee modal
│   ├── CreateOrderView.cs             # Order creation form
│   ├── OrdersHistoryView.cs           # Order grid with time-range tabs
│   ├── TimeTrackingView.cs            # Category chart + log hours
│   └── ImportEmployeesView.cs         # Single add + Excel bulk import
│
└── Helpers/
    ├── ThemeManager.cs                # Corporate dark theme palette
    └── UIFactory.cs                   # Reusable styled controls
```

---

## NuGet Packages

| Package | Version | Purpose |
|---------|---------|---------|
| `Microsoft.Data.SqlClient` | 6.0.1 | SQL Server connectivity |
| `Dapper` | 2.1.44 | Lightweight ORM |
| `BCrypt.Net-Next` | 4.0.3 | Password hashing |
| `ClosedXML` | 0.104.2 | Excel read/write (.xlsx) |

---

## License

MIT — free for personal and commercial use.

© 2026 Nexus Corp. All rights reserved.
