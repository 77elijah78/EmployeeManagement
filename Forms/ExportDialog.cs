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
    private List<Employee> exportEmployees;
    private readonly bool allowScopeSelection;
    private CheckedListBox chkColumns = null!;
    private ModernInput txtInfo = null!;
    private ModernTextLabel lblScopeCount = null!;
    private ComboBox cmbScope = null!, cmbScopeDepartment = null!;
    private RoundedButton btnScopeEmployees = null!;
    private readonly HashSet<int> scopeSelectedIds = [];
    private Dictionary<string, int> employeeColumnPositions = new(StringComparer.OrdinalIgnoreCase);

    public ExportDialog(List<Employee> empList, bool allowScopeSelection = false)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        employees = empList;
        exportEmployees = empList;
        this.allowScopeSelection = allowScopeSelection;
        BuildUI();
    }

    private void BuildUI()
    {
        Text = $"{S.ExportEmployeeData} — {AppSettings.CompanyName}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;

        const int listW = 440;
        // Give Stack a real client width before it places controls. This also keeps a wrapped
        // status/error box inside the dialog instead of initially anchoring from width zero.
        ClientSize = new Size(listW + FormKit.CardPad * 2, 590);
        var f = new Stack(this, FormKit.CardPad, FormKit.CardPad);

        f.Title(S.ExportEmployeeData);

        if (allowScopeSelection)
        {
            // Export scope: the page's current (filtered) list, exactly one department,
            // or a hand-picked set of employees. Everything below exports exportEmployees.
            f.Line(S.ExportScope, ThemeManager.SmallBold, ThemeManager.TextSecondary);
            cmbScope = UIFactory.ModernCombo(0, 0, listW);
            cmbScope.Items.AddRange([S.ExportCurrentList, S.ExportOneDepartment, S.ExportSelectedEmployees]);
            cmbScope.SelectedIndex = 0;
            f.Add(cmbScope, width: listW);

            cmbScopeDepartment = UIFactory.ModernCombo(0, 0, listW);
            try { foreach (var d in EmployeeService.GetDepartments()) cmbScopeDepartment.Items.Add(d.Name); } catch { }
            if (cmbScopeDepartment.Items.Count > 0) cmbScopeDepartment.SelectedIndex = 0;
            f.Add(cmbScopeDepartment, width: listW);

            btnScopeEmployees = UIFactory.GhostButton(S.SelectEmployees, 0, 0, listW, FormKit.InputH);
            btnScopeEmployees.Click += (s, e) =>
            {
                List<Employee> all;
                try { all = EmployeeService.GetAll(); } catch { all = employees; }
                if (all.Count == 0) { ShowInfo(S.NoEmployeesAvailable, ThemeManager.Danger); return; }
                using var picker = new EmployeeSelectionDialog(all, scopeSelectedIds);
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                scopeSelectedIds.Clear();
                scopeSelectedIds.UnionWith(picker.SelectedEmployeeIds);
                RefreshScope();
            };
            f.Add(btnScopeEmployees, width: listW);

            cmbScope.SelectedIndexChanged += (s, e) => RefreshScope();
            cmbScopeDepartment.SelectedIndexChanged += (s, e) => RefreshScope();

            lblScopeCount = new ModernTextLabel
            {
                Font = ThemeManager.Small, ForeColor = ThemeManager.TextSecondary,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight,
            };
            f.Add(lblScopeCount, width: listW);
            RefreshScope();
        }
        else
        {
            f.Line($"{PersianDigits.ToPersian(employees.Count.ToString())} {S.Employees} — {S.SelectColumns}", ThemeManager.Small, ThemeManager.TextSecondary);
        }

        chkColumns = new CheckedListBox
        {
            Size = new Size(listW, 280),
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
            "HireDate", "ExitDate", "Education", "AcademicDegree", "MilitaryServiceStatus",
            "MilitaryExemptionType", "MilitaryServiceEndDate", "Status"
        ];
        foreach (var col in allColumns)
            chkColumns.Items.Add(new ExportColumnOption(col), true); // all checked by default
        f.Add(chkColumns, width: listW);

        var btnAll = UIFactory.GhostButton(S.SelectAll, 0, 0, 110, 32);
        btnAll.Click += (s, e) => { for (int i = 0; i < chkColumns.Items.Count; i++) chkColumns.SetItemChecked(i, true); };
        var btnNone = UIFactory.GhostButton(S.SelectNone, 0, 0, 110, 32);
        btnNone.Click += (s, e) => { for (int i = 0; i < chkColumns.Items.Count; i++) chkColumns.SetItemChecked(i, false); };
        var btnLayout = UIFactory.GhostButton(S.ColumnLayout, 0, 0, 150, 32);
        btnLayout.Click += (s, e) =>
        {
            var checkedFields = chkColumns.CheckedItems.Cast<ExportColumnOption>().Select(o => o.Field).ToList();
            if (checkedFields.Count == 0) { ShowInfo(S.SelectFieldsFirst, ThemeManager.Danger); return; }
            using var layoutDialog = new ExportColumnLayoutDialog(
                checkedFields.Select(field => (field, ReportTemplateService.FriendlyFieldName(field))).ToList(),
                employeeColumnPositions);
            if (layoutDialog.ShowDialog(this) != DialogResult.OK) return;
            employeeColumnPositions = layoutDialog.Positions;
        };
        var pickRow = new FormKit.Row(this, FormKit.CardPad, f.Y, 32);
        pickRow.Add(btnAll);
        pickRow.Add(btnNone);
        pickRow.Add(btnLayout);
        f.Gap(32 + FormKit.RowGap);

        // A real multiline input keeps a long export exception inside its own outlined box,
        // wraps it, and offers a vertical scrollbar/copy support instead of pushing the text out
        // from the right edge of a one-line label.
        txtInfo = UIFactory.ModernTextBox(0, 0, listW);
        txtInfo.ReadOnly = true;
        txtInfo.Multiline = true;
        txtInfo.UseSingleLineLayout = false;
        txtInfo.WordWrap = true;
        txtInfo.ScrollBars = ScrollBars.Vertical;
        txtInfo.TextAlign = HorizontalAlignment.Right;
        txtInfo.Size = new Size(listW, 58);
        f.Add(txtInfo, width: listW, gap: FormKit.CardGap);

        var btnTemplate = UIFactory.GhostButton(S.ExportWithTemplate, 0, 0, 200, FormKit.ControlH);
        btnTemplate.Click += (s, e) => DoTemplateExport();
        var templateRow = new FormKit.Row(this, FormKit.CardPad, f.Y, FormKit.ControlH);
        templateRow.Add(btnTemplate);
        f.Gap(FormKit.ControlH + FormKit.RowGapSm);

        var btnExcel = UIFactory.AccentButton(S.ExportToExcel, 0, 0, 160, FormKit.ControlH);
        btnExcel.Click += (s, e) => DoExport("excel");
        var btnPdf = UIFactory.SuccessButton(S.ExportToPDF, 0, 0, 160, FormKit.ControlH);
        btnPdf.Click += (s, e) => DoExport("pdf");
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 92, FormKit.ControlH);
        btnCancel.Click += (s, e) => Close();
        var exportRow = new FormKit.Row(this, FormKit.CardPad, f.Y, FormKit.ControlH);
        exportRow.Add(btnExcel);
        exportRow.Add(btnPdf);
        exportRow.Add(btnCancel);
        f.Gap(FormKit.ControlH);

        int designW = listW + FormKit.CardPad * 2;
        int designH = f.Y + FormKit.CardPad;
        ClientSize = new Size(designW, designH);
        ResponsiveDialog.Fit(this, designW, designH);
    }

    /// <summary>Recomputes the export target from the chosen scope.</summary>
    private void RefreshScope()
    {
        if (!allowScopeSelection) { exportEmployees = employees; return; }
        switch (cmbScope.SelectedIndex)
        {
            case 1:
                string dept = cmbScopeDepartment.Text;
                try { exportEmployees = EmployeeService.GetAll().Where(e => string.Equals(e.Department?.Trim(), dept.Trim(), StringComparison.OrdinalIgnoreCase)).ToList(); }
                catch { exportEmployees = employees.Where(e => string.Equals(e.Department?.Trim(), dept.Trim(), StringComparison.OrdinalIgnoreCase)).ToList(); }
                break;
            case 2:
                try { exportEmployees = EmployeeService.GetAll().Where(e => scopeSelectedIds.Contains(e.Id)).ToList(); }
                catch { exportEmployees = employees.Where(e => scopeSelectedIds.Contains(e.Id)).ToList(); }
                btnScopeEmployees.Text = $"{S.SelectEmployees} ({PersianDigits.ToPersian(scopeSelectedIds.Count.ToString())})";
                break;
            default:
                exportEmployees = employees;
                break;
        }
        cmbScopeDepartment.Visible = cmbScope.SelectedIndex == 1;
        btnScopeEmployees.Visible = cmbScope.SelectedIndex == 2;
        lblScopeCount.Text = $"{PersianDigits.ToPersian(exportEmployees.Count.ToString())} {S.Employees} — {S.SelectColumns}";
    }

    private void DoTemplateExport()
    {
        if (exportEmployees.Count == 0)
        {
            ShowInfo(S.NoRecords, ThemeManager.Danger);
            return;
        }

        using var designer = new ReportTemplateDialog(
            ReportTemplateService.EmployeesReportKey,
            S.Employees,
            ReportTemplateService.EmployeeFields);
        if (designer.ShowDialog(this) != DialogResult.OK) return;

        string extension = ReportTemplateService.GetOutputExtension(designer.SelectedLayout.TemplatePath);
        using var save = new SaveFileDialog
        {
            Title = S.ExportWithTemplate,
            Filter = ReportTemplateService.GetOutputFilter(designer.SelectedLayout.TemplatePath),
            FileName = $"Employees_{DateTime.Now:yyyyMMdd}{extension}",
            AddExtension = true,
            DefaultExt = extension.TrimStart('.'),
        };
        if (save.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            ReportTemplateService.ExportEmployees(designer.SelectedLayout, save.FileName, exportEmployees);
            ShowInfo($"{S.Exported} {Path.GetFileName(save.FileName)}", ThemeManager.Success);
        }
        catch (Exception exception)
        {
            ShowInfo(S.LabelValue(S.Error, exception.Message), ThemeManager.Danger);
        }
    }

    private void DoExport(string format)
    {
        if (exportEmployees.Count == 0)
        {
            ShowInfo(S.NoRecords, ThemeManager.Danger);
            return;
        }
        var selected = chkColumns.CheckedItems.Cast<ExportColumnOption>().Select(option => option.Field).ToList();
        if (selected.Count == 0)
        {
            ShowInfo(S.SelectOneColumn, ThemeManager.Danger);
            return;
        }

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
                ExportService.ExportEmployeesToExcel(sfd.FileName, exportEmployees, selected, employeeColumnPositions);
            else
                ExportService.ExportEmployeesToPdf(sfd.FileName, exportEmployees,
                    ExportColumnLayout.OrderedFields(selected, employeeColumnPositions));

            ShowInfo($"{S.Exported} {Path.GetFileName(sfd.FileName)}", ThemeManager.Success);
        }
        catch (Exception exception)
        {
            ShowInfo(S.LabelValue(S.Error, exception.Message), ThemeManager.Danger);
        }
    }

    private void ShowInfo(string text, Color color)
    {
        txtInfo.ForeColor = color;
        txtInfo.Text = text;
    }

    /// <summary>Keeps implementation field keys out of the visible column-selection list.</summary>
    private sealed class ExportColumnOption
    {
        public ExportColumnOption(string field) => Field = field;
        public string Field { get; }
        public override string ToString() => ReportTemplateService.FriendlyFieldName(Field);
    }
}

