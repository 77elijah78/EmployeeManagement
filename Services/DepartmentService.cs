using Dapper;
using EmployeeManagement.Data;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

public static class DepartmentService
{
    public static List<Department> GetAll()
        => AppSettings.UseMockData ? MockDataStore.Departments.ToList() : SqlGetAll();

    public static int Create(string name, string colorHex, string head = "", string deputy = "", string manager = "")
        => AppSettings.UseMockData ? MockCreate(name, colorHex, head, deputy, manager) : SqlCreate(name, colorHex, head, deputy, manager);

    public static void Update(int id, string name, string colorHex, string head = "", string deputy = "", string manager = "")
    { if (AppSettings.UseMockData) MockUpdate(id, name, colorHex, head, deputy, manager); else SqlUpdate(id, name, colorHex, head, deputy, manager); }

    public static void Delete(int id)
    { if (AppSettings.UseMockData) MockDelete(id); else SqlDelete(id); }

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

    private static int SqlCreate(string name, string color, string head, string deputy, string manager)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        return c.ExecuteScalar<int>(
            "INSERT INTO dbo.Departments(Name,ColorHex,HeadName,DeputyName,ManagerName) VALUES(@N,@C,@H,@D,@M); SELECT SCOPE_IDENTITY();",
            new { N = name, C = color, H = head, D = deputy, M = manager });
    }

    private static void SqlUpdate(int id, string name, string color, string head, string deputy, string manager)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        var oldName = c.ExecuteScalar<string>("SELECT Name FROM dbo.Departments WHERE Id=@Id", new { Id = id });
        c.Execute("UPDATE dbo.Departments SET Name=@N,ColorHex=@C,HeadName=@H,DeputyName=@D,ManagerName=@M WHERE Id=@Id",
            new { Id = id, N = name, C = color, H = head, D = deputy, M = manager });
        if (oldName != null && oldName != name)
            c.Execute("UPDATE dbo.Employees SET Department=@New WHERE Department=@Old", new { New = name, Old = oldName });
    }

    private static void SqlDelete(int id)
    { using var c = DatabaseHelper.GetConnection(); c.Open(); c.Execute("DELETE FROM dbo.Departments WHERE Id=@Id", new { Id = id }); }
}
