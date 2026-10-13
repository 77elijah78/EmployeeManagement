# سیستم مدیریت اعضا

سامانه مدیریت اعضا و منابع انسانی، ساخته‌شده با **.NET 10**، **C# WinForms** و **SQL Server**.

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
| **Employees** | Directory with search by identity, department, education and academic degree; optional education/military records |
| **Deleted Employees** | Soft-delete recycle bin: restore records or explicitly clear employee/order/attendance data permanently |
| **Create Order** | Assign Task / Project / Leave / Training / Equipment / Travel orders |
| **Order History** | Time-range tabs (Today, Week, Month, Year, Custom) with status filtering |
| **Time Tracking** | Per-employee attendance summaries with national-code search, a monthly ح/د matrix, employee drill-down via right-click, monthly Excel import/export, and custom Word/Excel template output |
| **Import / Add** | Single employee form + bulk Excel (.xlsx) import with preview & validation |
| **Template Export** | Lightweight native Excel/Word workflow with copyable Persian tokens, Excel data start/end boundaries, and minimum/maximum rows per sheet for employee, attendance and order outputs |
| **Right-Click** | Right-click any employee card → Create Order for that employee |

---

## Quick Start

### Prerequisites

- **Visual Studio 2022 v17.12+** with .NET 10 SDK
- **SQL Server** — required for released/production operation

### Run the application

1. Open `EmployeeManagement.sln` in Visual Studio
2. Set `EMPLOYEE_MANAGEMENT_CONNECTION_STRING` for the SQL Server you will use
3. Press **F5**
4. Sign in with a database account (the seeded initial account is documented below)

The released app starts in **SQL Server mode**. Before the first production launch, run the scripts in `Database/` and configure the production connection string as described below. A local mock-data mode remains available only for deliberate development/testing.

The whole interface is set in **B Yekan+**, loaded at startup from `Assets/BYekan+.ttf` and `Assets/BYekan+ Bold.ttf` (regular + bold faces of the same family, so bold is the real face and not a synthesised one). Both files are copied beside the executable for folder publishes and embedded for single-file publishing. If they are missing, the app falls back to an installed Yekan, then to `IranYekan.ttf`/`.otf` in `Assets` if you supply one, and only then to Segoe UI — which has no Persian of its own and renders Arabic-script text through a substitution face.

To change the typeface, drop a different `.ttf`/`.otf` into `Assets` and add it to the `AppFontFileNames` list in `Helpers/ThemeManager.cs`; every face in the theme is built from that one family. Font sizes live together in `ThemeManager.Initialize`.

### Production SQL Server connection

`Services/AppSettings.cs` now defaults to:

```csharp
public static bool UseMockData { get; set; } = false;
```

Set the production server's `EMPLOYEE_MANAGEMENT_CONNECTION_STRING` environment variable instead of putting a server password in source control. For example:

```text
Server=SQL-PRODUCTION;Database=EmployeeManagementDB;User Id=EmpManagerApp;Password=replace-this-on-the-server;TrustServerCertificate=True;
```

If the variable is absent, the app falls back to the local integrated-security connection in `Data/DatabaseHelper.cs`, which is useful for a developer workstation. To deliberately use sample in-memory data during development only, set `UseMockData` to `true` locally.

Run the scripts in `Database/` in order for SQL Server mode. If upgrading an existing database, run `Database/07_EmployeeEnhancements.sql` for employee/recycle-bin fields and `Database/08_UserPermissions.sql` for root-admin permissions and department scopes. Default login: **admin** / **Admin@123**.

---

## Root administrator and restricted users

After `Database/08_UserPermissions.sql` is applied, the seeded **admin** account is the root/main
administrator. In **Settings → مدیریت کاربران و دسترسی‌ها**, only that root account can create an
additional limited Administrator or User. Select each account's allowed actions (including employee
delete, import and export) and the departments whose data it may access. A restricted Administrator
never becomes root merely because of its role name and cannot create other users.

---

## Company Branding

Open `Services/AppSettings.cs` to customise:

