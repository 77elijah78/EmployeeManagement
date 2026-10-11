using ClosedXML.Excel;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Import employees screen — two modes:
///   1. Single employee entry form
///   2. Bulk import from Excel (.xlsx), with a preview that reports duplicates by national code
/// </summary>
public class ImportEmployeesView : UserControl
{
    // Width of the page's content column and of one column of its four-column form. Both are
    // measured from the window and capped at the design measure, so the form narrows with the
    // window instead of being clipped at the left edge.
    private int ContentW => FormKit.ContentWidth(this, FormKit.PagePad, 1040);
    private int ColW => Math.Max(160, Math.Min(220, (ContentW - FormKit.CardPad * 2 - FormKit.ColGap * 3) / 4));

    private readonly MainForm mainForm;

    // Tab state
    private int activeTab = 0; // 0 = single, 1 = excel
    private RoundedButton tabSingle = null!, tabExcel = null!;
    private Panel singlePanel = null!, excelPanel = null!;

    // ── Single form controls ──
    private TextBox txtFirst = null!, txtLast = null!, txtFather = null!, txtNatCode = null!,
                    txtPassport = null!, txtPhone = null!, txtAddress = null!,
                    txtPosition = null!, txtBankAccount = null!, txtCompanyCode = null!;
    private ComboBox cmbDept = null!;
    private TextBox dtpHire = null!, dtpBirth = null!;
    private CheckBox chkActive = null!;
    private ModernTextLabel lblSingleMsg = null!;

    // ── Excel import controls ──
    private ModernTextLabel lblFilePath = null!, lblExcelMsg = null!, lblPreviewCount = null!;
    private DataGridView previewGrid = null!;
    private RoundedButton btnImportAll = null!, btnShowAll = null!;
    private List<Employee> parsedEmployees = [];
    private CheckedListBox clbImportCols = null!;
    private string currentImportPath = "";
    private bool showOnlyDuplicates;
    private readonly HashSet<string> skippedImportFields = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> importCheckFields = [];
    private string importColsKey = "";
    private bool suppressImportColEvents = false;

    private List<ImportValidationService.ImportRow> validatedRows = [];
    private List<ImportValidationService.ImportRow> shownRows = [];
    private Panel gridHost = null!;

    public ImportEmployeesView(MainForm main)
    {
        mainForm = main;
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        AutoScroll = true;

        BuildUI();
        FormKit.WatchRight(this, FormKit.PagePad);
    }

    private void BuildUI()
    {
        var stack = new Stack(this, FormKit.PagePad, FormKit.PagePad);

        stack.Note("افزودن کارمند به‌صورت تکی، یا ورود گروهی از فایل اکسل.", ThemeManager.Small, ThemeManager.TextSecondary);
        stack.Gap(FormKit.RowGapSm);

        // Tabs, then the tab body: both steps named, so the page does not depend on the tab
        // height staying 40px.
        var tabRow = new FormKit.Row(this, FormKit.PagePad, stack.Y, FormKit.ControlH);
        tabSingle = tabRow.Add(NewTab(S.SingleEmployee), 200);
        tabExcel = tabRow.Add(NewTab(S.ImportFromExcel), 200);
        stack.Gap(FormKit.ControlH + FormKit.CardGap);

        singlePanel = NewPanel();
        excelPanel = NewPanel();
        BuildSingleForm(singlePanel);
        BuildExcelPanel(excelPanel);

        // Both tabs share the taller of the two bodies so switching tabs never moves the page.
        int h = Math.Max(singlePanel.Height, excelPanel.Height);
        singlePanel.Height = excelPanel.Height = h;

        FormKit.Right(this, singlePanel, FormKit.PagePad, stack.Y, ContentW);
        FormKit.Right(this, excelPanel, FormKit.PagePad, stack.Y, ContentW);

        // The tab strip was decorative: SwitchTab was called once at startup but nothing was
        // wired to either button, so the Excel entry could never be opened.
        tabSingle.Click += (s, e) => SwitchTab(0);
        tabExcel.Click += (s, e) => SwitchTab(1);
        SwitchTab(0);
    }

    private Panel NewPanel() => new() { Size = new Size(ContentW, 10), BackColor = Color.Transparent };

    private static RoundedButton NewTab(string text) => new()
    {
        Text = text, Size = new Size(200, 36), Font = ThemeManager.SmallBold, Radius = FormKit.Radius,
        BackgroundColor = Color.Transparent, HoverColor = ThemeManager.BackCardHover, TextColor = ThemeManager.TextMuted,
    };

    private static RoundedButton NewSegBtn(string text, int w) => new()
    {
        Text = text, Size = new Size(w, FormKit.InputH), Font = ThemeManager.SmallBold, Radius = FormKit.Radius,
        BackgroundColor = Color.Transparent, HoverColor = ThemeManager.BackCardHover, TextColor = ThemeManager.TextMuted,
    };

