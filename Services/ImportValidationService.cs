using EmployeeManagement.Helpers;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// A source row that can be kept after an import attempt. Keeping the sheet and physical row is
/// important when a workbook has more than one worksheet: a user can correct a staged row without
/// having to guess which tab it originally came from.
/// </summary>
public sealed class EmployeeImportCandidate
{
    /// <summary>
    /// Stable local identity for a staged row. It is deliberately independent from the visible
    /// worksheet/row label so two different workbooks can both contain «Sheet1 / row 2» without
    /// one recovery record replacing the other.
    /// </summary>
    public string StageId { get; set; } = string.Empty;
    public string WorksheetName { get; set; } = string.Empty;
    public int RowNumber { get; set; }
    public Employee Employee { get; set; } = new();
}

/// <summary>
/// Validates employee data before import.
/// <para>
/// Duplicate detection is keyed on the national code and nothing else — no name, phone,
/// department or company-code heuristics — because a national code is the only identifier
/// in an employee file that is guaranteed unique per person. Everything else in a row is
/// free text that two different people can share, so matching on it would report people as
/// duplicates who are not.
/// </para>
/// </summary>
public static class ImportValidationService
{
    public class ImportRow
    {
        /// <summary>Stable local identity used by the persistent recovery queue.</summary>
        public string StageId { get; set; } = string.Empty;
        /// <summary>Visible source worksheet. Empty is used only by older callers without a workbook source.</summary>
        public string WorksheetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public Employee Employee { get; set; } = new();
        public List<string> Errors { get; set; } = [];
        public bool IsDuplicate { get; set; }
        /// <summary>Where the duplicate was found: <see cref="S.DuplicateInSystem"/> or <see cref="S.DuplicateInFile"/>.</summary>
        public string? DuplicateReason { get; set; }
        /// <summary>Row number of the earlier row in the same workbook, when applicable.</summary>
        public int? DuplicateOfRow { get; set; }
        /// <summary>Worksheet of the earlier duplicate when the workbook has multiple sheets.</summary>
        public string? DuplicateOfWorksheet { get; set; }
        /// <summary>Full name of the employee this row's national code belongs to (system or file).</summary>
        public string? DuplicateEmployeeName { get; set; }
        /// <summary>Department of that matching employee, when known.</summary>
        public string? DuplicateEmployeeDepartment { get; set; }
        /// <summary>The national code both rows share.</summary>
        public string? DuplicateNationalCode { get; set; }
        public bool IsValid => Errors.Count == 0 && !IsDuplicate;
        public string ErrorSummary => string.Join(" | ", Errors);

        public EmployeeImportCandidate ToCandidate() => new()
        {
            StageId = StageId,
            WorksheetName = WorksheetName,
            RowNumber = RowNumber,
            Employee = Employee,
        };
    }

