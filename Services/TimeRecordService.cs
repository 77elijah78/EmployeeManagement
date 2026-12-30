using System.Data;
using Dapper;
using EmployeeManagement.Data;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>One full-day attendance state used by the monthly Excel matrix.</summary>
public sealed record DailyAttendanceUpdate(int EmployeeId, DateTime RecordDate, string Category);

/// <summary>
/// Time recording service — 2 categories only: Remote & InCompany.
/// Measured in DAYS (1 = full day, 0.5 = half day).
/// </summary>
public static class TimeRecordService
{
    public static List<TimeRecord> GetByEmployee(int empId)
    {
        AuthorizationService.Demand(AppPermission.ManageAttendance);
        return FilterByScope(AppSettings.UseMockData ? MockByEmp(empId) : SqlByEmp(empId));
    }

    public static List<TimeRecord> GetByDepartment(string dept, DateTime? from = null, DateTime? to = null)
    {
        AuthorizationService.Demand(AppPermission.ManageAttendance);
        if (!AuthorizationService.CanAccessDepartment(dept)) return [];
        return FilterByScope(AppSettings.UseMockData ? MockByDept(dept, from, to) : SqlByDept(dept, from, to));
    }

    public static List<TimeRecord> GetByDateRange(DateTime from, DateTime to)
    {
        AuthorizationService.Demand(AppPermission.ManageAttendance);
        return FilterByScope(AppSettings.UseMockData ? MockByRange(from, to) : SqlByRange(from, to));
    }

    public static List<TimeRecord> GetAll(DateTime? from = null, DateTime? to = null)
    {
        AuthorizationService.Demand(AppPermission.ManageAttendance);
        return FilterByScope(AppSettings.UseMockData ? MockAll(from, to) : SqlAll(from, to));
    }

    /// <summary>Summary: total Remote days and InCompany days.</summary>
    public static (double remoteDays, double inCompanyDays) GetSummary(int? empId = null, string? dept = null, DateTime? from = null, DateTime? to = null)
    {
        AuthorizationService.DemandAny(AppPermission.ViewDashboard | AppPermission.ManageAttendance);
        var records = FilterByScope(AppSettings.UseMockData ? MockDataStore.TimeRecords : SqlAllRaw()).AsEnumerable();
        if (empId.HasValue) records = records.Where(r => r.EmployeeId == empId.Value);
        if (!string.IsNullOrEmpty(dept)) records = records.Where(r => string.Equals(r.EmployeeDepartment?.Trim(), dept.Trim(), StringComparison.OrdinalIgnoreCase));
        if (from.HasValue) records = records.Where(r => r.RecordDate >= from.Value);
        if (to.HasValue) records = records.Where(r => r.RecordDate <= to.Value);

        var list = records.ToList();
        return (
            list.Where(r => IsRemoteCategory(r.Category)).Sum(r => r.Days),
            list.Where(r => IsInCompanyCategory(r.Category)).Sum(r => r.Days)
        );
    }

    public static bool IsRemoteCategory(string? category)
        => string.Equals(category?.Trim(), "Remote", StringComparison.OrdinalIgnoreCase);

    public static bool IsInCompanyCategory(string? category)
        => string.Equals(category?.Trim(), "InCompany", StringComparison.OrdinalIgnoreCase);

    public static bool IsValidCategory(string? category)
        => IsRemoteCategory(category) || IsInCompanyCategory(category);

    public static bool IsValidDays(double days)
        => double.IsFinite(days) && days > 0 && days <= 366;

    public static int Create(TimeRecord rec)
    {
        ArgumentNullException.ThrowIfNull(rec);
        AuthorizationService.Demand(AppPermission.ManageAttendance);
        if (rec.EmployeeId <= 0) throw new InvalidOperationException(S.SelectEmployee);
        if (!IsValidCategory(rec.Category)) throw new InvalidOperationException(S.AttendanceType);
        if (rec.RecordDate == default) throw new InvalidOperationException(S.EnterDate);
        if (!IsValidDays(rec.Days)) throw new InvalidOperationException(S.EnterValidAttendanceDays);
        rec.Category = IsRemoteCategory(rec.Category) ? "Remote" : "InCompany";
        rec.Notes ??= string.Empty;
        DemandEmployeeScope(rec.EmployeeId);
        return AppSettings.UseMockData ? MockCreate(rec) : SqlCreate(rec);
    }

