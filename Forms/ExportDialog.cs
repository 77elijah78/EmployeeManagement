using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Dialog to export employee data to Excel or PDF with selectable columns.
/// Also handles: single order PDF, time report export.
/// </summary>
public class ExportDialog : Form
{
    private readonly List<Employee> employees;
    private CheckedListBox chkColumns = null!;
    private Label lblInfo = null!;

    public ExportDialog(List<Employee> empList)
    {
        employees = empList;
        BuildUI();
    }

    private void BuildUI()
    {
        Text = $"Export Employees — {AppSettings.CompanyName}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;

        const int listW = 440;
        var f = new Stack(this, FormKit.CardPad, FormKit.CardPad);

        f.Title("Export Employee Data");
        f.Line($"Exporting {employees.Count} employee(s). Select columns to include:", ThemeManager.Small, ThemeManager.TextSecondary);

        chkColumns = new CheckedListBox
        {
            Size = new Size(listW, 320),
            RightToLeft = RightToLeft.Yes,
            BackColor = ThemeManager.BackInput,
            ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            // Same flat frame as the other inputs; the stock sunken border is a system colour
            // the theme does not own and sits a shade off from every box above it.
            BorderStyle = BorderStyle.None,
            CheckOnClick = true,
        };
        UIFactory.StyleInputList(chkColumns);

        string[] allColumns = [
            "EmployeeNumber", "FirstName", "LastName", "FatherName", "NationalCode",
            "PassportNumber", "BirthDate", "Address", "Phone", "Email",
            "Department", "Position", "BankAccount", "CompanyCode",
            "HireDate", "ExitDate", "Status"
        ];
        foreach (var col in allColumns)
            chkColumns.Items.Add(col, true); // all checked by default
        f.Add(chkColumns, width: listW);

        var btnAll = UIFactory.GhostButton("Select All", 0, 0, 110, 32);
        btnAll.Click += (s, e) => { for (int i = 0; i < chkColumns.Items.Count; i++) chkColumns.SetItemChecked(i, true); };
        var btnNone = UIFactory.GhostButton("Select None", 0, 0, 110, 32);
        btnNone.Click += (s, e) => { for (int i = 0; i < chkColumns.Items.Count; i++) chkColumns.SetItemChecked(i, false); };
        var pickRow = new FormKit.Row(this, FormKit.CardPad, f.Y, 32);
        pickRow.Add(btnAll);
        pickRow.Add(btnNone);
        f.Gap(32 + FormKit.RowGap);

        lblInfo = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = ThemeManager.Success, BackColor = Color.Transparent,
            MaximumSize = new Size(listW, FormKit.CaptionH * 2 + 4),
        };
        FormKit.Right(this, lblInfo, FormKit.CardPad, f.Y);
        f.Gap(FormKit.SectionGap);

        var btnExcel = UIFactory.AccentButton("Export to Excel", 0, 0, 160, FormKit.ControlH);
        btnExcel.Click += (s, e) => DoExport("excel");
        var btnPdf = UIFactory.SuccessButton("Export to PDF", 0, 0, 160, FormKit.ControlH);
        btnPdf.Click += (s, e) => DoExport("pdf");
        var btnCancel = UIFactory.GhostButton("Cancel", 0, 0, 92, FormKit.ControlH);
        btnCancel.Click += (s, e) => Close();
        var exportRow = new FormKit.Row(this, FormKit.CardPad, f.Y, FormKit.ControlH);
        exportRow.Add(btnExcel);
        exportRow.Add(btnPdf);
        exportRow.Add(btnCancel);
        f.Gap(FormKit.ControlH);

