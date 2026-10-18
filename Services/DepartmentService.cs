using Dapper;
using EmployeeManagement.Data;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

public static class DepartmentService
{
    /// <summary>
    /// Raised after any successful department create/update/delete (including the
    /// import's automatic creation), so cached screens can refresh their department
    /// lists immediately instead of showing stale data until the app is restarted.
    /// </summary>
    public static event Action? DepartmentsChanged;

    private static void NotifyChanged()
    {
        try { DepartmentsChanged?.Invoke(); } catch { /* a broken listener must not fail the write */ }
    }

    public static List<Department> GetAll()
    {
        AuthorizationService.Demand(AppPermission.ViewDepartments);
        var departments = AppSettings.UseMockData ? MockDataStore.Departments.ToList() : SqlGetAll();
        return departments.Where(department => AuthorizationService.CanAccessDepartment(department.Name)).ToList();
    }

    public static int Create(string name, string colorHex, string head = "", string deputy = "", string manager = "")
    {
        AuthorizationService.Demand(AppPermission.ManageDepartments);
        if (!AuthorizationService.CanAccessDepartment(name))
            throw new UnauthorizedAccessException("برای ساخت این دپارتمان باید در محدوده دپارتمان‌های مجاز باشید.");
        int id = AppSettings.UseMockData ? MockCreate(name, colorHex, head, deputy, manager) : SqlCreate(name, colorHex, head, deputy, manager);
        NotifyChanged();
        return id;
    }

    public static void Update(int id, string name, string colorHex, string head = "", string deputy = "", string manager = "")
    {
        AuthorizationService.Demand(AppPermission.ManageDepartments);
        DemandDepartmentScope(id);
        if (!AuthorizationService.CanAccessDepartment(name)) throw new UnauthorizedAccessException("به این دپارتمان دسترسی ندارید.");
        if (AppSettings.UseMockData) MockUpdate(id, name, colorHex, head, deputy, manager); else SqlUpdate(id, name, colorHex, head, deputy, manager);
        NotifyChanged();
    }

    /// <summary>
    /// Deletes a department even when employees are assigned to it. The employees are NOT
    /// deleted (that is the recycle bin's job); they become unassigned (Department = ''),
    /// in the same transaction, so no employee can keep pointing at a name that no longer
    /// exists. The previous behaviour (refusing to delete a non-empty department) left
    /// seed/test departments impossible to remove from the UI at all.
    /// </summary>
    public static void Delete(int id) => Delete(id, deleteMembers: false);

    /// <summary>
    /// Deletes a department. When <paramref name="deleteMembers"/> is set, its employees
    /// are moved to the recycle bin in the same transaction; otherwise they simply
    /// become unassigned. Either way the operator chooses explicitly — nothing is
    /// silently kept or silently deleted.
    /// </summary>
    public static void Delete(int id, bool deleteMembers)
    {
        AuthorizationService.Demand(AppPermission.ManageDepartments);
        DemandDepartmentScope(id);
        if (AppSettings.UseMockData) MockDelete(id, deleteMembers); else SqlDelete(id, deleteMembers);
        NotifyChanged();
    }

