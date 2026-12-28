using System.Text;
using Dapper;
using EmployeeManagement.Data;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

public static class AuthService
{
    private const int MaxFailedLoginAttempts = 5;
    private static readonly TimeSpan LoginLockoutDuration = TimeSpan.FromMinutes(5);
    private static readonly object LoginSync = new();
    private static readonly Dictionary<string, LoginFailure> FailedLogins = new(StringComparer.OrdinalIgnoreCase);

    // Used only to make an unknown SQL user's login take a similar amount of time to a real
    // password check. It is not a credential and is never used to authenticate a user.
    private const string DummyPasswordHash = "$2a$12$63FrF9kOuvsRfdO3vChLJ.v30APgOnqGwZKUK77yfYEV41fodDrpG";

    private sealed class LoginFailure
    {
        public int Count { get; set; }
        public DateTime LockedUntil { get; set; }
    }

    public static AppUser? CurrentUser { get; private set; }

    public static AppUser? Login(string username, string password)
    {
        // A failed attempt must never leave a previous identity active.
        CurrentUser = null;
        string key = (username ?? string.Empty).Trim();

        // Keep the attempt counter and the password check together so concurrent requests
        // cannot bypass the lockout by racing one another.
        lock (LoginSync)
        {
            if (IsLocked(key)) return null;
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            {
                RegisterFailure(key);
                return null;
            }

            // Connection/schema errors are deliberately not converted into bad-password
            // failures; LoginForm can still show the useful connection diagnostic.
            AppUser? user = AppSettings.UseMockData
                ? LoginMock(username, password)
                : LoginSql(username, password);

            if (user is not null)
            {
                FailedLogins.Remove(key);
                // Never strip the hash in place: in mock mode the returned object is also the
                // account stored in MockDataStore, and doing so would make the next login fail.
                AppUser sessionUser = WithoutPasswordHash(user);
                CurrentUser = sessionUser;
                return sessionUser;
            }

            RegisterFailure(key);
            return null;
        }
    }

    public static void Logout() => CurrentUser = null;

    /// <summary>Minimum rules shared by the UI and the service-layer account-creation gate.</summary>
    public static bool IsUsernameValid(string? username)
    {
        string value = username?.Trim() ?? string.Empty;
        return value.Length is >= 3 and <= 100
            && value.All(c => char.IsLetterOrDigit(c) || c is '_' or '.' or '-');
    }

    /// <summary>
    /// New passwords need at least eight characters, a letter and a number, and at most
    /// BCrypt's 72 UTF-8 bytes. Existing accounts are still allowed to log in with older passwords.
    /// </summary>
    public static bool IsPasswordValid(string? password)
        => password is not null
           && password.Length >= 8
           && Encoding.UTF8.GetByteCount(password) <= 72
           && password.Any(char.IsLetter)
           && password.Any(char.IsDigit);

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
        IEnumerable<AppUser> users = AppSettings.UseMockData
            ? MockDataStore.Users
            : GetManagedUsersSql();
        return users.Select(WithoutPasswordHash).OrderBy(user => user.Username, StringComparer.OrdinalIgnoreCase).ToList();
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
        if (!IsUsernameValid(username) || fullName.Length == 0 || fullName.Length > 200
            || !IsPasswordValid(draft.Password)) return false;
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

    /// <summary>
    /// Updates a limited account's identity, role, grants, department scope, and optionally its
    /// password. Root identity and the root flag are deliberately not editable here.
    /// </summary>
    public static bool UpdateManagedUser(ManagedUserUpdate update)
    {
        AuthorizationService.DemandRoot();
        ArgumentNullException.ThrowIfNull(update);
        if (CurrentUser is null || update.UserId == CurrentUser.Id) return false;

        string username = (update.Username ?? string.Empty).Trim();
        string fullName = (update.FullName ?? string.Empty).Trim();
        string password = update.Password ?? string.Empty;
        if (!IsUsernameValid(username) || fullName.Length == 0 || fullName.Length > 200
            || string.Equals(username, "admin", StringComparison.OrdinalIgnoreCase)
            || (password.Length > 0 && !IsPasswordValid(password))) return false;

        string role = string.Equals(update.Role, "Admin", StringComparison.OrdinalIgnoreCase) ? "Admin" : "User";
        AppPermission permissions = update.Permissions & AuthorizationService.AllPermissions & ~AppPermission.ManageUsers;
        if (permissions == AppPermission.None) return false;
        string scopes = AuthorizationService.SerializeDepartmentScopes(update.DepartmentScopes);

        return AppSettings.UseMockData
            ? UpdateMock(update.UserId, username, password, fullName, role, permissions, scopes)
            : UpdateSql(update.UserId, username, password, fullName, role, permissions, scopes);
    }

    private static bool UpdateMock(int userId, string username, string password, string fullName,
        string role, AppPermission permissions, string scopes)
    {
        var target = MockDataStore.Users.FirstOrDefault(user => user.Id == userId);
        if (target is null || target.IsRoot || string.Equals(target.Username, "admin", StringComparison.OrdinalIgnoreCase)
            || CurrentUser?.Id == userId
            || MockDataStore.Users.Any(user => user.Id != userId
                && user.Username.Equals(username, StringComparison.OrdinalIgnoreCase))) return false;

        target.Username = username;
        target.FullName = fullName;
        target.Role = role;
        target.Permissions = AuthorizationService.SerializePermissions(permissions);
        target.DepartmentScopes = scopes;
        if (password.Length > 0) target.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
        return true;
    }