        Size = new Size(listW + FormKit.CardPad * 2 + 40, f.Y + FormKit.CardPad);
    }

    private void DoExport(string format)
    {
        var selected = chkColumns.CheckedItems.Cast<string>().ToList();
        if (selected.Count == 0) { lblInfo.ForeColor = ThemeManager.Danger; lblInfo.Text = "Select at least one column."; return; }

        var ext = format == "excel" ? "xlsx" : "pdf";
        using var sfd = new SaveFileDialog
        {
            Title = $"Save as {ext.ToUpper()}",
            Filter = format == "excel" ? "Excel (*.xlsx)|*.xlsx" : "PDF (*.pdf)|*.pdf",
            FileName = $"Employees_{DateTime.Now:yyyyMMdd}.{ext}",
        };
        if (sfd.ShowDialog() != DialogResult.OK) return;

        try
        {
            if (format == "excel")
                ExportService.ExportEmployeesToExcel(sfd.FileName, employees, selected);
            else
                ExportService.ExportEmployeesToPdf(sfd.FileName, employees, selected);

            lblInfo.ForeColor = ThemeManager.Success;
            lblInfo.Text = $"Exported to {sfd.FileName}";
        }
        catch (Exception ex) { lblInfo.ForeColor = ThemeManager.Danger; lblInfo.Text = $"Error: {ex.Message}"; }
    }
}

/// <summary>
/// Attendance-report export flow. It deliberately separates the report's audience (one person,
/// a department, chosen people, or everybody), its period, and its file type so a user can see
/// exactly what will be included before a document is written.
/// </summary>
public class TimeExportDialog : Form
{
    private const int ContentW = 480;

    private readonly List<Employee> employees = [];
    private readonly HashSet<int> selectedEmployeeIds = [];

    private ComboBox cmbMode = null!, cmbEmployee = null!, cmbDepartment = null!, cmbPeriodMode = null!;
    private ModernInput dtpFrom = null!, dtpTo = null!, txtLastDays = null!;
    private RoundedButton btnSelectEmployees = null!;
    private ModernTextLabel lblTarget = null!, lblAllTarget = null!, lblFrom = null!, lblTo = null!, lblLastDays = null!, lblInfo = null!;

    public TimeExportDialog()
    {
        try { employees = EmployeeService.GetAll(); } catch { }
        BuildUI();
    }

