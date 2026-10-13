using System.Text.Json;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// Central authorization/scope policy. UI buttons use it to hide unavailable actions, and data
/// services use it again before a write, so a limited account cannot gain an action simply by
/// reaching a form through code.
/// </summary>
public static class AuthorizationService
{
    public static readonly AppPermission AllPermissions = Enum.GetValues<AppPermission>()
        .Where(permission => permission != AppPermission.None)
        .Aggregate(AppPermission.None, (all, permission) => all | permission);

    /// <summary>Permissions that the root-account UI exposes for restricted accounts.</summary>
    public static readonly AppPermission[] AssignablePermissions =
    [
        AppPermission.ViewDashboard,
        AppPermission.ViewEmployees,
        AppPermission.ManageEmployees,
        AppPermission.DeleteEmployees,
        AppPermission.ViewDepartments,
        AppPermission.ManageDepartments,
        AppPermission.CreateOrders,
        AppPermission.ViewOrders,
        AppPermission.ManageAttendance,
        AppPermission.ImportData,
        AppPermission.ExportData,
        AppPermission.ManageTemplates,
        AppPermission.ManageBackup,
        AppPermission.UseExcelMerge,
        AppPermission.ManageSettings,
    ];

    /// <summary>
    /// The seeded <c>admin</c> is the root identity on installations upgraded from older schema.
    /// Newly created accounts can be Administrators in name, but cannot become root through role
    /// text alone.
    /// </summary>
    public static bool IsRoot(AppUser? user = null)
    {
        user ??= AuthService.CurrentUser;
        return user is not null && (user.IsRoot
            || string.Equals(user.Role, "Root", StringComparison.OrdinalIgnoreCase)
            || string.Equals(user.Username, "admin", StringComparison.OrdinalIgnoreCase));
    }

