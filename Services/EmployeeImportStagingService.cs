using System.Text;
using System.Text.Json;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// Durable scratch space for employee-import rows that were not written to the database. The
/// stage belongs to the local application profile, rather than the source workbook or template
/// folder, so a user can close the app, reopen the dedicated correction page, edit the rows, and
/// retry. It intentionally survives parsing a different workbook as well.
/// </summary>
public static class EmployeeImportStagingService
{
    private const string FileName = "employee-import-staging.json";
    private static readonly object Sync = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private sealed class StageDocument
    {
        public DateTime SavedAt { get; set; }
        public List<EmployeeImportCandidate> Rows { get; set; } = [];
    }

    private static string FolderPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "EmployeeManagement");

    private static string StagePath => Path.Combine(FolderPath, FileName);

    public static int Count
    {
        get
        {
            lock (Sync)
                return NormalizeRows(ReadUnsafe().Rows).Count;
        }
    }

    /// <summary>Loads the persistent correction queue and makes old/null JSON values safe to edit.</summary>
    public static List<EmployeeImportCandidate> Load()
    {
        lock (Sync)
        {
            // Read from disk each time; callers may freely edit the returned object graph and
            // explicitly persist it with Save without mutating an in-memory global cache.
            // Persist normalization too: legacy rows that did not have a StageId need that ID to
            // remain stable between this load and a later Remove call after successful import.
            var rows = NormalizeRows(ReadUnsafe().Rows);
            if (rows.Count > 0) WriteUnsafe(rows);
            return rows;
        }
    }

    /// <summary>Replaces the complete correction queue after an editor saves its latest state.</summary>
    public static void Save(IEnumerable<ImportValidationService.ImportRow> rows)
        => Save(rows.Select(row => row.ToCandidate()));

    /// <summary>Replaces the complete correction queue after an editor saves its latest state.</summary>
    public static void Save(IEnumerable<EmployeeImportCandidate> rows)
    {
        lock (Sync)
            WriteUnsafe(NormalizeRows(rows));
    }

    /// <summary>
    /// Adds newly discovered invalid rows without discarding rows saved from earlier workbooks.
    /// A local correction already saved for the same source row remains authoritative, so merely
    /// reopening/re-parsing its original workbook can never overwrite the user's edits.
    /// </summary>
    public static void Merge(IEnumerable<ImportValidationService.ImportRow> rows)
        => Merge(rows.Select(row => row.ToCandidate()));

    public static void Merge(IEnumerable<EmployeeImportCandidate> rows)
    {
        lock (Sync)
        {
            var merged = NormalizeRows(ReadUnsafe().Rows);
            var positions = merged
                .Select((row, index) => (StageId: row.StageId, Position: index))
                .ToDictionary(item => item.StageId, item => item.Position, StringComparer.Ordinal);

            foreach (EmployeeImportCandidate candidate in NormalizeRows(rows))
            {
                if (positions.ContainsKey(candidate.StageId)) continue;
                positions[candidate.StageId] = merged.Count;
                merged.Add(candidate);
            }
            WriteUnsafe(merged);
        }
    }

    /// <summary>Removes only the staged rows that were successfully imported or deliberately deleted.</summary>
    public static void Remove(IEnumerable<string> stageIds)
    {
        var ids = new HashSet<string>(stageIds.Where(id => !string.IsNullOrWhiteSpace(id)), StringComparer.Ordinal);
        if (ids.Count == 0) return;

        lock (Sync)
        {
            var rows = NormalizeRows(ReadUnsafe().Rows);
            rows.RemoveAll(row => ids.Contains(row.StageId));
            WriteUnsafe(rows);
        }
    }

    public static void Clear()
    {
        lock (Sync) TryDeleteUnsafe();
    }

    private static List<EmployeeImportCandidate> NormalizeRows(IEnumerable<EmployeeImportCandidate>? rows)
    {
        var normalized = new List<EmployeeImportCandidate>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (EmployeeImportCandidate? candidate in rows ?? [])
        {
            if (candidate is null) continue;
            candidate.StageId = string.IsNullOrWhiteSpace(candidate.StageId)
                ? Guid.NewGuid().ToString("N")
                : candidate.StageId.Trim();
            while (!seenIds.Add(candidate.StageId)) candidate.StageId = Guid.NewGuid().ToString("N");

            candidate.WorksheetName ??= string.Empty;
            candidate.Employee ??= new Employee();
            NormalizeEmployee(candidate.Employee);
            normalized.Add(candidate);
        }
        return normalized;
    }

    /// <summary>
    /// JSON written by an older app build or manually edited by a user can contain null string
    /// fields. Turn each into an empty string before a DataGridView or validation code touches
    /// it, so intentionally blanking a field can never crash the correction page.
    /// </summary>
    private static void NormalizeEmployee(Employee employee)
    {
        employee.FirstName ??= string.Empty;
        employee.LastName ??= string.Empty;
        employee.FatherName ??= string.Empty;
        employee.NationalCode ??= string.Empty;
        employee.PassportNumber ??= string.Empty;
        employee.Address ??= string.Empty;
        employee.Phone ??= string.Empty;
        employee.Email ??= string.Empty;
        employee.Department ??= string.Empty;
        employee.Position ??= string.Empty;
        employee.BankAccount ??= string.Empty;
        employee.CompanyCode ??= string.Empty;
        employee.Education ??= string.Empty;
        employee.AcademicDegree ??= string.Empty;
        employee.MilitaryServiceStatus ??= string.Empty;
        employee.MilitaryExemptionType ??= string.Empty;
        employee.AvatarColor ??= "#4A8CDC";
    }

    private static StageDocument ReadUnsafe()
    {
        try
        {
            if (!File.Exists(StagePath)) return new StageDocument();
            return JsonSerializer.Deserialize<StageDocument>(File.ReadAllText(StagePath)) ?? new StageDocument();
        }
        catch
        {
            // A partial/manual edit must not make employee import unusable. The original file is
            // left untouched for support/recovery rather than silently overwriting it.
            return new StageDocument();
        }
    }

    private static void WriteUnsafe(List<EmployeeImportCandidate> rows)
    {
        if (rows.Count == 0)
        {
            TryDeleteUnsafe();
            return;
        }

        try
        {
            Directory.CreateDirectory(FolderPath);
            var document = new StageDocument { SavedAt = DateTime.Now, Rows = rows };
            string temp = StagePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(document, JsonOptions), new UTF8Encoding(false));
            File.Move(temp, StagePath, overwrite: true);
        }
        catch
        {
            // Staging is a recovery aid. A read-only profile must never stop the normal
            // preview/import workflow; the live page still keeps the rows in memory.
        }
    }

    private static void TryDeleteUnsafe()
    {
        try
        {
            if (File.Exists(StagePath)) File.Delete(StagePath);
        }
        catch { }
    }
}
