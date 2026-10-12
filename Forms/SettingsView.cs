using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;
using EmployeeManagement.Services;
using EmployeeManagement.Data;

namespace EmployeeManagement.Forms;

/// <summary>
/// Settings screen — company info, template folder, database connection, generate templates.
/// </summary>
public class SettingsView : UserControl
{
    private ModernInput txtTemplatePath = null!;
    private ModernInput txtConnString = null!;
    private Label lblStatus = null!;
    private ListBox lstWordTemplates = null!, lstExcelTemplates = null!;
    private int cardW;

    /// <summary>Content width the current layout was built for; -1 until the first build.</summary>
    private int builtFor = -1;

    public SettingsView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        AutoScroll = true;

        // This view is constructed before it is added to the content area, so its width is
        // still the 150px placeholder at construction time — measuring here would lock the
        // cards to that floor forever. Build once the control has a real size instead, and
        // rebuild only when the width the cards should take actually changes.
        Resize += (s, e) => EnsureBuilt();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        EnsureBuilt();
    }

    private void EnsureBuilt()
    {
        int w = FormKit.FullContentWidth(this);
        if (w == builtFor) return;
        builtFor = w;
        Controls.Clear();
        BuildUI();
    }

    private void BuildUI()
    {
        // Cards take the full width the window actually offers. A hard-coded width looked
        // right on one monitor and was cut off on a smaller one, because WinForms does not
        // reflow a control that has been placed past the client area.
        cardW = builtFor;
        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);
        int cw = cardW - FormKit.CardPad * 2;

        // ═══════════════════════════════════════════════════════
        //  COMPANY INFO
        // ═══════════════════════════════════════════════════════
        var companyCard = MakeSection(cardW);
        FormKit.Right(this, companyCard, FormKit.PagePad, s.Y, cardW);
        var c = new Stack(companyCard, FormKit.CardPad, FormKit.PagePad);

        c.Title(S.CompanyInfo);
        c.Line($"Name: {AppSettings.CompanyName}", ThemeManager.Body, ThemeManager.TextSecondary);
        c.Note($"Version: {AppSettings.AppVersion}    ·    To change company name, edit Services/AppSettings.cs");
        companyCard.Height = c.Y + FormKit.CardPad;
        s.Below(companyCard);

        // ═══════════════════════════════════════════════════════
        //  TEMPLATE FOLDER
        // ═══════════════════════════════════════════════════════
        var templateCard = MakeSection(cardW);
        FormKit.Right(this, templateCard, FormKit.PagePad, s.Y, cardW);
        var t = new Stack(templateCard, FormKit.CardPad, FormKit.PagePad);

        t.Title(S.TemplateManagement);

        txtTemplatePath = t.Field(S.TemplateFolderPath, UIFactory.ModernTextBox(0, 0, 700, rtl: false, usePersianDigits: false), 700, FormKit.CardPad);

        var btnBrowse = UIFactory.GhostButton(S.Browse, 0, 0, 100, FormKit.ControlH);
        btnBrowse.Click += BtnBrowseFolder_Click;
        var btnApply = UIFactory.AccentButton(S.Apply, 0, 0, 90, FormKit.ControlH);
        btnApply.Click += (s2, e) =>
        {
            AppSettings.TemplateFolderPath = txtTemplatePath.Text.Trim();
            RefreshTemplateLists();
            lblStatus.Text = "Template folder updated."; lblStatus.ForeColor = ThemeManager.Success;
        };
        var btnOpen = UIFactory.GhostButton(S.OpenFolder, 0, 0, 110, FormKit.ControlH);
        btnOpen.Click += (s2, e) =>
        {
            AppSettings.EnsureTemplateFolderExists();
            System.Diagnostics.Process.Start("explorer.exe", AppSettings.TemplateFolderPath);
        };

        var pathRow = new WrapGroup(templateCard, FormKit.CardPad, t.Y, FormKit.ControlH);
        pathRow.Add(btnBrowse);
        pathRow.Add(btnApply);
        pathRow.Add(btnOpen);
        t.Gap(FormKit.ControlH + FormKit.RowGap);

        // Template lists side by side
        int listW = (cw - FormKit.ColGap) / 2;
        int listTop = t.Y + FormKit.CaptionH + FormKit.LabelGap;
        FormKit.Right(templateCard, FormKit.Caption(S.WordTemplates), FormKit.CardPad, t.Y);
        lstWordTemplates = NewList(listW, FormKit.ListH);
        FormKit.Right(templateCard, lstWordTemplates, FormKit.CardPad, listTop, listW);
        FormKit.Right(templateCard, FormKit.Caption(S.ExcelTemplates), FormKit.CardPad + listW + FormKit.ColGap, t.Y);
        lstExcelTemplates = NewList(listW, FormKit.ListH);
        FormKit.Right(templateCard, lstExcelTemplates, FormKit.CardPad + listW + FormKit.ColGap, listTop, listW);
        t.Gap(listTop + FormKit.ListH + FormKit.RowGap);

        // Generate buttons
        var btnGenWord = UIFactory.AccentButton(S.GenerateWordTpl, 0, 0, 230, FormKit.ControlH);
        btnGenWord.Click += BtnGenWord_Click;
        var btnGenExcelEmp = UIFactory.AccentButton(S.GenerateExcelEmpTpl, 0, 0, 230, FormKit.ControlH);
        btnGenExcelEmp.Click += BtnGenExcelEmp_Click;
        var btnGenExcelTime = UIFactory.AccentButton(S.GenerateExcelTimeTpl, 0, 0, 220, FormKit.ControlH);
        btnGenExcelTime.Click += BtnGenExcelTime_Click;
        var btnRefresh = UIFactory.GhostButton(S.Refresh, 0, 0, 100, FormKit.ControlH);
        btnRefresh.Click += (s2, e) => RefreshTemplateLists();

        // Four wide buttons in one hand-placed row need ~900px and run off the left edge on
        // anything narrower, so this group wraps rather than clips.
        var genRow = new WrapGroup(templateCard, FormKit.CardPad, t.Y, FormKit.ControlH, cw);
        genRow.Add(btnGenWord);
        genRow.Add(btnGenExcelEmp);
        genRow.Add(btnGenExcelTime);
        genRow.Add(btnRefresh);
        t.Gap(genRow.Height);

        templateCard.Height = t.Y + FormKit.CardPad;
        s.Below(templateCard);

        // ═══════════════════════════════════════════════════════
        //  DATABASE CONNECTION
        // ═══════════════════════════════════════════════════════
        var dbCard = MakeSection(cardW);
        FormKit.Right(this, dbCard, FormKit.PagePad, s.Y, cardW);
        var d = new Stack(dbCard, FormKit.CardPad, FormKit.PagePad);

        d.Title(S.DatabaseConnection);
        d.Line(AppSettings.UseMockData ? "Currently using DEMO MODE (in-memory data)" : "Connected to SQL Server",
            ThemeManager.Body, AppSettings.UseMockData ? ThemeManager.Warning : ThemeManager.Success);

        txtConnString = d.Field(S.ConnectionString, UIFactory.ModernTextBox(0, 0, 780, rtl: false, usePersianDigits: false), 780, FormKit.CardPad);
        txtConnString.Text = DatabaseHelper.ConnectionString;
        txtConnString.Enabled = !AppSettings.UseMockData;

        var btnTestConn = UIFactory.AccentButton(S.TestConnection, 0, 0, 170, FormKit.ControlH);
        btnTestConn.Click += (s2, e) =>
        {
            DatabaseHelper.ConnectionString = txtConnString.Text.Trim();
            var err = DatabaseHelper.TestConnection();
            lblStatus.ForeColor = err == null ? ThemeManager.Success : ThemeManager.Danger;
            lblStatus.Text = err == null ? S.ConnectionSuccess : $"Failed: {err}";
        };
        var connRow = new FormKit.Row(dbCard, FormKit.CardPad, d.Y, FormKit.ControlH);
        connRow.Add(btnTestConn);
        d.Gap(FormKit.ControlH);

        dbCard.Height = d.Y + FormKit.CardPad;
        s.Below(dbCard);

        // ═══════════════════════════════════════════════════════
        //  STATUS
        // ═══════════════════════════════════════════════════════
        lblStatus = new ModernTextLabel
        {
            Font = ThemeManager.Body, ForeColor = ThemeManager.Success, BackColor = Color.Transparent,
            MaximumSize = new Size(cardW, FormKit.CaptionH * 2 + 4),
        };
        FormKit.Right(this, lblStatus, FormKit.PagePad, s.Y, 0);

        RefreshTemplateLists();
    }

    /// <summary>A list box that looks like the text boxes and combos beside it.</summary>
    private static ListBox NewList(int w, int h) => UIFactory.ModernList(w, h);

    private void RefreshTemplateLists()
    {
        lstWordTemplates.Items.Clear();
        lstExcelTemplates.Items.Clear();

        foreach (var f in AppSettings.GetWordTemplates())
            lstWordTemplates.Items.Add(Path.GetFileName(f));

        foreach (var f in AppSettings.GetExcelTemplates())
            lstExcelTemplates.Items.Add(Path.GetFileName(f));
    }

    private void BtnBrowseFolder_Click(object? sender, EventArgs e)
    {
        using var fbd = new FolderBrowserDialog
        {
            Description = "Select template folder",
            InitialDirectory = AppSettings.TemplateFolderPath,
        };
        if (fbd.ShowDialog() == DialogResult.OK)
            txtTemplatePath.Text = fbd.SelectedPath;
    }

    private void BtnGenWord_Click(object? sender, EventArgs e)
    {
        try
        {
            AppSettings.EnsureTemplateFolderExists();
            var path = Path.Combine(AppSettings.TemplateFolderPath, "OrderTemplate.docx");
            TemplateExportService.GenerateWordTemplate(path);
            RefreshTemplateLists();
            lblStatus.ForeColor = ThemeManager.Success;
            lblStatus.Text = $"Word template generated: {path}";
        }
        catch (Exception ex) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = ex.Message; }
    }

    private void BtnGenExcelEmp_Click(object? sender, EventArgs e)
    {
        try
        {
            AppSettings.EnsureTemplateFolderExists();
            var path = Path.Combine(AppSettings.TemplateFolderPath, "EmployeeTemplate.xlsx");
            string[] headers = ["EmployeeNumber", "FirstName", "LastName", "FatherName",
                "NationalCode", "Department", "Position", "Phone", "Email",
                "BankAccount", "CompanyCode", "HireDate", "Education", "AcademicDegree",
                "MilitaryServiceStatus", "MilitaryExemptionType", "MilitaryServiceEndDate", "Status"];
            TemplateExportService.GenerateExcelTemplate(path, headers);
            RefreshTemplateLists();
            lblStatus.ForeColor = ThemeManager.Success;
            lblStatus.Text = $"Employee Excel template generated: {path}";
        }
        catch (Exception ex) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = ex.Message; }
    }

    private void BtnGenExcelTime_Click(object? sender, EventArgs e)
    {
        try
        {
            AppSettings.EnsureTemplateFolderExists();
            var path = Path.Combine(AppSettings.TemplateFolderPath, "TimeRecordTemplate.xlsx");
            string[] headers = ["Employee", "Department", "Type", "Date", "Days", "Notes"];
            TemplateExportService.GenerateExcelTemplate(path, headers);
            RefreshTemplateLists();
            lblStatus.ForeColor = ThemeManager.Success;
            lblStatus.Text = $"Time record Excel template generated: {path}";
        }
        catch (Exception ex) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = ex.Message; }
    }

    private static Panel MakeSection(int w)
        => new() { Size = new Size(w, 10), BackColor = Color.Transparent };
}
