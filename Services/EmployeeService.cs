using Dapper;
using EmployeeManagement.Data;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

public static class EmployeeService
{
    public static List<Employee> GetAll()
        => AppSettings.UseMockData ? MockGetAll() : SqlGetAll();

    public static List<Employee> GetByDepartment(string department)
        => AppSettings.UseMockData ? MockGetByDept(department) : SqlGetByDept(department);

    /// <summary>Search by national code, first name, or last name.</summary>
    public static List<Employee> Search(string query)
    {
        string normalized = PersianDigits.ToLatin(query);
        return AppSettings.UseMockData ? MockSearch(normalized) : SqlSearch(normalized);
    }

    public static Employee? GetById(int id)
        => AppSettings.UseMockData ? MockGetById(id) : SqlGetById(id);

    /// <summary>
    /// The one lookup duplicate checks are allowed to use: national code, digits only, so
    /// "۰۱۲۳…" and "0123…" find the same person. Name and phone are deliberately ignored —
    /// they are not unique and would report distinct people as duplicates.
    /// </summary>
    public static Employee? FindByNationalCode(string? nationalCode)
    {
        var nc = ImportValidationService.NormalizeNationalCode(nationalCode);
        if (nc.Length == 0) return null;
        return AppSettings.UseMockData ? MockFindByNationalCode(nc) : SqlFindByNationalCode(nc);
    }

    public static int Create(Employee emp)
    {
        NormalizeMachineReadableDigits(emp);
        return AppSettings.UseMockData ? MockCreate(emp) : SqlCreate(emp);
    }

    public static void Update(Employee emp)
    {
        NormalizeMachineReadableDigits(emp);
        if (AppSettings.UseMockData) MockUpdate(emp); else SqlUpdate(emp);
    }

    /// <summary>
    /// The UI displays Persian digits, while identifiers need one canonical representation for
    /// SQL comparisons, exports and duplicate checks. Preserve each field's punctuation and text
    /// but store its digits as Latin ASCII.
    /// </summary>
    private static void NormalizeMachineReadableDigits(Employee emp)
    {
        emp.NationalCode = PersianDigits.ToLatin(emp.NationalCode);
        emp.PassportNumber = PersianDigits.ToLatin(emp.PassportNumber);
        emp.Phone = PersianDigits.ToLatin(emp.Phone);
        emp.BankAccount = PersianDigits.ToLatin(emp.BankAccount);
        emp.CompanyCode = PersianDigits.ToLatin(emp.CompanyCode);
    }

    public static void Delete(int id)
    { if (AppSettings.UseMockData) MockDelete(id); else SqlDelete(id); }

    public static List<Department> GetDepartments()
        => AppSettings.UseMockData ? MockGetDepartments() : SqlGetDepartments();

    // ════════════════════ MOCK ════════════════════
    private static List<Employee> MockGetAll()
        => MockDataStore.Employees.OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ToList();

    private static List<Employee> MockGetByDept(string dept)
        => MockDataStore.Employees.Where(e => e.Department == dept).OrderBy(e => e.FirstName).ToList();

    private static List<Employee> MockSearch(string q)
        => MockDataStore.Employees.Where(e =>
            PersianDigits.Contains(e.NationalCode, q) ||
            e.FirstName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            e.LastName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            e.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            e.Email.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            e.Department.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            e.CompanyCode.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            e.EmployeeNumber.ToString().Contains(q))
          .OrderBy(e => e.FirstName).ToList();

    private static Employee? MockGetById(int id)
        => MockDataStore.Employees.FirstOrDefault(e => e.Id == id);

    private static Employee? MockFindByNationalCode(string nc)
        => MockDataStore.Employees.FirstOrDefault(e =>
            ImportValidationService.NormalizeNationalCode(e.NationalCode) == nc);

    private static int MockCreate(Employee emp)
    {
        emp.Id = MockDataStore.NextEmployeeId();
        // Auto-assign employee number
        emp.EmployeeNumber = 1000 + emp.Id;
        MockDataStore.Employees.Add(emp);
        return emp.Id;
    }

    private static void MockUpdate(Employee emp)
    {
        var idx = MockDataStore.Employees.FindIndex(e => e.Id == emp.Id);
        if (idx >= 0) MockDataStore.Employees[idx] = emp;
    }