    /// <summary>
    /// Used by the Excel import, where the worksheet name IS the department: creates the
    /// department when it does not exist yet and returns true when it was created.
    /// Existence is checked unfiltered so an import never fails with a duplicate-name
    /// error just because the existing department sits outside the importer's scope.
    /// </summary>
    public static bool EnsureExistsForImport(string name)
    {
        name = (name ?? string.Empty).Trim();
        if (name.Length == 0) return false;
        bool exists = AppSettings.UseMockData
            ? MockDataStore.Departments.Any(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            : SqlGetAll().Any(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (exists) return false;
        try
        {
            if (AppSettings.UseMockData)
            {
                MockDataStore.Departments.Add(new Department { Id = _nextId++, Name = name, ColorHex = "#3778DC" });
            }
            else
            {
                using var c = DatabaseHelper.GetConnection(); c.Open();
                c.Execute("INSERT INTO dbo.Departments(Name,ColorHex) VALUES(@N,'#3778DC')", new { N = name });
            }
            NotifyChanged();
            return true;
        }
        catch { return false; } // a parallel import created it first / name already taken
    }

    private static void DemandDepartmentScope(int id)
    {
        Department? department = (AppSettings.UseMockData ? MockDataStore.Departments : SqlGetAll())
            .FirstOrDefault(item => item.Id == id);
        if (department is null || !AuthorizationService.CanAccessDepartment(department.Name))
            throw new UnauthorizedAccessException("به این دپارتمان دسترسی ندارید.");
    }

    // ═══ MOCK ═══
    private static int _nextId = 7;

    private static int MockCreate(string name, string color, string head, string deputy, string manager)
    {
        if (MockDataStore.Departments.Any(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new Exception($"'{name}' already exists.");
        var id = _nextId++;
        MockDataStore.Departments.Add(new Department { Id = id, Name = name, ColorHex = color, HeadName = head, DeputyName = deputy, ManagerName = manager });
        return id;
    }

    private static void MockUpdate(int id, string name, string color, string head, string deputy, string manager)
    {
        var dept = MockDataStore.Departments.FirstOrDefault(d => d.Id == id) ?? throw new Exception("Not found.");
        var oldName = dept.Name;
        dept.Name = name; dept.ColorHex = color; dept.HeadName = head; dept.DeputyName = deputy; dept.ManagerName = manager;
        foreach (var emp in MockDataStore.Employees.Where(e => e.Department == oldName)) emp.Department = name;
    }

    private static void MockDelete(int id, bool deleteMembers = false)
    {
        var department = MockDataStore.Departments.FirstOrDefault(d => d.Id == id);
        MockDataStore.Departments.RemoveAll(d => d.Id == id);
        if (department is null) return;
        foreach (var employee in MockDataStore.Employees.Where(e => e.Department == department.Name))
        {
            if (deleteMembers) { employee.IsDeleted = true; employee.DeletedAt = DateTime.Now; employee.IsActive = false; }
            else employee.Department = string.Empty;
        }
    }

    // ═══ SQL ═══
    private static List<Department> SqlGetAll()
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        return c.Query<Department>("SELECT * FROM dbo.Departments").AsList();
    }

    // Column widths from 02_CreateTables.sql; null/over-long values are rejected by
    // SQL Server (mock mode accepts anything), so normalise before writing.
    private static string Fit(string? value, int max)
    {
        string v = (value ?? string.Empty).Trim();
        return v.Length > max ? v[..max] : v;
    }

    private static int SqlCreate(string name, string color, string head, string deputy, string manager)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        return c.ExecuteScalar<int>(
            "INSERT INTO dbo.Departments(Name,ColorHex,HeadName,DeputyName,ManagerName) VALUES(@N,@C,@H,@D,@M); SELECT CONVERT(int,SCOPE_IDENTITY());",
            new { N = Fit(name, 200), C = Fit(color, 10), H = Fit(head, 200), D = Fit(deputy, 200), M = Fit(manager, 200) });
    }

    private static void SqlUpdate(int id, string name, string color, string head, string deputy, string manager)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        // Renaming a department also rewrites its employees' Department text; both writes
        // must succeed or neither may happen, otherwise employees point at a name that
        // no longer exists and disappear from department filters.
        using var transaction = c.BeginTransaction();
        try
        {
            var oldName = c.ExecuteScalar<string>("SELECT Name FROM dbo.Departments WHERE Id=@Id", new { Id = id }, transaction);
            c.Execute("UPDATE dbo.Departments SET Name=@N,ColorHex=@C,HeadName=@H,DeputyName=@D,ManagerName=@M WHERE Id=@Id",
                new { Id = id, N = Fit(name, 200), C = Fit(color, 10), H = Fit(head, 200), D = Fit(deputy, 200), M = Fit(manager, 200) }, transaction);
            if (oldName != null && oldName != name)
                c.Execute("UPDATE dbo.Employees SET Department=@New WHERE Department=@Old", new { New = name, Old = oldName }, transaction);
            transaction.Commit();
        }
        catch { transaction.Rollback(); throw; }
    }

    private static void SqlDelete(int id, bool deleteMembers = false)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        using var transaction = c.BeginTransaction();
        try
        {
            var name = c.ExecuteScalar<string>("SELECT Name FROM dbo.Departments WHERE Id=@Id", new { Id = id }, transaction);
            if (name != null)
            {
                if (deleteMembers)
                    c.Execute("UPDATE dbo.Employees SET IsDeleted=1, DeletedAt=SYSDATETIME(), IsActive=0 WHERE Department=@Name AND IsDeleted=0", new { Name = name }, transaction);
                else
                    c.Execute("UPDATE dbo.Employees SET Department='' WHERE Department=@Name", new { Name = name }, transaction);
            }
            c.Execute("DELETE FROM dbo.Departments WHERE Id=@Id", new { Id = id }, transaction);
            transaction.Commit();
        }
        catch { transaction.Rollback(); throw; }
    }
}
