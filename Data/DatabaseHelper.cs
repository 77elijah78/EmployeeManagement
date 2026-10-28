using Microsoft.Data.SqlClient;

namespace EmployeeManagement.Data;

/// <summary>
/// SQL Server connection manager.
///
/// The database is set up separately on the server using the SQL scripts
/// in the /Database folder. This class only provides connections.
///
/// Connection resolution order (first hit wins):
///   1. Environment variable EMPLOYEE_MANAGEMENT_CONNECTION_STRING (deployment override).
///   2. The connection last saved from the app itself (login-screen instance picker or the
///      Settings screen) — stored per Windows user under %LocalAppData%\EmployeeManagement,
///      so changing the instance in the UI survives a restart and needs no code change.
///   3. Local development default (Windows Authentication against localhost).
///
/// If only the server/instance was ever changed in the UI, that instance is applied on top
/// of whichever base connection string was resolved, so SQL-auth credentials coming from
/// the environment variable are never overwritten by the picker.
/// </summary>
public static class DatabaseHelper
{
    private const string LocalDevelopmentConnection =
        "Server=localhost;Database=EmployeeManagementDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=True;";

    private static readonly string ConfigFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EmployeeManagement");
    private static readonly string ConnectionFile = Path.Combine(ConfigFolder, "connection.txt");
    private static readonly string InstanceFile = Path.Combine(ConfigFolder, "instance.txt");

    private static string _connectionString = ResolveConnectionString();

    public static string ConnectionString
    {
        get => _connectionString;
        set
        {
            // Validate + normalise through the builder so a malformed string typed in
            // Settings can never replace a working one and brick every later data call.
            // A malformed value is ignored here (the old string keeps working); callers
            // that need to report the problem use TryApplyConnectionString instead.
            if (TryApplyConnectionString(value, out _)) return;
        }
    }