    private static void MockDelete(int id)
        => MockDataStore.Employees.RemoveAll(e => e.Id == id);

    private static List<Department> MockGetDepartments()
        => MockDataStore.Departments.Select(d => new Department
        {
            Id = d.Id, Name = d.Name, ColorHex = d.ColorHex,
            EmployeeCount = MockDataStore.Employees.Count(e => e.Department == d.Name),
        }).OrderBy(d => d.Name).ToList();

    // ════════════════════ SQL ════════════════════
    private static List<Employee> SqlGetAll()
    { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<Employee>("SELECT * FROM dbo.Employees ORDER BY FirstName,LastName").AsList(); }

    private static List<Employee> SqlGetByDept(string dept)
    { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<Employee>("SELECT * FROM dbo.Employees WHERE Department=@D ORDER BY FirstName", new { D = dept }).AsList(); }

    private static List<Employee> SqlSearch(string q)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        return c.Query<Employee>(
            @"SELECT * FROM dbo.Employees
              WHERE NationalCode LIKE @Q OR FirstName LIKE @Q OR LastName LIKE @Q
                 OR Email LIKE @Q OR Department LIKE @Q OR CompanyCode LIKE @Q
                 OR CAST(EmployeeNumber AS NVARCHAR) LIKE @Q
              ORDER BY FirstName", new { Q = $"%{q}%" }).AsList();
    }

    private static Employee? SqlGetById(int id)
    { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.QueryFirstOrDefault<Employee>("SELECT * FROM dbo.Employees WHERE Id=@Id", new { Id = id }); }

    private static Employee? SqlFindByNationalCode(string nc)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        return c.QueryFirstOrDefault<Employee>(
            "SELECT TOP 1 * FROM dbo.Employees WHERE REPLACE(REPLACE(ISNULL(NationalCode,''),' ',''),'-','') = @NC",
            new { NC = nc });
    }

    private static int SqlCreate(Employee emp)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        // Insert without EmployeeNumber, then auto-set it = 1000 + Id
        var id = c.ExecuteScalar<int>(
            @"INSERT INTO dbo.Employees (FirstName,LastName,FatherName,NationalCode,PassportNumber,BirthDate,Address,Phone,Email,Department,Position,BankAccount,CompanyCode,HireDate,ExitDate,Salary,IsActive,AvatarColor)
              VALUES (@FirstName,@LastName,@FatherName,@NationalCode,@PassportNumber,@BirthDate,@Address,@Phone,@Email,@Department,@Position,@BankAccount,@CompanyCode,@HireDate,@ExitDate,0,@IsActive,@AvatarColor);
              SELECT SCOPE_IDENTITY();", emp);
        c.Execute("UPDATE dbo.Employees SET EmployeeNumber = 1000 + @Id WHERE Id = @Id", new { Id = id });
        return id;
    }

    private static void SqlUpdate(Employee emp)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        c.Execute(
            @"UPDATE dbo.Employees SET EmployeeNumber=@EmployeeNumber,FirstName=@FirstName,LastName=@LastName,
              FatherName=@FatherName,NationalCode=@NationalCode,PassportNumber=@PassportNumber,BirthDate=@BirthDate,
              Address=@Address,Phone=@Phone,Email=@Email,Department=@Department,Position=@Position,
              BankAccount=@BankAccount,CompanyCode=@CompanyCode,HireDate=@HireDate,ExitDate=@ExitDate,
              IsActive=@IsActive,AvatarColor=@AvatarColor WHERE Id=@Id", emp);
    }

    private static void SqlDelete(int id)
    { using var c = DatabaseHelper.GetConnection(); c.Open(); c.Execute("DELETE FROM dbo.Employees WHERE Id=@Id", new { Id = id }); }

    private static List<Department> SqlGetDepartments()
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        return c.Query<Department>(
            @"SELECT d.Id,d.Name,d.ColorHex,(SELECT COUNT(*) FROM dbo.Employees e WHERE e.Department=d.Name) AS EmployeeCount
              FROM dbo.Departments d ORDER BY d.Name").AsList();
    }
}
