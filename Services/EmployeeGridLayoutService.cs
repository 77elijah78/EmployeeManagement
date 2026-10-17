using System.Text;
using System.Text.Json;

namespace EmployeeManagement.Services;

/// <summary>
/// Persists the Employees grid personalisation (visible columns, their order and widths)
/// in the local application profile — never in the production database — so a layout
/// chosen once is restored on the next launch. A missing/corrupt file simply falls
/// back to the defaults supplied by the caller.
/// </summary>
public static class EmployeeGridLayoutService
{
    private const string FileName = "employees-grid-layout.json";
    private static readonly object Sync = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public sealed class Layout
    {
        public List<string> VisibleColumns { get; set; } = [];
        public List<string> ColumnOrder { get; set; } = [];
        public Dictionary<string, int> Widths { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "EmployeeManagement", FileName);

    public static Layout Load(IReadOnlyList<string> defaults)
    {
        lock (Sync)
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var layout = JsonSerializer.Deserialize<Layout>(File.ReadAllText(FilePath));
                    if (layout is not null && layout.VisibleColumns.Count > 0)
                        return layout;
                }
            }
            catch { /* fall through to defaults */ }
            return new Layout { VisibleColumns = defaults.ToList(), ColumnOrder = defaults.ToList() };
        }
    }

    public static void Save(Layout layout)
    {
        lock (Sync)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(layout, JsonOptions), new UTF8Encoding(false));
                File.Move(temp, FilePath, overwrite: true);
            }
            catch { /* personalisation is best-effort; never break the page over it */ }
        }
    }
}
