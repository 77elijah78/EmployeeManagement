using ClosedXML.Excel;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// Human-readable backup of the whole database as ONE Excel file, saved in the
/// "ExcelBackups" folder next to the executable (the program's own folder):
///
///   • one worksheet PER DEPARTMENT containing all of that department's employees
///     (a department with no employees still gets its own, empty, sheet);
///   • employees without a department go to a "بدون دپارتمان" sheet;
///   • extra sheets hold everything else, so the file really contains all data:
///     deleted (recycle-bin) employees, all orders, all attendance records,
///     the department list with heads/deputies/managers, and system users
///     (never password hashes).
///
/// This complements — never replaces — the SQL .bak backup: the .bak is for
/// restoring the database, this file is for reading/moving the data by hand.
/// Each section is best-effort: a section the current account may not read is
/// skipped instead of failing the whole backup.
/// </summary>
public static class ExcelBackupService
{
    /// <summary>Folder (next to the .exe) Excel backups are written to.</summary>
    public static string GetExcelBackupFolder()
    {
        var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ExcelBackups");
        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>Default Excel-backup file name (without extension) offered on exit.</summary>
    public static string GenerateExcelBackupFileName()
        => $"ExcelBackup_{DateTime.Now:yyyyMMdd_HHmmss}";

    /// <summary>
    /// Writes the workbook and returns its full path. <paramref name="fileName"/> may be
    /// given with or without the .xlsx extension.
    /// </summary>
    public static string CreateExcelBackup(string fileName)
    {
        AuthorizationService.Demand(AppPermission.ManageBackup);

        if (string.IsNullOrWhiteSpace(fileName)) fileName = GenerateExcelBackupFileName();
        fileName = Path.GetFileName(fileName.Trim());
        if (fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) fileName = fileName[..^4];
        if (!fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) fileName += ".xlsx";
        string path = Path.Combine(GetExcelBackupFolder(), fileName);

        var employees = Safe(() => EmployeeService.GetAll()) ?? [];
        var departments = Safe(() => DepartmentService.GetAll())
                          ?? Safe(() => EmployeeService.GetDepartments()) ?? [];

        using var workbook = new XLWorkbook();

        // ── One sheet per department (even empty ones) ─────────────────────
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var departmentNames = new List<string>();
        foreach (var department in departments)
            if (!string.IsNullOrWhiteSpace(department.Name) && !departmentNames.Contains(department.Name, StringComparer.OrdinalIgnoreCase))
                departmentNames.Add(department.Name.Trim());
        foreach (string name in employees.Select(e => e.Department.Trim())
                     .Where(name => name.Length > 0 && !departmentNames.Contains(name, StringComparer.OrdinalIgnoreCase)))
            departmentNames.Add(name);

        foreach (string departmentName in departmentNames)
        {
            var sheet = AddSheet(workbook, departmentName, usedNames);
            WriteEmployeeSheet(sheet, employees.Where(e => e.Department.Trim().Equals(departmentName, StringComparison.OrdinalIgnoreCase)));
        }

        var withoutDepartment = employees.Where(e => string.IsNullOrWhiteSpace(e.Department)).ToList();
        if (withoutDepartment.Count > 0)
            WriteEmployeeSheet(AddSheet(workbook, S.ExcelNoDepartment, usedNames), withoutDepartment);
        if (departmentNames.Count == 0 && withoutDepartment.Count == 0)
            WriteEmployeeSheet(AddSheet(workbook, S.ExcelNoDepartment, usedNames), []);

        // ── Everything else, one sheet each ────────────────────────────────
        var deleted = Safe(() => EmployeeService.GetDeleted());
        if (deleted is { Count: > 0 })
            WriteEmployeeSheet(AddSheet(workbook, S.ExcelSheetDeleted, usedNames), deleted, includeDeletedAt: true);

        WriteDepartmentsSheet(AddSheet(workbook, S.ExcelSheetDepartments, usedNames), departments);

        var orders = Safe(() => OrderService.GetAll());
        if (orders != null) WriteOrdersSheet(AddSheet(workbook, S.ExcelSheetOrders, usedNames), orders);

        var records = Safe(() => TimeRecordService.GetAll());
        if (records != null) WriteAttendanceSheet(AddSheet(workbook, S.ExcelSheetAttendance, usedNames), records);

        var users = SafeUsers();
        if (users != null) WriteUsersSheet(AddSheet(workbook, S.ExcelSheetUsers, usedNames), users);

        // ClosedXML cannot save a workbook with no sheets; the department sheets above
        // already guarantee there is at least one.
        workbook.SaveAs(path);
        return path;
    }

    private static IReadOnlyList<AppUser>? SafeUsers()
    {
        try { return AuthorizationService.IsRoot() ? AuthService.GetManagedUsers() : null; }
        catch { return null; }
    }

    private static T? Safe<T>(Func<T> read) where T : class
    {
        try { return read(); } catch { return null; }
    }

    // Excel sheet-name rules: max 31 chars, none of \ / ? * [ ] :, not blank, unique.
    private static IXLWorksheet AddSheet(XLWorkbook workbook, string wantedName, HashSet<string> usedNames)
    {
        string name = wantedName.Trim();
        foreach (char bad in "\\/?*[]:") name = name.Replace(bad, '-');
        if (name.Length == 0) name = "Sheet";
        if (name.Length > 31) name = name[..31].TrimEnd();
        string candidate = name;
        for (int i = 2; usedNames.Contains(candidate); i++)
        {
            string suffix = $" ({i})";
            candidate = name[..Math.Min(name.Length, 31 - suffix.Length)].TrimEnd() + suffix;
        }
        usedNames.Add(candidate);
        var sheet = workbook.Worksheets.Add(candidate);
        sheet.RightToLeft = true;
        return sheet;
    }

    private static void WriteHeaders(IXLWorksheet sheet, params string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            cell.SetSafeText(headers[i]);
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#3778DC");
            cell.Style.Font.FontColor = XLColor.White;
        }
        sheet.SheetView.FreezeRows(1);
    }

