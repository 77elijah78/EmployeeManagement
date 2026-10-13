using System.Text;
using System.Text.Json;

namespace EmployeeManagement.Services;

/// <summary>
/// Durable scratch space for employee-import rows that were not written to the database. The
/// stage belongs to the local application profile, rather than the source workbook or template
/// folder, so a user can close the app, reopen the import page, correct the rows, and retry.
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
                return ReadUnsafe().Rows.Count;
        }
    }

    public static List<EmployeeImportCandidate> Load()
    {
        lock (Sync)
        {
            // Return newly deserialized objects, so grid editing cannot mutate an in-memory
            // cache before the user intentionally saves/retries it.
            return ReadUnsafe().Rows;
        }
    }

    public static void Save(IEnumerable<ImportValidationService.ImportRow> rows)
        => Save(rows.Select(row => row.ToCandidate()));

    public static void Save(IEnumerable<EmployeeImportCandidate> rows)
    {
        lock (Sync)
        {
            var document = new StageDocument
            {
                SavedAt = DateTime.Now,
                Rows = rows.Where(row => row.Employee is not null).ToList(),
            };

            if (document.Rows.Count == 0)
            {
                TryDeleteUnsafe();
                return;
            }

            try
            {
                Directory.CreateDirectory(FolderPath);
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
    }

    public static void Clear()
    {
        lock (Sync) TryDeleteUnsafe();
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

    private static void TryDeleteUnsafe()
    {
        try
        {
            if (File.Exists(StagePath)) File.Delete(StagePath);
        }
        catch { }
    }
}
