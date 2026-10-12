using Dapper;
using Microsoft.Data.SqlClient;
using EmployeeManagement.Data;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// Employee data access. Normal reads deliberately exclude soft-deleted employees; use the
/// dedicated deleted-record methods when building the recycle-bin screen.
/// </summary>
public static class EmployeeService
{
    public static List<Employee> GetAll()
        => AppSettings.UseMockData ? MockGetAll() : SqlGetAll();

    public static List<Employee> GetDeleted()
        => AppSettings.UseMockData ? MockGetDeleted() : SqlGetDeleted();

    public static List<Employee> GetByDepartment(string department)
        => AppSettings.UseMockData ? MockGetByDept(department) : SqlGetByDept(department);

    /// <summary>Searches active employees by identity, organisational data, or education.</summary>
    public static List<Employee> Search(string query)
    {
        string normalized = PersianDigits.ToLatin(query);
        return AppSettings.UseMockData ? MockSearch(normalized) : SqlSearch(normalized);
    }

    public static Employee? GetById(int id)
        => AppSettings.UseMockData ? MockGetById(id) : SqlGetById(id);

    /// <summary>
    /// The one lookup duplicate checks are allowed to use: national code, digits only, so
    /// "۰۱۲۳…" and "0123…" find the same person. Deleted entries are included on purpose: a
    /// user should restore the original protected record rather than create a second identity.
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
    /// Moves an employee to the recycle bin without deleting their employee, order, or attendance
    /// data. The record remains in the database until an explicit permanent-clear operation.
    /// </summary>
    public static void Delete(int id)
    {
        if (AppSettings.UseMockData) MockDelete(id); else SqlDelete(id);
    }

    public static void Restore(int id)
    {
        if (AppSettings.UseMockData) MockRestore(id); else SqlRestore(id);
    }

    /// <summary>
    /// Permanently clears one recycled employee and their dependent order/attendance records.
    /// This is intentionally separate from <see cref="Delete"/> and should only be called from
    /// the deleted-employees screen after explicit user confirmation.
    /// </summary>
    public static void PermanentlyDelete(int id)
    {
        if (AppSettings.UseMockData) MockPermanentlyDelete(id); else SqlPermanentlyDelete(id);
    }

    public static void PermanentlyDeleteAll()
    {
        if (AppSettings.UseMockData) MockPermanentlyDeleteAll(); else SqlPermanentlyDeleteAll();
    }

    public static List<Department> GetDepartments()
        => AppSettings.UseMockData ? MockGetDepartments() : SqlGetDepartments();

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

    // ════════════════════ MOCK ════════════════════
    private static List<Employee> MockGetAll()
        => MockDataStore.Employees.Where(employee => !employee.IsDeleted)
            .OrderBy(employee => employee.FirstName).ThenBy(employee => employee.LastName).ToList();

    private static List<Employee> MockGetDeleted()
        => MockDataStore.Employees.Where(employee => employee.IsDeleted)
            .OrderByDescending(employee => employee.DeletedAt)
            .ThenBy(employee => employee.FirstName).ThenBy(employee => employee.LastName).ToList();

    private static List<Employee> MockGetByDept(string department)
        => MockDataStore.Employees.Where(employee => !employee.IsDeleted && employee.Department == department)
            .OrderBy(employee => employee.FirstName).ToList();

    private static List<Employee> MockSearch(string query)
        => MockDataStore.Employees.Where(employee =>
                !employee.IsDeleted &&
                (PersianDigits.Contains(employee.NationalCode, query) ||
                 employee.FirstName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 employee.LastName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 employee.FullName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 employee.Email.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 employee.Department.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 employee.CompanyCode.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 employee.Education.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 employee.AcademicDegree.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 employee.EmployeeNumber.ToString().Contains(query)))
            .OrderBy(employee => employee.FirstName).ToList();

    private static Employee? MockGetById(int id)
        => MockDataStore.Employees.FirstOrDefault(employee => employee.Id == id && !employee.IsDeleted);

    private static Employee? MockFindByNationalCode(string nationalCode)
        => MockDataStore.Employees.FirstOrDefault(employee =>
            ImportValidationService.NormalizeNationalCode(employee.NationalCode) == nationalCode);

    private static int MockCreate(Employee emp)
    {
        emp.Id = MockDataStore.NextEmployeeId();
        emp.EmployeeNumber = 1000 + emp.Id;
        emp.IsDeleted = false;
        emp.DeletedAt = null;
        MockDataStore.Employees.Add(emp);
        return emp.Id;
    }

