using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

public static class MockDataStore
{
    private static int _nextEmpId = 1, _nextOrderId = 1, _nextTimeId = 1, _nextUserId = 2;

    public static List<AppUser> Users { get; } =
    [
        // Development/demo mode only. The hash is for the documented local demo password;
        // production always uses SQL Server and never falls back to this account.
        new() { Id=1, Username="admin", PasswordHash="$2a$12$63FrF9kOuvsRfdO3vChLJ.v30APgOnqGwZKUK77yfYEV41fodDrpG", FullName="System Administrator", Role="Root", IsRoot=true,
                Permissions="All", DepartmentScopes="[]", CreatedAt=new(2025,1,1) }
    ];

    public static List<Department> Departments { get; } =
    [
        new() { Id=1, Name="Engineering",  ColorHex="#3C8CFA" },
        new() { Id=2, Name="Design",       ColorHex="#825ADB" },
        new() { Id=3, Name="Marketing",    ColorHex="#28B964" },
        new() { Id=4, Name="Sales",        ColorHex="#E68C32" },
        new() { Id=5, Name="HR",           ColorHex="#C8468C" },
        new() { Id=6, Name="Finance",      ColorHex="#28BED2" },
    ];

    public static List<Employee> Employees { get; } = [];
    public static List<Order> Orders { get; } = [];
    public static List<TimeRecord> TimeRecords { get; } = [];

    public static int NextEmployeeId() => _nextEmpId++;
    public static int NextOrderId() => _nextOrderId++;
    public static int NextTimeRecordId() => _nextTimeId++;
    public static int NextUserId() => _nextUserId++;
}
