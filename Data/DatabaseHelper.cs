using Microsoft.Data.SqlClient;

namespace EmployeeManagement.Data;

/// <summary>
/// SQL Server connection manager.
/// 
/// The database is set up separately on the server using the SQL scripts
/// in the /Database folder. This class only provides connections.
/// 
/// ╔══════════════════════════════════════════════════════════════════╗
/// ║  CONFIGURE YOUR SERVER CONNECTION BELOW                         ║
/// ║                                                                  ║
/// ║  Option A: SQL Authentication (recommended for client/server)   ║
/// ║    Server=192.168.1.100;Database=EmployeeManagementDB;          ║
/// ║    User Id=EmpManagerApp;Password=YourPass;                      ║
/// ║    TrustServerCertificate=True;                                  ║
/// ║                                                                  ║
/// ║  Option B: Windows Authentication (same domain)                  ║
/// ║    Server=192.168.1.100;Database=EmployeeManagementDB;          ║
/// ║    Integrated Security=True;TrustServerCertificate=True;        ║
/// ╚══════════════════════════════════════════════════════════════════╝
/// </summary>
public static class DatabaseHelper
{
    // ────────────────────────────────────────────────────────────
    //  Production connection: set EMPLOYEE_MANAGEMENT_CONNECTION_STRING on the server.
    //  The local integrated-security fallback keeps developer machines convenient without
    //  putting a production host name or password in source control.
    // ────────────────────────────────────────────────────────────
    private const string LocalDevelopmentConnection =
        "Server=localhost;Database=EmployeeManagementDB;Integrated Security=True;TrustServerCertificate=True;";

    public static string ConnectionString { get; set; } = ResolveConnectionString();

    private static string ResolveConnectionString()
    {
        string? configured = Environment.GetEnvironmentVariable("EMPLOYEE_MANAGEMENT_CONNECTION_STRING");
        return string.IsNullOrWhiteSpace(configured) ? LocalDevelopmentConnection : configured;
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
}