```csharp
public const string CompanyName     = "سیستم مدیریت اعضا"; // App / company name
public const string CompanyTagline  = "مدیریت یکپارچه اعضا";
public const string AppVersion      = "3.0";
public const string CopyrightYear   = "2026";
```

The sidebar logo and Windows application icon both use `Assets/app.ico`.

---

## Excel Import

### Importing employees from Excel

1. Navigate to **Import / Add** → **Import from Excel** tab
2. Click **Browse .xlsx File** and select your spreadsheet
3. The app parses **every worksheet** that contains employee headers, validates each row, and shows a preview grid with its source sheet and row number
4. Invalid or duplicate rows are shown read-only and automatically saved in the durable **اصلاح ردیف‌های ذخیره‌شده** section
5. Click **اصلاح ردیف‌های ذخیره‌شده** on the Excel-import page to open the separate correction section; edit them safely even after closing and reopening the app, and blank cells remain validation errors rather than crashing the program
6. Click **Import All Valid Rows** to add only valid rows to the system; unresolved rows remain staged

Header names are matched by label, not by position, so a file can carry its columns in any order.
The template the app writes is headed with the app's own Persian labels — the English field names
below are accepted as well, and either way the column picker shows what each column was matched to
and lets you drop the ones you do not want.

### Required columns

| Column | Required | Description |
|--------|----------|-------------|
| `FirstName` | ✅ | Employee first name |
| `LastName` | ✅ | Employee last name |
| `FatherName` | ✅ | Father's name |
| `NationalCode` | ✅ | Exactly 10 digits and unique in the system/workbook |
| `Phone` | ✅ | Phone number |
| `BankAccount` | ✅ | 24-digit bank account / IBAN value |
| `Email` | Optional | Email address |
| `Department` | Optional | Department name |
| `Position` | Optional | Job title |
| `HireDate` | Optional | `yyyy-MM-dd`, or Shamsi `۱۴۰۳/۰۷/۱۹` — a Shamsi-looking year is converted; an absent value remains blank |
| `Education` | Optional | Training/course information |
| `AcademicDegree` | Optional | Academic degree |
| `MilitaryServiceStatus` | Optional | Military-service status |
| `MilitaryExemptionType` | Optional | Exemption type |
| `MilitaryServiceEndDate` | Optional | Service completion date |
| `Salary` | Optional | Annual salary (numeric) |
| `IsActive` | Optional | TRUE/FALSE/1/0/yes/no |

### Download template

Click **Download Template** on either tab to generate a pre-formatted `.xlsx` file with sample data:
an RTL sheet, the ten columns the importer reads, and one sample row using the first department in
the system, so the file can be imported as it is to check the round trip.

---

## Monthly Attendance Matrix and Excel Workflow

The **حضور و غیاب** page has a **نمای ماهانه** selector alongside a Persian-month selector. It
shows one employee per row and one column for every valid day of the chosen month: **ح** means
in-company attendance, **د** means remote work, and an empty cell means no attendance record.

Use **خروجی ماهانه** with **قالب استاندارد** to create a ready-to-use `.xlsx` matrix with `نام`,
`نام خانوادگی`, `کد ملی`, and day columns `۱` through `۳۱`. Alternatively, choose a user-supplied
`.xlsx` template, its sheet, the row containing headers, and the first employee row. The header row
can use `نام`, `نام خانوادگی`, `نام و نام خانوادگی`, and/or `کد ملی`, plus day headings `۱` through
`۳۱` (Latin digits, `روز ۱`, and full Shamsi dates are accepted too). Only those recognised identity
and day columns are written; every other column remains as authored in the template. If a template
already contains employee national codes or names in fixed rows, those row positions are preserved.
Otherwise, the app fills employees from the configured first data row onward. When a configured
last data row creates a fixed page and the roster is longer, the remaining employees continue on
copied template sheets instead of overwriting the footer or being dropped.