    private static void PaintTab(RoundedButton btn, bool active)
    {
        btn.BackgroundColor = active ? ThemeManager.Accent : Color.Transparent;
        btn.HoverColor = active ? ThemeManager.AccentHover : ThemeManager.BackCardHover;
        btn.TextColor = active ? Color.White : ThemeManager.TextMuted;
        btn.Invalidate();
    }

    // ──────────────────── Tab switch ─────────────────────────────
    private void SwitchTab(int tab)
    {
        if (tabSingle is null || tabExcel is null) return;
        activeTab = tab;
        PaintTab(tabSingle, tab == 0);
        PaintTab(tabExcel, tab == 1);
        singlePanel.Visible = tab == 0;
        excelPanel.Visible = tab == 1;
        // The two bodies occupy the same rectangle, so the visible one has to be on top or it
        // is hidden by whichever was added last.
        (tab == 0 ? singlePanel : excelPanel).BringToFront();
    }

    // ═══════════════════════════════════════════════════════════
    //   SINGLE FORM
    // ═══════════════════════════════════════════════════════════
    private void BuildSingleForm(Panel host)
    {
        var s = new Stack(host, FormKit.CardPad, FormKit.CardPad);
        var cols = FormKit.Columns(4, ColW, FormKit.CardPad, FormKit.ColGap);

        s.Title(S.SingleEmployee);

        s.Section(S.SectionIdentity, s.Width);

        // Four fields per row. Written as a sequence of Field calls these came out as a
        // staircase — each one a row lower and a column to the left — because Field always
        // drops to the next row.
        s.BeginFieldRow();
        txtFirst = s.RowField(S.FirstName, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[0], required: true);
        txtLast = s.RowField(S.LastName, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[1], required: true);
        txtFather = s.RowField(S.FatherName, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[2]);
        txtNatCode = s.RowField(S.NationalCode, UIFactory.ModernTextBox(0, 0, ColW, rtl: false), ColW, cols[3], required: true);
        s.EndFieldRow();
        txtNatCode.MaxLength = 10;
        txtNatCode.PlaceholderText = S.PlaceholderNC;

        s.BeginFieldRow();
        txtPhone = s.RowField(S.Phone, UIFactory.ModernTextBox(0, 0, ColW, rtl: false), ColW, cols[0]);
        txtBankAccount = s.RowField(S.BankAccount, UIFactory.ModernTextBox(0, 0, ColW, rtl: false), ColW, cols[1]);
        dtpBirth = s.RowField(S.BirthDate, UIFactory.ShamsiDateBox(0, 0, ColW, new DateTime(1990, 1, 1)), ColW, cols[2]);
        txtPassport = s.RowField(S.Passport, UIFactory.ModernTextBox(0, 0, ColW, rtl: false), ColW, cols[3]);
        s.EndFieldRow();
        txtPhone.MaxLength = 20;
        txtPhone.PlaceholderText = S.PlaceholderPhone;
        txtBankAccount.MaxLength = 24;
        txtBankAccount.PlaceholderText = S.PlaceholderBank;
        txtPassport.MaxLength = 30;

        s.Section(S.SectionEmployment, s.Width);

        s.BeginFieldRow();
        cmbDept = s.RowField(S.Department, UIFactory.ModernCombo(0, 0, ColW), ColW, cols[0], required: true);
        txtPosition = s.RowField(S.Position, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[1]);
        txtCompanyCode = s.RowField(S.CompanyCode, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[2]);
        dtpHire = s.RowField(S.HireDate, UIFactory.ShamsiDateBox(0, 0, ColW), ColW, cols[3]);
        s.EndFieldRow();
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDept.Items.Add(d.Name); } catch { }
        if (cmbDept.Items.Count > 0) cmbDept.SelectedIndex = 0;

        int full = ColW * 4 + FormKit.ColGap * 3;
        txtAddress = s.Field(S.Address, UIFactory.ModernTextBox(0, 0, full), full);
        txtAddress.PlaceholderText = S.PlaceholderAddress;

        chkActive = new CheckBox
        {
            Text = S.Active, Checked = true, Font = ThemeManager.Body, AutoSize = true,
            ForeColor = ThemeManager.TextSecondary, BackColor = Color.Transparent, RightToLeft = RightToLeft.Yes,
        };
        s.Add(chkActive, gap: 16);

        lblSingleMsg = Message(host, FormKit.CardPad, s.Y, 480);
        s.Gap(FormKit.CardGap + FormKit.RowGapSm);