/// <summary>
/// Attendance-report export flow. It separates the report audience, its calendar period, an
/// optional employee attendance-total filter, and the output type. The combinations deliberately
/// stay independent: a department, one employee, selected employees, or everybody can use every
/// period preset and every day-total condition.
/// </summary>
public class TimeExportDialog : Form
{
    private const int ContentW = 480;

    private const int PeriodCustomRange = 0;
    private const int PeriodLastNDays = 1;
    private const int PeriodCurrentMonth = 2;
    private const int PeriodCurrentYear = 3;
    private const int PeriodAllTime = 4;
    private const int PeriodFirstFifteenDays = 5;
    private const int PeriodLastTwoMonths = 6;

    private const int DayFilterNone = 0;
    private const int DayFilterAtLeast = 1;
    private const int DayFilterExactly = 2;
    private const int DayFilterAtMost = 3;

    private readonly List<Employee> employees = [];
    private readonly HashSet<int> selectedEmployeeIds = [];

    private ComboBox cmbMode = null!, cmbEmployee = null!, cmbDepartment = null!, cmbPeriodMode = null!, cmbDayFilter = null!;
    private ModernInput dtpFrom = null!, dtpTo = null!, txtLastDays = null!, txtDayAmount = null!;
    private RoundedButton btnSelectEmployees = null!;
    private ModernTextLabel lblTarget = null!, lblAllTarget = null!, lblFrom = null!, lblTo = null!, lblLastDays = null!, lblDayAmount = null!;
    private ModernInput txtInfo = null!;
    private Dictionary<string, int> timeColumnPositions = new(StringComparer.OrdinalIgnoreCase);

