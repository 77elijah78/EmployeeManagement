using Dapper;
using EmployeeManagement.Data;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

public static class DepartmentService
{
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
        return AppSettings.UseMockData ? MockCreate(name, colorHex, head, deputy, manager) : SqlCreate(name, colorHex, head, deputy, manager);
    }

    public static void Update(int id, string name, string colorHex, string head = "", string deputy = "", string manager = "")
    {
        AuthorizationService.Demand(AppPermission.ManageDepartments);
        DemandDepartmentScope(id);
        if (!AuthorizationService.CanAccessDepartment(name)) throw new UnauthorizedAccessException("به این دپارتمان دسترسی ندارید.");
        if (AppSettings.UseMockData) MockUpdate(id, name, colorHex, head, deputy, manager); else SqlUpdate(id, name, colorHex, head, deputy, manager);
    }

    public static void Delete(int id)
    {
        AuthorizationService.Demand(AppPermission.ManageDepartments);
        DemandDepartmentScope(id);
        if (AppSettings.UseMockData) MockDelete(id); else SqlDelete(id);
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

    private static void MockDelete(int id) => MockDataStore.Departments.RemoveAll(d => d.Id == id);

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

    private static void SqlDelete(int id)
    { using var c = DatabaseHelper.GetConnection(); c.Open(); c.Execute("DELETE FROM dbo.Departments WHERE Id=@Id", new { Id = id }); }
}