    /// <summary>
    /// Replaces the attendance state for each employee/day pair. A monthly Excel grid represents
    /// one symbol per calendar day, so importing it must not create duplicate TimeLogs when the
    /// same workbook is corrected and imported again.
    /// </summary>
    public static int ReplaceDailyAttendance(IEnumerable<DailyAttendanceUpdate> updates)
    {
        AuthorizationService.Demand(AppPermission.ManageAttendance);
        ArgumentNullException.ThrowIfNull(updates);
        List<DailyAttendanceUpdate> source = updates.ToList();
        foreach (DailyAttendanceUpdate update in source)
        {
            if (update.EmployeeId <= 0) throw new InvalidOperationException(S.SelectEmployee);
            if (!IsValidCategory(update.Category)) throw new InvalidOperationException(S.AttendanceType);
            if (update.RecordDate == default) throw new InvalidOperationException(S.EnterDate);
        }

        var normalized = source
            .GroupBy(update => (update.EmployeeId, Date: update.RecordDate.Date))
            .Select(group =>
            {
                DailyAttendanceUpdate last = group.Last();
                return new DailyAttendanceUpdate(last.EmployeeId, last.RecordDate.Date,
                    IsRemoteCategory(last.Category) ? "Remote" : "InCompany");
            })
            .ToList();
        foreach (DailyAttendanceUpdate update in normalized) DemandEmployeeScope(update.EmployeeId);
        if (normalized.Count == 0) return 0;
        return AppSettings.UseMockData ? MockReplaceDailyAttendance(normalized) : SqlReplaceDailyAttendance(normalized);
    }

    public static void Delete(int id)
    {
        AuthorizationService.Demand(AppPermission.ManageAttendance);
        TimeRecord? record = (AppSettings.UseMockData ? MockDataStore.TimeRecords : SqlAllRaw()).FirstOrDefault(item => item.Id == id);
        if (record is null || !AuthorizationService.CanAccessDepartment(record.EmployeeDepartment))
            throw new UnauthorizedAccessException("به این رکورد حضور و غیاب دسترسی ندارید.");
        if (AppSettings.UseMockData) MockDelete(id); else SqlDelete(id);
    }

    private static List<TimeRecord> FilterByScope(IEnumerable<TimeRecord> records)
    {
        var result = records.Where(record => AuthorizationService.CanAccessDepartment(record.EmployeeDepartment)).ToList();
        // Older rows may use different casing. Normalize known categories at the read
        // boundary so summaries and exports agree with the write-side validator.
        foreach (TimeRecord record in result)
        {
            if (IsRemoteCategory(record.Category)) record.Category = "Remote";
            else if (IsInCompanyCategory(record.Category)) record.Category = "InCompany";
        }
        return result;
    }

    private static void DemandEmployeeScope(int employeeId)
    {
        Employee? employee = EmployeeService.GetAllForImportValidation().FirstOrDefault(item => item.Id == employeeId);
        if (employee is null || employee.IsDeleted || !AuthorizationService.CanAccessDepartment(employee.Department))
            throw new UnauthorizedAccessException("به کارمند انتخاب‌شده دسترسی ندارید.");
    }

    // ═══════ MOCK ═══════
    private static List<TimeRecord> MockByEmp(int empId)
        => MockDataStore.TimeRecords.Where(r => r.EmployeeId == empId).OrderByDescending(r => r.RecordDate).ToList();

    private static List<TimeRecord> MockByDept(string dept, DateTime? from, DateTime? to)
    {
        string wanted = dept.Trim();
        var empIds = MockDataStore.Employees
            .Where(e => string.Equals(e.Department?.Trim(), wanted, StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Id).ToHashSet();
        var q = MockDataStore.TimeRecords.Where(r => empIds.Contains(r.EmployeeId));
        if (from.HasValue) q = q.Where(r => r.RecordDate >= from.Value);
        if (to.HasValue) q = q.Where(r => r.RecordDate <= to.Value);
        return q.OrderByDescending(r => r.RecordDate).ToList();
    }

    private static List<TimeRecord> MockByRange(DateTime from, DateTime to)
        => MockDataStore.TimeRecords.Where(r => r.RecordDate >= from && r.RecordDate <= to).OrderByDescending(r => r.RecordDate).ToList();

    private static List<TimeRecord> MockAll(DateTime? from, DateTime? to)
    {
        var q = MockDataStore.TimeRecords.AsEnumerable();
        if (from.HasValue) q = q.Where(r => r.RecordDate >= from.Value);
        if (to.HasValue) q = q.Where(r => r.RecordDate <= to.Value);
        return q.OrderByDescending(r => r.RecordDate).ToList();
    }

    private static int MockCreate(TimeRecord rec)
    {
        rec.Id = MockDataStore.NextTimeRecordId();
        var emp = MockDataStore.Employees.FirstOrDefault(e => e.Id == rec.EmployeeId);
        if (emp != null) { rec.EmployeeName = emp.FullName; rec.EmployeeDepartment = emp.Department; }
        MockDataStore.TimeRecords.Insert(0, rec);
        return rec.Id;
    }

    private static int MockReplaceDailyAttendance(IEnumerable<DailyAttendanceUpdate> updates)
    {
        int replaced = 0;
        foreach (DailyAttendanceUpdate update in updates)
        {
            MockDataStore.TimeRecords.RemoveAll(record => record.EmployeeId == update.EmployeeId
                && record.RecordDate.Date == update.RecordDate.Date);
            MockCreate(new TimeRecord
            {
                EmployeeId = update.EmployeeId,
                Category = update.Category,
                RecordDate = update.RecordDate.Date,
                Days = 1,
                Notes = string.Empty,
            });
            replaced++;
        }
        return replaced;
    }

    private static void MockDelete(int id) => MockDataStore.TimeRecords.RemoveAll(r => r.Id == id);

    // ═══════ SQL ═══════
    // TimeLogs uses historical SQL names (LogDate and Hours); explicitly alias them to the
    // TimeRecord model so monthly grouping always sees the actual date and day amount.
    private const string Sel = @"SELECT t.Id,t.EmployeeId,t.Category,t.LogDate AS RecordDate,t.Hours AS Days,t.Notes,
        (e.FirstName+' '+e.LastName) AS EmployeeName, e.Department AS EmployeeDepartment
        FROM dbo.TimeLogs t JOIN dbo.Employees e ON e.Id=t.EmployeeId";

    private static List<TimeRecord> SqlByEmp(int empId)
    { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<TimeRecord>($"{Sel} WHERE t.EmployeeId=@E ORDER BY t.LogDate DESC", new { E = empId }).AsList(); }

    private static DynamicParameters RangeParams(DateTime? from, DateTime? to)
    {
        var p = new DynamicParameters();
        p.Add("@F", from?.Date, DbType.Date);
        p.Add("@T", to?.Date, DbType.Date);
        return p;
    }

    private static List<TimeRecord> SqlByDept(string dept, DateTime? from, DateTime? to)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        var sql = $"{Sel} WHERE UPPER(LTRIM(RTRIM(e.Department)))=UPPER(LTRIM(RTRIM(@D)))";
        if (from.HasValue) sql += " AND t.LogDate>=@F";
        if (to.HasValue) sql += " AND t.LogDate<=@T";
        var p = RangeParams(from, to);
        p.Add("@D", dept);
        return c.Query<TimeRecord>(sql + " ORDER BY t.LogDate DESC", p).AsList();
    }

