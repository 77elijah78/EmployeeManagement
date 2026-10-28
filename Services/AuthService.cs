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

    /// <summary>
    /// Compatibility entry point. Account creation is intentionally root-only; callers should
    /// prefer <see cref="CreateManagedUser"/> so permissions and department scope are explicit.
    /// </summary>
    public static bool Register(string username, string password, string fullName, string role = "User")
        => CreateManagedUser(new ManagedUserDraft
        {
            Username = username,
            Password = password,
            FullName = fullName,
            Role = role,
            Permissions = AppPermission.ViewDashboard | AppPermission.ViewEmployees,
        });

    /// <summary>
    /// Deletes a managed (non-root) account. Root-only, like creation. The seeded root
    /// account and the caller's own account can never be deleted. Orders created by the
    /// deleted user are kept and re-attributed to the root caller, because
    /// Orders.CreatedByUserId is a foreign key to Users and history must not be lost.
    /// </summary>
    public static bool DeleteManagedUser(int userId)
    {
        AuthorizationService.DemandRoot();
        if (CurrentUser is null || userId == CurrentUser.Id) return false;

        if (AppSettings.UseMockData)
        {
            var mock = MockDataStore.Users.FirstOrDefault(u => u.Id == userId);
            if (mock is null || mock.IsRoot || string.Equals(mock.Username, "admin", StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var order in MockDataStore.Orders.Where(o => o.CreatedByUserId == userId))
                order.CreatedByUserId = CurrentUser.Id;
            MockDataStore.Users.Remove(mock);
            return true;
        }

        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        using var transaction = conn.BeginTransaction();
        try
        {
            var target = conn.QueryFirstOrDefault<AppUser>(
                "SELECT * FROM dbo.Users WHERE Id = @Id", new { Id = userId }, transaction);
            if (target is null || target.IsRoot
                || string.Equals(target.Username, "admin", StringComparison.OrdinalIgnoreCase))
            {
                transaction.Rollback();
                return false;
            }
            conn.Execute("UPDATE dbo.Orders SET CreatedByUserId = @RootId WHERE CreatedByUserId = @Id",
                new { RootId = CurrentUser.Id, Id = userId }, transaction);
            conn.Execute("DELETE FROM dbo.Users WHERE Id = @Id", new { Id = userId }, transaction);
            transaction.Commit();
            return true;
        }
        catch { transaction.Rollback(); throw; }
    }

    public static IReadOnlyList<AppUser> GetManagedUsers()
    {
        AuthorizationService.DemandRoot();
        return AppSettings.UseMockData
            ? MockDataStore.Users.OrderBy(user => user.Username, StringComparer.OrdinalIgnoreCase).ToList()
            : GetManagedUsersSql();
    }

    /// <summary>
    /// Creates a limited administrator/user. Role is descriptive only: it never grants root or
    /// user-management access, which remain reserved for the original main administrator.
    /// </summary>
    public static bool CreateManagedUser(ManagedUserDraft draft)
    {
        AuthorizationService.DemandRoot();
        ArgumentNullException.ThrowIfNull(draft);

        string username = (draft.Username ?? string.Empty).Trim();
        string fullName = (draft.FullName ?? string.Empty).Trim();
        if (username.Length < 3 || fullName.Length == 0 || string.IsNullOrWhiteSpace(draft.Password)) return false;
        if (string.Equals(username, "admin", StringComparison.OrdinalIgnoreCase)) return false;

        string role = string.Equals(draft.Role, "Admin", StringComparison.OrdinalIgnoreCase) ? "Admin" : "User";
        // There is deliberately no UI/API path from an account draft to root. Even a crafted
        // permission payload cannot include ManageUsers or make IsRoot true.
        AppPermission permissions = draft.Permissions & AuthorizationService.AllPermissions & ~AppPermission.ManageUsers;
        // A permission-free account could log in but has no permitted destination; require the
        // root to make at least one deliberate grant when creating a restricted account.
        if (permissions == AppPermission.None) return false;
        string scopes = AuthorizationService.SerializeDepartmentScopes(draft.DepartmentScopes);

        return AppSettings.UseMockData
            ? RegisterMock(username, draft.Password, fullName, role, permissions, scopes)
            : RegisterSql(username, draft.Password, fullName, role, permissions, scopes);
    }

    // ═══════════════════ MOCK ═══════════════════
    private static AppUser? LoginMock(string username, string password)
    {
        // In demo mode accept any password for an existing demo account.
        var user = MockDataStore.Users.FirstOrDefault(
            u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
        if (user is null) return null;

        CurrentUser = user;
        return user;
    }

    private static bool RegisterMock(string username, string password, string fullName, string role,
        AppPermission permissions, string scopes)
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
            IsRoot = false,
            Permissions = AuthorizationService.SerializePermissions(permissions),
            DepartmentScopes = scopes,
            CreatedAt = DateTime.Now,
        });
        return true;
    }

    // ════════════════════ SQL SERVER ════════════════════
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

        // Allow seed admin first-time login.
        if (!valid && user.Username == "admin" && password == "Admin@123")
        {
            var hash = BCrypt.Net.BCrypt.HashPassword(password);
            conn.Execute("UPDATE dbo.Users SET PasswordHash = @Hash WHERE Id = @Id",
                new { Hash = hash, user.Id });
            valid = true;
        }

        if (!valid) return null;
        // Old databases may not yet have the migration columns, but the seed admin remains the
        // root after login so the migration can be run from the documented script.
        if (string.Equals(user.Username, "admin", StringComparison.OrdinalIgnoreCase)) user.IsRoot = true;
        CurrentUser = user;
        return user;
    }

    private static IReadOnlyList<AppUser> GetManagedUsersSql()
    {
        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        return conn.Query<AppUser>("SELECT * FROM dbo.Users ORDER BY Username").ToList();
    }

    private static bool RegisterSql(string username, string password, string fullName, string role,
        AppPermission permissions, string scopes)
    {
        try
        {
            using var conn = DatabaseHelper.GetConnection();
            conn.Open();
            var hash = BCrypt.Net.BCrypt.HashPassword(password);
            conn.Execute(
                @"INSERT INTO dbo.Users
                    (Username, PasswordHash, FullName, Role, IsRoot, Permissions, DepartmentScopes)
                  VALUES
                    (@Username, @Hash, @FullName, @Role, 0, @Permissions, @DepartmentScopes)",
                new
                {
                    Username = username,
                    Hash = hash,
                    FullName = fullName,
                    Role = role,
                    Permissions = AuthorizationService.SerializePermissions(permissions),
                    DepartmentScopes = scopes,
                });
            return true;
        }
        catch { return false; }
    }
}
