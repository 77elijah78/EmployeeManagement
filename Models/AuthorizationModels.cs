namespace EmployeeManagement.Models;

/// <summary>Actions that can be granted independently to a non-root account.</summary>
[Flags]
public enum AppPermission : long
{
    None = 0,
    ViewDashboard = 1L << 0,
    ViewEmployees = 1L << 1,
    ManageEmployees = 1L << 2,
    DeleteEmployees = 1L << 3,
    ViewDepartments = 1L << 4,
    ManageDepartments = 1L << 5,
    CreateOrders = 1L << 6,
    ViewOrders = 1L << 7,
    ManageAttendance = 1L << 8,
    ImportData = 1L << 9,
    ExportData = 1L << 10,
    ManageTemplates = 1L << 11,
    ManageBackup = 1L << 12,
    UseExcelMerge = 1L << 13,
    ManageSettings = 1L << 14,
    ManageUsers = 1L << 15,
}

/// <summary>Input accepted only from the root account when it creates a limited account.</summary>
public sealed class ManagedUserDraft
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    /// <summary>"Admin" or "User". Neither value grants root access.</summary>
    public string Role { get; set; } = "User";
    public AppPermission Permissions { get; set; }
    public IReadOnlyCollection<string> DepartmentScopes { get; set; } = Array.Empty<string>();
}

/// <summary>Root-only edit of an existing limited account. A blank password keeps the old hash.</summary>
public sealed class ManagedUserUpdate
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    /// <summary>Optional password reset; blank means no password change.</summary>
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    /// <summary>"Admin" or "User". Root is never accepted as an editable role.</summary>
    public string Role { get; set; } = "User";
    public AppPermission Permissions { get; set; }
    public IReadOnlyCollection<string> DepartmentScopes { get; set; } = Array.Empty<string>();
}
