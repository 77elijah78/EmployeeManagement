namespace EmployeeManagement.Models;

public class AppUser
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
    /// <summary>Only the original/root administrator may manage other accounts.</summary>
    public bool IsRoot { get; set; }
    /// <summary>Comma-separated <see cref="AppPermission"/> names; stored as text for SQL migration compatibility.</summary>
    public string Permissions { get; set; } = "";
    /// <summary>JSON/semicolon-separated department names an account may see and change.</summary>
    public string DepartmentScopes { get; set; } = "[]";
    public DateTime CreatedAt { get; set; }
}

public class Employee
{
    public int Id { get; set; }
    public int EmployeeNumber { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FatherName { get; set; } = string.Empty;
    public string NationalCode { get; set; } = string.Empty;
    public string PassportNumber { get; set; } = string.Empty;
    public DateTime BirthDate { get; set; }
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public string BankAccount { get; set; } = string.Empty;
    public string CompanyCode { get; set; } = string.Empty;
    // Optional by design: an absent source value must remain blank instead of becoming today.
    public DateTime? HireDate { get; set; }
    public DateTime? ExitDate { get; set; }
    public string Education { get; set; } = string.Empty;
    public string AcademicDegree { get; set; } = string.Empty;
    public string MilitaryServiceStatus { get; set; } = string.Empty;
    public string MilitaryExemptionType { get; set; } = string.Empty;
    public DateTime? MilitaryServiceEndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string AvatarColor { get; set; } = "#4A8CDC";

    public string FullName => $"{FirstName} {LastName}";
    public string Initials => $"{(FirstName.Length > 0 ? FirstName[0] : '?')}{(LastName.Length > 0 ? LastName[0] : '?')}".ToUpper();
    public string StatusText => IsActive ? "Active" : (ExitDate.HasValue ? $"Exited {ExitDate:yyyy-MM-dd}" : "Inactive");
}

public class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#4A8CDC";
    public int EmployeeCount { get; set; }
    // Leadership positions
    public string HeadName { get; set; } = string.Empty;       // Department Head / President
    public string DeputyName { get; set; } = string.Empty;     // Vice President / Deputy
    public string ManagerName { get; set; } = string.Empty;    // Manager / Supervisor
}

public class Order
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeNationalCode { get; set; } = string.Empty;
    public string EmployeeDepartment { get; set; } = string.Empty;
    public string EmployeePosition { get; set; } = string.Empty;
    public string OrderType { get; set; } = string.Empty;      // kept for DB compatibility, not shown in UI
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public string Status { get; set; } = "Pending";
    public DateTime CreatedAt { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int CreatedByUserId { get; set; }
}

public class TimeRecord
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeDepartment { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public DateTime RecordDate { get; set; }
    public double Days { get; set; } = 1;
    public string Notes { get; set; } = string.Empty;
}

public class DashboardStats
{
    public int TotalEmployees { get; set; }
    public int ActiveOrders { get; set; }
    public int CompletedOrders { get; set; }
    public double RemoteDaysThisMonth { get; set; }
    public double InCompanyDaysThisMonth { get; set; }
    public int DepartmentCount { get; set; }
}