    private void BuildUI()
    {
        Text = $"{S.ExportTimeReport} — {AppSettings.CompanyName}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;
        ClientSize = new Size(ContentW + FormKit.CardPad * 2, 520);

        int y = FormKit.CardPad;
        var title = FormKit.Title(S.ExportTimeReport);
        FormKit.Right(this, title, FormKit.CardPad, y);
        y += title.Height + FormKit.RowGap;

        // ── Audience ──
        var lblMode = AddCaption(S.Mode, y);
        cmbMode = UIFactory.ModernCombo(0, 0, ContentW);
        cmbMode.Items.AddRange([S.SingleEmp, S.ByDepartment, S.SelectedEmployees, S.AllEmployees]);
        cmbMode.SelectedIndex = 0;
        cmbMode.SelectedIndexChanged += (s, e) => UpdateVisibility();
        Place(cmbMode, y + lblMode.Height + FormKit.LabelGap, ContentW);
        y += lblMode.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        lblTarget = AddCaption(S.Employee, y);
        int targetTop = y + lblTarget.Height + FormKit.LabelGap;

        cmbEmployee = UIFactory.ModernCombo(0, 0, ContentW);
        foreach (var employee in employees)
            cmbEmployee.Items.Add(EmployeeDisplay(employee));
        if (cmbEmployee.Items.Count > 0) cmbEmployee.SelectedIndex = 0;
        Place(cmbEmployee, targetTop, ContentW);

        cmbDepartment = UIFactory.ModernCombo(0, 0, ContentW);
        try { foreach (var department in EmployeeService.GetDepartments()) cmbDepartment.Items.Add(department.Name); } catch { }
        if (cmbDepartment.Items.Count > 0) cmbDepartment.SelectedIndex = 0;
        Place(cmbDepartment, targetTop, ContentW);

        btnSelectEmployees = UIFactory.GhostButton(S.SelectEmployees, 0, 0, ContentW, FormKit.InputH);
        btnSelectEmployees.Click += BtnSelectEmployees_Click;
        Place(btnSelectEmployees, targetTop, ContentW);

        lblAllTarget = new ModernTextLabel
        {
            Text = S.AllEmployees,
            Font = ThemeManager.Body,
            ForeColor = ThemeManager.TextSecondary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
            Size = new Size(ContentW, FormKit.InputH),
        };
        Place(lblAllTarget, targetTop, ContentW);
        y += lblTarget.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        // ── Period ──
        var lblPeriodMode = AddCaption(S.FilterMethod, y);
        cmbPeriodMode = UIFactory.ModernCombo(0, 0, ContentW);
        cmbPeriodMode.Items.AddRange([S.DateRange, S.LastNDays]);
        cmbPeriodMode.SelectedIndex = 0;
        cmbPeriodMode.SelectedIndexChanged += (s, e) => UpdateVisibility();
        Place(cmbPeriodMode, y + lblPeriodMode.Height + FormKit.LabelGap, ContentW);
        y += lblPeriodMode.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        int halfW = (ContentW - FormKit.ColGap) / 2;
        int leftMargin = FormKit.CardPad + halfW + FormKit.ColGap;
        lblFrom = AddCaption(S.From, y, FormKit.CardPad);
        lblTo = AddCaption(S.To, y, leftMargin);
        dtpFrom = UIFactory.ShamsiDateBox(0, 0, halfW, DateTime.Today.AddMonths(-1));
        dtpTo = UIFactory.ShamsiDateBox(0, 0, halfW, DateTime.Today);
        Place(dtpFrom, y + lblFrom.Height + FormKit.LabelGap, halfW, FormKit.CardPad);
        Place(dtpTo, y + lblTo.Height + FormKit.LabelGap, halfW, leftMargin);

        lblLastDays = AddCaption(S.NumberOfDays, y);
        txtLastDays = UIFactory.ModernTextBox(0, 0, ContentW, rtl: false);
        txtLastDays.Text = PersianDigits.ToPersian("30");
        Place(txtLastDays, y + lblLastDays.Height + FormKit.LabelGap, ContentW);
        y += FormKit.CaptionH + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        // ── Result / format ──
        var lblFormat = AddCaption(S.ExportFormat, y);
        y += lblFormat.Height + FormKit.LabelGap;

        lblInfo = new ModernTextLabel
        {
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.TextSecondary,
            BackColor = Color.Transparent,
            MaximumSize = new Size(ContentW, FormKit.CaptionH * 2 + 6),
            Size = new Size(ContentW, FormKit.CaptionH * 2 + 6),
            TextAlign = ContentAlignment.MiddleRight,
        };
        int actionsTop = y + FormKit.CaptionH * 2 + FormKit.RowGapSm;
        Place(lblInfo, y, ContentW);

        var btnExcel = UIFactory.AccentButton(S.ExportToExcel, 0, 0, 150, FormKit.ControlH);
        btnExcel.Click += (s, e) => Export("excel");
        var btnWord = UIFactory.GhostButton(S.ExportToWord, 0, 0, 140, FormKit.ControlH);
        btnWord.Click += (s, e) => Export("word");
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 100, FormKit.ControlH);
        btnCancel.Click += (s, e) => Close();
        var actionRow = new FormKit.Row(this, FormKit.CardPad, actionsTop, FormKit.ControlH);
        actionRow.Add(btnExcel);
        actionRow.Add(btnWord);
        actionRow.Add(btnCancel);