    public TimeExportDialog()
    {
        AuthorizationService.Demand(AppPermission.ExportData);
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

        int y = FormKit.CardPad;
        var title = FormKit.Title(S.ExportTimeReport);
        FormKit.Right(this, title, FormKit.CardPad, y);
        y += title.Height + FormKit.RowGap;

        // ── Audience ──
        var lblMode = AddCaption(S.Mode, y);
        cmbMode = UIFactory.ModernCombo(0, 0, ContentW);
        cmbMode.Items.AddRange([S.SingleEmp, S.ByDepartment, S.SelectedEmployees, S.AllEmployees]);
        cmbMode.SelectedIndex = 0;
        cmbMode.SelectedIndexChanged += (sender, args) => UpdateVisibility();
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

        // ── Calendar period ──
        var lblPeriodMode = AddCaption(S.FilterMethod, y);
        cmbPeriodMode = UIFactory.ModernCombo(0, 0, ContentW);
        cmbPeriodMode.Items.AddRange([
            S.DateRange,
            S.LastNDays,
            S.CurrentShamsiMonth,
            S.CurrentShamsiYear,
            S.AllTime,
            S.FirstFifteenDays,
            S.LastTwoMonths,
        ]);
        cmbPeriodMode.SelectedIndex = PeriodCustomRange;
        cmbPeriodMode.SelectedIndexChanged += (sender, args) => UpdateVisibility();
        Place(cmbPeriodMode, y + lblPeriodMode.Height + FormKit.LabelGap, ContentW);
        y += lblPeriodMode.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        int halfWidth = (ContentW - FormKit.ColGap) / 2;
        int leftMargin = FormKit.CardPad + halfWidth + FormKit.ColGap;
        lblFrom = AddCaption(S.From, y, FormKit.CardPad);
        lblTo = AddCaption(S.To, y, leftMargin);
        dtpFrom = UIFactory.ShamsiDateBox(0, 0, halfWidth, DateTime.Today.AddMonths(-1));
        dtpTo = UIFactory.ShamsiDateBox(0, 0, halfWidth, DateTime.Today);
        Place(dtpFrom, y + lblFrom.Height + FormKit.LabelGap, halfWidth, FormKit.CardPad);
        Place(dtpTo, y + lblTo.Height + FormKit.LabelGap, halfWidth, leftMargin);

        lblLastDays = AddCaption(S.NumberOfDays, y);
        txtLastDays = UIFactory.ModernTextBox(0, 0, ContentW, rtl: false);
        txtLastDays.Text = PersianDigits.ToPersian("30");
        LiveValidation.Attach(txtLastDays, () =>
            int.TryParse(PersianDigits.ToLatin(txtLastDays.Text).Trim(), out int days) && days is >= 1 and <= 36525
                ? null : S.EnterValidDayCount);
        Place(txtLastDays, y + lblLastDays.Height + FormKit.LabelGap, ContentW);
        y += FormKit.CaptionH + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        // ── Optional attendance total ──
        var lblDayFilter = AddCaption(S.AttendanceDaysFilter, y);
        cmbDayFilter = UIFactory.ModernCombo(0, 0, ContentW);
        cmbDayFilter.Items.AddRange([
            S.NoAttendanceDaysFilter,
            S.AtLeastAttendanceDays,
            S.ExactlyAttendanceDays,
            S.AtMostAttendanceDays,
        ]);
        cmbDayFilter.SelectedIndex = DayFilterNone;
        cmbDayFilter.SelectedIndexChanged += (sender, args) => UpdateVisibility();
        Place(cmbDayFilter, y + lblDayFilter.Height + FormKit.LabelGap, ContentW);
        y += lblDayFilter.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        lblDayAmount = AddCaption(S.NumberOfDays, y);
        txtDayAmount = UIFactory.ModernTextBox(0, 0, ContentW, rtl: false);
        txtDayAmount.Text = PersianDigits.ToPersian("1");
        LiveValidation.Attach(txtDayAmount, () =>
            PersianDigits.TryParseDouble(txtDayAmount.Text, out double days)
            && double.IsFinite(days) && days > 0 ? null : S.EnterValidAttendanceDays);
        Place(txtDayAmount, y + lblDayAmount.Height + FormKit.LabelGap, ContentW);
        y += lblDayAmount.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        // ── Result / output format ──
        var lblFormat = AddCaption(S.ExportFormat, y);
        y += lblFormat.Height + FormKit.LabelGap;

        var btnColumnLayout = UIFactory.GhostButton(S.ColumnLayout, 0, 0, ContentW, FormKit.ControlH);
        btnColumnLayout.Click += (sender, args) =>
        {
            var fields = new (string Field, string Label)[]
            {
                ("Employee", S.Employee), ("Department", S.Department), ("Type", S.AttendanceType),
                ("Date", S.AttendanceDate), ("Days", S.NumberOfDays), ("Notes", S.AttendanceNotes),
            };
            using var layoutDialog = new ExportColumnLayoutDialog(fields, timeColumnPositions);
            if (layoutDialog.ShowDialog(this) != DialogResult.OK) return;
            timeColumnPositions = layoutDialog.Positions;
        };
        Place(btnColumnLayout, y, ContentW);
        y += FormKit.ControlH + FormKit.RowGapSm;

        var btnTemplate = UIFactory.GhostButton(S.ExportWithTemplate, 0, 0, ContentW, FormKit.ControlH);
        btnTemplate.Click += (sender, args) => ExportWithTemplate();
        Place(btnTemplate, y, ContentW);
        y += FormKit.ControlH + FormKit.RowGap;

        txtInfo = UIFactory.ModernTextBox(0, 0, ContentW);
        txtInfo.ReadOnly = true;
        txtInfo.Multiline = true;
        txtInfo.UseSingleLineLayout = false;
        txtInfo.WordWrap = true;
        txtInfo.ScrollBars = ScrollBars.Vertical;
        txtInfo.TextAlign = HorizontalAlignment.Right;
        txtInfo.Size = new Size(ContentW, 58);
        int actionsTop = y + txtInfo.Height + FormKit.RowGapSm;
        Place(txtInfo, y, ContentW);

        var btnExcel = UIFactory.AccentButton(S.ExportToExcel, 0, 0, 150, FormKit.ControlH);
        btnExcel.Click += (sender, args) => Export("excel");
        var btnWord = UIFactory.GhostButton(S.ExportToWord, 0, 0, 140, FormKit.ControlH);
        btnWord.Click += (sender, args) => Export("word");
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 100, FormKit.ControlH);
        btnCancel.Click += (sender, args) => Close();
        var actionRow = new FormKit.Row(this, FormKit.CardPad, actionsTop, FormKit.ControlH);
        actionRow.Add(btnExcel);
        actionRow.Add(btnWord);
        actionRow.Add(btnCancel);

