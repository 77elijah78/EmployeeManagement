# UI Fix Guide — Complete Checklist

Open the project in Visual Studio and follow this guide.

---

## 1. Settings Screen → Persian

Open `Forms/SettingsView.cs` and replace:

| Find | Replace With |
|------|-------------|
| `"Company Information"` | `S.CompanyInfo` |
| `"Template Management"` | `S.TemplateManagement` |
| `"TEMPLATE FOLDER PATH"` | `S.TemplateFolderPath` |
| `"Browse..."` | `S.Browse` |
| `"Apply"` | `S.Apply` |
| `"Open Folder"` | `S.OpenFolder` |
| `"Database Connection"` | `S.DatabaseConnection` |
| `"CONNECTION STRING"` | `S.ConnectionString` |
| `"Test Connection"` | `S.TestConnection` |
| `"Connection successful!"` | `S.ConnectionSuccess` |
| `"Generate Word Template"` | `S.GenerateWordTpl` |
| `"Generate Employee Excel"` | `S.GenerateExcelEmpTpl` |
| `"Generate Time Excel"` | `S.GenerateExcelTimeTpl` |
| `"Refresh"` | `S.Refresh` |
| `"WORD TEMPLATES (.docx)"` | `S.WordTemplates` |
| `"EXCEL TEMPLATES (.xlsx)"` | `S.ExcelTemplates` |
| `"Currently using DEMO MODE"` | `S.DemoMode` |
| `"Connected to SQL Server"` | `S.SqlMode` |

Also add `using EmployeeManagement.Helpers;` at the top if missing.

---

## 2. Import Screen → Persian

Open `Forms/ImportEmployeesView.cs` and replace:

| Find | Replace With |
|------|-------------|
| `"Single Employee"` | `S.SingleEmployee` |
| `"Import from Excel"` | `S.ImportFromExcel` |
| `"Browse .xlsx File"` | `S.BrowseFile` |
| `"No file selected"` | `S.NoFileSelected` |
| `"Download Template"` | `S.DownloadTemplate` |
| `"Add to System"` | `S.AddToSystem` |
| `"Clear Form"` | `S.Clear` |
| `"Select Excel File"` | `S.BrowseFile` |
| `"Add Single Employee"` | `S.SingleEmployee` |
| `"Import from Excel"` | `S.ImportFromExcel` |
| `"PERSONAL INFORMATION"` | `S.SectionIdentity` |
| `"EMPLOYMENT DETAILS"` | `S.SectionEmployment` |

---

## 3. Fix Buttons Going Under Components

The problem is that buttons use **fixed pixel positions**. To fix:

### Option A: Use FlowLayoutPanel (recommended)
Wrap toolbar buttons in a `FlowLayoutPanel` with `WrapContents = true`:
```csharp
var buttonRow = new FlowLayoutPanel { 
    Dock = DockStyle.Top, Height = 50, 
    WrapContents = true,  // ← buttons wrap when window is small
    BackColor = ThemeManager.BackMedium 
};
```

### Option B: Use Anchor
Set buttons to `Anchor = AnchorStyles.Top | AnchorStyles.Right` so they stay visible:
```csharp
btn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
```

---

## 4. Make Content Right-Sided

DO NOT use `RightToLeft = Yes` on forms — it flips everything including the sidebar.

Instead, position labels to the right manually:
```csharp
// Right-align a label at position x
var label = UIFactory.ModernLabel(S.Username, x, y);
// The label already has RightToLeft = Yes (set in UIFactory)
```

For forms where you want right-to-left flow:
```csharp
// Use FlowLayoutPanel with RightToLeft flow
var flow = new FlowLayoutPanel { 
    FlowDirection = FlowDirection.RightToLeft,
    // ... 
};
```

---

## 5. Text Input Rules

Already set in UIFactory:
- `ModernTextBox(x, y, w)` → RTL by default (Persian typing)
- `ModernTextBox(x, y, w, rtl: false)` → LTR (English/numbers)

For Login screen specifically:
```csharp
txtUser = UIFactory.ModernTextBox(cx, cy, w, rtl: false);  // LTR
txtPass = UIFactory.ModernTextBox(cx, cy, w, isPassword: true, rtl: false);  // LTR
```

---

## 6. Date Pickers → Shamsi

All `DateTimePicker` should be replaced with `ShamsiDateBox`:
```csharp
// Old:
dtpHire = UIFactory.ModernDatePicker(x, y, w);
dtpHire.Value = DateTime.Now;

// New:
dtpHire = UIFactory.ShamsiDateBox(x, y, w);
// To get DateTime value:
var date = UIFactory.GetShamsiDate(dtpHire);
```

---

## 7. Grid → Excel-like

Already set in `UIFactory.ModernGrid()`:
- Cell borders (Single)
- Row numbers
- Cell selection (not full row)
- Resizable columns/rows
- Compact 32px rows
- Alternating colors

---

## 8. Quick Reference: All S. Constants

```
S.AppTitle           → سیستم مدیریت کارکنان
S.Login              → ورود به سیستم
S.SignIn             → ورود
S.SignOut            → خروج
S.Username           → نام کاربری
S.Password           → رمز عبور
S.NavDashboard       → داشبورد
S.NavEmployees       → کارکنان
S.NavDepartments     → دپارتمان‌ها
S.NavCreateOrder     → ایجاد حکم
S.NavOrderHistory    → تاریخچه احکام
S.NavTimeTracking    → حضور و غیاب
S.NavImport          → ورود اطلاعات
S.NavSettings        → تنظیمات
S.NavBackup          → پشتیبان‌گیری
S.FirstName          → نام
S.LastName           → نام خانوادگی
S.FatherName         → نام پدر
S.NationalCode       → کد ملی
S.Department         → دپارتمان
S.Position           → سمت
S.CompanyCode        → کد شرکت
S.HireDate           → تاریخ استخدام
S.Phone              → تلفن
S.Add                → افزودن
S.Edit               → ویرایش
S.Delete             → حذف
S.Save               → ذخیره
S.Cancel             → انصراف
S.Export             → خروجی
S.Templates          → قالب‌ها
S.Search             → جستجو
S.Active             → فعال
S.Inactive           → غیرفعال
S.All                → همه
S.Status             → وضعیت
```