        ClientSize = new Size(ContentW + FormKit.CardPad * 2, actionsTop + FormKit.ControlH + FormKit.CardPad);
        UpdateSelectedEmployeesButton();
        UpdateVisibility();
    }

    private ModernTextLabel AddCaption(string text, int top, int margin = FormKit.CardPad)
    {
        var label = FormKit.Caption(text);
        FormKit.Right(this, label, margin, top);
        return label;
    }

    private void Place(Control control, int top, int width, int margin = FormKit.CardPad)
        => FormKit.Right(this, control, margin, top, width);

    private void UpdateVisibility()
    {
        int mode = cmbMode.SelectedIndex;
        bool single = mode == 0;
        bool department = mode == 1;
        bool selected = mode == 2;
        bool all = mode == 3;

        lblTarget.Text = single ? S.Employee
                       : department ? S.Department
                       : selected ? S.SelectedEmployees
                       : S.ReportScope;
        cmbEmployee.Visible = single;
        cmbDepartment.Visible = department;
        btnSelectEmployees.Visible = selected;
        lblAllTarget.Visible = all;

        bool dateRange = cmbPeriodMode.SelectedIndex != 1;
        lblFrom.Visible = dtpFrom.Visible = dateRange;
        lblTo.Visible = dtpTo.Visible = dateRange;
        lblLastDays.Visible = txtLastDays.Visible = !dateRange;

        lblInfo.Text = "";
        FormKit.AnchorRight(this, FormKit.CardPad);
    }

    private void BtnSelectEmployees_Click(object? sender, EventArgs e)
    {
        if (employees.Count == 0)
        {
            ShowInfo(S.NoEmployeesAvailable, ThemeManager.Warning);
            return;
        }

        using var picker = new EmployeeSelectionDialog(employees, selectedEmployeeIds);
        if (picker.ShowDialog(this) != DialogResult.OK) return;

        selectedEmployeeIds.Clear();
        selectedEmployeeIds.UnionWith(picker.SelectedEmployeeIds);
        UpdateSelectedEmployeesButton();
    }

    private void UpdateSelectedEmployeesButton()
    {
        string count = PersianDigits.ToPersian(selectedEmployeeIds.Count.ToString());
        btnSelectEmployees.Text = $"{S.SelectEmployees} ({count})";
    }

    private void Export(string format)
    {
        if (!TryBuildReport(out var records, out var scope, out var period)) return;

        bool word = format == "word";
        string extension = word ? "docx" : "xlsx";
        using var sfd = new SaveFileDialog
        {
            Title = word ? S.ExportToWord : S.ExportToExcel,
            Filter = word ? "Word (*.docx)|*.docx" : "Excel (*.xlsx)|*.xlsx",
            FileName = $"گزارش-حضور-غیاب-{DateTime.Now:yyyyMMdd}.{extension}",
            AddExtension = true,
            DefaultExt = extension,
        };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        string title = $"{S.TimeReport} — {scope}";
        try
        {
            if (word)
                ExportService.ExportTimeRecordWord(sfd.FileName, records, title, period);
            else
                ExportService.ExportTimeRecordExcel(sfd.FileName, records, title, period);

            ShowInfo($"{S.Exported} {Path.GetFileName(sfd.FileName)}", ThemeManager.Success);
        }
        catch (Exception ex)
        {
            ShowInfo(S.LabelValue(S.Error, ex.Message), ThemeManager.Danger);
        }
    }

    private bool TryBuildReport(out List<TimeRecord> records, out string scope, out string period)
    {
        records = [];
        scope = "";
        period = "";
        if (!TryGetPeriod(out var from, out var to, out period)) return false;

        try
        {
            switch (cmbMode.SelectedIndex)
            {
                case 0:
                    if (cmbEmployee.SelectedIndex < 0)
                    {
                        ShowInfo(S.NoEmployeesAvailable, ThemeManager.Warning);
                        return false;
                    }
                    var employee = employees[cmbEmployee.SelectedIndex];
                    records = TimeRecordService.GetByEmployee(employee.Id)
                        .Where(r => IsWithinRange(r, from, to)).ToList();
                    scope = $"{S.SingleEmp}: {employee.FullName}";
                    break;

                case 1:
                    if (cmbDepartment.SelectedIndex < 0)
                    {
                        ShowInfo(S.SelectDepartment, ThemeManager.Warning);
                        return false;
                    }
                    records = TimeRecordService.GetByDepartment(cmbDepartment.Text, from, to);
                    scope = $"{S.ByDepartment}: {cmbDepartment.Text}";
                    break;

                case 2:
                    if (selectedEmployeeIds.Count == 0)
                    {
                        ShowInfo(S.SelectEmployeesFirst, ThemeManager.Warning);
                        return false;
                    }
                    records = TimeRecordService.GetAll(from, to)
                        .Where(r => selectedEmployeeIds.Contains(r.EmployeeId)).ToList();
                    scope = $"{S.SelectedEmployees}: {PersianDigits.ToPersian(selectedEmployeeIds.Count.ToString())} {S.Employee}";
                    break;

                default:
                    records = TimeRecordService.GetAll(from, to);
                    scope = S.AllEmployees;
                    break;
            }
        }
        catch (Exception ex)
        {
            ShowInfo(S.LabelValue(S.Error, ex.Message), ThemeManager.Danger);
            return false;
        }

        records = records
            .OrderBy(r => r.RecordDate)
            .ThenBy(r => r.EmployeeDepartment)
            .ThenBy(r => r.EmployeeName)
            .ToList();

        if (records.Count == 0)
        {
            ShowInfo(S.NoRecords, ThemeManager.Warning);
            return false;
        }
        return true;
    }

    private bool TryGetPeriod(out DateTime from, out DateTime to, out string description)
    {
        from = DateTime.Today;
        to = DateTime.Today;
        description = "";

        if (cmbPeriodMode.SelectedIndex != 1)
        {
            from = UIFactory.GetShamsiDate(dtpFrom).Date;
            to = UIFactory.GetShamsiDate(dtpTo).Date;
            if (from > to)
            {
                ShowInfo(S.InvalidDateRange, ThemeManager.Danger);
                return false;
            }
            description = $"{S.From} {ShamsiDate.ToShamsi(from)} {S.To} {ShamsiDate.ToShamsi(to)}";
            return true;
        }

        if (!int.TryParse(PersianDigits.ToLatin(txtLastDays.Text).Trim(), out int dayCount) || dayCount is < 1 or > 36525)
        {
            ShowInfo(S.EnterValidDayCount, ThemeManager.Danger);
            return false;
        }

        to = DateTime.Today;
        from = to.AddDays(1 - dayCount);
        description = $"{S.LastNDays}: {PersianDigits.ToPersian(dayCount.ToString())} {S.Day} — {S.From} {ShamsiDate.ToShamsi(from)} {S.To} {ShamsiDate.ToShamsi(to)}";
        return true;
    }

    private static bool IsWithinRange(TimeRecord record, DateTime from, DateTime to)
        => record.RecordDate.Date >= from.Date && record.RecordDate.Date <= to.Date;

    private void ShowInfo(string text, Color color)
    {
        lblInfo.ForeColor = color;
        lblInfo.Text = text;
    }

    internal static string EmployeeDisplay(Employee employee)
        => $"{employee.FullName} — {employee.Department} — {S.EmpNumber} {PersianDigits.ToPersian(employee.EmployeeNumber.ToString())}";
}

