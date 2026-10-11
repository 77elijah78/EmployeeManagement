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
        chkColumns.Paint += (s, e) =>
        {
            using var pen = new Pen(chkColumns.Focused ? ThemeManager.Accent : ThemeManager.InputBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, chkColumns.Width - 1, chkColumns.Height - 1);
        };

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

/// <summary>Dialog to export time reports — single employee or department.</summary>
public class TimeExportDialog : Form
{
    private ComboBox cmbMode = null!, cmbEmployee = null!, cmbDepartment = null!;
    private TextBox dtpFrom = null!, dtpTo = null!;
    private Label lblInfo = null!;
    private List<Employee> employees = [];

    public TimeExportDialog()
    {
        try { employees = EmployeeService.GetAll(); } catch { }
        BuildUI();
    }

    private void BuildUI()
    {
        Text = $"Export Time Report — {AppSettings.CompanyName}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;

        const int listW = 420;
        var f = new Stack(this, FormKit.CardPad, FormKit.CardPad);

        f.Title("Export Working Time Report");

        cmbMode = f.Field("MODE", UIFactory.ModernCombo(0, 0, listW), listW);
        cmbMode.Items.AddRange(["Single Employee", "By Department", "All Employees"]);
        cmbMode.SelectedIndex = 0;
        cmbMode.SelectedIndexChanged += (s, e) => UpdateVisibility();

        cmbEmployee = f.Field("EMPLOYEE", UIFactory.ModernCombo(0, 0, listW), listW);
        foreach (var emp in employees) cmbEmployee.Items.Add($"{emp.FullName} — {emp.NationalCode}");
        if (cmbEmployee.Items.Count > 0) cmbEmployee.SelectedIndex = 0;

        // The department selector takes the employee slot when "By Department" is picked.
        cmbDepartment = UIFactory.ModernCombo(0, 0, listW);
        cmbDepartment.Visible = false;
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDepartment.Items.Add(d.Name); } catch { }
        if (cmbDepartment.Items.Count > 0) cmbDepartment.SelectedIndex = 0;
        FormKit.Right(this, cmbDepartment, FormKit.CardPad, f.Y, listW);

        // Date range side by side. Two Field calls with different offsets used to drop the
        // second one a row lower; BeginFieldRow keeps them on one line.
        int halfW = (listW - FormKit.ColGap) / 2;
        int leftCol = FormKit.CardPad + halfW + FormKit.ColGap;
        f.BeginFieldRow();
        dtpFrom = f.RowField("FROM", UIFactory.ShamsiDateBox(0, 0, halfW, DateTime.Now.AddMonths(-1)), halfW, FormKit.CardPad);
        dtpTo = f.RowField("TO", UIFactory.ShamsiDateBox(0, 0, halfW), halfW, leftCol);
        f.EndFieldRow();

        lblInfo = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = ThemeManager.Success, BackColor = Color.Transparent,
            MaximumSize = new Size(listW, FormKit.CaptionH * 2 + 4),
        };
        FormKit.Right(this, lblInfo, FormKit.CardPad, f.Y);
        f.Gap(FormKit.SectionGap);

        var btnExcel = UIFactory.AccentButton("Export to Excel", 0, 0, 180, FormKit.ControlH);
        btnExcel.Click += (s, e) => DoExport("excel");
        var btnCancel = UIFactory.GhostButton("Cancel", 0, 0, 100, FormKit.ControlH);
        btnCancel.Click += (s, e) => Close();
        var exportRow = new FormKit.Row(this, FormKit.CardPad, f.Y, FormKit.ControlH);
        exportRow.Add(btnExcel);
        exportRow.Add(btnCancel);
        f.Gap(FormKit.ControlH);

        Size = new Size(listW + FormKit.CardPad * 2 + 40, f.Y + FormKit.CardPad);

        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        cmbEmployee.Visible = cmbMode.SelectedIndex == 0;
        cmbDepartment.Visible = cmbMode.SelectedIndex == 1;
    }

    private void DoExport(string format)
    {
        List<TimeRecord> records;
        string title;

        try
        {
            if (cmbMode.SelectedIndex == 0 && cmbEmployee.SelectedIndex >= 0)
            {
                var emp = employees[cmbEmployee.SelectedIndex];
                records = TimeRecordService.GetByEmployee(emp.Id)
                    .Where(r => r.RecordDate >= UIFactory.GetShamsiDate(dtpFrom) && r.RecordDate <= UIFactory.GetShamsiDate(dtpTo)).ToList();
                title = $"Time Report — {emp.FullName}";
            }
            else if (cmbMode.SelectedIndex == 1 && cmbDepartment.SelectedIndex >= 0)
            {
                records = TimeRecordService.GetByDepartment(cmbDepartment.Text, UIFactory.GetShamsiDate(dtpFrom), UIFactory.GetShamsiDate(dtpTo));
                title = $"Time Report — {cmbDepartment.Text} Department";
            }
            else
            {
                records = TimeRecordService.GetByDateRange(UIFactory.GetShamsiDate(dtpFrom), UIFactory.GetShamsiDate(dtpTo));
                title = "Time Report — All Employees";
            }
        }
        catch (Exception ex) { lblInfo.ForeColor = ThemeManager.Danger; lblInfo.Text = $"Error: {ex.Message}"; return; }

        if (records.Count == 0) { lblInfo.ForeColor = ThemeManager.Warning; lblInfo.Text = "No records found."; return; }

        using var sfd = new SaveFileDialog
        {
            Title = "Save Time Report as Excel",
            Filter = "Excel (*.xlsx)|*.xlsx",
            FileName = $"TimeReport_{DateTime.Now:yyyyMMdd}.xlsx",
        };
        if (sfd.ShowDialog() != DialogResult.OK) return;

        try
        {
            ExportService.ExportTimeRecordExcel(sfd.FileName, records, title);
            lblInfo.ForeColor = ThemeManager.Success; lblInfo.Text = $"Saved: {sfd.FileName}";
        }
        catch (Exception ex) { lblInfo.ForeColor = ThemeManager.Danger; lblInfo.Text = $"Error: {ex.Message}"; }
    }
}
