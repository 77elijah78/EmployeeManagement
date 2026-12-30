using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Creates one attendance record for an employee already stored in the system. The dialog is
/// intentionally separate from Excel import so a manager can correct or enter a day immediately
/// without needing to prepare a spreadsheet.
/// </summary>
public sealed class AttendanceEntryDialog : Form
{
    private const int ContentW = 480;

    private readonly List<Employee> employees;
    private ComboBox cmbEmployee = null!, cmbCategory = null!;
    private ModernInput dtpDate = null!, txtDays = null!;
    private ModernTextLabel lblInfo = null!;

    public AttendanceEntryDialog(IEnumerable<Employee> source)
    {
        employees = source.OrderBy(employee => employee.Department)
                          .ThenBy(employee => employee.FullName)
                          .ToList();
        BuildUI();
    }

    private void BuildUI()
    {
        Text = $"{S.ManualAttendanceTitle} — {AppSettings.CompanyName}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;

        int y = FormKit.CardPad;
        var title = FormKit.Title(S.ManualAttendanceTitle);
        FormKit.Right(this, title, FormKit.CardPad, y);
        y += title.Height + FormKit.RowGapSm;

        var hint = FormKit.Note(S.ManualAttendanceHint, ThemeManager.Small, ThemeManager.TextSecondary, ContentW);
        FormKit.Right(this, hint, FormKit.CardPad, y, ContentW);
        y += hint.Height + FormKit.RowGap;

        var employeeLabel = AddCaption(S.Employee, y);
        cmbEmployee = UIFactory.ModernCombo(0, 0, ContentW);
        foreach (var employee in employees)
            cmbEmployee.Items.Add(EmployeeDisplay(employee));
        if (cmbEmployee.Items.Count > 0) cmbEmployee.SelectedIndex = 0;
        Place(cmbEmployee, y + employeeLabel.Height + FormKit.LabelGap, ContentW);
        y += employeeLabel.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        var categoryLabel = AddCaption(S.AttendanceType, y);
        cmbCategory = UIFactory.ModernCombo(0, 0, ContentW);
        cmbCategory.Items.AddRange([S.Remote, S.InCompany]);
        cmbCategory.SelectedIndex = 1;
        Place(cmbCategory, y + categoryLabel.Height + FormKit.LabelGap, ContentW);
        y += categoryLabel.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        int halfWidth = (ContentW - FormKit.ColGap) / 2;
        int leftMargin = FormKit.CardPad + halfWidth + FormKit.ColGap;
        var dateLabel = AddCaption(S.AttendanceDate, y, FormKit.CardPad);
        var daysLabel = AddCaption(S.NumberOfDays, y, leftMargin);
        dtpDate = UIFactory.ShamsiDateBox(0, 0, halfWidth, DateTime.Today);
        txtDays = UIFactory.ModernTextBox(0, 0, halfWidth, rtl: false);
        txtDays.Text = PersianDigits.ToPersian("1");
        Place(dtpDate, y + dateLabel.Height + FormKit.LabelGap, halfWidth, FormKit.CardPad);
        Place(txtDays, y + daysLabel.Height + FormKit.LabelGap, halfWidth, leftMargin);
        // Live validation: invalid day counts are flagged while typing.
        LiveValidation.Attach(txtDays, () =>
            !PersianDigits.TryParseDouble(txtDays.Text, out double d) || !double.IsFinite(d) || d <= 0 || d > 366
                ? S.EnterValidAttendanceDays : null);
        y += Math.Max(dateLabel.Height, daysLabel.Height) + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        lblInfo = new ModernTextLabel
        {
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.TextSecondary,
            BackColor = Color.Transparent,
            Size = new Size(ContentW, FormKit.CaptionH * 2 + 6),
            MaximumSize = new Size(ContentW, FormKit.CaptionH * 2 + 6),
            TextAlign = ContentAlignment.MiddleRight,
        };
        Place(lblInfo, y, ContentW);
        y += lblInfo.Height + FormKit.RowGapSm;

        var btnSave = UIFactory.AccentButton(S.Save, 0, 0, 130, FormKit.ControlH);
        btnSave.Click += BtnSave_Click;
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 100, FormKit.ControlH);
        btnCancel.Click += (sender, args) => Close();
        var actions = new FormKit.Row(this, FormKit.CardPad, y, FormKit.ControlH);
        actions.Add(btnSave);
        actions.Add(btnCancel);

        if (employees.Count == 0)
        {
            cmbEmployee.Enabled = false;
            cmbCategory.Enabled = false;
            dtpDate.Enabled = false;
            txtDays.Enabled = false;
            btnSave.Enabled = false;
            ShowInfo(S.NoEmployeesAvailable, ThemeManager.Warning);
        }

        int designWidth = ContentW + FormKit.CardPad * 2;
        int designHeight = y + FormKit.ControlH + FormKit.CardPad;
        ClientSize = new Size(designWidth, designHeight);
        ResponsiveDialog.Fit(this, designWidth, designHeight);
    }

    private ModernTextLabel AddCaption(string text, int top, int margin = FormKit.CardPad)
    {
        var label = FormKit.Caption(text);
        FormKit.Right(this, label, margin, top);
        return label;
    }

    private void Place(Control control, int top, int width, int margin = FormKit.CardPad)
        => FormKit.Right(this, control, margin, top, width);

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        if (cmbEmployee.SelectedIndex < 0 || cmbEmployee.SelectedIndex >= employees.Count)
        {
            ShowInfo(S.NoEmployeesAvailable, ThemeManager.Warning);
            return;
        }

        if (!PersianDigits.TryParseDouble(txtDays.Text, out double days) || !double.IsFinite(days) || days <= 0 || days > 366)
        {
            ShowInfo(S.EnterValidAttendanceDays, ThemeManager.Danger);
            txtDays.Focus();
            return;
        }

        if (!UIFactory.TryGetShamsiDate(dtpDate, out DateTime recordDate))
        {
            ShowInfo(S.EnterDate, ThemeManager.Danger);
            dtpDate.Focus();
            return;
        }

        var employee = employees[cmbEmployee.SelectedIndex];
        var record = new TimeRecord
        {
            EmployeeId = employee.Id,
            Category = cmbCategory.SelectedIndex == 0 ? "Remote" : "InCompany",
            RecordDate = recordDate.Date,
            Days = days,
            Notes = string.Empty,
        };

        try
        {
            TimeRecordService.Create(record);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            ShowInfo(S.LabelValue(S.Error, ex.Message), ThemeManager.Danger);
        }
    }

    private void ShowInfo(string text, Color color)
    {
        lblInfo.ForeColor = color;
        lblInfo.Text = text;
    }

    private static string EmployeeDisplay(Employee employee)
        => $"{employee.FullName} — {employee.Department} — {S.EmpNumber} {PersianDigits.ToPersian(employee.EmployeeNumber.ToString())}";
}