        int designW = ContentW + FormKit.CardPad * 2;
        int designH = actionsTop + FormKit.ControlH + FormKit.CardPad;
        ClientSize = new Size(designW, designH);
        ResponsiveDialog.Fit(this, designW, designH);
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

        bool dateRange = cmbPeriodMode.SelectedIndex == PeriodCustomRange;
        bool lastDays = cmbPeriodMode.SelectedIndex == PeriodLastNDays;
        lblFrom.Visible = dtpFrom.Visible = dateRange;
        lblTo.Visible = dtpTo.Visible = dateRange;
        lblLastDays.Visible = txtLastDays.Visible = lastDays;

        bool filterUsesAmount = cmbDayFilter.SelectedIndex != DayFilterNone;
        lblDayAmount.Visible = txtDayAmount.Visible = filterUsesAmount;

        txtInfo.Text = "";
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

    private void ExportWithTemplate()
    {
        if (!TryBuildReport(out var records, out _, out _)) return;

        using var designer = new ReportTemplateDialog(
            ReportTemplateService.AttendanceReportKey,
            S.TimeReport,
            ReportTemplateService.AttendanceFields);
        if (designer.ShowDialog(this) != DialogResult.OK) return;

        string extension = ReportTemplateService.GetOutputExtension(designer.SelectedLayout.TemplatePath);
        using var save = new SaveFileDialog
        {
            Title = S.ExportWithTemplate,
            Filter = ReportTemplateService.GetOutputFilter(designer.SelectedLayout.TemplatePath),
            FileName = $"گزارش-حضور-غیاب-{DateTime.Now:yyyyMMdd}{extension}",
            AddExtension = true,
            DefaultExt = extension.TrimStart('.'),
        };
        if (save.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            ReportTemplateService.ExportAttendance(designer.SelectedLayout, save.FileName, records);
            ShowInfo($"{S.Exported} {Path.GetFileName(save.FileName)}", ThemeManager.Success);
        }
        catch (Exception exception)
        {
            ShowInfo(S.LabelValue(S.Error, exception.Message), ThemeManager.Danger);
        }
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
                ExportService.ExportTimeRecordWord(sfd.FileName, records, title, period, timeColumnPositions);
            else
                ExportService.ExportTimeRecordExcel(sfd.FileName, records, title, period, timeColumnPositions);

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
        if (!TryGetPeriod(out DateTime? from, out DateTime? to, out period)) return false;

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
                        .Where(record => IsWithinRange(record, from, to))
                        .ToList();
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
                        .Where(record => selectedEmployeeIds.Contains(record.EmployeeId))
                        .ToList();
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

        if (!TryApplyAttendanceDayFilter(ref records, out string dayFilterDescription)) return false;
        if (!string.IsNullOrEmpty(dayFilterDescription))
            period = $"{period} — {dayFilterDescription}";

        records = records
            .OrderBy(record => record.RecordDate)
            .ThenBy(record => record.EmployeeDepartment)
            .ThenBy(record => record.EmployeeName)
            .ToList();

        if (records.Count == 0)
        {
            ShowInfo(S.NoRecords, ThemeManager.Warning);
            return false;
        }
        return true;
    }

