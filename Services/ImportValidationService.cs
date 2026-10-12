using EmployeeManagement.Helpers;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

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
        public int RowNumber { get; set; }
        public Employee Employee { get; set; } = new();
        public List<string> Errors { get; set; } = [];
        public bool IsDuplicate { get; set; }
        /// <summary>Where the duplicate was found: <see cref="S.DuplicateInSystem"/> or <see cref="S.DuplicateInFile"/>.</summary>
        public string? DuplicateReason { get; set; }
        /// <summary>Row number of the earlier row in the same file, when the duplicate is inside the file.</summary>
        public int? DuplicateOfRow { get; set; }
        public bool IsValid => Errors.Count == 0 && !IsDuplicate;
        public string ErrorSummary => string.Join(" | ", Errors);
    }

    /// <summary>
    /// Normalises a national code for comparison: Persian and Arabic digits become ASCII,
    /// spaces and separators are dropped. So "۰۱۲۳ ۴۵۶۷۸۹" and "0123456789" are one code.
    /// </summary>
    public static string NormalizeNationalCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var sb = new System.Text.StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            int d = c switch
            {
                >= '۰' and <= '۹' => c - '۰',              // Persian ۰-۹
                >= '٠' and <= '٩' => c - '٠',              // Arabic ٠-٩
                _ => char.IsDigit(c) ? c - '0' : -1,
            };
            if (d >= 0) sb.Append((char)('0' + d));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Validate a list of employees for import.
    /// Checks: required fields, formats, and duplicates by national code — against the
    /// system and inside the file itself.
    /// </summary>
    public static List<ImportRow> ValidateForImport(List<Employee> employees, int startRowNum = 1)
    {
        // National codes already in the system.
        var systemNCs = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (var e in EmployeeService.GetAll().Concat(EmployeeService.GetDeleted()))
            {
                var nc = NormalizeNationalCode(e.NationalCode);
                if (nc.Length > 0) systemNCs.Add(nc);
            }
        }
        catch { }

        // National codes seen earlier in this file.
        var fileNCs = new Dictionary<string, int>(StringComparer.Ordinal);

        var results = new List<ImportRow>(employees.Count);

        for (int i = 0; i < employees.Count; i++)
        {
            var emp = employees[i];
            var row = new ImportRow { RowNumber = startRowNum + i, Employee = emp };

            // ── Required fields ──
            if (string.IsNullOrWhiteSpace(emp.FirstName))
                row.Errors.Add(S.LabelValue(S.FirstName, S.NCRequired));

            if (string.IsNullOrWhiteSpace(emp.LastName))
                row.Errors.Add(S.LabelValue(S.LastName, S.NCRequired));

            if (string.IsNullOrWhiteSpace(emp.FatherName))
                row.Errors.Add(S.LabelValue(S.FatherName, S.NCRequired));

            var phone = emp.Phone?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(phone))
                row.Errors.Add(S.LabelValue(S.Phone, S.NCRequired));

            var bankAcc = NormalizeBankAccount(emp.BankAccount);
            if (string.IsNullOrWhiteSpace(bankAcc))
                row.Errors.Add(S.LabelValue(S.BankAccount, S.NCRequired));

            // ── National code: the one and only duplicate key ──
            var nc = NormalizeNationalCode(emp.NationalCode);
            if (nc.Length == 0)
                row.Errors.Add(S.LabelValue(S.NationalCode, S.NCRequired));
            else if (nc.Length != 10)
                row.Errors.Add(S.LabelValue(S.NationalCode, S.NC10Digits));
            else if (systemNCs.Contains(nc))
            {
                row.IsDuplicate = true;
                row.DuplicateReason = S.DuplicateInSystem;
            }
            else if (fileNCs.TryGetValue(nc, out int firstRow))
            {
                row.IsDuplicate = true;
                row.DuplicateOfRow = firstRow;
                row.DuplicateReason = S.DuplicateInFile;
            }
            else
            {
                fileNCs[nc] = row.RowNumber;
            }

            // ── Bank account format ──
            if (bankAcc.Length > 0 && bankAcc.Length != 24)
                row.Errors.Add(S.LabelValue(S.BankAccount, S.BankAccount24));

            // ── Phone format ──
            var ph = StripSeparators(phone);
            if (ph.Length > 0 && (ph.Length < 8 || !ph.All(char.IsDigit)))
                row.Errors.Add(S.LabelValue(S.Phone, S.NC10Digits));

            // ── Dates ──
            if (emp.BirthDate > DateTime.Today)
                row.Errors.Add(S.LabelValue(S.BirthDate, S.BirthInPast));

            if (emp.ExitDate.HasValue && emp.HireDate.HasValue && emp.ExitDate.Value < emp.HireDate.Value)
                row.Errors.Add(S.LabelValue(S.ExitDate, S.ExitAfterHire));

            results.Add(row);
        }

        return results;
    }

    private static string StripSeparators(string value)
        => value.Replace(" ", "").Replace("-", "").Replace("+", "").Replace("(", "").Replace(")", "");

    private static string NormalizeBankAccount(string? value) => StripSeparators((value ?? "").Trim());
}