    public static AppPermission EffectivePermissions(AppUser? user = null)
    {
        user ??= AuthService.CurrentUser;
        if (user is null || IsRoot(user)) return AllPermissions;

        AppPermission parsed = ParsePermissions(user.Permissions);
        if (parsed != AppPermission.None) return ExpandImpliedPermissions(parsed);

        // Existing database rows from before the permissions migration retain useful operation
        // for a legacy administrator, while the sensitive user-management action remains root
        // only. Newly created limited users always receive an explicit serialized list.
        if (string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            return AllPermissions & ~AppPermission.ManageUsers;

        return AppPermission.ViewDashboard | AppPermission.ViewEmployees;
    }

    public static bool Can(AppPermission permission, AppUser? user = null)
    {
        // Service-level calls made during startup/tests before authentication are trusted local
        // work. Once a user exists, every visible action is checked against that account.
        user ??= AuthService.CurrentUser;
        return user is null || IsRoot(user) || (EffectivePermissions(user) & permission) == permission;
    }

    public static bool CanAny(AppPermission permissions, AppUser? user = null)
    {
        user ??= AuthService.CurrentUser;
        return user is null || IsRoot(user) || (EffectivePermissions(user) & permissions) != AppPermission.None;
    }

    public static void Demand(AppPermission permission)
    {
        if (!Can(permission))
            throw new UnauthorizedAccessException("دسترسی لازم برای انجام این عملیات ندارید.");
    }

    /// <summary>Root is identity-based, not a grant that can be handed to a restricted account.</summary>
    public static void DemandRoot()
    {
        if (!IsRoot())
            throw new UnauthorizedAccessException("فقط مدیر اصلی اجازهٔ مدیریت کاربران را دارد.");
    }

    public static void DemandAny(AppPermission permissions)
    {
        if (!CanAny(permissions))
            throw new UnauthorizedAccessException("دسترسی لازم برای انجام این عملیات ندارید.");
    }

    public static IReadOnlyCollection<string> GetDepartmentScopes(AppUser? user = null)
    {
        user ??= AuthService.CurrentUser;
        if (user is null || IsRoot(user)) return Array.Empty<string>();
        return ParseDepartmentScopes(user.DepartmentScopes);
    }

    /// <summary>Root has all departments; a non-root account must be explicitly scoped to one.</summary>
    public static bool CanAccessDepartment(string? department, AppUser? user = null)
    {
        user ??= AuthService.CurrentUser;
        if (user is null || IsRoot(user)) return true;
        if (string.IsNullOrWhiteSpace(department)) return false;

        var scopes = GetDepartmentScopes(user);
        return scopes.Contains("*", StringComparer.Ordinal) ||
               scopes.Contains(department.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    public static IEnumerable<Employee> FilterEmployees(IEnumerable<Employee> employees, AppUser? user = null)
    {
        user ??= AuthService.CurrentUser;
        if (user is null || IsRoot(user)) return employees;
        var scopes = GetDepartmentScopes(user);
        if (scopes.Count == 0) return Enumerable.Empty<Employee>();
        if (scopes.Contains("*", StringComparer.Ordinal)) return employees;
        return employees.Where(employee => scopes.Contains(employee.Department, StringComparer.OrdinalIgnoreCase));
    }

    public static string SerializePermissions(AppPermission permissions)
    {
        if (permissions == AppPermission.None) return string.Empty;
        return string.Join(',', AssignablePermissions
            .Where(permission => (permissions & permission) == permission)
            .Select(permission => permission.ToString()));
    }

    public static string SerializeDepartmentScopes(IEnumerable<string>? scopes)
    {
        var values = (scopes ?? Enumerable.Empty<string>())
            .Select(scope => scope?.Trim() ?? string.Empty)
            .Where(scope => scope.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return JsonSerializer.Serialize(values);
    }

    public static string PermissionLabel(AppPermission permission) => permission switch
    {
        AppPermission.ViewDashboard => "مشاهده داشبورد",
        AppPermission.ViewEmployees => "مشاهده کارکنان",
        AppPermission.ManageEmployees => "افزودن و ویرایش کارکنان",
        AppPermission.DeleteEmployees => "حذف و بازیابی کارکنان",
        AppPermission.ViewDepartments => "مشاهده دپارتمان‌ها",
        AppPermission.ManageDepartments => "مدیریت دپارتمان‌ها",
        AppPermission.CreateOrders => "ایجاد حکم",
        AppPermission.ViewOrders => "مشاهده احکام",
        AppPermission.ManageAttendance => "مدیریت حضور و غیاب",
        AppPermission.ImportData => "ورود اطلاعات",
        AppPermission.ExportData => "گرفتن خروجی",
        AppPermission.ManageTemplates => "مدیریت قالب‌ها",
        AppPermission.ManageBackup => "پشتیبان‌گیری و بازیابی",
        AppPermission.UseExcelMerge => "ترکیب فایل‌های اکسل",
        AppPermission.ManageSettings => "تنظیمات سامانه",
        AppPermission.ManageUsers => "مدیریت کاربران",
        _ => permission.ToString(),
    };

    /// <summary>
    /// An action grant also exposes the minimum read surface needed to use that action. The root
    /// still chooses the action itself; this only avoids an unusable account whose "edit" button
    /// exists but whose employee list is hidden.
    /// </summary>
    private static AppPermission ExpandImpliedPermissions(AppPermission permissions)
    {
        if ((permissions & (AppPermission.ManageEmployees | AppPermission.DeleteEmployees |
                            AppPermission.CreateOrders | AppPermission.ManageAttendance |
                            AppPermission.ExportData | AppPermission.ManageTemplates)) != AppPermission.None)
            permissions |= AppPermission.ViewEmployees;
        if ((permissions & AppPermission.ManageDepartments) != AppPermission.None)
            permissions |= AppPermission.ViewDepartments;
        if ((permissions & AppPermission.CreateOrders) != AppPermission.None)
            permissions |= AppPermission.ViewOrders;
        return permissions;
    }

    private static AppPermission ParsePermissions(string? serialized)
    {
        if (string.IsNullOrWhiteSpace(serialized)) return AppPermission.None;
        string text = serialized.Trim();
        if (string.Equals(text, "All", StringComparison.OrdinalIgnoreCase)) return AllPermissions;
        if (long.TryParse(text, out long numeric)) return (AppPermission)numeric;

        AppPermission result = AppPermission.None;
        foreach (string part in text.Split([',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (Enum.TryParse(part, ignoreCase: true, out AppPermission permission)) result |= permission;
        return result;
    }

    private static IReadOnlyCollection<string> ParseDepartmentScopes(string? serialized)
    {
        if (string.IsNullOrWhiteSpace(serialized)) return Array.Empty<string>();
        string text = serialized.Trim();
        try
        {
            if (text.StartsWith('['))
                return (JsonSerializer.Deserialize<List<string>>(text) ?? [])
                    .Select(scope => scope.Trim())
                    .Where(scope => scope.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
        }
        catch { }

        return text.Split([',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
