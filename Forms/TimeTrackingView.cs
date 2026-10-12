using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Time Tracking — attendance can be imported from Excel or entered manually for employees who
/// already exist in the database. The table keeps the dated detail rows while also showing each
/// employee's remote, in-company, and current-month totals.
/// </summary>
public class TimeTrackingView : UserControl
{
    private ComboBox cmbDept = null!, cmbPeriod = null!;
    private DataGridView grid = null!;
    private Label lblRemote = null!, lblInCompany = null!, lblTotal = null!;

    public TimeTrackingView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        AutoScroll = true;
        BuildUI();
        FormKit.WatchRight(this, FormKit.PagePad);
    }

    /// <summary>Data surfaces use the full page width, matching the Employees page.</summary>
    private int ContentW => FormKit.FullContentWidth(this, FormKit.PagePad, 1040);

    private void BuildUI()
    {
        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);

        // ── Filters and actions ──
        // Keep actions on their own line so the attendance toolbar remains usable at the app's
        // minimum window width instead of letting its last buttons overlap the filters.
        int filterBarHeight = FormKit.InputH * 2 + FormKit.ItemGap;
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

        var btnManual = UIFactory.AccentButton(S.ManualAttendance, 0, 0, 110, FormKit.InputH);
        btnManual.Click += BtnManual_Click;
        var btnImport = UIFactory.GhostButton(S.ImportExcel, 0, 0, 120, FormKit.InputH);
        btnImport.Click += BtnImport_Click;
        var btnTemplate = UIFactory.GhostButton(S.UseTemplate, 0, 0, 115, FormKit.InputH);
        btnTemplate.Click += BtnUseTemplate_Click;
        var btnExport = UIFactory.GhostButton(S.Export, 0, 0, 85, FormKit.InputH);
        btnExport.Click += BtnExport_Click;

        filters.Inline(S.WithColon(S.Department), cmbDept, 180);
        filters.Space(FormKit.ItemGap + 6);
        filters.Inline(S.WithColon(S.Period), cmbPeriod, 150);

        var actions = new FormKit.Row(filterBar, 0, FormKit.InputH + FormKit.ItemGap, FormKit.InputH);
        actions.Add(btnManual);
        actions.Add(btnImport);
        actions.Add(btnTemplate);
        actions.Add(btnExport);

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
        var section = s.Section(S.AttendanceRecords, ContentW);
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
        grid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "EmpNo",         HeaderText = "#",                          FillWeight = 5  },
            new DataGridViewTextBoxColumn { Name = "Employee",      HeaderText = S.Employee,                    FillWeight = 15 },
            new DataGridViewTextBoxColumn { Name = "Department",    HeaderText = S.Department,                  FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "Type",          HeaderText = S.AttendanceType,              FillWeight = 9  },
            new DataGridViewTextBoxColumn { Name = "Date",          HeaderText = S.AttendanceDate,              FillWeight = 10 },
            new DataGridViewTextBoxColumn { Name = "Days",          HeaderText = S.NumberOfDays,                FillWeight = 8  },
            new DataGridViewTextBoxColumn { Name = "RemoteDays",    HeaderText = S.RemoteDays,                  FillWeight = 11 },
            new DataGridViewTextBoxColumn { Name = "InCompanyDays", HeaderText = S.InCompanyDays,               FillWeight = 11 },
            new DataGridViewTextBoxColumn { Name = "MonthDays",     HeaderText = S.CurrentMonthAttendance,      FillWeight = 13 },
            new DataGridViewTextBoxColumn { Name = "Id",            HeaderText = "ID", Visible = false },
        ]);
        grid.CellFormatting += Grid_CellFormatting;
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
        var (from, to) = GetPeriod();
        List<TimeRecord> records;
        List<TimeRecord> monthRecords;
        try
        {
            records = cmbDept.SelectedIndex <= 0
                ? TimeRecordService.GetAll(from, to)
                : TimeRecordService.GetByDepartment(cmbDept.Text, from, to);

            var currentMonth = ShamsiDate.CurrentMonthToDate();
            monthRecords = TimeRecordService.GetAll(currentMonth.From, currentMonth.To);
        }
        catch
        {
            records = [];
            monthRecords = [];
        }

        double remote = records.Where(record => record.Category == "Remote").Sum(record => record.Days);
        double inCompany = records.Where(record => record.Category == "InCompany").Sum(record => record.Days);
        lblRemote.Text = FormatDays(remote);
        lblInCompany.Text = FormatDays(inCompany);
        lblTotal.Text = FormatDays(remote + inCompany);

        var periodTotals = records
            .GroupBy(record => record.EmployeeId)
            .ToDictionary(
                group => group.Key,
                group => new AttendanceTotals(
                    group.Where(record => record.Category == "Remote").Sum(record => record.Days),
                    group.Where(record => record.Category == "InCompany").Sum(record => record.Days)));
        var monthTotals = monthRecords
            .GroupBy(record => record.EmployeeId)
            .ToDictionary(group => group.Key, group => group.Sum(record => record.Days));

        var employeeNumbers = new Dictionary<int, int>();
        try
        {
            foreach (var employee in EmployeeService.GetAll())
                employeeNumbers[employee.Id] = employee.EmployeeNumber;
        }
        catch { }

        grid.Rows.Clear();
        foreach (var record in records.Take(500))
        {
            int employeeNumber = employeeNumbers.TryGetValue(record.EmployeeId, out int number) ? number : 0;
            AttendanceTotals totals = periodTotals.TryGetValue(record.EmployeeId, out var foundTotals)
                ? foundTotals
                : new AttendanceTotals(0, 0);
            double currentMonthTotal = monthTotals.TryGetValue(record.EmployeeId, out double foundMonthTotal)
                ? foundMonthTotal
                : 0;

            grid.Rows.Add(employeeNumber, record.EmployeeName, record.EmployeeDepartment, record.Category,
                ShamsiDate.ToShamsi(record.RecordDate), record.Days, totals.RemoteDays, totals.InCompanyDays,
                currentMonthTotal, record.Id);
        }
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (grid.Columns[e.ColumnIndex].Name != "Type") return;

        bool remote = string.Equals(e.Value?.ToString(), "Remote", StringComparison.Ordinal);
        e.CellStyle!.ForeColor = remote ? ThemeManager.CatPurple : ThemeManager.CatCyan;
        e.Value = remote ? S.Remote : S.InCompany;
        e.FormattingApplied = true;
    }

    private void BtnManual_Click(object? sender, EventArgs e)
    {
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
        using var ofd = new OpenFileDialog { Title = S.BrowseFile, Filter = "Excel (*.xlsx)|*.xlsx" };
        if (ofd.ShowDialog() != DialogResult.OK) return;

        try
        {
            var records = ImportTimeRecordsFromExcel(ofd.FileName);
            int imported = 0;
            foreach (var record in records)
            {
                try { TimeRecordService.Create(record); imported++; }
                catch { }
            }
            MessageBox.Show(PersianDigits.ToPersian($"Imported {imported} of {records.Count} records."), S.ImportComplete, MessageBoxButtons.OK, MessageBoxIcon.Information);
            RefreshData();
        }
        catch (Exception ex) { MessageBox.Show($"Import failed: {ex.Message}", S.Error); }
    }

    private void BtnUseTemplate_Click(object? sender, EventArgs e)
    {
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

    private void BtnExport_Click(object? sender, EventArgs e)
    {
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