        var btnAdd = UIFactory.AccentButton(S.AddToSystem, 0, 0, 180, FormKit.ControlH);
        btnAdd.Click += BtnAddSingle_Click;
        var btnClear = UIFactory.GhostButton(S.Clear, 0, 0, 110, FormKit.ControlH);
        btnClear.Click += (s2, e) => ClearSingleForm();
        var btnTpl = UIFactory.GhostButton(S.DownloadTemplate, 0, 0, 180, FormKit.ControlH);
        btnTpl.Click += BtnDownloadTemplate_Click;

        var btnRow = new FormKit.Row(host, FormKit.CardPad, s.Y, FormKit.ControlH);
        btnRow.Add(btnAdd);
        btnRow.Add(btnClear);
        btnRow.Add(btnTpl);
        s.Gap(FormKit.ControlH);

        host.Height = s.Y + FormKit.CardPad;
    }

    /// <summary>A status line under a toolbar: up to two lines, ellipsised, never overlapping the buttons.</summary>
    private static ModernTextLabel Message(Control host, int margin, int top, int width)
    {
        var lbl = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = ThemeManager.Success, BackColor = Color.Transparent,
            MaximumSize = new Size(width, FormKit.CaptionH * 2 + 4),
        };
        FormKit.Right(host, lbl, margin, top);
        return lbl;
    }

    private void BtnAddSingle_Click(object? sender, EventArgs e)
    {
        lblSingleMsg.Text = ""; lblSingleMsg.ForeColor = ThemeManager.Success;
        if (string.IsNullOrWhiteSpace(txtFirst.Text)) { Fail(S.FirstNameRequired); txtFirst.Focus(); return; }
        if (string.IsNullOrWhiteSpace(txtLast.Text)) { Fail(S.LastNameRequired); txtLast.Focus(); return; }
        if (cmbDept.SelectedItem == null) { Fail(S.SelectDepartment); return; }

        var nc = ImportValidationService.NormalizeNationalCode(txtNatCode.Text);
        if (nc.Length != 10) { Fail(S.NC10Digits); txtNatCode.Focus(); return; }

        // National code is the app's only duplicate key — checked before anything is written.
        var existing = EmployeeService.FindByNationalCode(nc);
        if (existing != null) { Fail($"{S.DuplicateInSystem}: {existing.FullName}"); txtNatCode.Focus(); return; }

        string[] colors = ["#4A8CDC", "#8A64DC", "#38B464", "#DC8C32", "#C8508C", "#32BED2"];
        var emp = new Employee
        {
            FirstName = txtFirst.Text.Trim(), LastName = txtLast.Text.Trim(),
            FatherName = txtFather.Text.Trim(), NationalCode = nc,
            PassportNumber = txtPassport.Text.Trim(), BirthDate = UIFactory.GetShamsiDate(dtpBirth),
            Phone = txtPhone.Text.Trim(), BankAccount = txtBankAccount.Text.Trim(),
            Department = cmbDept.Text, Position = txtPosition.Text.Trim(),
            CompanyCode = txtCompanyCode.Text.Trim(), Address = txtAddress.Text.Trim(),
            HireDate = UIFactory.GetShamsiDate(dtpHire), IsActive = chkActive.Checked,
            AvatarColor = colors[Random.Shared.Next(colors.Length)],
        };

        try
        {
            EmployeeService.Create(emp);
            lblSingleMsg.Text = $"{S.ImportComplete}: {emp.FullName}";
            mainForm.RefreshEmployees();
            ClearSingleForm();
        }
        catch (Exception ex) { Fail($"{S.Error}: {ex.Message}"); }
    }

    private void Fail(string message)
    {
        lblSingleMsg.ForeColor = ThemeManager.Danger;
        lblSingleMsg.Text = message;
    }

    private void ClearSingleForm()
    {
        txtFirst.Clear(); txtLast.Clear(); txtFather.Clear(); txtNatCode.Clear();
        txtPassport.Clear(); txtPhone.Clear(); txtBankAccount.Clear();
        txtPosition.Clear(); txtCompanyCode.Clear(); txtAddress.Clear();
        if (cmbDept.Items.Count > 0) cmbDept.SelectedIndex = 0;
        dtpHire.Text = ShamsiDate.ToShamsi(DateTime.Now); dtpHire.Tag = DateTime.Now;
        dtpBirth.Text = ShamsiDate.ToShamsi(new DateTime(1990, 1, 1)); dtpBirth.Tag = new DateTime(1990, 1, 1);
        chkActive.Checked = true;
    }

    // ═══════════════════════════════════════════════════════════
    //   EXCEL IMPORT
    // ═══════════════════════════════════════════════════════════
    private void BuildExcelPanel(Panel host)
    {
        var s = new Stack(host, FormKit.CardPad, 16);

        s.Title(S.ImportFromExcel);
        s.Note("فایل ‎.xlsx را انتخاب کنید؛ ردیف اول باید سرستون‌ها باشد. تکراری‌ها فقط بر اساس «کد ملی» شناسایی می‌شوند.", lines: 2);

        // ── File ──
        s.Section(S.BrowseFile, s.Width);
        int yFile = s.Y;

        var btnBrowse = UIFactory.AccentButton(S.BrowseFile, 0, 0, 150, FormKit.InputH);
        btnBrowse.Click += BtnBrowseExcel_Click;
        var btnTemplate = UIFactory.GhostButton(S.DownloadTemplate, 0, 0, 170, FormKit.InputH);
        btnTemplate.Click += BtnDownloadTemplate_Click;

        var fileRow = new FormKit.Row(host, FormKit.CardPad, yFile, FormKit.InputH);
        fileRow.Add(btnBrowse);
        fileRow.Add(btnTemplate);

        int pathMargin = FormKit.CardPad + btnBrowse.Width + FormKit.ItemGap + btnTemplate.Width + FormKit.ItemGap;
        lblFilePath = RightAligned(host, S.NoFileSelected, ThemeManager.Small, ThemeManager.TextMuted,
            pathMargin, yFile, FormKit.InputH, s.Width - pathMargin - 120);
        lblFilePath.RightToLeft = RightToLeft.No;
        lblFilePath.AutoEllipsis = true;

        s.At(yFile + FormKit.InputH + FormKit.RowGap);

        // ── Column picker ──
        s.Section(S.ImportPickColumns, s.Width);
        int yCols = s.Y;
        var lblCols = FormKit.Caption(S.ImportPickColumns);
        FormKit.Right(host, lblCols, FormKit.CardPad, yCols);
        int yList = yCols + lblCols.Height + FormKit.LabelGap;

clbImportCols = new CheckedListBox
        {
            Size = new Size(560, 150),
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            RightToLeft = RightToLeft.Yes, CheckOnClick = true,
        };
        clbImportCols.ItemCheck += ClbImportCols_ItemCheck;
        FormKit.Right(host, clbImportCols, FormKit.CardPad, yList, 560);

        var btnColsAll = UIFactory.GhostButton(S.SelectAll, 0, 0, 150, 32);
        btnColsAll.Click += (s2, e) => SetAllImportCols(true);
        int colsBtnMargin = FormKit.CardPad + 560 + FormKit.ColGap;
        var colsRow = new FormKit.Row(host, colsBtnMargin, yList + 150 - 32, 32);
        colsRow.Add(btnColsAll);

        s.At(yList + 150 + FormKit.RowGap);

        // ── Preview ──
        s.Section(S.Preview, s.Width);
        int yPreview = s.Y;

        btnShowAll = NewSegBtn(S.ShowAllRows, 170);
        btnShowAll.Click += (s2, e) => { showOnlyDuplicates = false; RenderPreview(); };

        var segRow = new FormKit.Row(host, FormKit.CardPad, yPreview, FormKit.InputH);
        segRow.Add(btnShowAll, 170);

        lblPreviewCount = FormKit.Note("", ThemeManager.SmallBold, ThemeManager.TextSecondary);
        FormKit.Right(host, lblPreviewCount, FormKit.CardPad + 220 + FormKit.ItemGap + 170 + FormKit.ItemGap,
            yPreview + (FormKit.InputH - lblPreviewCount.Height) / 2);

        // The grid fills the space between the preview header and the import row, so every column is
        // legible at any window height and the bottom of the card never has a floating strip of
        // empty panel. The host is anchored top and bottom; the grid inside it is Fill.
        int yGrid = yPreview + FormKit.InputH + FormKit.RowGap;
        gridHost = new Panel
        {
            Dock = DockStyle.Fill, BackColor = ThemeManager.BackCard,
            MinimumSize = new Size(0, 180),
        };
        gridHost.Paint += (s2, e) =>
        {
            using var pen = new Pen(ThemeManager.Border, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, gridHost.Width - 1, gridHost.Height - 1);
        };
        host.Controls.Add(gridHost);
        FormKit.Right(host, gridHost, FormKit.CardPad, yGrid, s.Width);
        gridHost.Resize += (s2, e) => { if (previewGrid != null) previewGrid.Size = new Size(gridHost.Width - 2, gridHost.Height - 2); };

        previewGrid = UIFactory.ModernGrid();
        previewGrid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "Row",        HeaderText = S.RowNum,       FillWeight = 4  },
            new DataGridViewTextBoxColumn { Name = "FirstName",  HeaderText = S.FirstName,    FillWeight = 8  },
            new DataGridViewTextBoxColumn { Name = "LastName",   HeaderText = S.LastName,     FillWeight = 8  },
            new DataGridViewTextBoxColumn { Name = "FatherName", HeaderText = S.FatherName,   FillWeight = 8  },
            new DataGridViewTextBoxColumn { Name = "NatCode",    HeaderText = S.NationalCode, FillWeight = 8  },
            new DataGridViewTextBoxColumn { Name = "Passport",   HeaderText = S.Passport,     FillWeight = 7  },
            new DataGridViewTextBoxColumn { Name = "BirthDate",  HeaderText = S.BirthDate,    FillWeight = 7  },
            new DataGridViewTextBoxColumn { Name = "Phone",      HeaderText = S.Phone,        FillWeight = 7  },
            new DataGridViewTextBoxColumn { Name = "BankAccount",HeaderText = S.BankAccount,  FillWeight = 7  },
            new DataGridViewTextBoxColumn { Name = "Position",   HeaderText = S.Position,     FillWeight = 7  },
            new DataGridViewTextBoxColumn { Name = "HireDate",   HeaderText = S.HireDate,     FillWeight = 7  },
            new DataGridViewTextBoxColumn { Name = "Address",    HeaderText = S.Address,      FillWeight = 8  },
            new DataGridViewTextBoxColumn { Name = "Status",     HeaderText = S.Status,       FillWeight = 7  },
            new DataGridViewTextBoxColumn { Name = "Errors",     HeaderText = S.ErrorColumn,  FillWeight = 18 },
        ]);
        previewGrid.CellFormatting += PreviewGrid_CellFormatting;
        gridHost.Controls.Add(previewGrid);

        // ── Import ──
        btnImportAll = UIFactory.SuccessButton(S.ImportOnlyValid, 0, 0, 250, FormKit.ControlH);
        btnImportAll.Enabled = false;
        btnImportAll.Click += BtnImportAll_Click;
        // The import row sits under the grid and the grid fills the space above it, so the card
        // grows with the window instead of clipping the preview or leaving a floating strip of
        // empty panel at the bottom.
        int importBandH = FormKit.ControlH + FormKit.CaptionH + FormKit.ItemGap;
        var importRow = new FormKit.Row(host, FormKit.CardPad, 0, FormKit.ControlH);
        importRow.Add(btnImportAll);
        btnImportAll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnImportAll.Location = new Point(Math.Max(0, host.Width - FormKit.CardPad - btnImportAll.Width),
            host.Height - importBandH - FormKit.ControlH);

        lblExcelMsg = new ModernTextLabel
        {
            Font = ThemeManager.Body, ForeColor = ThemeManager.Success, BackColor = Color.Transparent,
            MaximumSize = new Size(host.Width - FormKit.CardPad - btnImportAll.Width - FormKit.ItemGap - FormKit.CardPad, FormKit.CaptionH * 4 + 4),
        };
        lblExcelMsg.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        lblExcelMsg.Location = new Point(Math.Max(0, host.Width - FormKit.CardPad - lblExcelMsg.Width),
            host.Height - importBandH + (FormKit.ControlH - FormKit.CaptionH) / 2);

        host.Height = s.Y + FormKit.CardPad;
    }

    /// <summary>A label pinned to the right edge of a band, vertically centred in it, ellipsised.</summary>
    private static ModernTextLabel RightAligned(Control host, string text, Font font, Color color,
        int margin, int top, int bandHeight, int maxWidth)
    {
        var lbl = new ModernTextLabel
        {
            Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        var sz = TextLayout.MeasureOneLine(text, font);
        int w = Math.Max(Math.Min(maxWidth, Math.Max(80, sz.Width + 4)), 80);
        FormKit.Right(host, lbl, margin, top + (bandHeight - FormKit.CaptionH) / 2, w);
        return lbl;
    }

    /// <summary>
    /// Row tint and status colour by outcome: a duplicate row warns, a row that failed
    /// validation errors, and the national code of a duplicate is highlighted too — the grid
    /// is the report, not just a list of values.
    /// </summary>
    private void PreviewGrid_CellFormatting(object? s, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= shownRows.Count) return;
        var row = shownRows[e.RowIndex];
        string col = previewGrid.Columns[e.ColumnIndex].Name;

        e.CellStyle!.BackColor = row.IsDuplicate ? ThemeManager.BackWarn
                              : row.IsValid ? ThemeManager.BackMedium
                              : ThemeManager.BackError;
        e.CellStyle.SelectionBackColor = row.IsDuplicate ? ThemeManager.Warning : ThemeManager.Accent;

        if (col == "Status")
        {
            e.CellStyle.ForeColor = row.IsDuplicate ? ThemeManager.Warning
                                  : row.IsValid ? ThemeManager.Success
                                  : ThemeManager.Danger;
            e.CellStyle.Font = ThemeManager.SmallBold;
        }
        else if (col == "NatCode" && row.IsDuplicate)
        {
            e.CellStyle.ForeColor = ThemeManager.Warning;
            e.CellStyle.Font = ThemeManager.SmallBold;
        }
        else if (col == "Errors")
        {
            e.CellStyle.ForeColor = row.IsDuplicate || !row.IsValid ? ThemeManager.Danger : ThemeManager.TextMuted;
        }
    }

    private void BtnBrowseExcel_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog
        {
            Title = S.BrowseFile,
            Filter = "Excel Files (*.xlsx)|*.xlsx",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };

        if (ofd.ShowDialog() != DialogResult.OK) return;

        lblFilePath.Text = ofd.FileName;
        lblFilePath.ForeColor = ThemeManager.TextSecondary;
        lblExcelMsg.Text = "";
        currentImportPath = ofd.FileName;
        skippedImportFields.Clear();
        importColsKey = "";
        ParseExcelFile(ofd.FileName);
    }

    /// <summary>Rows the grid is currently showing — all of them, or only the duplicates.</summary>
    private void UpdateShownRows() => shownRows = showOnlyDuplicates ? validatedRows.Where(r => r.IsDuplicate).ToList() : validatedRows;

    /// <summary>Map Persian/placeholder headers to English field names.</summary>
    private static string NormalizeHeader(string h)
    {
        h = h.Trim();
        if (h.StartsWith("{") && h.EndsWith("}")) h = h[1..^1]; // Remove { }
        return h switch
        {
            S.FirstName or "نام" => "FirstName",
            S.LastName or "نام خانوادگی" => "LastName",
            S.FatherName or "نام پدر" => "FatherName",
            S.NationalCode or "کد ملی" => "NationalCode",
            S.Passport or "شماره شناسنامه" or "شماره گذرنامه" => "PassportNumber",
            S.BirthDate or "تاریخ تولد" => "BirthDate",
            S.Phone or "تلفن" or "تلفن همراه" => "Phone",
            S.Department or "دپارتمان" => "Department",
            S.Position or "سمت" => "Position",
            S.CompanyCode or "کد شرکت" => "CompanyCode",
            S.BankAccount or "شماره حساب بانکی" or "شماره بانکی" => "BankAccount",
            S.HireDate or "تاریخ استخدام" => "HireDate",
            S.ExitDate or "تاریخ خروج" => "ExitDate",
            S.Address or "آدرس" => "Address",
            S.EmpNumber or "شماره پرسنلی" => "EmployeeNumber",
            S.Status or "وضعیت" => "IsActive",
            S.RowNum or "ردیف" => "Row",
            _ => h, // keep as-is (already English)
        };
    }

    private void ParseExcelFile(string filePath)
    {
        parsedEmployees.Clear();
        validatedRows.Clear();
        shownRows.Clear();
        previewGrid.Rows.Clear();

        try
        {
            using var workbook = new XLWorkbook(filePath);
            var ws = workbook.Worksheets.First();
            int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;

            // Detect headers: Row 1 first, Row 2 fallback for {placeholders}
            var detected = new List<(string Raw, string Field, int Col)>();
            int dataStartRow = 2;
            for (int c = 1; c <= lastCol; c++)
            {
                var raw = ws.Cell(1, c).GetString().Trim();
                if (!string.IsNullOrEmpty(raw))
                    detected.Add((raw, NormalizeHeader(raw), c));
            }
            if (!detected.Any(d => d.Field is "FirstName" or "LastName"))
            {
                detected.Clear();
                for (int c = 1; c <= lastCol; c++)
                {
                    var raw = ws.Cell(2, c).GetString().Trim();
                    if (!string.IsNullOrEmpty(raw))
                        detected.Add((raw, NormalizeHeader(raw), c));
                }
                dataStartRow = 3;
            }
            if (!detected.Any(d => d.Field is "FirstName" or "LastName"))
            { lblExcelMsg.ForeColor = ThemeManager.Danger; lblExcelMsg.Text = S.FirstNameRequired; return; }

            // Graphical column picker
            RefreshImportColChecklist(detected);

            // Build column map minus user-skipped columns
            var colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var (raw, field, col) in detected)
                if (!skippedImportFields.Contains(field))
                    colMap[field] = col;

            if (!colMap.ContainsKey("FirstName") && !colMap.ContainsKey("LastName"))
            {
                lblExcelMsg.ForeColor = ThemeManager.Danger; lblExcelMsg.Text = S.ImportNeedNameCols;
                parsedEmployees.Clear(); validatedRows.Clear(); shownRows.Clear(); previewGrid.Rows.Clear();
                lblPreviewCount.Text = ""; btnImportAll.Enabled = false;
                return;
            }

            int lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
            string[] avatarCols = ["#4A8CDC", "#8A64DC", "#38B464", "#DC8C32", "#C8508C", "#32BED2"];

            for (int r = dataStartRow; r <= lastRow; r++)
            {
                var row = ws.Row(r);
                string Get(string key) { if (!colMap.TryGetValue(key, out int c)) return ""; var cell = row.Cell(c); try { return cell.DataType == XLDataType.DateTime ? cell.GetDateTime().ToString("yyyy-MM-dd") : cell.GetString().Trim(); } catch { return cell.GetString().Trim(); } }

                var fn = Get("FirstName"); var ln = Get("LastName");
                if (string.IsNullOrWhiteSpace(fn) && string.IsNullOrWhiteSpace(ln)) continue;

                var emp = new Employee
                {
                    FirstName = fn, LastName = ln, FatherName = Get("FatherName"),
                    NationalCode = Get("NationalCode"), PassportNumber = Get("PassportNumber"),
                    Phone = Get("Phone"), Department = Get("Department"), Position = Get("Position"),
                    BankAccount = Get("BankAccount"), CompanyCode = Get("CompanyCode"), Address = Get("Address"),
                    AvatarColor = avatarCols[Random.Shared.Next(avatarCols.Length)],
                };
                if (DateTime.TryParse(Get("BirthDate"), out var bd)) emp.BirthDate = bd; else emp.BirthDate = new DateTime(1990, 1, 1);
                if (DateTime.TryParse(Get("HireDate"), out var hd)) emp.HireDate = hd; else emp.HireDate = DateTime.Today;
                var ia = Get("IsActive"); emp.IsActive = string.IsNullOrWhiteSpace(ia) || ia is "1" or "true" or "True" or "yes" or "Yes";

                parsedEmployees.Add(emp);
            }

            // Validate every row, including duplicates by national code only
            validatedRows = ImportValidationService.ValidateForImport(parsedEmployees, startRowNum: dataStartRow);
            RenderPreview();
        }
        catch (Exception ex) { lblExcelMsg.ForeColor = ThemeManager.Danger; lblExcelMsg.Text = $"Parse error: {ex.Message}"; }
    }

    /// <summary>
    /// Fills the preview and the counts. Duplicates are a first-class outcome: their own row
    /// tint, their own status word, their own count, and they are never imported.
    /// </summary>
    private void RenderPreview()
    {
        previewGrid.SuspendLayout();
        previewGrid.Rows.Clear();

        int duplicates = validatedRows.Count(r => r.IsDuplicate);
        int invalid = validatedRows.Count(r => !r.IsDuplicate && !r.IsValid);
        int valid = validatedRows.Count(r => r.IsValid);

        UpdateShownRows();
        foreach (var vr in shownRows)
        {
            var emp = vr.Employee;
            string status = vr.IsDuplicate ? S.RowDuplicate : vr.IsValid ? S.RowValid : S.RowInvalid;

            string note = vr.DuplicateReason != null
                ? (vr.DuplicateOfRow.HasValue ? $"{vr.DuplicateReason} — {S.RowNum} {vr.DuplicateOfRow}" : vr.DuplicateReason)
                : vr.ErrorSummary;

            previewGrid.Rows.Add(vr.RowNumber, emp.FirstName, emp.LastName, emp.FatherName,
                ImportValidationService.NormalizeNationalCode(emp.NationalCode),
                emp.PassportNumber, ShamsiDate.ToShamsi(emp.BirthDate), emp.Phone,
                emp.BankAccount, emp.Position,
                ShamsiDate.ToShamsi(emp.HireDate), emp.Address,
                status, note);
        }
        previewGrid.ResumeLayout();
        previewGrid.ClearSelection();

lblPreviewCount.Text = $"{S.ValidRows}: {valid}   ·   {S.InvalidRows}: {invalid}   ·   {S.DuplicateRows}: {duplicates}";
        lblPreviewCountmodules

        PaintTab(btnShowAll, true);

        btnImportAll.Enabled = valid > 0;
        btnImportAll.Text = $"{S.ImportOnlyValid} ({valid})";

        if (duplicates > 0)
        {
            lblExcelMsgmodules
            lblExcelMsg.Text = $"{duplicates} {S.DuplicateRows} ({S.DuplicateByNC}) — {S.ImportOnlyValid}";
        }
        else if (invalid > 0)
        {
            lblExcelMsg.ForeColor = ThemeManager.Danger;
            lblExcelMsg.Text = $"{invalid} {S.InvalidRows} — {S.ErrorColumn}";
        }
        else
        {
            lblExcelMsg.ForeColor = ThemeManager.Success;
            lblExcelMsg.Text = $"{valid} {S.RowValid}";
        }
    }

    // ─── Graphical column picker ─────────────────────────────
    private void RefreshImportColChecklist(List<(string Raw, string Field, int Col)> detected)
    {
        string key = string.Join("|", detected.Select(d => d.Raw + "=" + d.Field));
        if (key == importColsKey) return; // same headers — keep check states
        importColsKey = key;

        suppressImportColEvents = true;
        try
        {
            clbImportCols.Items.Clear();
            importCheckFields.Clear();
            foreach (var (raw, field, _) in detected)
            {
                importCheckFields.Add(field);
                string label = ImportFieldLabel(field);
                string item = raw == label || raw == field ? label : $"{raw}  →  {label}";
                clbImportCols.Items.Add(item, !skippedImportFields.Contains(field));
            }
        }
        finally { suppressImportColEvents = false; }
    }

    private void ClbImportCols_ItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (suppressImportColEvents || currentImportPath == "") return;
        if (e.Index < 0 || e.Index >= importCheckFields.Count) return;
        int idx = e.Index;
        string field = importCheckFields[idx];
        BeginInvoke(() =>
        {
            if (clbImportCols.GetItemChecked(idx)) skippedImportFields.Remove(field);
            else skippedImportFields.Add(field);
            ParseExcelFile(currentImportPath);
        });
    }

    private void SetAllImportCols(bool check)
    {
        if (currentImportPath == "" || importCheckFields.Count == 0) return;
        suppressImportColEvents = true;
        try
        {
            for (int i = 0; i < clbImportCols.Items.Count; i++)
                clbImportCols.SetItemChecked(i, check);
            skippedImportFields.Clear();
            if (!check)
                foreach (var f in importCheckFields)
                    skippedImportFields.Add(f);
        }
        finally { suppressImportColEvents = false; }
        ParseExcelFile(currentImportPath);
    }

    private static string ImportFieldLabel(string field) => field switch
    {
        "FirstName" => S.FirstName, "LastName" => S.LastName, "FatherName" => S.FatherName,
        "NationalCode" => S.NationalCode, "PassportNumber" or "Passport" => S.Passport,
        "BirthDate" => S.BirthDate, "Phone" => S.Phone, "Department" => S.Department,
        "Position" => S.Position, "CompanyCode" => S.CompanyCode, "BankAccount" => S.BankAccount,
        "HireDate" => S.HireDate, "ExitDate" => S.ExitDate, "Address" => S.Address,
        "EmployeeNumber" => S.EmpNumber, "IsActive" => S.Status, "Row" => S.RowNum,
        _ => field,
    };

    private void BtnImportAll_Click(object? sender, EventArgs e)
    {
        int imported = 0, skipped = 0, dupes = 0;

        foreach (var row in validatedRows)
        {
            if (row.IsDuplicate) { dupes++; continue; }
            if (!row.IsValid) { skipped++; continue; }
            try { EmployeeService.Create(row.Employee); imported++; }
            catch { skipped++; }
        }

        lblExcelMsg.ForeColor = ThemeManager.Success;
        lblExcelMsg.Text = $"{S.ImportComplete}: {imported} — {skipped} {S.InvalidRows}" + (dupes > 0 ? $" — {dupes} {S.DuplicateRows}" : "");
        mainForm.RefreshEmployees();

        // Re-reading the file reports the rows just written as duplicates of the system.
        if (currentImportPath != "") ParseExcelFile(currentImportPath);
    }

    private void BtnDownloadTemplate_Click(object? sender, EventArgs e)
    {
        using var sfd = new SaveFileDialog
        {
            Title = S.DownloadTemplate,
            Filter = "Excel Files (*.xlsx)|*.xlsx",
            FileName = "EmployeeImportTemplate.xlsx",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };

        if (sfd.ShowDialog() != DialogResult.OK) return;

        try
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Employees");

            string[] headers = ["FirstName", "LastName", "FatherName", "NationalCode", "Phone",
                               "Department", "Position", "CompanyCode", "BankAccount", "HireDate"];
            for (int i = 0; i < headers.Length; i++)
            {
                ws.Cell(1, i + 1).Value = headers[i];
                ws.Cell(1, i + 1).Style.Font.Bold = true;
                ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.FromArgb(79, 107, 237);
                ws.Cell(1, i + 1).Style.Font.FontColor = XLColor.White;
            }

            ws.Cell(2, 1).Value = "علی";
            ws.Cell(2, 2).Value = "رضایی";
            ws.Cell(2, 3).Value = "محمد";
            ws.Cell(2, 4).Value = "0012345678";
            ws.Cell(2, 5).Value = "09123456789";
            ws.Cell(2, 6).Value = "Engineering";
            ws.Cell(2, 7).Value = "Software Engineer";
            ws.Cell(2, 8).Value = "N1001";
            ws.Cell(2, 9).Value = "000000000000000000000000";
            ws.Cell(2, 10).Value = DateTime.Now.ToString("yyyy-MM-dd");

            ws.Columns().AdjustToContents();
            workbook.SaveAs(sfd.FileName);

            var lbl = activeTab == 0 ? lblSingleMsg : lblExcelMsg;
            lbl.ForeColor = ThemeManager.Success;
            lbl.Text = $"{S.TemplateSaved}: {Path.GetFileName(sfd.FileName)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save template: {ex.Message}", S.Error,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