    private static void FinishSheet(IXLWorksheet sheet)
    {
        sheet.Columns().AdjustToContents(8, 40);
    }

    private static void WriteEmployeeSheet(IXLWorksheet sheet, IEnumerable<Employee> employees, bool includeDeletedAt = false)
    {
        var headers = new List<string>
        {
            S.EmpNumber, S.FirstName, S.LastName, S.FatherName, S.NationalCode, S.Passport,
            S.BirthDate, S.Phone, S.Email, S.Address, S.Department, S.Position, S.CompanyCode,
            S.BankAccount, S.HireDate, S.ExitDate, S.Education, S.AcademicDegree,
            S.MilitaryStatus, S.MilitaryExemptionType, S.MilitaryServiceEndDate, S.Status,
        };
        if (includeDeletedAt) headers.Add(S.DeletedAt);
        WriteHeaders(sheet, headers.ToArray());
        int row = 2;
        foreach (var e in employees)
        {
            int col = 1;
            sheet.Cell(row, col++).Value = e.EmployeeNumber;
            sheet.Cell(row, col++).SetSafeText(e.FirstName);
            sheet.Cell(row, col++).SetSafeText(e.LastName);
            sheet.Cell(row, col++).SetSafeText(e.FatherName);
            sheet.Cell(row, col++).SetSafeText(e.NationalCode);
            sheet.Cell(row, col++).SetSafeText(e.PassportNumber);
            sheet.Cell(row, col++).SetSafeText(ShamsiDate.ToShamsi(e.BirthDate));
            sheet.Cell(row, col++).SetSafeText(e.Phone);
            sheet.Cell(row, col++).SetSafeText(e.Email);
            sheet.Cell(row, col++).SetSafeText(e.Address);
            sheet.Cell(row, col++).SetSafeText(e.Department);
            sheet.Cell(row, col++).SetSafeText(e.Position);
            sheet.Cell(row, col++).SetSafeText(e.CompanyCode);
            sheet.Cell(row, col++).SetSafeText(e.BankAccount);
            sheet.Cell(row, col++).SetSafeText(ShamsiDate.ToShamsi(e.HireDate, ""));
            sheet.Cell(row, col++).SetSafeText(ShamsiDate.ToShamsi(e.ExitDate, ""));
            sheet.Cell(row, col++).SetSafeText(e.Education);
            sheet.Cell(row, col++).SetSafeText(e.AcademicDegree);
            sheet.Cell(row, col++).SetSafeText(e.MilitaryServiceStatus);
            sheet.Cell(row, col++).SetSafeText(e.MilitaryExemptionType);
            sheet.Cell(row, col++).SetSafeText(ShamsiDate.ToShamsi(e.MilitaryServiceEndDate, ""));
            sheet.Cell(row, col++).SetSafeText(e.IsActive ? S.Active : S.Inactive);
            if (includeDeletedAt) sheet.Cell(row, col).SetSafeText(ShamsiDate.ToShamsi(e.DeletedAt, ""));
            row++;
        }
        FinishSheet(sheet);
    }

