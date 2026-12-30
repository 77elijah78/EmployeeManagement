using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// A light, RTL HR dashboard modelled on the reference screen: a row of people metrics,
/// three analytical cards, compact operational metrics, and three supporting lists.
/// All values come from the existing services; this view never writes to the database.
/// </summary>
public class DashboardView : UserControl
{
    private readonly List<Control> _kpiCards = [];
    private readonly List<Control> _analyticsCards = [];
    private readonly List<Control> _miniCards = [];
    private readonly List<Control> _bottomCards = [];

    private DashboardListCard? _quickCard;
    private DashboardListCard? _birthdayCard;
    private DashboardListCard? _serviceCard;

    private DashboardStats _stats = new();
    private List<Department> _depts = [];
    private List<Employee> _employees = [];
    private bool _dataLoaded;
    private bool _employeeDataLoaded;
    private bool _built;
    private bool _building;

    private static readonly Color[] DashboardColors =
    [
        ThemeManager.CatBlue, ThemeManager.CatPurple, ThemeManager.CatGreen,
        ThemeManager.CatOrange, ThemeManager.CatPink, ThemeManager.CatCyan,
    ];

    public DashboardView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackSurface;
        RightToLeft = RightToLeft.Yes;
        AutoScroll = true;
        Resize += (s, e) =>
        {
            if (_building) return;
            if (!_built) EnsureBuilt(); else LayoutDashboard();
        };
        DepartmentService.DepartmentsChanged += OnDepartmentsChanged;
    }

    private void OnDepartmentsChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(new Action(RefreshDashboardData));
        else RefreshDashboardData();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) DepartmentService.DepartmentsChanged -= OnDepartmentsChanged;
        base.Dispose(disposing);
    }

    /// <summary>Reloads the existing read models and rebuilds only the presentation.</summary>
    public void RefreshDashboardData()
    {
        LoadData();
        if (!_built)
        {
            EnsureBuilt();
            return;
        }

        while (Controls.Count > 0)
        {
            var control = Controls[0];
            Controls.RemoveAt(0);
            control.Dispose();
        }
        _kpiCards.Clear();
        _analyticsCards.Clear();
        _miniCards.Clear();
        _bottomCards.Clear();
        _built = false;
        EnsureBuilt();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        EnsureBuilt();
    }

    private void LoadData()
    {
        try { _stats = OrderService.GetDashboardStats(); }
        catch { _stats = new(); }

        try { _depts = EmployeeService.GetDepartments(); }
        catch { _depts = []; }

        _employees = [];
        _employeeDataLoaded = false;
        if (AuthorizationService.Can(AppPermission.ViewEmployees))
        {
            try
            {
                _employees = EmployeeService.GetAll();
                _employeeDataLoaded = true;
            }
            catch { }
        }
        _dataLoaded = true;
    }

    private void EnsureBuilt()
    {
        if (_built || _building) return;
        if (ClientSize.Width < FormKit.MinContentW) return;
        _building = true;
        try
        {
            BuildUI();
            _built = true;
            LayoutDashboard();
        }
        finally { _building = false; }
    }

    private void BuildUI()
    {
        if (!_dataLoaded) LoadData();

        Action? employeeAction = null;
        Action? orderAction = null;
        Action? attendanceAction = null;
        Action? departmentAction = null;
        if (AuthorizationService.Can(AppPermission.ViewEmployees)) employeeAction = () => GoTo(1);
        if (AuthorizationService.Can(AppPermission.ViewOrders)) orderAction = () => GoTo(4);
        if (AuthorizationService.Can(AppPermission.ManageAttendance)) attendanceAction = () => GoTo(5);
        if (AuthorizationService.Can(AppPermission.ViewDepartments)) departmentAction = () => GoTo(2);

        int total = _employeeDataLoaded ? _employees.Count(e => !e.IsDeleted) : _stats.TotalEmployees;
        int active = _employeeDataLoaded ? _employees.Count(e => e.IsActive && !e.IsDeleted) : _stats.TotalEmployees;
        int newThisMonth = _employeeDataLoaded ? _employees.Count(e => IsCurrentShamsiMonth(e.HireDate)) : 0;
        string newValue = _employeeDataLoaded ? newThisMonth.ToString() : "—";
        string ageValue = FormatNullable(AverageAge(_employees));
        string serviceValue = FormatNullable(AverageService(_employees));

        // The five people cards mirror the reference hierarchy: total, active, new,
        // average age, and average service. Missing source dates stay blank as an em dash.
        AddMetric(_kpiCards, S.TotalEmployees, total.ToString(), S.EmployeeCount, S.Employees,
            ThemeManager.CatPurple, "♟", employeeAction);
        AddMetric(_kpiCards, S.Active, active.ToString(), S.EmployeeCount, S.Active,
            ThemeManager.CatGreen, "✓", employeeAction);
        AddMetric(_kpiCards, S.NewEmployeesThisMonth, newValue, S.EmployeeCount, S.ThisMonth,
            ThemeManager.CatBlue, "＋", employeeAction);
        AddMetric(_kpiCards, S.AverageAge, ageValue, S.Year, "—",
            ThemeManager.CatOrange, "◷", employeeAction);
        AddMetric(_kpiCards, S.AverageService, serviceValue, S.Year, "—",
            ThemeManager.CatPink, "▤", employeeAction);

        var departmentSlices = BuildDepartmentSlices();
        double departmentTotal = departmentSlices.Sum(s => s.Value);
        double attendanceTotal = _stats.RemoteDaysThisMonth + _stats.InCompanyDaysThisMonth;
        double attendanceRate = attendanceTotal > 0
            ? _stats.InCompanyDaysThisMonth / attendanceTotal * 100D : 0D;

        // In RTL the first card is the rightmost one: attendance, trend, departments.
        var attendanceChart = new DashboardDonutCard
        {
            Title = S.AttendanceOverview,
            CenterTitle = S.AttendanceRate,
            CenterValue = attendanceTotal > 0 ? $"{attendanceRate:0}٪" : "—",
            Unit = S.Day,
            Slices =
            [
                new DashboardSlice(S.InCompany, _stats.InCompanyDaysThisMonth, ThemeManager.Accent),
                new DashboardSlice(S.Remote, _stats.RemoteDaysThisMonth, ThemeManager.CatOrange),
            ],
        };
        _analyticsCards.Add(attendanceChart);
        Controls.Add(attendanceChart);

        var trendChart = new DashboardLineCard
        {
            Title = S.EmployeeTrend,
            RangeText = S.Last6Months,
            Points = BuildEmployeeTrend(),
        };
        _analyticsCards.Add(trendChart);
        Controls.Add(trendChart);

        var departmentChart = new DashboardDonutCard
        {
            Title = S.DepartmentDistribution,
            CenterTitle = S.TotalEmployees,
            CenterValue = departmentSlices.Any(s => s.Value > 0) ? departmentTotal.ToString("0") : "—",
            Unit = S.EmployeeCount,
            Slices = departmentSlices.Take(6).ToList(),
        };
        _analyticsCards.Add(departmentChart);
        Controls.Add(departmentChart);

        int departmentCount = _depts.Count > 0 ? _depts.Count : _stats.DepartmentCount;
        AddMetric(_miniCards, S.ActiveOrders, _stats.ActiveOrders.ToString(), S.OrderUnit, S.PendingInProgress,
            ThemeManager.CatOrange, "▤", orderAction);
        AddMetric(_miniCards, S.CompletedOrders, _stats.CompletedOrders.ToString(), S.OrderUnit, S.Fulfilled,
            ThemeManager.CatGreen, "✓", orderAction);
        AddMetric(_miniCards, S.RemoteDays, FormatNumber(_stats.RemoteDaysThisMonth), S.Day, S.ThisMonth,
            ThemeManager.CatPurple, "◷", attendanceAction);
        AddMetric(_miniCards, S.InCompanyDays, FormatNumber(_stats.InCompanyDaysThisMonth), S.Day, S.ThisMonth,
            ThemeManager.CatCyan, "▣", attendanceAction);
        AddMetric(_miniCards, S.Departments, departmentCount.ToString(), S.DepartmentUnit, S.OrgUnits,
            ThemeManager.CatPink, "▦", departmentAction);
        AddMetric(_miniCards, S.TotalDays, FormatNumber(_stats.RemoteDaysThisMonth + _stats.InCompanyDaysThisMonth), S.Day, S.ThisMonth,
            ThemeManager.CatBlue, "▣", attendanceAction);

        _quickCard = new DashboardListCard
        {
            Title = S.RemindersAndUpdates,
            Footer = S.ViewAll,
            Presentation = DashboardListPresentation.Reminders,
            Rows =
            [
                new DashboardListRow(S.ActiveOrders, S.PendingInProgress, _stats.ActiveOrders.ToString(), ThemeManager.CatOrange),
                new DashboardListRow(S.RemoteDays, S.ThisMonth, FormatNumber(_stats.RemoteDaysThisMonth), ThemeManager.CatPurple),
                new DashboardListRow(S.Departments, S.OrgUnits, departmentCount.ToString(), ThemeManager.CatGreen),
            ],
        };
        _quickCard.RowActivated += index =>
        {
            if (index == 0) GoTo(4);
            else if (index == 1) GoTo(5);
            else if (index == 2) GoTo(2);
        };
        _bottomCards.Add(_quickCard);
        Controls.Add(_quickCard);

        _birthdayCard = new DashboardListCard
        {
            Title = S.BirthdaysThisMonth,
            Footer = S.ViewAll,
            Presentation = DashboardListPresentation.Birthdays,
            Rows = BuildBirthdayRows(),
        };
        _birthdayCard.RowActivated += _ => GoTo(1);
        _bottomCards.Add(_birthdayCard);
        Controls.Add(_birthdayCard);

        _serviceCard = new DashboardListCard
        {
            Title = S.LongestService,
            Footer = S.ViewAll,
            Presentation = DashboardListPresentation.Service,
            Rows = BuildServiceRows(),
        };
        _serviceCard.RowActivated += _ => GoTo(1);
        _bottomCards.Add(_serviceCard);
        Controls.Add(_serviceCard);
    }

    private void AddMetric(List<Control> destination, string title, string value, string unit,
        string hint, Color color, string icon, Action? action, bool showHint = true)
    {
        var card = new DashboardMetricCard
        {
            Title = title, Value = value, Unit = unit, Hint = hint, Accent = color,
            Icon = icon, ShowHint = showHint,
            AccessibleName = $"{title} {value} {unit}", AccessibleDescription = hint,
            Cursor = action is null ? Cursors.Default : Cursors.Hand,
        };
        if (action is not null) card.Click += (s, e) => action();
        destination.Add(card);
        Controls.Add(card);
    }

    private void GoTo(int index) => (FindForm() as MainForm)?.NavigateTo(index);

    private static string FormatNumber(double value) => value.ToString("0.##");
    private static string FormatNullable(double? value) => value.HasValue ? value.Value.ToString("0.0") : "—";

    private static bool IsCurrentShamsiMonth(DateTime? value)
    {
        if (!value.HasValue || value.Value.Year < 622) return false;
        try
        {
            var current = ShamsiDate.GetParts(DateTime.Today);
            var source = ShamsiDate.GetParts(value.Value);
            return current.Year == source.Year && current.Month == source.Month;
        }
        catch { return false; }
    }

    private static double? AverageAge(IEnumerable<Employee> employees)
    {
        var values = employees.Where(e => !e.IsDeleted && e.BirthDate.Year >= 622 && e.BirthDate < DateTime.Today)
            .Select(e => (DateTime.Today - e.BirthDate).TotalDays / 365.25D).ToList();
        return values.Count == 0 ? null : values.Average();
    }

    private static double? AverageService(IEnumerable<Employee> employees)
    {
        var values = employees.Where(e => !e.IsDeleted && e.HireDate.HasValue && e.HireDate.Value.Year >= 622 && e.HireDate.Value <= DateTime.Today)
            .Select(e => (DateTime.Today - e.HireDate!.Value).TotalDays / 365.25D).ToList();
        return values.Count == 0 ? null : values.Average();
    }

    private static int CalculateAge(DateTime birthDate)
    {
        int age = DateTime.Today.Year - birthDate.Year;
        if (birthDate.Date > DateTime.Today.AddYears(-age)) age--;
        return Math.Max(0, age);
    }

    private List<DashboardSlice> BuildDepartmentSlices()
    {
        var counts = _employeeDataLoaded
            ? _employees.Where(e => !e.IsDeleted)
                .GroupBy(e => e.Department?.Trim() ?? string.Empty)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var result = _depts.Select((department, index) =>
        {
            string name = department.Name?.Trim() ?? string.Empty;
            int count = counts.TryGetValue(name, out int employeeCount) ? employeeCount : department.EmployeeCount;
            return new DashboardSlice(name, count, DepartmentColor(department, index));
        }).OrderByDescending(s => s.Value).ToList();

        // If departments have not been defined yet, still show the real employee groups.
        if (result.Count == 0 && _employeeDataLoaded)
        {
            int index = 0;
            foreach (var group in _employees.Where(e => !e.IsDeleted).GroupBy(e => e.Department?.Trim() ?? string.Empty))
                result.Add(new DashboardSlice(group.Key, group.Count(), DashboardColors[index++ % DashboardColors.Length]));
        }
        return result.OrderByDescending(s => s.Value).ToList();
    }

    private static Color DepartmentColor(Department department, int index)
    {
        try
        {
            var color = ColorTranslator.FromHtml(department.ColorHex);
            if (!color.IsEmpty) return color;
        }
        catch { }
        return DashboardColors[index % DashboardColors.Length];
    }

    private List<DashboardLinePoint> BuildEmployeeTrend()
    {
        if (!_employeeDataLoaded || !_employees.Any(e => !e.IsDeleted && e.HireDate.HasValue && e.HireDate.Value.Year >= 622))
            return [];
        var points = new List<DashboardLinePoint>();
        var months = ShamsiDate.GetSelectableMonths(previousMonths: 5, futureMonths: 0).Reverse().ToList();
        foreach (var month in months)
        {
            var range = ShamsiDate.GetMonthRange(month.Year, month.Month);
            double count = _employeeDataLoaded
                ? _employees.Count(e => !e.IsDeleted && e.HireDate.HasValue && e.HireDate.Value.Date <= range.To)
                : 0D;
            points.Add(new DashboardLinePoint(ShamsiDate.GetMonthName(month.Month), count));
        }
        return points;
    }

    private List<DashboardListRow> BuildBirthdayRows()
    {
        if (!_employeeDataLoaded) return [];
        int currentMonth = ShamsiDate.GetParts(DateTime.Today).Month;
        var rows = new List<DashboardListRow>();
        int index = 0;
        foreach (var employee in _employees.Where(e => !e.IsDeleted && e.BirthDate.Year >= 622 && e.BirthDate < DateTime.Today)
                     .Where(e => ShamsiDate.GetParts(e.BirthDate).Month == currentMonth)
                     .OrderBy(e => ShamsiDate.GetParts(e.BirthDate).Day).Take(5))
        {
            rows.Add(new DashboardListRow(employee.FullName, employee.Department,
                ShamsiDate.ToShamsi(employee.BirthDate), DashboardColors[index++ % DashboardColors.Length],
                Meta: CalculateAge(employee.BirthDate).ToString()));
        }
        return rows;
    }

    private List<DashboardListRow> BuildServiceRows()
    {
        if (!_employeeDataLoaded) return [];
        var rows = new List<DashboardListRow>();
        int index = 0;
        foreach (var employee in _employees.Where(e => !e.IsDeleted && e.HireDate.HasValue && e.HireDate.Value.Year >= 622 && e.HireDate.Value <= DateTime.Today)
                     .OrderBy(e => e.HireDate).Take(5))
        {
            double years = (DateTime.Today - employee.HireDate!.Value).TotalDays / 365.25D;
            rows.Add(new DashboardListRow(employee.FullName, employee.Department,
                $"{years:0.0} {S.Year}", DashboardColors[index++ % DashboardColors.Length], years));
        }
        return rows;
    }

    private void LayoutDashboard()
    {
        if (!_built || ClientSize.Width <= 0) return;
        const int pad = 8;
        const int gap = 8;
        int width = ClientSize.Width;
        int contentWidth = Math.Max(FormKit.MinContentW, width - pad * 2);
        int right = width - pad;
        int y = pad;

        // The reference uses six tracks for the operational row, but five wider people
        // cards and a narrow empty reading-edge area. Measure that row separately rather
        // than making the people cards as narrow as the six operational cards.
        int kpiColumns = contentWidth >= 1000 ? 6 : contentWidth >= 720 ? 3 : contentWidth >= 480 ? 2 : 1;
        y = LayoutKpiFlow(_kpiCards, y, contentWidth, right, kpiColumns, 132, gap) + gap;

        int analyticsColumns = contentWidth >= 900 ? 3 : contentWidth >= 560 ? 2 : 1;
        y = LayoutFlow(_analyticsCards, y, contentWidth, right, analyticsColumns, 228, gap) + gap;

        int miniColumns = contentWidth >= 1000 ? 6 : contentWidth >= 720 ? 3 : contentWidth >= 480 ? 2 : 1;
        y = LayoutFlow(_miniCards, y, contentWidth, right, miniColumns, 120, gap) + gap;

        int bottomColumns = contentWidth >= 900 ? 3 : 1;
        y = LayoutFlow(_bottomCards, y, contentWidth, right, bottomColumns, 219, gap) + pad;
        AutoScrollMinSize = new Size(0, Math.Max(ClientSize.Height, y));
    }

    private static int LayoutKpiFlow(IReadOnlyList<Control> cards, int top, int contentWidth,
        int right, int columns, int cardHeight, int gap)
    {
        if (columns != 6 || cards.Count != 5)
            return LayoutFlow(cards, top, contentWidth, right, columns, cardHeight, gap);

        // At the reference width this leaves about 120px on the reading edge and gives
        // each people card roughly the same width as the reference's 175px cards.
        int emptyWidth = Math.Min(120, contentWidth / 8);
        int cardWidth = Math.Max(1, (contentWidth - emptyWidth - gap * 5) / 5);
        int x = right - emptyWidth - gap;
        for (int i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            card.Anchor = AnchorStyles.None;
            card.SetBounds(x - cardWidth, top, cardWidth, cardHeight);
            x -= cardWidth + gap;
        }
        return top + cardHeight;
    }

    /// <summary>Lays out cards from right to left and returns the bottom of the last row.</summary>
    private static int LayoutFlow(IReadOnlyList<Control> cards, int top, int contentWidth,
        int right, int columns, int cardHeight, int gap)
    {
        if (cards.Count == 0) return top;
        columns = Math.Max(1, columns);
        int cardWidth = Math.Max(1, (contentWidth - (columns - 1) * gap) / columns);
        int x = right;
        int rowY = top;
        for (int i = 0; i < cards.Count; i++)
        {
            if (i > 0 && i % columns == 0)
            {
                rowY += cardHeight + gap;
                x = right;
            }
            var card = cards[i];
            card.Anchor = AnchorStyles.None;
            card.SetBounds(x - cardWidth, rowY, cardWidth, cardHeight);
            x -= cardWidth + gap;
        }
        return rowY + cardHeight;
    }
}
