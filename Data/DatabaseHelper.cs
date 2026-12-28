using Microsoft.Data.SqlClient;

namespace EmployeeManagement.Data;

/// <summary>
/// SQL Server connection manager. Only SQL Server instances on the local computer are
/// accepted; remote database hosts are intentionally not supported.
///
/// The database is set up separately on the server using the SQL scripts
/// in the /Database folder. This class only provides connections.
///
/// Connection resolution order (first hit wins):
///   1. Environment variable EMPLOYEE_MANAGEMENT_CONNECTION_STRING (deployment override).
///   2. The local connection last saved from the app itself (login-screen instance picker) —
///      stored per Windows user under %LocalAppData%\EmployeeManagement, so changing the
///      local instance in the UI survives a restart and needs no code change. Remote hosts
///      and password-bearing saved files are rejected.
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

    public const string LocalOnlyError = "فقط اتصال به SQL Server روی همین کامپیوتر مجاز است";
    private static string? _configurationError;

    /// <summary>Explains why a non-local saved/environment connection was not used.</summary>
    public static string? ConfigurationError => _configurationError;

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

    /// <summary>A connection string safe to show in Settings; SQL passwords are masked.</summary>
    public static string ConnectionStringForDisplay
    {
        get
        {
            try
            {
                var builder = new SqlConnectionStringBuilder(_connectionString);
                if (!string.IsNullOrEmpty(builder.Password)) builder.Password = "********";
                return builder.ConnectionString;
            }
            catch { return "Invalid connection string"; }
        }
    }

    /// <summary>Applies and persists a connection string. Returns false (keeping the
    /// current one) when the text is not a valid connection string.</summary>
    public static bool TryApplyConnectionString(string? value, out string? error)
    {
        if (!TryGetLocalConnectionString(value, out string localConnectionString, out error)) return false;
        _connectionString = localConnectionString;
        _configurationError = null;
        SavePersisted(new SqlConnectionStringBuilder(localConnectionString));
        return true;
    }

    private static string ResolveConnectionString()
    {
        string? configured = Environment.GetEnvironmentVariable("EMPLOYEE_MANAGEMENT_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (TryGetLocalConnectionString(configured, out string localConfigured, out string? configuredError))
                return ApplySavedInstance(localConfigured);
            _configurationError = configuredError ?? LocalOnlyError;
        }

        string? saved = ReadFile(ConnectionFile);
        if (!string.IsNullOrWhiteSpace(saved))
        {
            bool savedHasPassword = false;
            try { savedHasPassword = !string.IsNullOrEmpty(new SqlConnectionStringBuilder(saved.Trim()).Password); }
            catch { /* the validation below reports malformed input */ }

            // A password-bearing file is a legacy secret, not a reusable setting. Never
            // authenticate with it merely because its server happens to be local.
            string? savedError = null;
            if (!savedHasPassword
                && TryGetLocalConnectionString(saved, out string localSaved, out savedError))
                return ApplySavedInstance(localSaved);

            _configurationError = savedHasPassword
                ? "The saved SQL-auth password was removed; configure a local connection through the environment or secret store."
                : savedError ?? LocalOnlyError;
            // Do not leave a legacy plaintext SQL password behind, and do not reuse a
            // remote saved instance now that the application is explicitly local-only.
            try
            {
                var legacyBuilder = new SqlConnectionStringBuilder(saved.Trim());
                if (savedHasPassword || !IsLocalDataSource(legacyBuilder.DataSource))
                {
                    File.Delete(ConnectionFile);
                    if (!IsLocalDataSource(legacyBuilder.DataSource) && File.Exists(InstanceFile))
                        File.Delete(InstanceFile);
                }
            }
            catch { /* a malformed legacy file is ignored and the local default is used */ }
        }

        if (TryGetLocalConnectionString(LocalDevelopmentConnection, out string localDefault, out _))
            return ApplySavedInstance(localDefault);
        return LocalDevelopmentConnection;
    }

    private static string ApplySavedInstance(string baseConnectionString)
    {
        if (!TryGetLocalConnectionString(baseConnectionString, out string localBase, out string? baseError))
        {
            _configurationError = baseError ?? LocalOnlyError;
            if (!TryGetLocalConnectionString(LocalDevelopmentConnection, out localBase, out _))
                return LocalDevelopmentConnection;
        }

        string? instance = ReadFile(InstanceFile);
        if (string.IsNullOrWhiteSpace(instance)) return localBase;
        if (!IsLocalDataSource(instance))
        {
            _configurationError = LocalOnlyError;
            return localBase;
        }

        try
        {
            var builder = new SqlConnectionStringBuilder(localBase) { DataSource = instance.Trim() };
            return builder.ConnectionString;
        }
        catch
        {
            _configurationError = LocalOnlyError;
            return localBase;
        }
    }

    private static bool TryGetLocalConnectionString(string? value, out string connectionString, out string? error)
    {
        connectionString = string.Empty;
        error = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            error = "Connection string is empty.";
            return false;
        }

        try
        {
            var builder = new SqlConnectionStringBuilder(value.Trim());
            if (!IsLocalDataSource(builder.DataSource))
            {
                error = LocalOnlyError;
                return false;
            }
            connectionString = builder.ConnectionString;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Whether a SQL data source names only this computer (including loopback IPs).</summary>
    public static bool IsLocalDataSource(string? dataSource)
    {
        if (string.IsNullOrWhiteSpace(dataSource)) return true; // SqlClient's default is local.
        string source = dataSource.Trim();
        foreach (string prefix in new[] { "tcp:", "np:", "lpc:" })
        {
            if (source.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                source = source[prefix.Length..].Trim();
                break;
            }
        }

        // Local named-pipe endpoints are also local; no DNS or remote host is involved.
        if (source.StartsWith(@"\\.\pipe\", StringComparison.OrdinalIgnoreCase)
            || source.StartsWith(@"\\localhost\pipe\", StringComparison.OrdinalIgnoreCase)) return true;

        string host = source;
        int instanceSeparator = host.IndexOf('\\');
        if (instanceSeparator >= 0) host = host[..instanceSeparator];
        int portSeparator = host.IndexOf(',');
        if (portSeparator >= 0) host = host[..portSeparator];
        host = host.Trim();
        if (host.StartsWith('[') && host.EndsWith(']')) host = host[1..^1];

        if (host.Equals(".", StringComparison.Ordinal)
            || host.Equals("(local)", StringComparison.OrdinalIgnoreCase)
            || host.Equals("(localdb)", StringComparison.OrdinalIgnoreCase)
            || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.Equals("localhost.", StringComparison.OrdinalIgnoreCase)) return true;

        return System.Net.IPAddress.TryParse(host, out System.Net.IPAddress? address)
            && System.Net.IPAddress.IsLoopback(address);
    }

    public static bool IsLocalConnectionString(string? value)
    {
        try { return IsLocalDataSource(new SqlConnectionStringBuilder(value ?? string.Empty).DataSource); }
        catch { return false; }
    }

    private static void SavePersisted(SqlConnectionStringBuilder builder)
    {
        try
        {
            if (!IsLocalDataSource(builder.DataSource)) throw new InvalidOperationException(LocalOnlyError);
            Directory.CreateDirectory(ConfigFolder);
            if (!string.IsNullOrWhiteSpace(builder.DataSource))
                File.WriteAllText(InstanceFile, builder.DataSource);

            if (string.IsNullOrEmpty(builder.Password))
            {
                // Integrated-security/non-secret settings can be reused after restart.
                File.WriteAllText(ConnectionFile, builder.ConnectionString);
            }
            else
            {
                // SQL-auth passwords remain in memory for this run and in the operator's
                // secret store (normally the environment variable). Never persist them in
                // a plain text file; remove a legacy file if one exists.
                if (File.Exists(ConnectionFile)) File.Delete(ConnectionFile);
            }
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

    /// <summary>Local SQL Server instances offered on the login screen.</summary>
    public static IReadOnlyList<string> KnownInstances
    {
        get
        {
            var instances = new List<string> { ".", "localhost", @".\SQLEXPRESS", @"localhost\SQLEXPRESS", @"(localdb)\MSSQLLocalDB" };
            string current = ServerInstance;
            if (IsLocalDataSource(current) && !string.IsNullOrWhiteSpace(current)
                && !instances.Contains(current, StringComparer.OrdinalIgnoreCase))
                instances.Insert(0, current);
            string? saved = ReadFile(InstanceFile);
            if (IsLocalDataSource(saved) && !string.IsNullOrWhiteSpace(saved)
                && !instances.Contains(saved.Trim(), StringComparer.OrdinalIgnoreCase))
                instances.Insert(0, saved.Trim());
            return instances;
        }
    }

    /// <summary>Attempts to select a local SQL Server instance without changing authentication.</summary>
    public static bool TrySetServerInstance(string instance, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(instance))
        {
            error = LocalOnlyError;
            return false;
        }
        if (!IsLocalDataSource(instance))
        {
            error = LocalOnlyError;
            return false;
        }

        try
        {
            var builder = new SqlConnectionStringBuilder(_connectionString) { DataSource = instance.Trim() };
            if (string.IsNullOrWhiteSpace(builder.InitialCatalog)) builder.InitialCatalog = "EmployeeManagementDB";
            if (!IsLocalDataSource(builder.DataSource))
            {
                error = LocalOnlyError;
                return false;
            }
            _connectionString = builder.ConnectionString;
            _configurationError = null;
            SavePersisted(builder);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Compatibility wrapper for callers that require a valid local instance.</summary>
    public static void SetServerInstance(string instance)
    {
        if (!TrySetServerInstance(instance, out string? error))
            throw new InvalidOperationException(error ?? LocalOnlyError);
    }

    /// <summary>Creates a new connection, refusing any non-local data source.</summary>
    public static SqlConnection GetConnection() => GetConnection(ConnectionString);

    public static SqlConnection GetConnection(string connectionString)
    {
        if (!IsLocalConnectionString(connectionString)) throw new InvalidOperationException(LocalOnlyError);
        return new SqlConnection(connectionString);
    }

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