    private static void WriteDepartmentsSheet(IXLWorksheet sheet, IReadOnlyList<Department> departments)
    {
        WriteHeaders(sheet, S.Department, S.DeptColor, S.DeptHead, S.DeptDeputy, S.DeptManager, S.Employees);
        int row = 2;
        foreach (var d in departments)
        {
            sheet.Cell(row, 1).SetSafeText(d.Name);
            sheet.Cell(row, 2).SetSafeText(d.ColorHex);
            sheet.Cell(row, 3).SetSafeText(d.HeadName);
            sheet.Cell(row, 4).SetSafeText(d.DeputyName);
            sheet.Cell(row, 5).SetSafeText(d.ManagerName);
            sheet.Cell(row, 6).Value = d.EmployeeCount;
            row++;
        }
        FinishSheet(sheet);
    }

    private static void WriteOrdersSheet(IXLWorksheet sheet, IReadOnlyList<Order> orders)
    {
        WriteHeaders(sheet, "#", S.Employee, S.NationalCode, S.Department, S.Position,
            S.OrderType, S.OrderTitle, S.OrderDescription, S.OrderPriority, S.OrderStatus,
            S.OrderCreatedAt, S.DueDate);
        int row = 2;
        foreach (var o in orders)
        {
            sheet.Cell(row, 1).Value = o.Id;
            sheet.Cell(row, 2).SetSafeText(o.EmployeeName);
            sheet.Cell(row, 3).SetSafeText(o.EmployeeNationalCode);
            sheet.Cell(row, 4).SetSafeText(o.EmployeeDepartment);
            sheet.Cell(row, 5).SetSafeText(o.EmployeePosition);
            sheet.Cell(row, 6).SetSafeText(o.OrderType);
            sheet.Cell(row, 7).SetSafeText(o.Title);
            sheet.Cell(row, 8).SetSafeText(o.Description);
            sheet.Cell(row, 9).SetSafeText(o.Priority);
            sheet.Cell(row, 10).SetSafeText(o.Status);
            sheet.Cell(row, 11).SetSafeText(ShamsiDate.ToShamsiDateTime(o.CreatedAt));
            sheet.Cell(row, 12).SetSafeText(ShamsiDate.ToShamsi(o.DueDate, ""));
            row++;
        }
        FinishSheet(sheet);
    }

    private static void WriteAttendanceSheet(IXLWorksheet sheet, IReadOnlyList<TimeRecord> records)
    {
        WriteHeaders(sheet, "#", S.Employee, S.EmployeeDepartment, S.AttendanceCategory, S.AttendanceDate, S.NumberOfDays, S.AttendanceNotes);
        int row = 2;
        foreach (var r in records)
        {
            sheet.Cell(row, 1).Value = r.Id;
            sheet.Cell(row, 2).SetSafeText(r.EmployeeName);
            sheet.Cell(row, 3).SetSafeText(r.EmployeeDepartment);
            sheet.Cell(row, 4).SetSafeText(r.Category);
            sheet.Cell(row, 5).SetSafeText(ShamsiDate.ToShamsi(r.RecordDate));
            sheet.Cell(row, 6).Value = r.Days;
            sheet.Cell(row, 7).SetSafeText(r.Notes);
            row++;
        }
        FinishSheet(sheet);
    }

    private static void WriteUsersSheet(IXLWorksheet sheet, IReadOnlyList<AppUser> users)
    {
        // Deliberately NO password hash: this file is meant to be read and shared by hand.
        WriteHeaders(sheet, S.Username, S.UserFullName, S.UserRole, S.Status);
        int row = 2;
        foreach (var u in users)
        {
            sheet.Cell(row, 1).SetSafeText(u.Username);
            sheet.Cell(row, 2).SetSafeText(u.FullName);
            sheet.Cell(row, 3).SetSafeText(u.Role);
            sheet.Cell(row, 4).SetSafeText(u.CreatedAt == default ? "" : ShamsiDate.ToShamsi(u.CreatedAt));
            row++;
        }
        FinishSheet(sheet);
    }
}
