using Dapper;
using EmployeeManagement.Data;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

public static class OrderService
{
    public static List<Order> GetAll()
    {
        AuthorizationService.Demand(AppPermission.ViewOrders);
        return FilterByScope(AppSettings.UseMockData ? MockGetAll() : SqlGetAll());
    }

    public static List<Order> GetByEmployee(int empId)
    {
        AuthorizationService.Demand(AppPermission.ViewOrders);
        return FilterByScope(AppSettings.UseMockData ? MockGetByEmp(empId) : SqlGetByEmp(empId));
    }

    public static List<Order> GetByDateRange(DateTime from, DateTime to)
    {
        AuthorizationService.Demand(AppPermission.ViewOrders);
        return FilterByScope(AppSettings.UseMockData ? MockGetByRange(from, to) : SqlGetByRange(from, to));
    }

    public static List<Order> GetByStatus(string status)
    {
        AuthorizationService.Demand(AppPermission.ViewOrders);
        return FilterByScope(AppSettings.UseMockData ? MockGetByStatus(status) : SqlGetByStatus(status));
    }

    public static int Create(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);
        AuthorizationService.Demand(AppPermission.CreateOrders);
        DemandOrderEmployeeScope(order.EmployeeId);
        return AppSettings.UseMockData ? MockCreate(order) : SqlCreate(order);
    }

    public static void UpdateStatus(int id, string status)
    {
        AuthorizationService.Demand(AppPermission.CreateOrders);
        DemandOrderScope(id);
        if (AppSettings.UseMockData) MockUpdateStatus(id, status); else SqlUpdateStatus(id, status);
    }

    public static void Delete(int id)
    {
        AuthorizationService.Demand(AppPermission.CreateOrders);
        DemandOrderScope(id);
        if (AppSettings.UseMockData) MockDelete(id); else SqlDelete(id);
    }

    /// <summary>Returns dashboard counts without allowing a scoped account to infer other departments' data.</summary>
    public static DashboardStats GetDashboardStats()
    {
        AuthorizationService.Demand(AppPermission.ViewDashboard);
        if (AuthService.CurrentUser is null || AuthorizationService.IsRoot())
            return AppSettings.UseMockData ? MockStats() : SqlStats();

        var scopedEmployees = AuthorizationService.FilterEmployees(EmployeeService.GetAllForImportValidation()).ToList();
        var scopedOrders = FilterByScope(AppSettings.UseMockData ? MockGetAll() : SqlGetAll());
        DateTime now = DateTime.Now;
        var (remote, inCompany) = TimeRecordService.GetSummary(
            from: new DateTime(now.Year, now.Month, 1), to: now);
        return new DashboardStats
        {
            TotalEmployees = scopedEmployees.Count(employee => employee.IsActive && !employee.IsDeleted),
            ActiveOrders = scopedOrders.Count(order => order.Status is "Pending" or "InProgress"),
            CompletedOrders = scopedOrders.Count(order => order.Status == "Completed"),
            RemoteDaysThisMonth = remote,
            InCompanyDaysThisMonth = inCompany,
            DepartmentCount = EmployeeService.GetDepartments().Count,
        };
    }

    private static List<Order> FilterByScope(IEnumerable<Order> orders)
        => orders.Where(order => AuthorizationService.CanAccessDepartment(order.EmployeeDepartment)).ToList();

    private static void DemandOrderEmployeeScope(int employeeId)
    {
        Employee? employee = EmployeeService.GetAllForImportValidation().FirstOrDefault(item => item.Id == employeeId);
        if (employee is null || !AuthorizationService.CanAccessDepartment(employee.Department))
            throw new UnauthorizedAccessException("به کارمند انتخاب‌شده دسترسی ندارید.");
    }

    private static void DemandOrderScope(int orderId)
    {
        Order? order = (AppSettings.UseMockData ? MockGetAll() : SqlGetAll()).FirstOrDefault(item => item.Id == orderId);
        if (order is null || !AuthorizationService.CanAccessDepartment(order.EmployeeDepartment))
            throw new UnauthorizedAccessException("به این حکم دسترسی ندارید.");
    }

    // ════════════════════ MOCK ════════════════════
    private static List<Order> MockGetAll() => MockDataStore.Orders.OrderByDescending(o => o.CreatedAt).ToList();
    private static List<Order> MockGetByEmp(int empId) => MockDataStore.Orders.Where(o => o.EmployeeId == empId).OrderByDescending(o => o.CreatedAt).ToList();
    private static List<Order> MockGetByRange(DateTime from, DateTime to) => MockDataStore.Orders.Where(o => o.CreatedAt >= from && o.CreatedAt <= to).OrderByDescending(o => o.CreatedAt).ToList();
    private static List<Order> MockGetByStatus(string s) => MockDataStore.Orders.Where(o => o.Status == s).OrderByDescending(o => o.CreatedAt).ToList();

    private static int MockCreate(Order order)
    {
        order.Id = MockDataStore.NextOrderId();
        order.CreatedAt = DateTime.Now;
        var emp = MockDataStore.Employees.FirstOrDefault(e => e.Id == order.EmployeeId);
        if (emp != null)
        {
            order.EmployeeName = emp.FullName;
            order.EmployeeNationalCode = emp.NationalCode;
            order.EmployeeDepartment = emp.Department;
            order.EmployeePosition = emp.Position;
        }
        MockDataStore.Orders.Insert(0, order);
        return order.Id;
    }

    private static void MockUpdateStatus(int id, string status)
    {
        var o = MockDataStore.Orders.FirstOrDefault(x => x.Id == id);
        if (o != null) { o.Status = status; o.CompletedAt = status == "Completed" ? DateTime.Now : null; }
    }

    private static void MockDelete(int id) => MockDataStore.Orders.RemoveAll(o => o.Id == id);

    private static DashboardStats MockStats()
    {
        var now = DateTime.Now;
        var (remote, inCompany) = TimeRecordService.GetSummary(
            from: new DateTime(now.Year, now.Month, 1), to: now);
        return new DashboardStats
        {
            TotalEmployees = MockDataStore.Employees.Count(e => e.IsActive && !e.IsDeleted),
            ActiveOrders = MockDataStore.Orders.Count(o => o.Status is "Pending" or "InProgress"),
            CompletedOrders = MockDataStore.Orders.Count(o => o.Status == "Completed"),
            RemoteDaysThisMonth = remote,
            InCompanyDaysThisMonth = inCompany,
            DepartmentCount = MockDataStore.Departments.Count,
        };
    }

    // ════════════════════ SQL ════════════════════
    private const string SqlSelect = @"SELECT o.*, (e.FirstName+' '+e.LastName) AS EmployeeName, e.NationalCode AS EmployeeNationalCode, e.Department AS EmployeeDepartment, e.Position AS EmployeePosition FROM dbo.Orders o JOIN dbo.Employees e ON e.Id=o.EmployeeId";

    private static List<Order> SqlGetAll() { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<Order>($"{SqlSelect} ORDER BY o.CreatedAt DESC").AsList(); }
    private static List<Order> SqlGetByEmp(int empId) { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<Order>($"{SqlSelect} WHERE o.EmployeeId=@E ORDER BY o.CreatedAt DESC", new { E = empId }).AsList(); }
    private static List<Order> SqlGetByRange(DateTime f, DateTime t) { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<Order>($"{SqlSelect} WHERE o.CreatedAt>=@F AND o.CreatedAt<=@T ORDER BY o.CreatedAt DESC", new { F = f, T = t }).AsList(); }
    private static List<Order> SqlGetByStatus(string s) { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<Order>($"{SqlSelect} WHERE o.Status=@S ORDER BY o.CreatedAt DESC", new { S = s }).AsList(); }

    private static int SqlCreate(Order o) { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.ExecuteScalar<int>(@"INSERT INTO dbo.Orders(EmployeeId,OrderType,Title,Description,Priority,Status,DueDate,CreatedByUserId) VALUES(@EmployeeId,@OrderType,@Title,@Description,@Priority,@Status,@DueDate,@CreatedByUserId); SELECT CONVERT(int,SCOPE_IDENTITY());", o); }
    private static void SqlUpdateStatus(int id, string status) { using var c = DatabaseHelper.GetConnection(); c.Open(); c.Execute("UPDATE dbo.Orders SET Status=@S,CompletedAt=@C WHERE Id=@Id", new { Id = id, S = status, C = status == "Completed" ? DateTime.Now : (DateTime?)null }); }
    private static void SqlDelete(int id) { using var c = DatabaseHelper.GetConnection(); c.Open(); c.Execute("DELETE FROM dbo.Orders WHERE Id=@Id", new { Id = id }); }

    private static DashboardStats SqlStats()
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        return new DashboardStats
        {
            TotalEmployees = c.ExecuteScalar<int>("SELECT COUNT(*) FROM dbo.Employees WHERE IsActive=1 AND IsDeleted=0"),
            ActiveOrders = c.ExecuteScalar<int>("SELECT COUNT(*) FROM dbo.Orders WHERE Status IN('Pending','InProgress')"),
            CompletedOrders = c.ExecuteScalar<int>("SELECT COUNT(*) FROM dbo.Orders WHERE Status='Completed'"),
            RemoteDaysThisMonth = c.ExecuteScalar<double>("SELECT ISNULL(SUM(Hours),0) FROM dbo.TimeLogs WHERE Category='Remote' AND MONTH(LogDate)=MONTH(GETDATE()) AND YEAR(LogDate)=YEAR(GETDATE())"),
            InCompanyDaysThisMonth = c.ExecuteScalar<double>("SELECT ISNULL(SUM(Hours),0) FROM dbo.TimeLogs WHERE Category='InCompany' AND MONTH(LogDate)=MONTH(GETDATE()) AND YEAR(LogDate)=YEAR(GETDATE())"),
            DepartmentCount = c.ExecuteScalar<int>("SELECT COUNT(*) FROM dbo.Departments"),
        };
    }
}