    private static void MockUpdate(Employee emp)
    {
        var index = MockDataStore.Employees.FindIndex(employee => employee.Id == emp.Id);
        if (index >= 0) MockDataStore.Employees[index] = emp;
    }

    private static void MockDelete(int id)
    {
        var employee = MockDataStore.Employees.FirstOrDefault(item => item.Id == id);
        if (employee == null) return;
        employee.IsDeleted = true;
        employee.DeletedAt = DateTime.Now;
    }

    private static void MockRestore(int id)
    {
        var employee = MockDataStore.Employees.FirstOrDefault(item => item.Id == id);
        if (employee == null) return;
        employee.IsDeleted = false;
        employee.DeletedAt = null;
    }

    private static void MockPermanentlyDelete(int id)
    {
        // Destructive cleanup is deliberately gated by the recycle-bin state. Calling this
        // service method with an active employee must never erase their orders/time records.
        if (MockDataStore.Employees.FirstOrDefault(employee => employee.Id == id)?.IsDeleted != true) return;
        MockDataStore.TimeRecords.RemoveAll(record => record.EmployeeId == id);
        MockDataStore.Orders.RemoveAll(order => order.EmployeeId == id);
        MockDataStore.Employees.RemoveAll(employee => employee.Id == id && employee.IsDeleted);
    }

    private static void MockPermanentlyDeleteAll()
    {
        foreach (int id in MockDataStore.Employees.Where(employee => employee.IsDeleted).Select(employee => employee.Id).ToList())
            MockPermanentlyDelete(id);
    }

    private static List<Department> MockGetDepartments()
        => MockDataStore.Departments.Select(department => new Department
        {
            Id = department.Id,
            Name = department.Name,
            ColorHex = department.ColorHex,
            EmployeeCount = MockDataStore.Employees.Count(employee => !employee.IsDeleted && employee.Department == department.Name),
        }).OrderBy(department => department.Name).ToList();

    // ════════════════════ SQL ════════════════════
    private static SqlConnection OpenSqlConnection()
    {
        var connection = DatabaseHelper.GetConnection();
        connection.Open();
        return connection;
    }

    private static List<Employee> SqlGetAll()
    {
        using var connection = OpenSqlConnection();
        return connection.Query<Employee>(
            "SELECT * FROM dbo.Employees WHERE IsDeleted=0 ORDER BY FirstName,LastName").AsList();
    }

    private static List<Employee> SqlGetDeleted()
    {
        using var connection = OpenSqlConnection();
        return connection.Query<Employee>(
            "SELECT * FROM dbo.Employees WHERE IsDeleted=1 ORDER BY DeletedAt DESC,FirstName,LastName").AsList();
    }

    private static List<Employee> SqlGetByDept(string department)
    {
        using var connection = OpenSqlConnection();
        return connection.Query<Employee>(
            "SELECT * FROM dbo.Employees WHERE IsDeleted=0 AND Department=@Department ORDER BY FirstName,LastName",
            new { Department = department }).AsList();
    }

    private static List<Employee> SqlSearch(string query)
    {
        using var connection = OpenSqlConnection();
        return connection.Query<Employee>(
            @"SELECT * FROM dbo.Employees
              WHERE IsDeleted=0 AND
                    (NationalCode LIKE @Query OR FirstName LIKE @Query OR LastName LIKE @Query
                     OR Email LIKE @Query OR Department LIKE @Query OR CompanyCode LIKE @Query
                     OR Education LIKE @Query OR AcademicDegree LIKE @Query
                     OR CAST(EmployeeNumber AS NVARCHAR) LIKE @Query)
              ORDER BY FirstName,LastName",
            new { Query = $"%{query}%" }).AsList();
    }

    private static Employee? SqlGetById(int id)
    {
        using var connection = OpenSqlConnection();
        return connection.QueryFirstOrDefault<Employee>(
            "SELECT * FROM dbo.Employees WHERE Id=@Id AND IsDeleted=0", new { Id = id });
    }

    private static Employee? SqlFindByNationalCode(string nationalCode)
    {
        using var connection = OpenSqlConnection();
        return connection.QueryFirstOrDefault<Employee>(
            "SELECT TOP 1 * FROM dbo.Employees WHERE REPLACE(REPLACE(ISNULL(NationalCode,''),' ',''),'-','')=@NationalCode",
            new { NationalCode = nationalCode });
    }

