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
    //  CHANGE THIS to your SQL Server address
    // ────────────────────────────────────────────────────────────
    public static string ConnectionString { get; set; } =
        "Server=localhost;Database=EmployeeManagementDB;Integrated Security=True;TrustServerCertificate=True;";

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
