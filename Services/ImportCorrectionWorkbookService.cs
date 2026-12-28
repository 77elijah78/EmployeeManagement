using ClosedXML.Excel;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Forms;

namespace EmployeeManagement.Services;

/// <summary>
/// Excel round-trip for the import-correction queue: exports the staged problem rows
/// (one worksheet per original sheet/department, with status and error text) and reads
/// a corrected copy of that workbook back, matching rows by worksheet + source row
/// number so even a row whose national code was itself wrong can be found again.
/// </summary>
public static class ImportCorrectionWorkbookService
{
    public sealed class BulkResult
    {
        public List<EmployeeImportCandidate> Rows { get; set; } = [];
        public int Updated { get; set; }
        public int Added { get; set; }
    }

    private static readonly string[] AvatarColors = ["#4A8CDC", "#8A64DC", "#38B464", "#DC8C32", "#C8508C", "#32BED2"];

    // ───────────────────────── Export ─────────────────────────

    public static void ExportBySheet(string filePath, IReadOnlyList<ImportValidationService.ImportRow> rows,
        IReadOnlyList<string> columns, IReadOnlyDictionary<string, int>? columnPositions = null)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var wb = new XLWorkbook();
        var groups = rows.GroupBy(row => string.IsNullOrWhiteSpace(row.WorksheetName) ? S.ExcelNoDepartment : row.WorksheetName.Trim());
        bool any = false;
        foreach (var group in groups)
        {
            any = true;
            var ws = wb.Worksheets.Add(UniqueSheetName(wb, group.Key));
            // Metadata (row/status/error) owns the first three columns; chosen fields
            // follow at their explicitly assigned positions after them.
            WriteHeader(ws, [S.RowNum, S.Status, S.ErrorColumn]);
            for (int c = 0; c < columns.Count; c++)
            {
                var header = ws.Cell(1, 3 + ExportColumnLayout.ColumnOf(columns[c], c, columnPositions));
                header.SetSafeText(ReportTemplateService.FriendlyFieldName(columns[c]));
                header.Style.Font.Bold = true;
                header.Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
                header.Style.Font.FontColor = XLColor.White;
            }

            int r = 2;
            foreach (var row in group)
            {
                ws.Cell(r, 1).Value = row.RowNumber;
                ws.Cell(r, 2).SetSafeText(row.IsValid ? S.RowValid : row.IsDuplicate ? S.RowDuplicate : S.RowInvalid);
                ws.Cell(r, 3).SetSafeText(ErrorText(row));
                for (int c = 0; c < columns.Count; c++)
                    ws.Cell(r, 3 + ExportColumnLayout.ColumnOf(columns[c], c, columnPositions)).SetSafeText(FieldValue(row.Employee, columns[c]));
                r++;
            }
            ws.Columns().AdjustToContents();
            ws.RightToLeft = true;
            ws.SheetView.FreezeRows(1);
        }
        if (!any)
        {
            var ws = wb.Worksheets.Add(S.ExcelNoDepartment);
            WriteHeader(ws, [S.RowNum, S.Status, S.ErrorColumn]);
            ws.RightToLeft = true;
        }
        ExcelOutputLayout.ApplyPersianLayout(wb);
        wb.SaveAs(filePath);
    }

    private static void WriteHeader(IXLWorksheet ws, IReadOnlyList<string> headers)
    {
        for (int i = 0; i < headers.Count; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.SetSafeText(headers[i]);
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
            cell.Style.Font.FontColor = XLColor.White;
        }
    }

    private static string ErrorText(ImportValidationService.ImportRow row)
        => row.IsDuplicate
            ? ImportValidationService.DescribeDuplicate(row)
            : row.ErrorSummary ?? string.Empty;

    private static string FieldValue(Employee emp, string col) => col switch
    {
        "EmployeeNumber" => emp.EmployeeNumber == 0 ? "" : emp.EmployeeNumber.ToString(),
        "FirstName" => emp.FirstName, "LastName" => emp.LastName, "FullName" => emp.FullName,
        "FatherName" => emp.FatherName, "NationalCode" => emp.NationalCode,
        "PassportNumber" or "Passport" => emp.PassportNumber,
        "BirthDate" => ShamsiDate.ToShamsi(emp.BirthDate),
        "Address" => emp.Address, "Phone" => emp.Phone, "Email" => emp.Email,
        "Department" => emp.Department, "Position" => emp.Position,
        "BankAccount" => emp.BankAccount, "CompanyCode" => emp.CompanyCode,
        "HireDate" => ShamsiDate.ToShamsi(emp.HireDate, ""),
        "ExitDate" => ShamsiDate.ToShamsi(emp.ExitDate, ""),
        "Education" => emp.Education, "AcademicDegree" => emp.AcademicDegree,
        "MilitaryStatus" or "MilitaryServiceStatus" => emp.MilitaryServiceStatus,
        "MilitaryExemptionType" => emp.MilitaryExemptionType,
        "MilitaryServiceEndDate" => ShamsiDate.ToShamsi(emp.MilitaryServiceEndDate, ""),
        "Status" => emp.IsActive ? S.Active : S.Inactive,
        _ => "",
    };

    private static string UniqueSheetName(XLWorkbook wb, string raw)
    {
        string name = Sanitize(raw);
        string candidate = name;
        int n = 2;
        while (wb.Worksheets.Any(ws => string.Equals(ws.Name, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            string suffix = $" ({n++})";
            candidate = name[..Math.Min(name.Length, 31 - suffix.Length)] + suffix;
        }
        return candidate;
    }

    private static string Sanitize(string raw)
    {
        string name = (raw ?? "").Trim();
        foreach (char bad in new[] { '\\', '/', '?', '*', '[', ']', ':' }) name = name.Replace(bad, '-');
        if (name.Length == 0) name = S.ExcelNoDepartment;
        return name.Length <= 31 ? name : name[..31];
    }

    // ───────────────────── Bulk correction import ─────────────────────

    /// <summary>
    /// Applies a corrected workbook to the staged queue. A row is matched first by
    /// (worksheet, source row number) — the columns this service's own export writes —
    /// then by a unique national code. Unmatched workbook rows are appended as new
    /// staged rows so nothing typed in the file is silently lost.
    /// </summary>
    public static BulkResult ApplyCorrections(IReadOnlyList<EmployeeImportCandidate> existing, string filePath)
    {
        var result = new BulkResult();
        var merged = existing.Select(Clone).ToList();

        var bySheetRow = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var byNationalCode = new Dictionary<string, int>(StringComparer.Ordinal);
        void Reindex()
        {
            bySheetRow.Clear(); byNationalCode.Clear();
            for (int i = 0; i < merged.Count; i++)
            {
                var row = merged[i];
                string key = SheetRowKey(row.WorksheetName, row.RowNumber);
                if (!bySheetRow.ContainsKey(key)) bySheetRow[key] = i;
                string nc = ImportValidationService.NormalizeNationalCode(row.Employee.NationalCode);
                if (nc.Length == 10 && !byNationalCode.ContainsKey(nc)) byNationalCode[nc] = i;
            }
        }
        Reindex();

        using var wb = new XLWorkbook(filePath);
        foreach (var ws in wb.Worksheets)
        {
            var headers = DetectHeaders(ws, out int dataStart);
            var colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var (_, field, col) in headers)
                if (field.Length > 0) colMap[field] = col;
            if (!colMap.ContainsKey("FirstName") && !colMap.ContainsKey("LastName")) continue;

            int lastRow = ws.LastRowUsed()?.RowNumber() ?? dataStart - 1;
            for (int rowNumber = dataStart; rowNumber <= lastRow; rowNumber++)
            {
                var xlRow = ws.Row(rowNumber);
                string Get(string field)
                {
                    if (!colMap.TryGetValue(field, out int col)) return "";
                    try
                    {
                        var cell = xlRow.Cell(col);
                        return cell.DataType == XLDataType.DateTime
                            ? cell.GetDateTime().ToString("yyyy-MM-dd")
                            : cell.GetString().Trim();
                    }
                    catch { return ""; }
                }
                bool Has(string field) => colMap.ContainsKey(field);

                bool anyValue = colMap.Keys
                     .Where(f => !(f is "Row" or "Status" or "Errors"))
                    .Any(f => Get(f).Length > 0);
                if (!anyValue) continue;

                int sourceRow = int.TryParse(ToLatin(Get("Row")), out int parsed) ? parsed : rowNumber;
                string sheet = (ws.Name ?? "").Trim();

                int index = -1;
                if (bySheetRow.TryGetValue(SheetRowKey(sheet, sourceRow), out int bySr)) index = bySr;
                else
                {
                    string nc = ImportValidationService.NormalizeNationalCode(Get("NationalCode"));
                    if (nc.Length == 10 && byNationalCode.TryGetValue(nc, out int byNc)) index = byNc;
                }

                EmployeeImportCandidate target;
                if (index >= 0) { target = merged[index]; result.Updated++; }
                else
                {
                    target = new EmployeeImportCandidate
                    {
                        StageId = $"{Path.GetFullPath(filePath)}\u001F{sheet}\u001F{sourceRow}",
                        WorksheetName = sheet,
                        RowNumber = sourceRow,
                        Employee = new Employee { AvatarColor = AvatarColors[Random.Shared.Next(AvatarColors.Length)] },
                    };
                    merged.Add(target);
                    index = merged.Count - 1;
                    result.Added++;
                }

                var emp = target.Employee;
                if (Has("FirstName")) emp.FirstName = Get("FirstName");
                if (Has("LastName")) emp.LastName = Get("LastName");
                if (Has("FatherName")) emp.FatherName = Get("FatherName");
                if (Has("NationalCode")) emp.NationalCode = Get("NationalCode");
                if (Has("PassportNumber")) emp.PassportNumber = Get("PassportNumber");
                if (Has("Phone")) emp.Phone = Get("Phone");
                if (Has("BankAccount")) emp.BankAccount = Get("BankAccount");
                if (Has("CompanyCode")) emp.CompanyCode = Get("CompanyCode");
                if (Has("Position")) emp.Position = Get("Position");
                if (Has("Address")) emp.Address = Get("Address");
                if (Has("Email")) emp.Email = Get("Email");
                if (Has("Education")) emp.Education = Get("Education");
                if (Has("AcademicDegree")) emp.AcademicDegree = Get("AcademicDegree");
                if (Has("MilitaryServiceStatus")) emp.MilitaryServiceStatus = Get("MilitaryServiceStatus");
                if (Has("MilitaryExemptionType")) emp.MilitaryExemptionType = Get("MilitaryExemptionType");
                if (Has("BirthDate") && ParseDate(Get("BirthDate")) is { } bd) emp.BirthDate = bd;
                if (Has("HireDate")) emp.HireDate = ParseDate(Get("HireDate"));
                if (Has("ExitDate")) emp.ExitDate = ParseDate(Get("ExitDate"));
                if (Has("MilitaryServiceEndDate")) emp.MilitaryServiceEndDate = ParseDate(Get("MilitaryServiceEndDate"));
                if (Has("EmployeeNumber") && int.TryParse(ToLatin(Get("EmployeeNumber")), out int en)) emp.EmployeeNumber = en;
                if (Has("IsActive")) emp.IsActive = IsActiveValue(Get("IsActive"));
                // Same rule as the main import: the sheet name is the department.
                emp.Department = sheet;

                Reindex();
            }
        }

        result.Rows = merged;
        return result;
    }

    private static string SheetRowKey(string sheet, int row) => $"{(sheet ?? "").Trim()}\u001F{row}";

    private static EmployeeImportCandidate Clone(EmployeeImportCandidate source) => new()
    {
        StageId = source.StageId,
        WorksheetName = source.WorksheetName,
        RowNumber = source.RowNumber,
        Employee = CloneEmployee(source.Employee ?? new Employee()),
    };

    private static Employee CloneEmployee(Employee e) => new()
    {
        Id = e.Id, EmployeeNumber = e.EmployeeNumber, FirstName = e.FirstName, LastName = e.LastName,
        FatherName = e.FatherName, NationalCode = e.NationalCode, PassportNumber = e.PassportNumber,
        BirthDate = e.BirthDate, Address = e.Address, Phone = e.Phone, Email = e.Email,
        Department = e.Department, Position = e.Position, BankAccount = e.BankAccount,
        CompanyCode = e.CompanyCode, HireDate = e.HireDate, ExitDate = e.ExitDate,
        Education = e.Education, AcademicDegree = e.AcademicDegree,
        MilitaryServiceStatus = e.MilitaryServiceStatus, MilitaryExemptionType = e.MilitaryExemptionType,
        MilitaryServiceEndDate = e.MilitaryServiceEndDate, IsActive = e.IsActive,
        IsDeleted = e.IsDeleted, DeletedAt = e.DeletedAt, AvatarColor = e.AvatarColor,
    };

    private static List<(string Raw, string Field, int Col)> DetectHeaders(IXLWorksheet ws, out int dataStart)
    {
        int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        var headers = new List<(string Raw, string Field, int Col)>();
        dataStart = 2;
        for (int c = 1; c <= lastCol; c++)
        {
            string raw = ws.Cell(1, c).GetString().Trim();
            if (raw.Length > 0) headers.Add((raw, NormalizeHeader(raw), c));
        }
        if (headers.Any(h => h.Field is "FirstName" or "LastName")) return headers;

        headers.Clear();
        for (int c = 1; c <= lastCol; c++)
        {
            string raw = ws.Cell(2, c).GetString().Trim();
            if (raw.Length > 0) headers.Add((raw, NormalizeHeader(raw), c));
        }
        dataStart = 3;
        return headers;
    }

    private static string NormalizeHeader(string h)
    {
        h = h.Trim();
        if (h.StartsWith("{") && h.EndsWith("}")) h = h[1..^1];
        return h switch
        {
            _ when h == S.FirstName || h == "نام" => "FirstName",
            _ when h == S.LastName || h == "نام خانوادگی" => "LastName",
            _ when h == S.FatherName || h == "نام پدر" => "FatherName",
            _ when h == S.NationalCode || h == "کد ملی" => "NationalCode",
            _ when h == S.Passport || h == "شماره شناسنامه" || h == "شماره گذرنامه" => "PassportNumber",
            _ when h == S.BirthDate || h == "تاریخ تولد" => "BirthDate",
            _ when h == S.Phone || h == "تلفن" || h == "تلفن همراه" => "Phone",
            _ when h == S.Department || h == "دپارتمان" => "Department",
            _ when h == S.Position || h == "سمت" => "Position",
            _ when h == S.CompanyCode || h == "کد شرکت" => "CompanyCode",
            _ when h == S.BankAccount || h == "شماره حساب بانکی" || h == "شماره بانکی" => "BankAccount",
            _ when h == S.HireDate || h == "تاریخ استخدام" => "HireDate",
            _ when h == S.ExitDate || h == "تاریخ خروج" => "ExitDate",
            _ when h == S.Education || h == "آموزش" => "Education",
            _ when h == S.AcademicDegree || h == "مدرک تحصیلی" => "AcademicDegree",
            _ when h == S.MilitaryStatus || h == "وضعیت خدمت" => "MilitaryServiceStatus",
            _ when h == S.MilitaryExemptionType || h == "نوع معافیت" => "MilitaryExemptionType",
            _ when h == S.MilitaryServiceEndDate || h == "تاریخ اتمام خدمت" => "MilitaryServiceEndDate",
            _ when h == S.Address || h == "آدرس" => "Address",
            _ when h == S.Email => "Email",
            _ when h == S.EmpNumber || h == "شماره پرسنلی" => "EmployeeNumber",
            _ when h == S.Status || h == "وضعیت" => "IsActive",
            _ when h == S.RowNum || h == "ردیف" => "Row",
            _ when h == S.ErrorColumn => "Errors",
            _ when h == S.Worksheet => "Sheet",
            _ => h,
        };
    }

    private static DateTime? ParseDate(string raw)
    {
        raw = ToLatin(raw ?? "").Trim();
        if (raw.Length == 0) return null;
        var parts = raw.Split('/', '-');
        if (parts.Length == 3 && int.TryParse(parts[0], out int y) && y is >= 1300 and <= 1500)
        {
            var shamsi = ShamsiDate.FromShamsi($"{parts[0]}/{parts[1]}/{parts[2]}");
            if (shamsi.HasValue) return shamsi;
        }
        return DateTime.TryParse(raw, out var g) ? g : null;
    }

    private static bool IsActiveValue(string value)
    {
        string v = ToLatin(value ?? "").Trim();
        return v.Length == 0 || v.Equals("1", StringComparison.OrdinalIgnoreCase)
            || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || v.Equals(S.Active, StringComparison.Ordinal) || v.Equals(S.Yes, StringComparison.Ordinal);
    }

    private static string ToLatin(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var sb = new System.Text.StringBuilder(value.Length);
        foreach (char c in value)
            sb.Append(c switch
            {
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (c - '\u06F0')),
                >= '\u0660' and <= '\u0669' => (char)('0' + (c - '\u0660')),
                _ => c,
            });
        return sb.ToString();
    }
}