    /// <summary>
    /// Normalises a national code for comparison: Persian and Arabic digits become ASCII,
    /// spaces and hyphens are dropped. Other characters are preserved so validation can
    /// reject them instead of silently turning an invalid value into a valid-looking code.
    /// So "۰۱۲۳ ۴۵۶۷۸۹" and "0123456789" are one code.
    /// </summary>
    public static string NormalizeNationalCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var sb = new System.Text.StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            int d = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= '۰' and <= '۹' => c - '۰',              // Persian ۰-۹
                >= '٠' and <= '٩' => c - '٠',              // Arabic ٠-٩
                _ => -1,
            };
            if (d >= 0) sb.Append((char)('0' + d));
            else if (c is not (' ' or '-' or '\t')) sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>The single canonical validity rule used by every employee write path.</summary>
    public static bool IsValidNationalCode(string? raw)
    {
        string normalized = NormalizeNationalCode(raw);
        return normalized.Length == 10 && IsAsciiDigits(normalized);
    }

    /// <summary>Normalizes a phone for validation without changing the value shown to the user.</summary>
    public static string NormalizePhone(string? value) => StripSeparators(value?.Trim() ?? string.Empty);

    /// <summary>Validates a phone when supplied; a blank manual-entry phone remains allowed.</summary>
    public static bool IsValidPhone(string? value)
    {
        string normalized = NormalizePhone(value);
        return normalized.Length == 0 || (normalized.Length >= 8 && IsAsciiDigits(normalized));
    }

    /// <summary>Normalizes a bank account for the 24-digit format check.</summary>
    public static string NormalizeBankAccount(string? value) => StripSeparators((value ?? string.Empty).Trim());

    /// <summary>Validates a bank account when supplied; blank is allowed for manual entry.</summary>
    public static bool IsValidBankAccount(string? value)
    {
        string normalized = NormalizeBankAccount(value);
        return normalized.Length == 0 || (normalized.Length == 24 && IsAsciiDigits(normalized));
    }

    /// <summary>Company codes are nonempty ASCII decimal numbers after keyboard digit conversion.</summary>
    public static bool IsValidCompanyCode(string? value)
    {
        string normalized = PersianDigits.ToLatin(value?.Trim());
        return normalized.Length > 0 && IsAsciiDigits(normalized);
    }

    private static bool IsAsciiDigits(string value) => value.All(c => c is >= '0' and <= '9');

    /// <summary>
    /// Backward-compatible validation entry point for a single worksheet/list source.
    /// </summary>
    public static List<ImportRow> ValidateForImport(List<Employee> employees, int startRowNum = 1)
        => ValidateForImport(employees.Select((employee, index) => new EmployeeImportCandidate
        {
            RowNumber = startRowNum + index,
            Employee = employee,
        }));

    /// <summary>
    /// Validate rows from one or more worksheets. National-code duplicate detection spans the
    /// entire supplied workbook, not just one sheet, and each result retains its own source.
    /// </summary>
    public static List<ImportRow> ValidateForImport(IEnumerable<EmployeeImportCandidate> candidates)
    {
        var sourceRows = candidates?.ToList() ?? [];

        // National codes already in the system. Use an unrestricted internal read so a scoped
        // operator cannot accidentally add a second national code that exists in another unit.
        var systemByNC = new Dictionary<string, Employee>(StringComparer.Ordinal);
        // Do not turn a failed database read into an empty duplicate map. Callers already
        // surface validation exceptions; continuing here could approve a duplicate row.
        foreach (var e in EmployeeService.GetAllForImportValidation())
        {
            var nc = NormalizeNationalCode(e.NationalCode);
            if (nc.Length > 0 && !systemByNC.ContainsKey(nc)) systemByNC[nc] = e;
        }

        // National codes seen earlier in this workbook.
        var fileNCs = new Dictionary<string, (int RowNumber, string WorksheetName, Employee Employee)>(StringComparer.Ordinal);
        var results = new List<ImportRow>(sourceRows.Count);

        foreach (EmployeeImportCandidate candidate in sourceRows)
        {
            Employee emp = candidate.Employee ?? new Employee();
            var row = new ImportRow
            {
                StageId = candidate.StageId ?? string.Empty,
                WorksheetName = candidate.WorksheetName ?? string.Empty,
                RowNumber = candidate.RowNumber,
                Employee = emp,
            };

            // ── Required fields ──
            // Each message names its own field: the text after the colon is the generic
            // "الزامی است", never another field's message (a missing bank account used to
            // be reported as "کد ملی الزامی است" because NCRequired was reused for all).
            if (string.IsNullOrWhiteSpace(emp.FirstName))
                row.Errors.Add(S.LabelValue(S.FirstName, S.RequiredField));

            if (string.IsNullOrWhiteSpace(emp.LastName))
                row.Errors.Add(S.LabelValue(S.LastName, S.RequiredField));

            if (string.IsNullOrWhiteSpace(emp.FatherName))
                row.Errors.Add(S.LabelValue(S.FatherName, S.RequiredField));

            var ph = NormalizePhone(emp.Phone);
            if (ph.Length == 0)
                row.Errors.Add(S.LabelValue(S.Phone, S.RequiredField));

            var bankAcc = NormalizeBankAccount(emp.BankAccount);
            // Company code is mandatory for imported employees: without it a row is a
            // correction task, never a database write. It must also be purely numeric —
            // letters or symbols in it make the row a correction task too.
            var companyCode = PersianDigits.ToLatin(emp.CompanyCode?.Trim());
            if (string.IsNullOrWhiteSpace(companyCode))
                row.Errors.Add(S.LabelValue(S.CompanyCode, S.RequiredField));
            else if (!IsValidCompanyCode(companyCode))
                row.Errors.Add(S.LabelValue(S.CompanyCode, S.CompanyCodeNumeric));

            // ── National code: the one and only duplicate key ──
            var nc = NormalizeNationalCode(emp.NationalCode);
            if (nc.Length == 0)
                row.Errors.Add(S.LabelValue(S.NationalCode, S.RequiredField));
            else if (!IsValidNationalCode(nc))
                row.Errors.Add(S.LabelValue(S.NationalCode, S.NC10Digits));
            else if (systemByNC.TryGetValue(nc, out var systemEmployee))
            {
                row.IsDuplicate = true;
                row.DuplicateReason = S.DuplicateInSystem;
                row.DuplicateEmployeeName = systemEmployee.FullName;
                row.DuplicateEmployeeDepartment = systemEmployee.Department;
                row.DuplicateNationalCode = nc;
            }
            else if (fileNCs.TryGetValue(nc, out var first))
            {
                row.IsDuplicate = true;
                row.DuplicateOfRow = first.RowNumber;
                row.DuplicateOfWorksheet = first.WorksheetName;
                row.DuplicateReason = S.DuplicateInFile;
                row.DuplicateEmployeeName = first.Employee.FullName;
                row.DuplicateEmployeeDepartment = first.Employee.Department;
                row.DuplicateNationalCode = nc;
            }
            else
            {
                fileNCs[nc] = (row.RowNumber, row.WorksheetName, emp);
            }

            // ── Bank account format ──
            // Optional since now: blank is fine, but a provided account (Excel import)
            // must be exactly 24 digits — anything else is a correction task.
            if (bankAcc.Length > 0 && !IsValidBankAccount(bankAcc))
                row.Errors.Add(S.LabelValue(S.BankAccount, S.BankAccount24Digits));

            // ── Phone format ──
            if (ph.Length > 0 && !IsValidPhone(ph))
                row.Errors.Add(S.LabelValue(S.Phone, S.PhoneInvalid));

            // ── Dates ──
            // BirthDate is a non-nullable model field because the SQL schema requires it. The
            // correction grid represents a deliberately cleared value as DateTime.MinValue so it
            // remains a normal validation error instead of reaching a database write/crash.
            if (emp.BirthDate == DateTime.MinValue)
                row.Errors.Add(S.LabelValue(S.BirthDate, S.EnterDate));
            else if (emp.BirthDate > DateTime.Today)
                row.Errors.Add(S.LabelValue(S.BirthDate, S.BirthInPast));

            if (emp.ExitDate.HasValue && emp.HireDate.HasValue && emp.ExitDate.Value < emp.HireDate.Value)
                row.Errors.Add(S.LabelValue(S.ExitDate, S.ExitAfterHire));

            results.Add(row);
        }

        return results;
    }

    /// <summary>
    /// Human-readable duplicate explanation naming the exact employee the national code
    /// belongs to, so the operator can find that person instead of hunting for the code.
    /// </summary>
    public static string DescribeDuplicate(ImportRow row)
    {
        if (!row.IsDuplicate) return row.ErrorSummary ?? string.Empty;
        string nc = NormalizeNationalCode(row.DuplicateNationalCode ?? row.Employee.NationalCode);
        string who = string.IsNullOrWhiteSpace(row.DuplicateEmployeeName) ? "" : row.DuplicateEmployeeName.Trim();
        string dept = string.IsNullOrWhiteSpace(row.DuplicateEmployeeDepartment) ? "" : row.DuplicateEmployeeDepartment.Trim();
        string match = who.Length == 0 ? "" : $" — {S.DuplicateWith}: {who}" +
            (dept.Length == 0 ? "" : $" ({dept})") +
            (nc.Length == 0 ? "" : $" — {S.NationalCode} {nc}");
        if (row.DuplicateOfRow.HasValue)
            return $"{row.DuplicateReason} — {S.Worksheet} {row.DuplicateOfWorksheet ?? row.WorksheetName}، {S.RowNum} {row.DuplicateOfRow}{match}";
        return $"{row.DuplicateReason}{match}";
    }

    private static string StripSeparators(string value)
        => PersianDigits.ToLatin(value)
            .Replace(" ", "").Replace("-", "").Replace("+", "").Replace("(", "").Replace(")", "");
}
