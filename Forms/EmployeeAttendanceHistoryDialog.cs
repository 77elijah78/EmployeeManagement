using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Daily attendance history for one employee. The parent attendance summary stays compact (one
/// row per employee), while this dialog offers year/month drill-down and template-based output.
/// </summary>
public sealed class EmployeeAttendanceHistoryDialog : Form
{
    private const int ContentW = 900;

    private readonly Employee employee;
    private readonly List<TimeRecord> allRecords;
    private ComboBox cmbYear = null!, cmbMonth = null!;
    private DataGridView grid = null!;
    private ModernTextLabel lblSummary = null!;
    private RoundedButton btnExport = null!;

    private sealed record YearChoice(int Year)
    {
        public override string ToString() => PersianDigits.ToPersian(Year.ToString());
    }

    private sealed record MonthChoice(int? Month)
    {
        public override string ToString() => Month.HasValue ? ShamsiDate.GetMonthName(Month.Value) : S.AllMonths;
    }

    private sealed record DailyAttendanceSummary(DateTime Date, double RemoteDays, double InCompanyDays,
        string Notes)
    {
        public double TotalDays => RemoteDays + InCompanyDays;
    }

    public EmployeeAttendanceHistoryDialog(Employee employee)
    {
        this.employee = employee;
        try
        {
            allRecords = TimeRecordService.GetByEmployee(employee.Id)
                .Where(record => record.RecordDate.Year >= 622)
                .ToList();
        }
        catch
        {
            allRecords = [];
        }
        BuildUI();
        LoadYears();
        RefreshHistory();
    }

    private void BuildUI()
    {
        Text = $"{S.EmployeeAttendanceHistory} — {employee.FullName}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(ContentW + FormKit.CardPad * 2, 620);
        RightToLeft = RightToLeft.Yes;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;

        int y = FormKit.CardPad;
        var title = FormKit.Title(S.EmployeeAttendanceHistory);
        FormKit.Right(this, title, FormKit.CardPad, y, ContentW);
        y += title.Height + FormKit.RowGapSm;

        var employeeInfo = FormKit.Note(
            $"{employee.FullName} — {S.NationalCode}: {PersianDigits.ToPersian(employee.NationalCode)} — {employee.Department}",
            ThemeManager.Body, ThemeManager.TextSecondary, ContentW);
        FormKit.Right(this, employeeInfo, FormKit.CardPad, y, ContentW);
        y += employeeInfo.Height + FormKit.RowGap;

        var filters = new Panel { Size = new Size(ContentW, FormKit.InputH), BackColor = Color.Transparent };
        FormKit.Right(this, filters, FormKit.CardPad, y, ContentW);
        filters.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        var row = new FormKit.Row(filters, 0, 0, FormKit.InputH);

        cmbYear = UIFactory.ModernCombo(0, 0, 145);
        cmbMonth = UIFactory.ModernCombo(0, 0, 170);
        cmbYear.SelectedIndexChanged += (sender, args) => RefreshHistory();
        cmbMonth.SelectedIndexChanged += (sender, args) => RefreshHistory();
        row.Inline(S.WithColon(S.AttendanceYear), cmbYear, 145);
        row.Space(FormKit.ItemGap + 8);
        row.Inline(S.WithColon(S.AttendanceMonth), cmbMonth, 170);

        btnExport = UIFactory.GhostButton(S.ExportAnnualAttendanceTemplate, 0, 0, 185, FormKit.InputH);
        btnExport.Click += BtnExport_Click;
        if (AuthorizationService.Can(AppPermission.ExportData))
        {
            row.Space(FormKit.ItemGap + 8);
            row.Add(btnExport);
        }
        else btnExport.Visible = false;
        y += filters.Height + FormKit.RowGapSm;

        lblSummary = new ModernTextLabel
        {
            Font = ThemeManager.BodyBold,
            ForeColor = ThemeManager.TextPrimary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
            Size = new Size(ContentW, FormKit.ControlH),
        };
        FormKit.Right(this, lblSummary, FormKit.CardPad, y, ContentW);
        lblSummary.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        y += lblSummary.Height + FormKit.RowGapSm;

        var gridBox = new Panel
        {
            BackColor = ThemeManager.BackMedium,
            Padding = new Padding(FormKit.BorderInset),
            Anchor = AnchorStyles.None,
        };
        gridBox.Paint += (sender, args) => FormKit.DrawFrame(args.Graphics, ThemeManager.Border, gridBox.ClientRectangle);
        gridBox.SetBounds(FormKit.CardPad, y, ContentW, 340);
        Controls.Add(gridBox);

        grid = UIFactory.ModernGrid();
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "Date", HeaderText = S.AttendanceDate, FillWeight = 16 },
            new DataGridViewTextBoxColumn { Name = "DayName", HeaderText = S.DayName, FillWeight = 14 },
            new DataGridViewTextBoxColumn { Name = "Remote", HeaderText = S.RemoteDays, FillWeight = 13 },
            new DataGridViewTextBoxColumn { Name = "InCompany", HeaderText = S.InCompanyDays, FillWeight = 13 },
            new DataGridViewTextBoxColumn { Name = "Total", HeaderText = S.TotalDays, FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "Mark", HeaderText = S.AttendanceType, FillWeight = 10 },
            new DataGridViewTextBoxColumn { Name = "Notes", HeaderText = S.AttendanceNotes, FillWeight = 22 },
        ]);
        grid.CellFormatting += Grid_CellFormatting;
        gridBox.Controls.Add(grid);

        var close = UIFactory.AccentButton(S.Close, 0, 0, 110, FormKit.ControlH);
        close.Click += (sender, args) => Close();
        FormKit.Right(this, close, FormKit.CardPad, y + gridBox.Height + FormKit.RowGapSm);
        close.Anchor = AnchorStyles.None;

        int designW = ContentW + FormKit.CardPad * 2;
        int designH = Math.Max(620, close.Bottom + FormKit.CardPad);
        ClientSize = new Size(designW, designH);
        gridBox.SetBounds(FormKit.CardPad, y, ContentW, 340);
        FormKit.Right(this, close, FormKit.CardPad, y + gridBox.Height + FormKit.RowGapSm);
        close.Anchor = AnchorStyles.None;
        ResponsiveDialog.Fit(this, designW, designH);
    }

    private void LoadYears()
    {
        var (currentYear, _, _) = ShamsiDate.GetParts(DateTime.Today);
        var years = allRecords
            .Select(record => ShamsiDate.GetParts(record.RecordDate).Year)
            .Append(currentYear)
            .Distinct()
            .OrderByDescending(year => year)
            .ToList();

        cmbYear.BeginUpdate();
        cmbMonth.BeginUpdate();
        try
        {
            cmbYear.Items.Clear();
            foreach (int year in years) cmbYear.Items.Add(new YearChoice(year));
            cmbMonth.Items.Clear();
            cmbMonth.Items.Add(new MonthChoice(null));
            for (int month = 1; month <= 12; month++) cmbMonth.Items.Add(new MonthChoice(month));
            cmbYear.SelectedIndex = 0;
            cmbMonth.SelectedIndex = 0;
        }
        finally
        {
            cmbMonth.EndUpdate();
            cmbYear.EndUpdate();
        }
    }

    private int SelectedYear => cmbYear.SelectedItem is YearChoice year
        ? year.Year
        : ShamsiDate.GetParts(DateTime.Today).Year;

    private int? SelectedMonth => cmbMonth.SelectedItem is MonthChoice month ? month.Month : null;

    private List<TimeRecord> GetSelectedRecords()
    {
        int year = SelectedYear;
        int? month = SelectedMonth;
        return allRecords.Where(record =>
        {
            var (recordYear, recordMonth, _) = ShamsiDate.GetParts(record.RecordDate);
            return recordYear == year && (!month.HasValue || recordMonth == month.Value);
        }).OrderBy(record => record.RecordDate).ToList();
    }

    private void RefreshHistory()
    {
        if (grid is null || cmbYear.Items.Count == 0) return;

        List<TimeRecord> records = GetSelectedRecords();
        var dailyRows = records.GroupBy(record => record.RecordDate.Date)
            .OrderByDescending(group => group.Key)
            .Select(group => new DailyAttendanceSummary(
                group.Key,
                group.Where(record => IsRemote(record.Category)).Sum(record => record.Days),
                group.Where(record => IsInCompany(record.Category)).Sum(record => record.Days),
                string.Join(" | ", group.Select(record => record.Notes?.Trim()).Where(note => !string.IsNullOrWhiteSpace(note)).Distinct())))
            .ToList();

        grid.Rows.Clear();
        foreach (DailyAttendanceSummary daily in dailyRows)
        {
            string mark = daily.InCompanyDays >= daily.RemoteDays && daily.InCompanyDays > 0
                ? S.AttendanceInCompanyMark
                : daily.RemoteDays > 0 ? S.AttendanceRemoteMark : string.Empty;
            grid.Rows.Add(
                ShamsiDate.ToShamsi(daily.Date),
                ShamsiDate.GetDayName(daily.Date),
                FormatDays(daily.RemoteDays),
                FormatDays(daily.InCompanyDays),
                FormatDays(daily.TotalDays),
                mark,
                daily.Notes);
        }

        double remote = dailyRows.Sum(row => row.RemoteDays);
        double inCompany = dailyRows.Sum(row => row.InCompanyDays);
        string scope = SelectedMonth.HasValue
            ? $"{ShamsiDate.GetMonthName(SelectedMonth.Value)} {PersianDigits.ToPersian(SelectedYear.ToString())}"
            : $"{S.AllMonths} {PersianDigits.ToPersian(SelectedYear.ToString())}";
        lblSummary.Text = $"{scope} — {S.RemoteDays}: {FormatDays(remote)} | {S.InCompanyDays}: {FormatDays(inCompany)} | {S.TotalDays}: {FormatDays(remote + inCompany)}";
        btnExport.Text = SelectedMonth.HasValue ? S.ExportMonthlyAttendanceTemplate : S.ExportAnnualAttendanceTemplate;
    }

    private void BtnExport_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        List<TimeRecord> records = GetSelectedRecords();
        if (records.Count == 0)
        {
            MessageBox.Show(S.NoRecords, S.EmployeeAttendanceHistory, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string reportKey = SelectedMonth.HasValue
            ? ReportTemplateService.EmployeeMonthlyAttendanceReportKey
            : ReportTemplateService.EmployeeAnnualAttendanceReportKey;
        using var designer = new ReportTemplateDialog(reportKey, S.EmployeeAttendanceHistory,
            ReportTemplateService.AttendanceFields);
        if (designer.ShowDialog(this) != DialogResult.OK) return;

        string extension = ReportTemplateService.GetOutputExtension(designer.SelectedLayout.TemplatePath);
        string period = SelectedMonth.HasValue
            ? $"{SelectedYear:D4}-{SelectedMonth.Value:D2}"
            : SelectedYear.ToString("D4");
        using var save = new SaveFileDialog
        {
            Title = btnExport.Text,
            Filter = ReportTemplateService.GetOutputFilter(designer.SelectedLayout.TemplatePath),
            AddExtension = true,
            DefaultExt = extension.TrimStart('.'),
            FileName = $"گزارش-حضور-غیاب-{employee.NationalCode}-{period}{extension}",
        };
        if (save.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            foreach (TimeRecord record in records)
            {
                if (string.IsNullOrWhiteSpace(record.EmployeeName)) record.EmployeeName = employee.FullName;
                if (string.IsNullOrWhiteSpace(record.EmployeeDepartment)) record.EmployeeDepartment = employee.Department;
            }
            ReportTemplateService.ExportAttendance(designer.SelectedLayout, save.FileName, records);
            MessageBox.Show($"{S.Exported} {Path.GetFileName(save.FileName)}", S.Success,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != "Mark") return;
        string mark = e.Value?.ToString() ?? string.Empty;
        if (mark == S.AttendanceRemoteMark) e.CellStyle!.ForeColor = ThemeManager.CatPurple;
        else if (mark == S.AttendanceInCompanyMark) e.CellStyle!.ForeColor = ThemeManager.CatCyan;
        e.CellStyle!.Alignment = DataGridViewContentAlignment.MiddleCenter;
    }

    private static bool IsRemote(string? category)
        => string.Equals(category, "Remote", StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, S.Remote, StringComparison.Ordinal);

    private static bool IsInCompany(string? category)
        => string.Equals(category, "InCompany", StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, S.InCompany, StringComparison.Ordinal);

    private static string FormatDays(double days)
        => PersianDigits.ToPersian(days.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
}