    /// <summary>Applies and persists a connection string. Returns false (keeping the
    /// current one) when the text is not a valid connection string.</summary>
    public static bool TryApplyConnectionString(string? value, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(value)) { error = "Connection string is empty."; return false; }
        try
        {
            var builder = new SqlConnectionStringBuilder(value.Trim());
            _connectionString = builder.ConnectionString;
            SavePersisted(builder);
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    private static string ResolveConnectionString()
    {
        string? configured = Environment.GetEnvironmentVariable("EMPLOYEE_MANAGEMENT_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(configured)) return ApplySavedInstance(configured.Trim());

        string? saved = ReadFile(ConnectionFile);
        if (!string.IsNullOrWhiteSpace(saved)) return saved.Trim();

        return ApplySavedInstance(LocalDevelopmentConnection);
    }

    private static string ApplySavedInstance(string baseConnectionString)
    {
        string? instance = ReadFile(InstanceFile);
        if (string.IsNullOrWhiteSpace(instance)) return baseConnectionString;
        try
        {
            var builder = new SqlConnectionStringBuilder(baseConnectionString) { DataSource = instance.Trim() };
            return builder.ConnectionString;
        }
        catch { return baseConnectionString; }
    }

    private static void SavePersisted(SqlConnectionStringBuilder builder)
    {
        try
        {
            Directory.CreateDirectory(ConfigFolder);
            File.WriteAllText(ConnectionFile, builder.ConnectionString);
            if (!string.IsNullOrWhiteSpace(builder.DataSource))
                File.WriteAllText(InstanceFile, builder.DataSource);
        }
        catch { /* persistence is best-effort; the in-memory value still applies this run */ }
    }

    private static string? ReadFile(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; }
        catch { return null; }
    }

    /// <summary>The server/instance part of the current connection string (e.g. <c>.\SQLEXPRESS</c>).</summary>
    public static string ServerInstance
    {
        get
        {
            try { return new SqlConnectionStringBuilder(_connectionString).DataSource; }
            catch { return string.Empty; }
        }
    }

    /// <summary>
    /// Instances offered on the login screen. Typed values are also accepted there, so any
    /// <c>host</c>, <c>host\INSTANCE</c> or <c>host,port</c> can be entered without recompiling.
    /// </summary>
    public static IReadOnlyList<string> KnownInstances
    {
        get
        {
            var instances = new List<string> { ".", "localhost", @".\SQLEXPRESS", @"localhost\SQLEXPRESS", "(localdb)\\MSSQLLocalDB" };
            string current = ServerInstance;
            if (!string.IsNullOrWhiteSpace(current) && !instances.Contains(current, StringComparer.OrdinalIgnoreCase))
                instances.Insert(0, current);
            string? saved = ReadFile(InstanceFile);
            if (!string.IsNullOrWhiteSpace(saved) && !instances.Contains(saved.Trim(), StringComparer.OrdinalIgnoreCase))
                instances.Insert(0, saved.Trim());
            return instances;
        }
    }

    /// <summary>
    /// Points the app at another SQL Server instance, keeping the database name and the
    /// authentication already present in the connection string, and persists the choice.
    /// </summary>
    public static void SetServerInstance(string instance)
    {
        if (string.IsNullOrWhiteSpace(instance)) return;
        var builder = new SqlConnectionStringBuilder(_connectionString) { DataSource = instance.Trim() };
        if (string.IsNullOrWhiteSpace(builder.InitialCatalog)) builder.InitialCatalog = "EmployeeManagementDB";
        builder.TrustServerCertificate = true;
        _connectionString = builder.ConnectionString;
        SavePersisted(builder);
    }

    /// <summary>Creates a new connection to the database.</summary>
    public static SqlConnection GetConnection() => new(ConnectionString);

    /// <summary>
    /// Tests the connection to the server. Returns null on success,
    /// or the error message on failure.
    /// </summary>
    public static string? TestConnection()
    {
        try
        {
            using var conn = GetConnection();
            conn.Open();
            return null; // success
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    // Tables/columns the current code reads or writes. A production database created with an
    // older script set (e.g. before 07/08) connects fine but then fails on INSERT/SELECT with
    // "Invalid column name" — exactly the failure that mock mode can never reproduce.
    private static readonly (string Table, string[] Columns)[] RequiredSchema =
    [
        ("Users", ["Id", "Username", "PasswordHash", "FullName", "Role", "IsRoot", "Permissions", "DepartmentScopes", "CreatedAt"]),
        ("Departments", ["Id", "Name", "ColorHex", "HeadName", "DeputyName", "ManagerName"]),
        ("Employees", ["Id", "EmployeeNumber", "FirstName", "LastName", "FatherName", "NationalCode", "PassportNumber",
                       "BirthDate", "Address", "Phone", "Email", "Department", "Position", "BankAccount", "CompanyCode",
                       "HireDate", "ExitDate", "Education", "AcademicDegree", "MilitaryServiceStatus",
                       "MilitaryExemptionType", "MilitaryServiceEndDate", "IsActive", "IsDeleted", "DeletedAt", "AvatarColor"]),
        ("Orders", ["Id", "EmployeeId", "OrderType", "Title", "Description", "Priority", "Status", "CreatedAt", "DueDate", "CompletedAt", "CreatedByUserId"]),
        ("TimeLogs", ["Id", "EmployeeId", "Category", "LogDate", "Hours", "Notes"]),
    ];

    /// <summary>
    /// Returns the tables/columns the app needs but the connected database does not have
    /// (empty list = schema is complete). Run Database/09_ProductionFixes.sql to repair.
    /// Never throws: a connection failure is reported by <see cref="TestConnection"/> instead.
    /// </summary>
    public static IReadOnlyList<string> GetMissingSchemaObjects()
    {
        var missing = new List<string>();
        try
        {
            using var conn = GetConnection();
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT TABLE_NAME, COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = 'dbo'
                """;
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) present.Add($"{reader.GetString(0)}.{reader.GetString(1)}");

            foreach (var (table, columns) in RequiredSchema)
            {
                if (!present.Any(p => p.StartsWith(table + ".", StringComparison.OrdinalIgnoreCase)))
                {
                    missing.Add($"جدول {table}");
                    continue;
                }
                missing.AddRange(columns.Where(c => !present.Contains($"{table}.{c}")).Select(c => $"{table}.{c}"));
            }
        }
        catch { /* connection problems are surfaced separately */ }
        return missing;
    }
}
