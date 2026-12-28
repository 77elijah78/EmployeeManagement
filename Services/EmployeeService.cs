using System.Data;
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
    {
        AuthorizationService.Demand(AppPermission.ViewEmployees);
        return FilterByCurrentScope(AppSettings.UseMockData ? MockGetAll() : SqlGetAll());
    }

    public static List<Employee> GetDeleted()
    {
        AuthorizationService.Demand(AppPermission.DeleteEmployees);
        return FilterByCurrentScope(AppSettings.UseMockData ? MockGetDeleted() : SqlGetDeleted());
    }

    /// <summary>
    /// Integrity-only read used while validating imports. It deliberately includes every active
    /// and recycled employee irrespective of the signed-in user's department scope, because a
    /// national code must remain globally unique across the organisation.
    /// </summary>
    internal static List<Employee> GetAllForImportValidation()
        => AppSettings.UseMockData ? MockDataStore.Employees.ToList() : SqlGetAllForImportValidation();

    public static List<Employee> GetByDepartment(string department)
    {
        AuthorizationService.Demand(AppPermission.ViewEmployees);
        if (!AuthorizationService.CanAccessDepartment(department)) return [];
        return FilterByCurrentScope(AppSettings.UseMockData ? MockGetByDept(department) : SqlGetByDept(department));
    }

    /// <summary>Searches active employees by identity, organisational data, or education.</summary>
    public static List<Employee> Search(string query)
    {
        AuthorizationService.Demand(AppPermission.ViewEmployees);
        string normalized = PersianDigits.ToLatin(query);
        return FilterByCurrentScope(AppSettings.UseMockData ? MockSearch(normalized) : SqlSearch(normalized));
    }

    public static Employee? GetById(int id)
    {
        AuthorizationService.Demand(AppPermission.ViewEmployees);
        Employee? employee = AppSettings.UseMockData ? MockGetById(id) : SqlGetById(id);
        return employee is not null && AuthorizationService.CanAccessDepartment(employee.Department) ? employee : null;
    }

    /// <summary>
    /// The one lookup duplicate checks are allowed to use: national code, digits only, so
    /// "۰۱۲۳…" and "0123…" find the same person. Deleted entries are included on purpose: a
    /// user should restore the original protected record rather than create a second identity.
    /// </summary>
    public static Employee? FindByNationalCode(string? nationalCode)
    {
        AuthorizationService.DemandAny(AppPermission.ManageEmployees | AppPermission.ImportData);
        var nc = ImportValidationService.NormalizeNationalCode(nationalCode);
        if (nc.Length == 0) return null;
        return AppSettings.UseMockData ? MockFindByNationalCode(nc) : SqlFindByNationalCode(nc);
    }

    public static int Create(Employee emp)
    {
        ArgumentNullException.ThrowIfNull(emp);
        AuthorizationService.DemandAny(AppPermission.ManageEmployees | AppPermission.ImportData);
        DemandDepartmentScope(emp.Department);
        NormalizeMachineReadableDigits(emp);
        ValidateContactFields(emp);
        EnsureNationalCodeUnique(emp);
        return AppSettings.UseMockData ? MockCreate(emp) : SqlCreate(emp);
    }

    public static void Update(Employee emp)
    {
        ArgumentNullException.ThrowIfNull(emp);
        AuthorizationService.Demand(AppPermission.ManageEmployees);
        DemandEmployeeScope(emp.Id, requireDeleted: false);
        DemandDepartmentScope(emp.Department);
        NormalizeMachineReadableDigits(emp);
        ValidateContactFields(emp);
        EnsureNationalCodeUnique(emp);
        if (AppSettings.UseMockData) MockUpdate(emp); else SqlUpdate(emp);
    }

    /// <summary>
    /// The national code is the one globally unique identity (see
    /// <see cref="ImportValidationService"/>). Enforce it here, not only in the UI, so no
    /// caller can write a second employee with the same code — the database only has a
    /// non-unique index, so without this guard a duplicate saves silently. The employee
    /// being updated is excluded: keeping your own code is not a duplicate. Deleted
    /// records are included on purpose (via <see cref="FindByNationalCode"/>): the user
    /// should restore the original record rather than create a second identity.
    /// </summary>
    private static void EnsureNationalCodeUnique(Employee emp)
    {
        string nc = ImportValidationService.NormalizeNationalCode(emp.NationalCode);
        if (nc.Length == 0) throw new InvalidOperationException(S.NCRequired);
        if (!ImportValidationService.IsValidNationalCode(nc))
            throw new InvalidOperationException(S.NC10Digits);
        // Store one canonical representation so subsequent duplicate checks and SQL queries
        // cannot disagree because of Persian digits, spaces, hyphens, or tabs.
        emp.NationalCode = nc;
        Employee? duplicate = FindByNationalCode(nc);
        if (duplicate is not null && duplicate.Id != emp.Id)
            throw new InvalidOperationException(S.LabelValue(S.DuplicateInSystem, duplicate.FullName));
    }

    /// <summary>
    /// Moves an employee to the recycle bin without deleting their employee, order, or attendance
    /// data. The record remains in the database until an explicit permanent-clear operation.
    /// </summary>
    public static void Delete(int id)
    {
        AuthorizationService.Demand(AppPermission.DeleteEmployees);
        DemandEmployeeScope(id, requireDeleted: false);
        if (AppSettings.UseMockData) MockDelete(id); else SqlDelete(id);
    }

    public static void Restore(int id)
    {
        AuthorizationService.Demand(AppPermission.DeleteEmployees);
        DemandEmployeeScope(id, requireDeleted: true);
        if (AppSettings.UseMockData) MockRestore(id); else SqlRestore(id);
    }

    /// <summary>
    /// Permanently clears one recycled employee and their dependent order/attendance records.
    /// This is intentionally separate from <see cref="Delete"/> and should only be called from
    /// the deleted-employees screen after explicit user confirmation.
    /// </summary>
    public static void PermanentlyDelete(int id)
    {
        AuthorizationService.Demand(AppPermission.DeleteEmployees);
        DemandEmployeeScope(id, requireDeleted: true);
        if (AppSettings.UseMockData) MockPermanentlyDelete(id); else SqlPermanentlyDelete(id);
    }

    public static void PermanentlyDeleteAll()
    {
        AuthorizationService.Demand(AppPermission.DeleteEmployees);
        if (AppSettings.UseMockData)
        {
            foreach (Employee employee in MockDataStore.Employees.Where(employee => employee.IsDeleted).ToList())
                if (AuthorizationService.CanAccessDepartment(employee.Department)) MockPermanentlyDelete(employee.Id);
        }
        else
        {
            foreach (Employee employee in SqlGetDeleted())
                if (AuthorizationService.CanAccessDepartment(employee.Department)) SqlPermanentlyDelete(employee.Id);
        }
    }

    public static List<Department> GetDepartments()
    {
        var departments = AppSettings.UseMockData ? MockGetDepartments() : SqlGetDepartments();
        // The employee form needs department names whenever the account may view employees, even
        // if it is not allowed to manage department definitions themselves.
        return AuthorizationService.IsRoot() ? departments
            : departments.Where(department => AuthorizationService.CanAccessDepartment(department.Name)).ToList();
    }

    private static List<Employee> FilterByCurrentScope(IEnumerable<Employee> employees)
        => AuthorizationService.FilterEmployees(employees).ToList();

    private static void DemandDepartmentScope(string? department)
    {
        if (!AuthorizationService.CanAccessDepartment(department))
            throw new UnauthorizedAccessException("به این دپارتمان دسترسی ندارید.");
    }

    private static void DemandEmployeeScope(int id, bool? requireDeleted = null)
    {
        Employee? employee = GetAllForImportValidation().FirstOrDefault(item => item.Id == id);
        if (employee is null
            || (requireDeleted.HasValue && employee.IsDeleted != requireDeleted.Value)
            || !AuthorizationService.CanAccessDepartment(employee.Department))
            throw new UnauthorizedAccessException("به این کارمند دسترسی ندارید.");
    }

    /// <summary>
    /// The UI displays Persian digits, while identifiers need one canonical representation for
    /// SQL comparisons, exports and duplicate checks. Preserve each field's punctuation and text
    /// but store its digits as Latin ASCII.
    /// </summary>
    private static void NormalizeMachineReadableDigits(Employee emp)
    {
        emp.NationalCode = ImportValidationService.NormalizeNationalCode(emp.NationalCode);
        emp.PassportNumber = PersianDigits.ToLatin(emp.PassportNumber);
        emp.Phone = PersianDigits.ToLatin(emp.Phone);
        emp.BankAccount = PersianDigits.ToLatin(emp.BankAccount);
        emp.CompanyCode = PersianDigits.ToLatin(emp.CompanyCode);
    }

    /// <summary>Applies the same optional-contact format rules as the import and employee UI.</summary>
    private static void ValidateContactFields(Employee emp)
    {
        if (!ImportValidationService.IsValidPhone(emp.Phone))
            throw new InvalidOperationException(S.LabelValue(S.Phone, S.PhoneInvalid));
        if (!ImportValidationService.IsValidBankAccount(emp.BankAccount))
            throw new InvalidOperationException(S.LabelValue(S.BankAccount, S.BankAccount24Digits));
        if (!string.IsNullOrWhiteSpace(emp.CompanyCode) && !ImportValidationService.IsValidCompanyCode(emp.CompanyCode))
            throw new InvalidOperationException(S.LabelValue(S.CompanyCode, S.CompanyCodeNumeric));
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
        => MockDataStore.Employees.Where(employee => !employee.IsDeleted
            && string.Equals(employee.Department?.Trim(), department?.Trim(), StringComparison.OrdinalIgnoreCase))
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
            EmployeeCount = MockDataStore.Employees.Count(employee => !employee.IsDeleted
                && string.Equals(employee.Department?.Trim(), department.Name?.Trim(), StringComparison.OrdinalIgnoreCase)),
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

    private static List<Employee> SqlGetAllForImportValidation()
    {
        using var connection = OpenSqlConnection();
        return connection.Query<Employee>("SELECT * FROM dbo.Employees").AsList();
    }

    private static List<Employee> SqlGetByDept(string department)
    {
        using var connection = OpenSqlConnection();
        return connection.Query<Employee>(
            "SELECT * FROM dbo.Employees WHERE IsDeleted=0 AND UPPER(LTRIM(RTRIM(Department)))=UPPER(LTRIM(RTRIM(@Department))) ORDER BY FirstName,LastName",
            new { Department = department }).AsList();
    }

    private static List<Employee> SqlSearch(string query)
    {
        using var connection = OpenSqlConnection();
        // Mock search treats the text literally; SQL LIKE would treat %, _ and [ as wildcards
        // and return different (wrong) results in production. Escape them with '\'.
        string escaped = query.Replace("\\", "\\\\", StringComparison.Ordinal)
                              .Replace("%", "\\%", StringComparison.Ordinal)
                              .Replace("_", "\\_", StringComparison.Ordinal)
                              .Replace("[", "\\[", StringComparison.Ordinal);
        return connection.Query<Employee>(
            @"SELECT * FROM dbo.Employees
              WHERE IsDeleted=0 AND
                    (NationalCode LIKE @Query ESCAPE '\' OR FirstName LIKE @Query ESCAPE '\' OR LastName LIKE @Query ESCAPE '\'
                     OR Email LIKE @Query ESCAPE '\' OR Department LIKE @Query ESCAPE '\' OR CompanyCode LIKE @Query ESCAPE '\'
                     OR Education LIKE @Query ESCAPE '\' OR AcademicDegree LIKE @Query ESCAPE '\'
                     OR CAST(EmployeeNumber AS NVARCHAR) LIKE @Query ESCAPE '\')
              ORDER BY FirstName,LastName",
            new { Query = $"%{escaped}%" }).AsList();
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
        // Normalize in the same place as mock mode. SQL REPLACE alone cannot convert
        // Persian/Arabic digits or tabs in rows written by older versions, which would
        // let a duplicate through only in production.
        return connection.Query<Employee>("SELECT * FROM dbo.Employees").AsList()
            .FirstOrDefault(employee => string.Equals(
                ImportValidationService.NormalizeNationalCode(employee.NationalCode),
                nationalCode, StringComparison.Ordinal));
    }

    /// <summary>
    /// Builds SQL parameters explicitly instead of handing Dapper the entity. Two production-only
    /// failures hide in the naive version and can never occur against the mock store:
    ///  1. Dapper infers DbType.DateTime (SQL <c>datetime</c>, range 1753–9999) for DateTime,
    ///     while the date columns are <c>DATE</c> (range 0001–9999). A missing/ancient date such
    ///     as DateTime.MinValue then dies with a SqlDateTime overflow on INSERT.
    ///  2. A null string property becomes a NULL write into a NOT NULL column, and an over-long
    ///     Excel value dies with "String or binary data would be truncated".
    /// So dates are sent as DbType.Date, nulls become empty strings, and text is clipped to the
    /// exact column lengths declared in Database/02_CreateTables.sql.
    /// </summary>
    private static DynamicParameters SqlParameters(Employee emp, bool includeId)
    {
        static string T(string? value, int max)
        {
            string v = (value ?? string.Empty).Trim();
            return v.Length > max ? v[..max] : v;
        }
        var p = new DynamicParameters();
        if (includeId) p.Add("@Id", emp.Id);
        p.Add("@EmployeeNumber", emp.EmployeeNumber);
        p.Add("@FirstName", T(emp.FirstName, 100));
        p.Add("@LastName", T(emp.LastName, 100));
        p.Add("@FatherName", T(emp.FatherName, 100));
        p.Add("@NationalCode", T(emp.NationalCode, 20));
        p.Add("@PassportNumber", T(emp.PassportNumber, 30));
        p.Add("@BirthDate", emp.BirthDate, DbType.Date);
        p.Add("@Address", T(emp.Address, 500));
        p.Add("@Phone", T(emp.Phone, 50));
        p.Add("@Email", T(emp.Email, 200));
        p.Add("@Department", T(emp.Department, 200));
        p.Add("@Position", T(emp.Position, 200));
        p.Add("@BankAccount", T(emp.BankAccount, 50));
        p.Add("@CompanyCode", T(emp.CompanyCode, 30));
        p.Add("@HireDate", emp.HireDate, DbType.Date);
        p.Add("@ExitDate", emp.ExitDate, DbType.Date);
        p.Add("@Education", T(emp.Education, 500));
        p.Add("@AcademicDegree", T(emp.AcademicDegree, 200));
        p.Add("@MilitaryServiceStatus", T(emp.MilitaryServiceStatus, 100));
        p.Add("@MilitaryExemptionType", T(emp.MilitaryExemptionType, 200));
        p.Add("@MilitaryServiceEndDate", emp.MilitaryServiceEndDate, DbType.Date);
        p.Add("@IsActive", emp.IsActive);
        p.Add("@AvatarColor", T(emp.AvatarColor, 10));
        return p;
    }

    private static int SqlCreate(Employee emp)
    {
        using var connection = OpenSqlConnection();
        // Insert + employee-number assignment are one unit: if the second statement fails
        // (connection drop, timeout), a half-created employee with EmployeeNumber=0 must not
        // be left behind in production data.
        using var transaction = connection.BeginTransaction();
        try
        {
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
              SELECT CONVERT(int,SCOPE_IDENTITY());", SqlParameters(emp, includeId: false), transaction);
        connection.Execute("UPDATE dbo.Employees SET EmployeeNumber=1000+@Id WHERE Id=@Id", new { Id = id }, transaction);
        transaction.Commit();
        return id;
        }
        catch { transaction.Rollback(); throw; }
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
              WHERE Id=@Id AND IsDeleted=0", SqlParameters(emp, includeId: true));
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
            // Keep the identifier selection in SQL as a fixed subquery. No SQL text is
            // assembled from a list of values, even when that list is integer-derived.
            connection.Execute(
                "DELETE FROM dbo.TimeLogs WHERE EmployeeId IN (SELECT Id FROM dbo.Employees WHERE IsDeleted=1)",
                transaction: transaction);
            connection.Execute(
                "DELETE FROM dbo.Orders WHERE EmployeeId IN (SELECT Id FROM dbo.Employees WHERE IsDeleted=1)",
                transaction: transaction);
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
                     (SELECT COUNT(*) FROM dbo.Employees e WHERE UPPER(LTRIM(RTRIM(e.Department)))=UPPER(LTRIM(RTRIM(d.Name))) AND e.IsDeleted=0) AS EmployeeCount
              FROM dbo.Departments d
              ORDER BY d.Name").AsList();
    }
}