/// <summary>
/// Multi-selection picker for the attendance report. Checked identities are stored separately
/// from the currently filtered list, so search never drops a selection the user already made.
/// </summary>
public sealed class EmployeeSelectionDialog : Form
{
    private const int ContentW = 480;

    private readonly List<Employee> employees;
    private readonly HashSet<int> selectedIds;
    private List<Employee> visibleEmployees = [];
    private ModernInput txtSearch = null!;
    private CheckedListBox employeeList = null!;
    private ModernTextLabel lblCount = null!;

    public IReadOnlyCollection<int> SelectedEmployeeIds => selectedIds;

    public EmployeeSelectionDialog(IEnumerable<Employee> source, IEnumerable<int> initiallySelected)
    {
        employees = source.OrderBy(e => e.Department).ThenBy(e => e.FullName).ToList();
        selectedIds = new HashSet<int>(initiallySelected);
        BuildUI();
    }

    private void BuildUI()
    {
        Text = S.EmployeeSelection;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;
        ClientSize = new Size(ContentW + FormKit.CardPad * 2, 490);

        int y = FormKit.CardPad;
        var title = FormKit.Title(S.EmployeeSelection);
        FormKit.Right(this, title, FormKit.CardPad, y);
        y += title.Height + FormKit.RowGap;

        var lblSearch = FormKit.Caption(S.Search);
        FormKit.Right(this, lblSearch, FormKit.CardPad, y);
        txtSearch = UIFactory.ModernTextBox(0, 0, ContentW);
        txtSearch.PlaceholderText = S.SearchNameNC;
        txtSearch.TextChanged += (s, e) => RefreshEmployeeList();
        FormKit.Right(this, txtSearch, FormKit.CardPad, y + lblSearch.Height + FormKit.LabelGap, ContentW);
        y += lblSearch.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        employeeList = new CheckedListBox
        {
            Size = new Size(ContentW, 260),
            BackColor = ThemeManager.BackInput,
            ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            RightToLeft = RightToLeft.Yes,
            BorderStyle = BorderStyle.None,
            CheckOnClick = true,
            IntegralHeight = false,
            ItemHeight = TextLayout.LineHeight(ThemeManager.Body) + 6,
        };
        UIFactory.StyleInputList(employeeList);
        employeeList.ItemCheck += EmployeeList_ItemCheck;
        FormKit.Right(this, employeeList, FormKit.CardPad, y, ContentW);
        y += employeeList.Height + FormKit.RowGapSm;

        var btnAll = UIFactory.GhostButton(S.SelectAll, 0, 0, 120, 30);
        btnAll.Click += (s, e) =>
        {
            selectedIds.UnionWith(employees.Select(employee => employee.Id));
            RefreshEmployeeList();
        };
        var btnNone = UIFactory.GhostButton(S.SelectNone, 0, 0, 120, 30);
        btnNone.Click += (s, e) =>
        {
            selectedIds.Clear();
            RefreshEmployeeList();
        };
        var pickerRow = new FormKit.Row(this, FormKit.CardPad, y, 30);
        pickerRow.Add(btnAll);
        pickerRow.Add(btnNone);

        lblCount = new ModernTextLabel
        {
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.TextSecondary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
            Size = new Size(ContentW - pickerRow.Used - FormKit.ItemGap, 30),
        };
        FormKit.Right(this, lblCount, FormKit.CardPad + pickerRow.Used + FormKit.ItemGap, y,
            ContentW - pickerRow.Used - FormKit.ItemGap);
        y += 30 + FormKit.RowGap;

        var btnConfirm = UIFactory.AccentButton(S.Confirm, 0, 0, 130, FormKit.ControlH);
        btnConfirm.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 100, FormKit.ControlH);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
        var actionRow = new FormKit.Row(this, FormKit.CardPad, y, FormKit.ControlH);
        actionRow.Add(btnConfirm);
        actionRow.Add(btnCancel);