Use **ورود از اکسل** for the same matrix format. Select the Persian month represented by the day
columns. A valid row must contain a national-code column; explicit **ح** and **د** cells are saved
as that employee's attendance for the selected day (an explicit mark replaces any earlier state for
that employee/day). Blank day cells do not overwrite existing data, which makes it safe to import a
correction sheet. A national code that is absent from the database
is listed as a row-level error while valid rows continue importing. If the workbook has overflow
pages produced by the exporter, every worksheet that contains the attendance identity/day headers is
read, so all of those template pages are imported together.

The default **خلاصه کارکنان** view has exactly one row per active employee, with national-code
search, remote-day total, in-company-day total, overall total, and the total for the selected Persian
month. Right-click an employee and select **مشاهده سوابق حضور و غیاب** to open daily records for any
available Persian year and optionally one month. That dialog can export its currently selected annual
or monthly records through a separately configured Excel or Word template.

### Changing the attendance symbols

The two matrix symbols are centralized in `Helpers/Strings.cs`:

```csharp
public const string AttendanceRemoteMark = "د";
public const string AttendanceInCompanyMark = "ح";
```

Change those two values and rebuild the application. The monthly page, standard Excel export, custom
Excel export, display colours, import hint, and importer all use these settings. The importer also
continues to recognize the original Persian letters and descriptive words such as `دورکاری` and
`حضوری`, which helps with older workbooks.

---

## Configurable Word and Excel Output Templates

Use **خروجی با قالب** from the employee export dialog, attendance report, Create Order, or an
order in history. The template dialog accepts a user-provided `.xlsx`, `.docx`, or legacy `.doc`
file and remembers one lightweight layout for each report area. It deliberately does not render a
spreadsheet or Word preview, so opening the dialog and changing a setting does not load the
workbook's cells, formulas, styles, or document content.

For **Excel**, open the original file with **باز کردن و ویرایش فایل** and design all titles,
headers, colours, and footers directly in Excel. Select the output sheet (the sheet list is read
only when requested), set the first data **row** and **column**, then copy a plain Persian field
name such as `نام و نام خانوادگی` or `دپارتمان` from the dialog. If headers or placeholders are
on a separate row, set **ردیف سرستون / جای‌نگهدار** to that earlier row and set **ردیف شروع داده**
to the first row that should receive record values. The mapping row never receives per-record
values, so it remains visible in the finished workbook. No brace, parenthesis, or other marker is added, so the same name can also
be used as a header. Only columns whose selected mapping row contains a recognised field name or
placeholder receive record values; all other columns retain the content authored in the template.
A field can be placed in as many separate data cells as needed. Set **آخرین ردیف ناحیه داده** when
the workbook has a fixed footer: that row is the final available data row and the footer begins on
the next row. The exporter then fills only that reserved region without inserting rows or moving
the footer. Leave it blank when data rows should grow normally. Minimum and maximum rows per sheet
still control output batching; a fixed region also caps the maximum safely. When a report contains
more records than that reserved region, the exporter copies the selected template sheet and continues
on the next sheet, retaining the same headers, footer, formatting, and layout instead of overwriting
or dropping records. Every generated Excel workbook switches its sheet view to right-to-left while preserving each template cell's authored
font, size, alignment, width, height, number format, and other styling. In a fixed data region,
unmapped cells such as a pre-numbered column A remain untouched; in a growing template, a literal
`ردیف` / `Row` sequence beginning with `1` continues as `2`, `3`, and so on. Persian or older English
field headers/tokens remain readable for existing templates, as do previously saved cell mappings.

For **Word**, use **باز کردن و ویرایش فایل** to open the selected document in its native editor,
where page geometry, logos, drawings, fonts, headers, and tables can be viewed and personalised
exactly. Copy a plain Persian field name from the dialog and place it as the complete text of a
paragraph or table cell; it can be used repeatedly. This exact-field rule avoids changing ordinary
Persian prose that happens to contain the same word. Each report record is exported as a separate
page based on the selected document while preserving the supplied layout, fonts, tables, and
images. A genuine legacy binary `.doc` is converted safely through installed Microsoft Word; if
Word is not available, the app explains that the file should first be saved as `.docx` rather than
treating binary content as an Open XML file.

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

© ۲۰۲۶ سیستم مدیریت اعضا. تمامی حقوق محفوظ است.
