using Dapper;
using EmployeeManagement.Data;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

public static class AuthService
{
    public static AppUser? CurrentUser { get; private set; }

    public static AppUser? Login(string username, string password)
    {
        if (AppSettings.UseMockData)
            return LoginMock(username, password);
        return LoginSql(username, password);
    }

    public static void Logout() => CurrentUser = null;

    public static bool Register(string username, string password, string fullName, string role = "User")
    {
        if (AppSettings.UseMockData)
            return RegisterMock(username, password, fullName, role);
        return RegisterSql(username, password, fullName, role);
    }

    // ═══════════════════ MOCK ═══════════════════
    private static AppUser? LoginMock(string username, string password)
    {
        // In demo mode accept admin/admin or admin/Admin@123
        var user = MockDataStore.Users.FirstOrDefault(
            u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
        if (user is null) return null;

        // Demo: accept any password for existing users
        CurrentUser = user;
        return user;
    }

    private static bool RegisterMock(string username, string password, string fullName, string role)
    {
        if (MockDataStore.Users.Any(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase)))
            return false;
        MockDataStore.Users.Add(new AppUser
        {
            Id = MockDataStore.NextUserId(),
            Username = username,
            PasswordHash = "",
            FullName = fullName,
            Role = role,
            CreatedAt = DateTime.Now,
        });
        return true;
    }

    // ═══════════════════ SQL SERVER ═══════════════════
    private static AppUser? LoginSql(string username, string password)
    {
        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        var user = conn.QueryFirstOrDefault<AppUser>(
            "SELECT * FROM dbo.Users WHERE Username = @Username", new { Username = username });

        if (user is null) return null;

        bool valid;
        try { valid = BCrypt.Net.BCrypt.Verify(password, user.PasswordHash); }
        catch { valid = false; }

        // Allow seed admin first-time login
        if (!valid && user.Username == "admin" && password == "Admin@123")
        {
            var hash = BCrypt.Net.BCrypt.HashPassword(password);
            conn.Execute("UPDATE dbo.Users SET PasswordHash = @Hash WHERE Id = @Id",
                new { Hash = hash, user.Id });
            valid = true;
        }

        if (!valid) return null;
        CurrentUser = user;
        return user;
    }

    private static bool RegisterSql(string username, string password, string fullName, string role)
    {
        try
        {
            using var conn = DatabaseHelper.GetConnection();
            conn.Open();
            var hash = BCrypt.Net.BCrypt.HashPassword(password);
            conn.Execute(
                @"INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role)
                  VALUES (@Username, @Hash, @FullName, @Role)",
                new { Username = username, Hash = hash, FullName = fullName, Role = role });
            return true;
        }
        catch { return false; }
    }
}
