using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Time Tracking — import attendance by department via Excel template.
/// No manual log form — all data comes from Excel import.
/// </summary>
public class TimeTrackingView : UserControl
{
    private ComboBox cmbDept = null!, cmbPeriod = null!;
    private DataGridView grid = null!;
    private Label lblRemote = null!, lblInCompany = null!, lblTotal = null!;

    public TimeTrackingView() { DoubleBuffered = true; BackColor = ThemeManager.BackDark; AutoScroll = true; BuildUI(); FormKit.WatchRight(this, FormKit.PagePad); }

    /// <summary>Width of the page's content column — capped so it never runs off a narrow
    /// window, and never wider than the design measure.</summary>
    private int ContentW => FormKit.ContentWidth(this, FormKit.PagePad, 1040);

    private void BuildUI()
    {
        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);

        // ── Filter bar: caption, control, caption, control, then the actions ──
        var filterBar = new Panel { Size = new Size(ContentW, FormKit.InputH), BackColor = Color.Transparent };
        FormKit.Right(this, filterBar, FormKit.PagePad, s.Y, ContentW);
        var bar = new FormKit.Row(filterBar, 0, 0, FormKit.InputH);


        cmbDept = UIFactory.ModernCombo(0, 0, 180);
        cmbDept.Items.Add(S.All);
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDept.Items.Add(d.Name); } catch { }
        cmbDept.SelectedIndex = 0;
        cmbDept.SelectedIndexChanged += (s2, e) => RefreshData();

        cmbPeriod = UIFactory.ModernCombo(0, 0, 160);
        cmbPeriod.Items.AddRange([S.AllTime, S.ThisWeek, S.ThisMonth, "This Quarter", S.ThisYear]);
        cmbPeriod.SelectedIndex = 0;
        cmbPeriod.SelectedIndexChanged += (s2, e) => RefreshData();

        var btnImport = UIFactory.AccentButton(S.ImportExcel, 0, 0, 140, FormKit.InputH);
        btnImport.Click += BtnImport_Click;
        var btnTemplate = UIFactory.GhostButton(S.UseTemplate, 0, 0, 120, FormKit.InputH);
        btnTemplate.Click += BtnUseTemplate_Click;
        var btnExport = UIFactory.GhostButton(S.Export, 0, 0, 90, FormKit.InputH);
        btnExport.Click += BtnExport_Click;

        bar.Inline(S.WithColon(S.Department), cmbDept, 180);
        bar.Space(FormKit.ItemGap + 8);
        bar.Inline(S.WithColon(S.Period), cmbPeriod, 160);
        bar.Space(FormKit.ItemGap + 8);
        bar.Add(btnImport);
        bar.Add(btnTemplate);
        bar.Add(btnExport);

        s.Gap(FormKit.InputH + FormKit.RowGap);

        // ── Summary ──
        var summaryBar = new Panel { Size = new Size(ContentW, 64), BackColor = Color.Transparent };
        summaryBar.Paint += (s2, e) =>
        {
            using var pen = new Pen(ThemeManager.Border, FormKit.BorderWidth);
            e.Graphics.DrawLine(pen, summaryBar.Width - 232, 8, summaryBar.Width - 232, summaryBar.Height - 8);
            e.Graphics.DrawLine(pen, summaryBar.Width - 472, 8, summaryBar.Width - 472, summaryBar.Height - 8);
        };
        FormKit.Right(this, summaryBar, FormKit.PagePad, s.Y, ContentW);

        lblRemote = Stat(summaryBar, S.WithColon(S.RemoteDays), ThemeManager.CatPurple, 0);
        lblInCompany = Stat(summaryBar, S.WithColon(S.InCompanyDays), ThemeManager.CatCyan, 240);
        lblTotal = Stat(summaryBar, S.WithColon(S.TotalDays), ThemeManager.Accent, 480);

        // Height from the content: the big value is taller than a plain label, so a fixed 64px
        // band clipped the numbers' descenders.
        summaryBar.Height = Math.Max(Math.Max(lblRemote.Bottom, lblInCompany.Bottom), lblTotal.Bottom) + FormKit.RowGapSm;


        s.Below(summaryBar);

        // ── Grid ──
        s.Section(S.AttendanceRecords, ContentW);
        int y = s.Y;

        var gridBox = new Panel
        {
            Size = new Size(ContentW, 360), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            BackColor = ThemeManager.BackMedium, Padding = new Padding(FormKit.BorderInset),
        };
        gridBox.Paint += (s2, e) => FormKit.DrawFrame(e.Graphics, ThemeManager.Border, gridBox.ClientRectangle);
        FormKit.Right(this, gridBox, FormKit.PagePad, y, ContentW);

        grid = UIFactory.ModernGrid();
        grid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "EmpNo",      HeaderText = "#",                 FillWeight = 6  },
            new DataGridViewTextBoxColumn { Name = "Employee",   HeaderText = S.Employee,           FillWeight = 18 },
            new DataGridViewTextBoxColumn { Name = "Department", HeaderText = S.Department,         FillWeight = 14 },
            new DataGridViewTextBoxColumn { Name = "Type",       HeaderText = S.Status,             FillWeight = 10 },
            new DataGridViewTextBoxColumn { Name = "Date",       HeaderText = S.HireDate,           FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "Days",       HeaderText = S.TotalDays,          FillWeight = 8  },
            new DataGridViewTextBoxColumn { Name = "Notes",      HeaderText = S.OrderDescription,   FillWeight = 22 },
            new DataGridViewTextBoxColumn { Name = "Id",         HeaderText = "ID",                 FillWeight = 5  },
        ]);

        grid.CellFormatting += (s2, e) =>
        { if (grid.Columns[e.ColumnIndex].Name == "Type") e.CellStyle!.ForeColor = e.Value?.ToString() == "Remote" ? ThemeManager.CatPurple : ThemeManager.CatCyan; };
        gridBox.Controls.Add(grid);

        RefreshData();
    }

    /// <summary>
    /// One statistic: caption above a fixed-width value, in the column that starts
    /// <paramref name="margin"/> px from the right edge. A fixed value box keeps the three
    /// figures aligned on their left edge as the numbers change length.
    /// </summary>
    private static ModernTextLabel Stat(Control host, string caption, Color color, int margin)
    {
        var lbl = FormKit.Caption(caption, font: ThemeManager.Small);
        FormKit.Right(host, lbl, margin, 4);

        var value = new ModernTextLabel
        {
            Text = "0", Font = ThemeManager.HeadingMedium, ForeColor = color, BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        FormKit.Right(host, value, margin, lbl.Height + 4 + 4, 100);
        return value;
    }

    private (DateTime? from, DateTime? to) GetPeriod() => cmbPeriod.SelectedIndex switch
    {
        0 => (null, null), 1 => (DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Now),
        2 => (new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1), DateTime.Now),
        3 => (new DateTime(DateTime.Now.Year, ((DateTime.Now.Month - 1) / 3) * 3 + 1, 1), DateTime.Now),
        4 => (new DateTime(DateTime.Now.Year, 1, 1), DateTime.Now), _ => (null, null),
    };

    private void RefreshData()
    {
        var (from, to) = GetPeriod();
        List<TimeRecord> records;
        try
        {
            records = cmbDept.SelectedIndex <= 0
                ? TimeRecordService.GetAll(from, to)
                : TimeRecordService.GetByDepartment(cmbDept.Text, from, to);
        }
        catch { records = []; }

        var remote = records.Where(r => r.Category == "Remote").Sum(r => r.Days);
        var inCo = records.Where(r => r.Category == "InCompany").Sum(r => r.Days);
        lblRemote.Text = remote.ToString("N1"); lblInCompany.Text = inCo.ToString("N1"); lblTotal.Text = (remote + inCo).ToString("N1");

        // Build employee number lookup
        var empLookup = new Dictionary<int, int>();
        try { foreach (var emp in EmployeeService.GetAll()) empLookup[emp.Id] = emp.EmployeeNumber; } catch { }

        grid.Rows.Clear();
        foreach (var r in records.Take(500))
        {
            var empNo = empLookup.TryGetValue(r.EmployeeId, out var n) ? n : 0;
            grid.Rows.Add(empNo, r.EmployeeName, r.EmployeeDepartment, r.Category, ShamsiDate.ToShamsi(r.RecordDate), r.Days.ToString("N1"), r.Notes, r.Id);
        }
    }

    private void BtnImport_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog { Title = S.BrowseFile, Filter = "Excel (*.xlsx)|*.xlsx" };
        if (ofd.ShowDialog() != DialogResult.OK) return;

        try
        {
            var records = ImportTimeRecordsFromExcel(ofd.FileName);
            int imported = 0;
            foreach (var r in records)
            { try { TimeRecordService.Create(r); imported++; } catch { } }
            MessageBox.Show(PersianDigits.ToPersian($"Imported {imported} of {records.Count} records."), S.ImportComplete, MessageBoxButtons.OK, MessageBoxIcon.Information);
            RefreshData();
        }
        catch (Exception ex) { MessageBox.Show($"Import failed: {ex.Message}", S.Error); }
    }

    private void BtnUseTemplate_Click(object? sender, EventArgs e)
    {
        var tpls = AppSettings.GetExcelTemplates();
        if (tpls.Length == 0) { MessageBox.Show($"No templates in:\n{AppSettings.TemplateFolderPath}", S.NoTemplates); return; }

        using var picker = new TemplatePicker(S.SelectTemplate, tpls);
        if (picker.ShowDialog() != DialogResult.OK || picker.SelectedTemplate == null) return;

        var (from, to) = GetPeriod();
        var records = cmbDept.SelectedIndex <= 0 ? TimeRecordService.GetAll(from, to) : TimeRecordService.GetByDepartment(cmbDept.Text, from, to);
        if (records.Count == 0) { MessageBox.Show(S.NoRecords, "Info"); return; }

        using var sfd = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = $"TimeReport_{DateTime.Now:yyyyMMdd}.xlsx" };
        if (sfd.ShowDialog() != DialogResult.OK) return;

        try { TemplateExportService.ExportTimeRecordsFromTemplate(picker.SelectedTemplate, sfd.FileName, records); MessageBox.Show(S.Exported, S.Success); }
        catch (Exception ex) { MessageBox.Show(ex.Message, S.Error); }
    }

    private void BtnExport_Click(object? sender, EventArgs e)
    {
        var (from, to) = GetPeriod();
        var records = cmbDept.SelectedIndex <= 0 ? TimeRecordService.GetAll(from, to) : TimeRecordService.GetByDepartment(cmbDept.Text, from, to);
        if (records.Count == 0) { MessageBox.Show(S.NoRecords, "Info"); return; }

        using var sfd = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = $"TimeRecords_{DateTime.Now:yyyyMMdd}.xlsx" };
        if (sfd.ShowDialog() != DialogResult.OK) return;

        try
        {
            ExportService.ExportTimeRecordExcel(sfd.FileName, records, cmbDept.SelectedIndex <= 0 ? S.All : cmbDept.Text);
            MessageBox.Show(S.Exported, S.Success);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, S.Error); }
    }

    /// <summary>Parse an Excel file with columns: EmployeeNationalCode or EmployeeName, Category (Remote/InCompany), Date, Days, Notes</summary>
    private static List<TimeRecord> ImportTimeRecordsFromExcel(string filePath)
    {
        using var wb = new ClosedXML.Excel.XLWorkbook(filePath);
        var ws = wb.Worksheets.First();
        var colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (int c = 1; c <= lastCol; c++)
        {
            var h = ws.Cell(1, c).GetString().Trim();
            if (!string.IsNullOrEmpty(h)) colMap[h] = c;
        }

        var results = new List<TimeRecord>();
        var employees = EmployeeService.GetAll();
        int lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

        for (int r = 2; r <= lastRow; r++)
        {
            var row = ws.Row(r);
            string empName = ""; int empId = 0; string empDept = "";

            // Match by national code first, then by name
            if (colMap.TryGetValue("NationalCode", out int ncCol) || colMap.TryGetValue("EmployeeNationalCode", out ncCol))
            {
                var nc = row.Cell(ncCol).GetString().Trim();
                var emp = employees.FirstOrDefault(e => e.NationalCode == nc);
                if (emp != null) { empId = emp.Id; empName = emp.FullName; empDept = emp.Department; }
            }
            if (empId == 0 && (colMap.TryGetValue("Employee", out int nameCol) || colMap.TryGetValue("EmployeeName", out nameCol)))
            {
                var name = row.Cell(nameCol).GetString().Trim();
                var emp = employees.FirstOrDefault(e => e.FullName.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (emp != null) { empId = emp.Id; empName = emp.FullName; empDept = emp.Department; }
            }

            if (empId == 0) continue; // skip unknown employees

            string category = "InCompany";
            if (colMap.TryGetValue("Category", out int catCol) || colMap.TryGetValue("Type", out catCol))
                category = row.Cell(catCol).GetString().Trim();
            if (category != "Remote" && category != "InCompany") category = "InCompany";

            DateTime date = DateTime.Today;
            if (colMap.TryGetValue("Date", out int dateCol) || colMap.TryGetValue("RecordDate", out dateCol))
            {
                var cell = row.Cell(dateCol);
                if (cell.DataType == ClosedXML.Excel.XLDataType.DateTime) date = cell.GetDateTime();
                else DateTime.TryParse(cell.GetString(), out date);
            }

            double days = 1;
            if (colMap.TryGetValue("Days", out int daysCol))
                double.TryParse(row.Cell(daysCol).GetString(), out days);

            string notes = "";
            if (colMap.TryGetValue("Notes", out int notesCol))
                notes = row.Cell(notesCol).GetString().Trim();

            results.Add(new TimeRecord { EmployeeId = empId, EmployeeName = empName, EmployeeDepartment = empDept, Category = category, RecordDate = date, Days = days, Notes = notes });
        }

        return results;
    }
}