    private static int SqlCreate(Employee emp)
    {
        using var connection = OpenSqlConnection();
        int id = connection.ExecuteScalar<int>(
            @"INSERT INTO dbo.Employees
                (FirstName,LastName,FatherName,NationalCode,PassportNumber,BirthDate,Address,Phone,Email,
                 Department,Position,BankAccount,CompanyCode,HireDate,ExitDate,Education,AcademicDegree,
                 MilitaryServiceStatus,MilitaryExemptionType,MilitaryServiceEndDate,Salary,IsActive,
                 IsDeleted,DeletedAt,AvatarColor)
              VALUES
                (@FirstName,@LastName,@FatherName,@NationalCode,@PassportNumber,@BirthDate,@Address,@Phone,@Email,
                 @Department,@Position,@BankAccount,@CompanyCode,@HireDate,@ExitDate,@Education,@AcademicDegree,
                 @MilitaryServiceStatus,@MilitaryExemptionType,@MilitaryServiceEndDate,0,@IsActive,0,NULL,@AvatarColor);
              SELECT CONVERT(int,SCOPE_IDENTITY());", emp);
        connection.Execute("UPDATE dbo.Employees SET EmployeeNumber=1000+@Id WHERE Id=@Id", new { Id = id });
        return id;
    }

    private static void SqlUpdate(Employee emp)
    {
        using var connection = OpenSqlConnection();
        connection.Execute(
            @"UPDATE dbo.Employees SET
                EmployeeNumber=@EmployeeNumber,FirstName=@FirstName,LastName=@LastName,FatherName=@FatherName,
                NationalCode=@NationalCode,PassportNumber=@PassportNumber,BirthDate=@BirthDate,Address=@Address,
                Phone=@Phone,Email=@Email,Department=@Department,Position=@Position,BankAccount=@BankAccount,
                CompanyCode=@CompanyCode,HireDate=@HireDate,ExitDate=@ExitDate,Education=@Education,
                AcademicDegree=@AcademicDegree,MilitaryServiceStatus=@MilitaryServiceStatus,
                MilitaryExemptionType=@MilitaryExemptionType,MilitaryServiceEndDate=@MilitaryServiceEndDate,
                IsActive=@IsActive,AvatarColor=@AvatarColor
              WHERE Id=@Id AND IsDeleted=0", emp);
    }

    private static void SqlDelete(int id)
    {
        using var connection = OpenSqlConnection();
        connection.Execute(
            "UPDATE dbo.Employees SET IsDeleted=1,DeletedAt=SYSDATETIME() WHERE Id=@Id AND IsDeleted=0",
            new { Id = id });
    }

    private static void SqlRestore(int id)
    {
        using var connection = OpenSqlConnection();
        connection.Execute(
            "UPDATE dbo.Employees SET IsDeleted=0,DeletedAt=NULL WHERE Id=@Id AND IsDeleted=1",
            new { Id = id });
    }

    private static void SqlPermanentlyDelete(int id)
    {
        using var connection = OpenSqlConnection();
        using var transaction = connection.BeginTransaction();
        try
        {
            // Never destroy dependents unless this exact employee is in the dedicated recycle bin.
            bool isDeleted = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM dbo.Employees WHERE Id=@Id AND IsDeleted=1", new { Id = id }, transaction) > 0;
            if (!isDeleted)
            {
                transaction.Commit();
                return;
            }

            connection.Execute("DELETE FROM dbo.TimeLogs WHERE EmployeeId=@Id", new { Id = id }, transaction);
            connection.Execute("DELETE FROM dbo.Orders WHERE EmployeeId=@Id", new { Id = id }, transaction);
            connection.Execute("DELETE FROM dbo.Employees WHERE Id=@Id AND IsDeleted=1", new { Id = id }, transaction);
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void SqlPermanentlyDeleteAll()
    {
        using var connection = OpenSqlConnection();
        using var transaction = connection.BeginTransaction();
        try
        {
            const string deletedIds = "SELECT Id FROM dbo.Employees WHERE IsDeleted=1";
            connection.Execute($"DELETE FROM dbo.TimeLogs WHERE EmployeeId IN ({deletedIds})", transaction: transaction);
            connection.Execute($"DELETE FROM dbo.Orders WHERE EmployeeId IN ({deletedIds})", transaction: transaction);
            connection.Execute("DELETE FROM dbo.Employees WHERE IsDeleted=1", transaction: transaction);
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static List<Department> SqlGetDepartments()
    {
        using var connection = OpenSqlConnection();
        return connection.Query<Department>(
            @"SELECT d.Id,d.Name,d.ColorHex,
                     (SELECT COUNT(*) FROM dbo.Employees e WHERE e.Department=d.Name AND e.IsDeleted=0) AS EmployeeCount
              FROM dbo.Departments d
              ORDER BY d.Name").AsList();
    }
}