        ClientSize = new Size(ContentW + FormKit.CardPad * 2, y + FormKit.ControlH + FormKit.CardPad);
        RefreshEmployeeList();
    }

    private void RefreshEmployeeList()
    {
        string search = txtSearch is null ? "" : txtSearch.Text.Trim();
        visibleEmployees = employees.Where(employee => Matches(employee, search)).ToList();

        employeeList.BeginUpdate();
        try
        {
            employeeList.Items.Clear();
            foreach (var employee in visibleEmployees)
                employeeList.Items.Add(TimeExportDialog.EmployeeDisplay(employee), selectedIds.Contains(employee.Id));
        }
        finally { employeeList.EndUpdate(); }

        UpdateCount();
    }

    private void EmployeeList_ItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (e.Index < 0 || e.Index >= visibleEmployees.Count) return;
        int employeeId = visibleEmployees[e.Index].Id;
        if (e.NewValue == CheckState.Checked) selectedIds.Add(employeeId);
        else selectedIds.Remove(employeeId);
        UpdateCount();
    }

    private bool Matches(Employee employee, string search)
    {
        if (string.IsNullOrWhiteSpace(search)) return true;
        return PersianDigits.Contains(employee.FullName, search) ||
               PersianDigits.Contains(employee.Department, search) ||
               PersianDigits.Contains(employee.NationalCode, search) ||
               PersianDigits.Contains(employee.EmployeeNumber.ToString(), search);
    }

    private void UpdateCount()
    {
        if (selectedIds.Count == 0)
        {
            lblCount.Text = S.SelectEmployeesFirst;
            lblCount.ForeColor = ThemeManager.TextMuted;
            return;
        }

        lblCount.ForeColor = ThemeManager.Success;
        lblCount.Text = $"{PersianDigits.ToPersian(selectedIds.Count.ToString())} {S.Employee}";
    }

}