    private static List<TimeRecord> SqlByRange(DateTime from, DateTime to)
    { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<TimeRecord>($"{Sel} WHERE t.LogDate>=@F AND t.LogDate<=@T ORDER BY t.LogDate DESC", RangeParams(from, to)).AsList(); }

    private static List<TimeRecord> SqlAll(DateTime? from, DateTime? to)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        var sql = Sel + " WHERE 1=1";
        if (from.HasValue) sql += " AND t.LogDate>=@F";
        if (to.HasValue) sql += " AND t.LogDate<=@T";
        return c.Query<TimeRecord>(sql + " ORDER BY t.LogDate DESC", RangeParams(from, to)).AsList();
    }

    private static IEnumerable<TimeRecord> SqlAllRaw()
    { using var c = DatabaseHelper.GetConnection(); c.Open(); return c.Query<TimeRecord>($"{Sel} ORDER BY t.LogDate DESC").AsList(); }

    /// <summary>LogDate is a DATE column: send it as DbType.Date (never the legacy datetime,
    /// whose 1753 floor overflows for out-of-range values) and keep Notes non-null.</summary>
    private static int SqlCreate(TimeRecord rec)
    {
        using var c = DatabaseHelper.GetConnection(); c.Open();
        var p = new DynamicParameters();
        p.Add("@EmployeeId", rec.EmployeeId);
        p.Add("@Category", (rec.Category ?? string.Empty).Trim());
        p.Add("@RecordDate", rec.RecordDate.Date, DbType.Date);
        p.Add("@Days", rec.Days);
        p.Add("@Notes", rec.Notes ?? string.Empty);
        return c.ExecuteScalar<int>(
            @"INSERT INTO dbo.TimeLogs(EmployeeId,Category,LogDate,Hours,Notes)
              VALUES(@EmployeeId,@Category,@RecordDate,@Days,@Notes); SELECT CONVERT(int,SCOPE_IDENTITY());", p);
    }

    private static int SqlReplaceDailyAttendance(IReadOnlyList<DailyAttendanceUpdate> updates)
    {
        using var connection = DatabaseHelper.GetConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            foreach (DailyAttendanceUpdate update in updates)
            {
                // TimeLogs historically allowed several rows for a day. The matrix is one daily
                // state, so clear every prior entry for this employee/date before writing it.
                var dayParams = new DynamicParameters();
                dayParams.Add("@EmployeeId", update.EmployeeId);
                dayParams.Add("@Category", update.Category);
                dayParams.Add("@RecordDate", update.RecordDate.Date, DbType.Date);
                connection.Execute(
                    "DELETE FROM dbo.TimeLogs WHERE EmployeeId=@EmployeeId AND LogDate=@RecordDate",
                    dayParams, transaction);
                connection.Execute(
                    @"INSERT INTO dbo.TimeLogs(EmployeeId,Category,LogDate,Hours,Notes)
                      VALUES(@EmployeeId,@Category,@RecordDate,1,N'')",
                    dayParams, transaction);
            }
            transaction.Commit();
            return updates.Count;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void SqlDelete(int id)
    { using var c = DatabaseHelper.GetConnection(); c.Open(); c.Execute("DELETE FROM dbo.TimeLogs WHERE Id=@Id", new { Id = id }); }
}