    private bool TryGetPeriod(out DateTime? from, out DateTime? to, out string description)
    {
        from = null;
        to = null;
        description = "";

        switch (cmbPeriodMode.SelectedIndex)
        {
            case PeriodCustomRange:
            {
                if (!UIFactory.TryGetShamsiDate(dtpFrom, out DateTime selectedFrom))
                {
                    ShowInfo(S.EnterDate, ThemeManager.Danger);
                    dtpFrom.Focus();
                    return false;
                }
                if (!UIFactory.TryGetShamsiDate(dtpTo, out DateTime selectedTo))
                {
                    ShowInfo(S.EnterDate, ThemeManager.Danger);
                    dtpTo.Focus();
                    return false;
                }
                selectedFrom = selectedFrom.Date;
                selectedTo = selectedTo.Date;
                if (selectedFrom > selectedTo)
                {
                    ShowInfo(S.InvalidDateRange, ThemeManager.Danger);
                    return false;
                }
                from = selectedFrom;
                to = selectedTo;
                description = DescribeRange(S.DateRange, selectedFrom, selectedTo);
                return true;
            }

            case PeriodLastNDays:
            {
                if (!int.TryParse(PersianDigits.ToLatin(txtLastDays.Text).Trim(), out int dayCount) || dayCount is < 1 or > 36525)
                {
                    ShowInfo(S.EnterValidDayCount, ThemeManager.Danger);
                    return false;
                }

                DateTime selectedTo = DateTime.Today;
                DateTime selectedFrom = selectedTo.AddDays(1 - dayCount);
                from = selectedFrom;
                to = selectedTo;
                description = $"{S.LastNDays}: {PersianDigits.ToPersian(dayCount.ToString())} {S.Day} — {S.From} {ShamsiDate.ToShamsi(selectedFrom)} {S.To} {ShamsiDate.ToShamsi(selectedTo)}";
                return true;
            }

            case PeriodCurrentMonth:
            {
                var range = ShamsiDate.CurrentMonthToDate();
                from = range.From;
                to = range.To;
                description = DescribeRange(S.CurrentShamsiMonth, range.From, range.To);
                return true;
            }

            case PeriodCurrentYear:
            {
                var range = ShamsiDate.CurrentYearToDate();
                from = range.From;
                to = range.To;
                description = DescribeRange(S.CurrentShamsiYear, range.From, range.To);
                return true;
            }

            case PeriodFirstFifteenDays:
            {
                var range = ShamsiDate.FirstDaysOfCurrentMonth(15);
                from = range.From;
                to = range.To;
                description = DescribeRange(S.FirstFifteenDays, range.From, range.To);
                return true;
            }

            case PeriodLastTwoMonths:
            {
                var range = ShamsiDate.LastPersianMonthsToDate(2);
                from = range.From;
                to = range.To;
                description = DescribeRange(S.LastTwoMonths, range.From, range.To);
                return true;
            }

            case PeriodAllTime:
            default:
                description = S.AllTime;
                return true;
        }
    }