    private static bool UpdateSql(int userId, string username, string password, string fullName,
        string role, AppPermission permissions, string scopes)
    {
        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        using var transaction = conn.BeginTransaction();
        try
        {
            var target = conn.QueryFirstOrDefault<AppUser>(
                "SELECT * FROM dbo.Users WHERE Id = @Id", new { Id = userId }, transaction);
            if (target is null || target.IsRoot
                || string.Equals(target.Username, "admin", StringComparison.OrdinalIgnoreCase)
                || CurrentUser?.Id == userId)
            {
                transaction.Rollback();
                return false;
            }

            int duplicates = conn.ExecuteScalar<int>(
                "SELECT COUNT(1) FROM dbo.Users WHERE Id <> @Id AND LOWER(Username) = LOWER(@Username)",
                new { Id = userId, Username = username }, transaction);
            if (duplicates > 0)
            {
                transaction.Rollback();
                return false;
            }

            string? hash = password.Length > 0 ? BCrypt.Net.BCrypt.HashPassword(password) : null;
            int affected;
            if (hash is null)
            {
                affected = conn.Execute(
                    @"UPDATE dbo.Users SET Username = @Username, FullName = @FullName, Role = @Role,
                        Permissions = @Permissions, DepartmentScopes = @DepartmentScopes
                      WHERE Id = @Id AND IsRoot = 0",
                    new
                    {
                        Username = username, FullName = fullName, Role = role,
                        Permissions = AuthorizationService.SerializePermissions(permissions),
                        DepartmentScopes = scopes, Id = userId,
                    }, transaction);
            }
            else
            {
                affected = conn.Execute(
                    @"UPDATE dbo.Users SET Username = @Username, FullName = @FullName, Role = @Role,
                        Permissions = @Permissions, DepartmentScopes = @DepartmentScopes, PasswordHash = @Hash
                      WHERE Id = @Id AND IsRoot = 0",
                    new
                    {
                        Username = username, FullName = fullName, Role = role,
                        Permissions = AuthorizationService.SerializePermissions(permissions),
                        DepartmentScopes = scopes, Hash = hash, Id = userId,
                    }, transaction);
            }
            if (affected != 1)
            {
                transaction.Rollback();
                return false;
            }
            transaction.Commit();
            return true;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    // ═══════════════════ MOCK ═══════════════════
    private static AppUser? LoginMock(string username, string password)
    {
        var user = MockDataStore.Users.FirstOrDefault(
            u => u.Username.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase));
        if (user is null)
        {
            VerifyPassword(password, DummyPasswordHash);
            return null;
        }
        if (!VerifyPassword(password, user.PasswordHash)) return null;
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
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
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
            "SELECT * FROM dbo.Users WHERE Username = @Username", new { Username = username.Trim() });

        // There is intentionally no first-login backdoor and no built-in default password.
        // A seed must contain a real BCrypt hash supplied by the database administrator.
        if (user is null)
        {
            VerifyPassword(password, DummyPasswordHash);
            return null;
        }
        if (!VerifyPassword(password, user.PasswordHash)) return null;

        // Do not infer root from the username or role. Older installations must run the
        // explicit 08_UserPermissions.sql migration to set IsRoot on the seeded account.
        return user;
    }

    private static bool VerifyPassword(string password, string? hash)
    {
        if (string.IsNullOrWhiteSpace(hash)) return false;
        try { return BCrypt.Net.BCrypt.Verify(password, hash); }
        catch { return false; }
    }

    private static IReadOnlyList<AppUser> GetManagedUsersSql()
    {
        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        return conn.Query<AppUser>("SELECT * FROM dbo.Users ORDER BY Username").ToList();
    }

    private static AppUser WithoutPasswordHash(AppUser user) => new()
    {
        Id = user.Id,
        Username = user.Username,
        PasswordHash = string.Empty,
        FullName = user.FullName,
        Role = user.Role,
        IsRoot = user.IsRoot,
        Permissions = user.Permissions,
        DepartmentScopes = user.DepartmentScopes,
        CreatedAt = user.CreatedAt,
    };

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

    private static bool IsLocked(string key)
    {
        if (!FailedLogins.TryGetValue(key, out LoginFailure? failure)) return false;
        if (failure.LockedUntil > DateTime.UtcNow) return true;
        if (failure.LockedUntil != default) FailedLogins.Remove(key);
        return false;
    }

    private static void RegisterFailure(string key)
    {
        if (!FailedLogins.TryGetValue(key, out LoginFailure? failure))
        {
            failure = new LoginFailure();
            FailedLogins[key] = failure;
        }
        failure.Count++;
        if (failure.Count >= MaxFailedLoginAttempts)
        {
            failure.LockedUntil = DateTime.UtcNow.Add(LoginLockoutDuration);
            failure.Count = 0;
        }
    }
}
