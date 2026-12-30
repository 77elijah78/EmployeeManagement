using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Time Tracking — attendance can be entered manually, exchanged through a monthly Excel matrix,
/// or inspected as dated detail rows. The monthly view shows one employee per row with ح/د day
/// cells, while the detailed view keeps totals and individual records.
/// </summary>
public class TimeTrackingView : UserControl
{
    private ComboBox cmbDept = null!, cmbPeriod = null!, cmbView = null!, cmbMonth = null!;
    private ModernInput txtNationalCodeSearch = null!;
    private DataGridView grid = null!;
    private ContextMenuStrip employeeContextMenu = null!;
    private readonly List<ShamsiMonth> selectableMonths = ShamsiDate.GetSelectableMonths().ToList();
    private readonly Dictionary<int, Employee> visibleEmployees = [];
    private int? contextEmployeeId;
    private Label lblRemote = null!, lblInCompany = null!, lblTotal = null!;

    public TimeTrackingView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        AutoScroll = true;
        BuildUI();
        DepartmentService.DepartmentsChanged += () =>
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(RefreshDepartmentFilter));
            else RefreshDepartmentFilter();
        };
        FormKit.WatchRight(this, FormKit.PagePad);
    }

    /// <summary>Rebuilds the department filter after departments change elsewhere.</summary>
    public void RefreshDepartmentFilter()
    {
        if (cmbDept is null) return;
        string selected = cmbDept.Text;
        cmbDept.Items.Clear();
        cmbDept.Items.Add(S.All);
        try { foreach (var department in EmployeeService.GetDepartments()) cmbDept.Items.Add(department.Name); } catch { }
        int index = cmbDept.Items.IndexOf(selected);
        cmbDept.SelectedIndex = index >= 0 ? index : 0;
    }

    /// <summary>Data surfaces use the full page width, matching the Employees page.</summary>
    private int ContentW => FormKit.FullContentWidth(this, FormKit.PagePad, 1040);

    private void BuildUI()
    {
        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);

        // ── Filters and actions ──
        // Keep actions on their own line so the attendance toolbar remains usable at the app's
        // minimum window width instead of letting its last buttons overlap the filters.
        int filterBarHeight = FormKit.InputH * 3 + FormKit.ItemGap * 2;
        var filterBar = new Panel { Size = new Size(ContentW, filterBarHeight), BackColor = Color.Transparent };
        FormKit.Right(this, filterBar, FormKit.PagePad, s.Y, ContentW);
        FormKit.FitFullWidth(this, filterBar, FormKit.PagePad, 1040);
        var filters = new FormKit.Row(filterBar, 0, 0, FormKit.InputH);

        cmbDept = UIFactory.ModernCombo(0, 0, 180);
        cmbDept.Items.Add(S.All);
        try { foreach (var department in EmployeeService.GetDepartments()) cmbDept.Items.Add(department.Name); } catch { }
        cmbDept.SelectedIndex = 0;
        cmbDept.SelectedIndexChanged += (sender, args) => RefreshData();

        cmbPeriod = UIFactory.ModernCombo(0, 0, 150);
        cmbPeriod.Items.AddRange([S.AllTime, S.ThisWeek, S.ThisMonth, "سه‌ماهه جاری", S.ThisYear]);
        cmbPeriod.SelectedIndex = 0;
        cmbPeriod.SelectedIndexChanged += (sender, args) => RefreshData();

        txtNationalCodeSearch = UIFactory.ModernTextBox(0, 0, 190, rtl: false, usePersianDigits: false);
        txtNationalCodeSearch.PlaceholderText = S.SearchNationalCode;
        txtNationalCodeSearch.TextChanged += (sender, args) => RefreshData();

        cmbView = UIFactory.ModernCombo(0, 0, 155);
        cmbView.Items.AddRange([S.AttendanceDetailView, S.AttendanceMonthlyView]);
        cmbView.SelectedIndex = 0;
        cmbView.SelectedIndexChanged += (sender, args) => RefreshData();

        cmbMonth = UIFactory.ModernCombo(0, 0, 190);
        foreach (ShamsiMonth month in selectableMonths) cmbMonth.Items.Add(month);
        var (currentYear, currentMonth, _) = ShamsiDate.GetParts(DateTime.Today);
        int selectedMonth = selectableMonths.FindIndex(month => month.Year == currentYear && month.Month == currentMonth);
        cmbMonth.SelectedIndex = selectedMonth >= 0 ? selectedMonth : (selectableMonths.Count > 0 ? 0 : -1);
        cmbMonth.SelectedIndexChanged += (sender, args) => RefreshData();

        var btnManual = UIFactory.AccentButton(S.ManualAttendance, 0, 0, 110, FormKit.InputH);
        btnManual.Click += BtnManual_Click;
        var btnImport = UIFactory.GhostButton(S.ImportExcel, 0, 0, 120, FormKit.InputH);
        btnImport.Click += BtnImport_Click;
        var btnTemplate = UIFactory.GhostButton(S.UseTemplate, 0, 0, 115, FormKit.InputH);
        btnTemplate.Click += BtnUseTemplate_Click;
        var btnExport = UIFactory.GhostButton(S.Export, 0, 0, 85, FormKit.InputH);
        btnExport.Click += BtnExport_Click;
        var btnMonthlyExport = UIFactory.GhostButton(S.ExportMonthlyAttendance, 0, 0, 145, FormKit.InputH);
        btnMonthlyExport.Click += BtnMonthlyExport_Click;

        filters.Inline(S.WithColon(S.Department), cmbDept, 180);
        filters.Space(FormKit.ItemGap + 6);
        filters.Inline(S.WithColon(S.Period), cmbPeriod, 150);
        filters.Space(FormKit.ItemGap + 6);
        filters.Inline(S.WithColon(S.NationalCode), txtNationalCodeSearch, 190);

        var displayFilters = new FormKit.Row(filterBar, 0, FormKit.InputH + FormKit.ItemGap, FormKit.InputH);
        displayFilters.Inline(S.WithColon(S.AttendanceView), cmbView, 155);
        displayFilters.Space(FormKit.ItemGap + 6);
        displayFilters.Inline(S.WithColon(S.AttendanceMonth), cmbMonth, 190);

        var actions = new FormKit.Row(filterBar, 0, (FormKit.InputH + FormKit.ItemGap) * 2, FormKit.InputH);
        if (AuthorizationService.Can(AppPermission.ManageAttendance)) actions.Add(btnManual);
        if (AuthorizationService.Can(AppPermission.ImportData)) actions.Add(btnImport);
        if (AuthorizationService.Can(AppPermission.ManageTemplates) && AuthorizationService.Can(AppPermission.ExportData)) actions.Add(btnTemplate);
        if (AuthorizationService.Can(AppPermission.ExportData))
        {
            actions.Add(btnMonthlyExport);
            actions.Add(btnExport);
        }

        s.Gap(filterBarHeight + FormKit.RowGap);

        // ── Summary ──
        var summaryBar = new Panel { Size = new Size(ContentW, 64), BackColor = Color.Transparent };
        summaryBar.Paint += (sender, args) =>
        {
            using var pen = new Pen(ThemeManager.Border, FormKit.BorderWidth);
            args.Graphics.DrawLine(pen, summaryBar.Width - 232, 8, summaryBar.Width - 232, summaryBar.Height - 8);
            args.Graphics.DrawLine(pen, summaryBar.Width - 472, 8, summaryBar.Width - 472, summaryBar.Height - 8);
        };
        FormKit.Right(this, summaryBar, FormKit.PagePad, s.Y, ContentW);
        FormKit.FitFullWidth(this, summaryBar, FormKit.PagePad, 1040);

        lblRemote = Stat(summaryBar, S.WithColon(S.RemoteDays), ThemeManager.CatPurple, 0);
        lblInCompany = Stat(summaryBar, S.WithColon(S.InCompanyDays), ThemeManager.CatCyan, 240);
        lblTotal = Stat(summaryBar, S.WithColon(S.TotalDays), ThemeManager.Accent, 480);
        summaryBar.Height = Math.Max(Math.Max(lblRemote.Bottom, lblInCompany.Bottom), lblTotal.Bottom) + FormKit.RowGapSm;
        s.Below(summaryBar);

        // ── Grid ──
        var section = s.Section(S.AttendanceEmployeeSummary, ContentW);
        FormKit.FitFullWidth(this, section, FormKit.PagePad, 1040);
        int gridTop = s.Y;

        var gridBox = new Panel
        {
            Size = new Size(ContentW, 360),
            BackColor = ThemeManager.BackMedium,
            Padding = new Padding(FormKit.BorderInset),
        };
        gridBox.Paint += (sender, args) => FormKit.DrawFrame(args.Graphics, ThemeManager.Border, gridBox.ClientRectangle);
        FormKit.Right(this, gridBox, FormKit.PagePad, gridTop, ContentW);
        FormKit.FitFullWidth(this, gridBox, FormKit.PagePad, 1040);
        Resize += (sender, args) => FitGridHeight(gridBox, gridTop);
        FitGridHeight(gridBox, gridTop);

        grid = UIFactory.ModernGrid();
        ConfigureEmployeeSummaryGrid(SelectedAttendanceMonth);
        grid.CellFormatting += Grid_CellFormatting;
        grid.CellMouseDown += Grid_CellMouseDown;
        BuildEmployeeContextMenu();
        gridBox.Controls.Add(grid);

        RefreshData();
    }

    /// <summary>Lets the table use the remaining page height on a large window.</summary>
    private void FitGridHeight(Panel gridBox, int top)
    {
        int available = ClientSize.Height - top - FormKit.PagePad;
        gridBox.Height = available >= 280 ? available : 360;
    }

    /// <summary>
    /// One statistic: caption above a fixed-width value, in the column that starts
    /// <paramref name="margin"/> px from the right edge. A fixed value box keeps the three
    /// figures aligned as the numbers change length.
    /// </summary>
    private static ModernTextLabel Stat(Control host, string caption, Color color, int margin)
    {
        var label = FormKit.Caption(caption, font: ThemeManager.Small);
        FormKit.Right(host, label, margin, 4);

        var value = new ModernTextLabel
        {
            Text = "0",
            Font = ThemeManager.HeadingMedium,
            ForeColor = color,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        FormKit.Right(host, value, margin, label.Height + 8, 100);
        return value;
    }

    private bool IsMonthlyView => cmbView.SelectedIndex == 1;

    private ShamsiMonth SelectedAttendanceMonth
    {
        get
        {
            if (cmbMonth.SelectedItem is ShamsiMonth selected) return selected;
            var (year, month, _) = ShamsiDate.GetParts(DateTime.Today);
            return new ShamsiMonth(year, month);
        }
    }

    /// <summary>
    /// The default attendance table is deliberately one row per employee. Detailed daily records
    /// are available from its right-click menu, so totals are not repeated for every log entry.
    /// </summary>
    private void ConfigureEmployeeSummaryGrid(ShamsiMonth month)
    {
        grid.Columns.Clear();
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.ScrollBars = ScrollBars.Both;
        grid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "EmpNo",         HeaderText = "#",                                              FillWeight = 6  },
            new DataGridViewTextBoxColumn { Name = "Employee",      HeaderText = S.Employee,                                        FillWeight = 17 },
            new DataGridViewTextBoxColumn { Name = "NationalCode",  HeaderText = S.NationalCode,                                    FillWeight = 13 },
            new DataGridViewTextBoxColumn { Name = "Department",    HeaderText = S.Department,                                      FillWeight = 13 },
            new DataGridViewTextBoxColumn { Name = "RemoteDays",    HeaderText = S.RemoteDays,                                      FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "InCompanyDays", HeaderText = S.InCompanyDays,                                   FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "TotalDays",     HeaderText = S.TotalDays,                                       FillWeight = 11 },
            new DataGridViewTextBoxColumn { Name = "MonthDays",     HeaderText = $"{S.SelectedMonthAttendance} ({month.Display})", FillWeight = 16 },
            new DataGridViewTextBoxColumn { Name = "Id",            HeaderText = "ID", Visible = false },
        ]);
    }

    private void ConfigureMonthlyGrid(ShamsiMonth month)
    {
        grid.Columns.Clear();
        // Fit the employee identity columns and all 29–31 day columns into the available page
        // width. Fixed 42px day columns forced a horizontal scroll bar and, together with the
        // global 16px cell padding, left no drawable area for the day digits.
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.ScrollBars = ScrollBars.Vertical;
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "EmpNo", HeaderText = "#", FillWeight = 5, MinimumWidth = 36,
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Employee", HeaderText = S.Employee, FillWeight = 17, MinimumWidth = 120,
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "NationalCode", HeaderText = S.NationalCode, FillWeight = 12, MinimumWidth = 86,
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Department", HeaderText = S.Department, FillWeight = 11, MinimumWidth = 82,
        });
        for (int day = 1; day <= month.DaysInMonth; day++)
        {
            var column = new DataGridViewTextBoxColumn
            {
                Name = "Day" + day,
                HeaderText = PersianDigits.ToPersian(day.ToString()),
                FillWeight = 1.8F,
                MinimumWidth = 15,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            };
            // Day columns need compact padding: their former 32px horizontal padding made the
            // one- or two-digit Persian header disappear even though HeaderText was populated.
            column.HeaderCell.Style.Padding = new Padding(1, 0, 1, 0);
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            column.DefaultCellStyle.Padding = new Padding(1, FormKit.CellPadY, 1, FormKit.CellPadY);
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns.Add(column);
        }
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Visible = false });
    }

    private (DateTime? from, DateTime? to) GetPeriod()
    {
        switch (cmbPeriod.SelectedIndex)
        {
            case 1:
                return (DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Today);
            case 2:
            {
                var month = ShamsiDate.CurrentMonthToDate();
                return (month.From, month.To);
            }
            case 3:
            {
                var quarter = ShamsiDate.CurrentQuarterToDate();
                return (quarter.From, quarter.To);
            }
            case 4:
            {
                var year = ShamsiDate.CurrentYearToDate();
                return (year.From, year.To);
            }
            default:
                return (null, null);
        }
    }

    private void RefreshData()
    {
        if (IsMonthlyView)
        {
            RefreshMonthlyData();
            return;
        }

        RefreshEmployeeSummaryData();
    }

    private void RefreshEmployeeSummaryData()
    {
        ShamsiMonth month = SelectedAttendanceMonth;
        List<Employee> employees;
        List<TimeRecord> periodRecords;
        List<TimeRecord> selectedMonthRecords;
        try
        {
            employees = GetFilteredEmployees();
            var employeeIds = employees.Select(employee => employee.Id).ToHashSet();
            var (from, to) = GetPeriod();
            periodRecords = TimeRecordService.GetAll(from, to)
                .Where(record => employeeIds.Contains(record.EmployeeId))
                .ToList();
            selectedMonthRecords = TimeRecordService.GetAll(month.FirstDay, month.LastDay)
                .Where(record => employeeIds.Contains(record.EmployeeId))
                .ToList();
        }
        catch
        {
            employees = [];
            periodRecords = [];
            selectedMonthRecords = [];
        }

        visibleEmployees.Clear();
        foreach (Employee employee in employees) visibleEmployees[employee.Id] = employee;
        contextEmployeeId = null;
        UpdateSummary(periodRecords);
        ConfigureEmployeeSummaryGrid(month);
        grid.Rows.Clear();

        var periodTotals = periodRecords
            .GroupBy(record => record.EmployeeId)
            .ToDictionary(
                group => group.Key,
                group => new AttendanceTotals(
                    group.Where(record => IsRemote(record.Category)).Sum(record => record.Days),
                    group.Where(record => IsInCompany(record.Category)).Sum(record => record.Days)));
        var monthTotals = selectedMonthRecords
            .GroupBy(record => record.EmployeeId)
            .ToDictionary(group => group.Key, group => group.Sum(record => record.Days));

        foreach (Employee employee in employees.OrderBy(employee => employee.Department)
                                                   .ThenBy(employee => employee.LastName)
                                                   .ThenBy(employee => employee.FirstName))
        {
            AttendanceTotals totals = periodTotals.TryGetValue(employee.Id, out AttendanceTotals foundTotals)
                ? foundTotals
                : new AttendanceTotals(0, 0);
            double monthTotal = monthTotals.TryGetValue(employee.Id, out double foundMonthTotal)
                ? foundMonthTotal
                : 0;
            grid.Rows.Add(
                PersianDigits.ToPersian(employee.EmployeeNumber.ToString()),
                employee.FullName,
                PersianDigits.ToPersian(employee.NationalCode),
                employee.Department,
                FormatDays(totals.RemoteDays),
                FormatDays(totals.InCompanyDays),
                FormatDays(totals.RemoteDays + totals.InCompanyDays),
                FormatDays(monthTotal),
                employee.Id);
        }
    }

    private List<Employee> GetFilteredEmployees()
    {
        List<Employee> employees = EmployeeService.GetAll();
        if (cmbDept.SelectedIndex > 0)
            employees = employees.Where(employee => string.Equals(employee.Department?.Trim(), cmbDept.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        string nationalCodeQuery = ImportValidationService.NormalizeNationalCode(txtNationalCodeSearch.Text);
        if (nationalCodeQuery.Length > 0)
        {
            employees = employees.Where(employee =>
                ImportValidationService.NormalizeNationalCode(employee.NationalCode)
                    .Contains(nationalCodeQuery, StringComparison.Ordinal)).ToList();
        }
        return employees;
    }

    private void RefreshMonthlyData()
    {
        ShamsiMonth month = SelectedAttendanceMonth;
        List<Employee> employees;
        List<TimeRecord> records;
        try
        {
            employees = GetFilteredEmployees();
            var employeeIds = employees.Select(employee => employee.Id).ToHashSet();
            records = TimeRecordService.GetAll(month.FirstDay, month.LastDay)
                .Where(record => employeeIds.Contains(record.EmployeeId))
                .ToList();
        }
        catch
        {
            employees = [];
            records = [];
        }

        visibleEmployees.Clear();
        foreach (Employee employee in employees) visibleEmployees[employee.Id] = employee;
        contextEmployeeId = null;
        UpdateSummary(records);
        ConfigureMonthlyGrid(month);
        grid.Rows.Clear();

        var marks = records
            .Where(record => IsRemote(record.Category) || IsInCompany(record.Category))
            .GroupBy(record =>
            {
                var (_, _, day) = ShamsiDate.GetParts(record.RecordDate);
                return (record.EmployeeId, day);
            })
            .ToDictionary(group => group.Key, AttendanceMark);

        foreach (Employee employee in employees.OrderBy(employee => employee.Department)
                                                   .ThenBy(employee => employee.LastName)
                                                   .ThenBy(employee => employee.FirstName))
        {
            var values = new object[5 + month.DaysInMonth];
            values[0] = PersianDigits.ToPersian(employee.EmployeeNumber.ToString());
            values[1] = employee.FullName;
            values[2] = PersianDigits.ToPersian(employee.NationalCode);
            values[3] = employee.Department;
            for (int day = 1; day <= month.DaysInMonth; day++)
                values[3 + day] = marks.TryGetValue((employee.Id, day), out string? mark) ? mark : string.Empty;
            values[4 + month.DaysInMonth] = employee.Id;
            grid.Rows.Add(values);
        }
    }

    private void UpdateSummary(IEnumerable<TimeRecord> records)
    {
        double remote = records.Where(record => IsRemote(record.Category)).Sum(record => record.Days);
        double inCompany = records.Where(record => IsInCompany(record.Category)).Sum(record => record.Days);
        lblRemote.Text = FormatDays(remote);
        lblInCompany.Text = FormatDays(inCompany);
        lblTotal.Text = FormatDays(remote + inCompany);
    }

    private static string AttendanceMark(IEnumerable<TimeRecord> records)
    {
        double remote = records.Where(record => IsRemote(record.Category)).Sum(record => record.Days);
        double inCompany = records.Where(record => IsInCompany(record.Category)).Sum(record => record.Days);
        return inCompany >= remote && inCompany > 0 ? S.AttendanceInCompanyMark : S.AttendanceRemoteMark;
    }

    private static bool IsRemote(string? category)
        => string.Equals(category, "Remote", StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, S.Remote, StringComparison.Ordinal);

    private static bool IsInCompany(string? category)
        => string.Equals(category, "InCompany", StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, S.InCompany, StringComparison.Ordinal);

    private void BuildEmployeeContextMenu()
    {
        employeeContextMenu = new ContextMenuStrip
        {
            RightToLeft = RightToLeft.Yes,
            BackColor = ThemeManager.BackCard,
            ForeColor = ThemeManager.TextPrimary,
        };
        var viewHistory = new ToolStripMenuItem(S.ViewEmployeeAttendanceHistory);
        viewHistory.Click += ViewEmployeeAttendanceHistory_Click;
        employeeContextMenu.Items.Add(viewHistory);
        employeeContextMenu.Opening += (sender, args) =>
            args.Cancel = !contextEmployeeId.HasValue || !visibleEmployees.ContainsKey(contextEmployeeId.Value);
        grid.ContextMenuStrip = employeeContextMenu;
    }

    private void Grid_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right) return;
        if (e.RowIndex < 0 || !grid.Columns.Contains("Id"))
        {
            contextEmployeeId = null;
            return;
        }

        grid.ClearSelection();
        grid.Rows[e.RowIndex].Selected = true;
        if (e.ColumnIndex >= 0) grid.CurrentCell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
        object? value = grid.Rows[e.RowIndex].Cells["Id"].Value;
        contextEmployeeId = value is null || value == DBNull.Value
            ? null
            : Convert.ToInt32(value);
    }

    private void ViewEmployeeAttendanceHistory_Click(object? sender, EventArgs e)
    {
        if (!contextEmployeeId.HasValue || !visibleEmployees.TryGetValue(contextEmployeeId.Value, out Employee? employee)) return;
        using var dialog = new EmployeeAttendanceHistoryDialog(employee);
        dialog.ShowDialog(FindForm());
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.ColumnIndex < 0) return;
        string columnName = grid.Columns[e.ColumnIndex].Name;
        if (columnName == "Type")
        {
            bool remote = string.Equals(e.Value?.ToString(), "Remote", StringComparison.Ordinal);
            e.CellStyle!.ForeColor = remote ? ThemeManager.CatPurple : ThemeManager.CatCyan;
            e.Value = remote ? S.Remote : S.InCompany;
            e.FormattingApplied = true;
            return;
        }

        if (IsMonthlyView && columnName.StartsWith("Day", StringComparison.Ordinal))
        {
            string mark = e.Value?.ToString() ?? string.Empty;
            e.CellStyle!.Alignment = DataGridViewContentAlignment.MiddleCenter;
            if (mark == S.AttendanceRemoteMark) e.CellStyle.ForeColor = ThemeManager.CatPurple;
            else if (mark == S.AttendanceInCompanyMark) e.CellStyle.ForeColor = ThemeManager.CatCyan;
        }
    }

    private void BtnManual_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ManageAttendance);
        List<Employee> employees;
        try { employees = EmployeeService.GetAll(); }
        catch (Exception ex)
        {
            MessageBox.Show(S.LabelValue(S.Error, ex.Message), S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using var dialog = new AttendanceEntryDialog(employees);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        RefreshData();
        MessageBox.Show(S.AttendanceSaved, S.Success, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void BtnImport_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ImportData);
        using var dialog = new MonthlyAttendanceExcelDialog(exportMode: false);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            MonthlyAttendanceImportResult result = MonthlyAttendanceExcelService.ImportMonthlyAttendance(
                dialog.SelectedLayout, dialog.SelectedMonth);
            RefreshData();
            using var resultDialog = new MonthlyAttendanceImportResultDialog(result, dialog.SelectedMonth);
            resultDialog.ShowDialog(FindForm());
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnUseTemplate_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ManageTemplates);
        AuthorizationService.Demand(AppPermission.ExportData);
        var (from, to) = GetPeriod();
        List<TimeRecord> records;
        try
        {
            records = cmbDept.SelectedIndex <= 0
                ? TimeRecordService.GetAll(from, to)
                : TimeRecordService.GetByDepartment(cmbDept.Text, from, to);
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (records.Count == 0)
        {
            MessageBox.Show(S.NoRecords, S.TimeReport, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var designer = new ReportTemplateDialog(
            ReportTemplateService.AttendanceReportKey,
            S.TimeReport,
            ReportTemplateService.AttendanceFields);
        if (designer.ShowDialog(FindForm()) != DialogResult.OK) return;

        string extension = ReportTemplateService.GetOutputExtension(designer.SelectedLayout.TemplatePath);
        using var save = new SaveFileDialog
        {
            Title = S.ExportWithTemplate,
            Filter = ReportTemplateService.GetOutputFilter(designer.SelectedLayout.TemplatePath),
            FileName = $"گزارش-حضور-غیاب-{DateTime.Now:yyyyMMdd}{extension}",
            AddExtension = true,
            DefaultExt = extension.TrimStart('.'),
        };
        if (save.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            ReportTemplateService.ExportAttendance(designer.SelectedLayout, save.FileName, records);
            MessageBox.Show($"{S.Exported} {Path.GetFileName(save.FileName)}", S.Success,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnMonthlyExport_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var dialog = new MonthlyAttendanceExcelDialog(exportMode: true);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        List<Employee> employees;
        List<TimeRecord> records;
        try
        {
            employees = GetFilteredEmployees();
            records = TimeRecordService.GetAll(dialog.SelectedMonth.FirstDay, dialog.SelectedMonth.LastDay);
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using var save = new SaveFileDialog
        {
            Title = S.ExportMonthlyAttendance,
            Filter = "Excel (*.xlsx)|*.xlsx",
            AddExtension = true,
            DefaultExt = "xlsx",
            FileName = $"حضور-غیاب-{PersianDigits.ToPersian(dialog.SelectedMonth.Year.ToString())}-{PersianDigits.ToPersian(dialog.SelectedMonth.Month.ToString("D2"))}.xlsx",
        };
        if (save.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            MonthlyAttendanceExportResult result = MonthlyAttendanceExcelService.ExportMonthlyAttendance(
                dialog.SelectedLayout, dialog.SelectedMonth, employees, records, save.FileName);
            MessageBox.Show(
                $"{S.MonthlyAttendanceExported}\n{PersianDigits.ToPersian(result.EmployeeRowsWritten.ToString())} {S.Employees}\n{PersianDigits.ToPersian(result.AttendanceMarksWritten.ToString())} {S.Day}",
                S.Success, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnExport_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var dialog = new TimeExportDialog();
        dialog.ShowDialog(FindForm());
    }

    /// <summary>Parses an Excel file with EmployeeNationalCode or EmployeeName, Category, Date, Days, and Notes columns.</summary>
    private static List<TimeRecord> ImportTimeRecordsFromExcel(string filePath)
    {
        using var wb = new ClosedXML.Excel.XLWorkbook(filePath);
        var ws = wb.Worksheets.First();
        var colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int lastColumn = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (int column = 1; column <= lastColumn; column++)
        {
            string header = ws.Cell(1, column).GetString().Trim();
            if (!string.IsNullOrEmpty(header)) colMap[header] = column;
        }

        var results = new List<TimeRecord>();
        var employees = EmployeeService.GetAll();
        int lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

        for (int rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var row = ws.Row(rowNumber);
            string employeeName = "";
            int employeeId = 0;
            string employeeDepartment = "";

            // Match by national code first, then by full name.
            if (colMap.TryGetValue("NationalCode", out int nationalCodeColumn) ||
                colMap.TryGetValue("EmployeeNationalCode", out nationalCodeColumn))
            {
                string nationalCode = row.Cell(nationalCodeColumn).GetString().Trim();
                var employee = employees.FirstOrDefault(candidate => candidate.NationalCode == nationalCode);
                if (employee != null)
                {
                    employeeId = employee.Id;
                    employeeName = employee.FullName;
                    employeeDepartment = employee.Department;
                }
            }
            if (employeeId == 0 && (colMap.TryGetValue("Employee", out int nameColumn) ||
                                   colMap.TryGetValue("EmployeeName", out nameColumn)))
            {
                string name = row.Cell(nameColumn).GetString().Trim();
                var employee = employees.FirstOrDefault(candidate => candidate.FullName.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (employee != null)
                {
                    employeeId = employee.Id;
                    employeeName = employee.FullName;
                    employeeDepartment = employee.Department;
                }
            }

            if (employeeId == 0) continue;

            string category = "InCompany";
            if (colMap.TryGetValue("Category", out int categoryColumn) || colMap.TryGetValue("Type", out categoryColumn))
                category = row.Cell(categoryColumn).GetString().Trim();
            if (category != "Remote" && category != "InCompany") category = "InCompany";

            DateTime date = DateTime.Today;
            if (colMap.TryGetValue("Date", out int dateColumn) || colMap.TryGetValue("RecordDate", out dateColumn))
            {
                var cell = row.Cell(dateColumn);
                if (cell.DataType == ClosedXML.Excel.XLDataType.DateTime)
                    date = cell.GetDateTime();
                else
                {
                    string text = cell.GetString();
                    DateTime? shamsi = ShamsiDate.FromShamsi(text);
                    if (shamsi.HasValue) date = shamsi.Value;
                    else if (DateTime.TryParse(text, out DateTime parsed)) date = parsed;
                }
            }

            double days = 1;
            if (colMap.TryGetValue("Days", out int daysColumn) &&
                PersianDigits.TryParseDouble(row.Cell(daysColumn).GetString(), out double parsedDays) && parsedDays > 0)
                days = parsedDays;

            string notes = "";
            if (colMap.TryGetValue("Notes", out int notesColumn))
                notes = row.Cell(notesColumn).GetString().Trim();

            results.Add(new TimeRecord
            {
                EmployeeId = employeeId,
                EmployeeName = employeeName,
                EmployeeDepartment = employeeDepartment,
                Category = category,
                RecordDate = date,
                Days = days,
                Notes = notes,
            });
        }

        return results;
    }

    private static string FormatDays(double days)
        => PersianDigits.ToPersian(days.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));

    private readonly record struct AttendanceTotals(double RemoteDays, double InCompanyDays);
}