    private bool TryApplyAttendanceDayFilter(ref List<TimeRecord> records, out string description)
    {
        description = "";
        int condition = cmbDayFilter.SelectedIndex;
        if (condition <= DayFilterNone) return true;

        if (!PersianDigits.TryParseDouble(txtDayAmount.Text, out double targetDays)
            || !double.IsFinite(targetDays) || targetDays <= 0)
        {
            ShowInfo(S.EnterValidAttendanceDays, ThemeManager.Danger);
            txtDayAmount.Focus();
            return false;
        }

        var qualifyingEmployeeIds = records
            .GroupBy(record => record.EmployeeId)
            .Where(group => MeetsDayCondition(group.Sum(record => record.Days), targetDays, condition))
            .Select(group => group.Key)
            .ToHashSet();
        records = records.Where(record => qualifyingEmployeeIds.Contains(record.EmployeeId)).ToList();

        string conditionLabel = condition switch
        {
            DayFilterAtLeast => S.AtLeastAttendanceDays,
            DayFilterExactly => S.ExactlyAttendanceDays,
            DayFilterAtMost => S.AtMostAttendanceDays,
            _ => S.NoAttendanceDaysFilter,
        };
        description = $"{conditionLabel}: {FormatDays(targetDays)} {S.Day}";
        return true;
    }

    private static bool MeetsDayCondition(double total, double target, int condition)
        => condition switch
        {
            DayFilterAtLeast => total >= target,
            DayFilterExactly => Math.Abs(total - target) < 0.000001,
            DayFilterAtMost => total <= target,
            _ => true,
        };

    private static string DescribeRange(string label, DateTime from, DateTime to)
        => $"{label} — {S.From} {ShamsiDate.ToShamsi(from)} {S.To} {ShamsiDate.ToShamsi(to)}";

    private static string FormatDays(double days)
        => PersianDigits.ToPersian(days.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));

    private static bool IsWithinRange(TimeRecord record, DateTime? from, DateTime? to)
        => (!from.HasValue || record.RecordDate.Date >= from.Value.Date) &&
           (!to.HasValue || record.RecordDate.Date <= to.Value.Date);

    private void ShowInfo(string text, Color color)
    {
        txtInfo.ForeColor = color;
        txtInfo.Text = text;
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

        int designW = ContentW + FormKit.CardPad * 2;
        int designH = y + FormKit.ControlH + FormKit.CardPad;
        ClientSize = new Size(designW, designH);
        ResponsiveDialog.Fit(this, designW, designH);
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
