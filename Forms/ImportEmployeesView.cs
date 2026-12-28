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
    // Width of the page's content column and of one column of its four-column form. The preview
    // uses all available page width while the form columns retain a readable maximum width.
    private int ContentW => FormKit.FullContentWidth(this, FormKit.PagePad, 1040);
    private int ColW => Math.Max(160, Math.Min(220, (ContentW - FormKit.CardPad * 2 - FormKit.ColGap * 3) / 4));

    private readonly MainForm mainForm;

    // Tab state
    private int activeTab = 0; // 0 = single, 1 = excel
    private RoundedButton tabSingle = null!, tabExcel = null!;
    private Panel singlePanel = null!, excelPanel = null!;

    // ── Single form controls ──
    private ModernInput txtFirst = null!, txtLast = null!, txtFather = null!, txtNatCode = null!,
                    txtPassport = null!, txtPhone = null!, txtAddress = null!, txtPosition = null!,
                    txtBankAccount = null!, txtCompanyCode = null!, txtEducation = null!,
                    txtAcademicDegree = null!, txtMilitaryExemption = null!;
    private ComboBox cmbDept = null!, cmbMilitaryStatus = null!;
    private ModernInput dtpHire = null!, dtpBirth = null!, dtpMilitaryEnd = null!;
    private CheckBox chkActive = null!;
    private ModernTextLabel lblSingleMsg = null!;

    // ── Excel import controls ──
    // The tab is three bands: the picker on top, the preview grid in the middle, the import row
    // at the bottom. They are docked, because their positions depend on a width the panel only
    // has once it is on screen.
    private Panel excelTop = null!, importBand = null!;
    private ModernTextLabel lblFilePath = null!, lblExcelMsg = null!, lblPreviewCount = null!;
    private DataGridView previewGrid = null!;
    private RoundedButton btnImportAll = null!, btnShowAll = null!, btnShowDupes = null!;
    private CheckBox chkUpdateDuplicates = null!;
    private RoundedButton btnColsAll = null!, btnColsNone = null!;
    private List<EmployeeImportCandidate> parsedEmployees = [];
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
    private HashSet<string>? selectedImportSheets;
    private bool chooseSheetsOnNextParse;

    public ImportEmployeesView(MainForm main)
    {
        mainForm = main;
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        AutoScroll = true;

        BuildUI();
        // Departments created by this very import (sheet names) — or anywhere else —
        // refresh the single-entry department list without reopening the app.
        DepartmentService.DepartmentsChanged += () =>
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(RefreshSingleDepartments));
            else RefreshSingleDepartments();
        };
        FormKit.WatchRight(this, FormKit.PagePad);
    }

    /// <summary>Rebuilds the single-entry form's department combo, keeping the selection.</summary>
    public void RefreshSingleDepartments()
    {
        if (cmbDept is null) return;
        string selected = cmbDept.Text;
        cmbDept.Items.Clear();
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDept.Items.Add(d.Name); } catch { }
        int index = cmbDept.Items.IndexOf(selected);
        if (index >= 0) cmbDept.SelectedIndex = index;
        else if (cmbDept.Items.Count > 0) cmbDept.SelectedIndex = 0;
    }

    private void BuildUI()
    {
        var stack = new Stack(this, FormKit.PagePad, FormKit.PagePad);

        stack.Note(S.ImportPageNote, ThemeManager.Small, ThemeManager.TextSecondary);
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

        // Each body keeps the height its own content needs, and the Excel body then grows into
        // whatever the page has left below the tabs. Sharing one height between the two — which
        // this did — left the single-entry form standing in a strip of empty page as tall as the
        // preview grid, and pinned the grid to a card height chosen at build time.
        bodyTop = stack.Y;
        singleBodyH = singlePanel.Height;
        excelBodyH = excelPanel.Height;

        FormKit.Right(this, singlePanel, FormKit.PagePad, stack.Y, ContentW);
        FormKit.Right(this, excelPanel, FormKit.PagePad, stack.Y, ContentW);
        Resize += (s, e) => FitBodies();
        FitBodies();

        // The tab strip was decorative: SwitchTab was called once at startup but nothing was
        // wired to either button, so the Excel entry could never be opened.
        tabSingle.Click += (s, e) => SwitchTab(0);
        tabExcel.Click += (s, e) => SwitchTab(1);
        SwitchTab(0);
    }

    /// <summary>
    /// A tab body uses the page surface explicitly. It keeps its contents and the tab transition
    /// visually stable even while the container is being resized or switched.
    /// </summary>
    private Panel NewPanel() => new() { Size = new Size(ContentW, 10), BackColor = ThemeManager.BackDark };

    // Where the tab bodies start and how tall each one needs to be; see <see cref="FitBodies"/>.
    private int bodyTop, singleBodyH, excelBodyH;

    /// <summary>
    /// Height of the tab bodies. The Excel body takes the room between the tabs and the bottom of
    /// the page, never less than its own rows need, so the preview grid follows the window instead
    /// of the page scrolling to reach it. The clamp keeps that stable: once the window is short
    /// enough for the page's own scrollbar, the body stays at its natural height rather than
    /// shrinking against the narrower client area and asking for the scrollbar again.
    /// </summary>
    private void FitBodies()
    {
        if (singlePanel is null || excelPanel is null) return;

        int width = FormKit.FullContentWidth(this, FormKit.PagePad, 1040);
        int left = Math.Max(0, ClientSize.Width - FormKit.PagePad - width);
        singlePanel.Width = width;
        singlePanel.Left = left;
        excelPanel.Width = width;
        excelPanel.Left = left;

        singlePanel.Height = singleBodyH;
        excelPanel.Height = Math.Max(excelBodyH, ClientSize.Height - bodyTop - FormKit.PagePad);
    }

    private static RoundedButton NewTab(string text) => NewTabButton(text, 200, 36);

    private static RoundedButton NewSegBtn(string text, int w) => NewTabButton(text, w, FormKit.InputH);

    private static RoundedButton NewTabButton(string text, int width, int height) => new()
    {
        Text = text, Size = new Size(width, height), Font = ThemeManager.SmallBold, Radius = FormKit.Radius,
        BackgroundColor = Color.Transparent, HoverColor = ThemeManager.ButtonSecondaryHover,
        PressedColor = ThemeManager.ButtonSecondaryPressed, TextColor = ThemeManager.TextMuted,
        BorderColor = ThemeManager.InputBorder,
        HoverBorderColor = ThemeManager.ButtonSecondaryHoverBorder,
        PressedBorderColor = ThemeManager.ButtonSecondaryPressedBorder,
        FocusBorderColor = ThemeManager.InputFocusBorder,
    };

    private static void PaintTab(RoundedButton btn, bool active)
    {
        // Match selected fill and outline so every rounded edge stays crisp at normal and high DPI.
        btn.BackgroundColor = active ? ThemeManager.Accent : Color.Transparent;
        btn.HoverColor = active ? ThemeManager.AccentHover : ThemeManager.ButtonSecondaryHover;
        btn.PressedColor = active ? ThemeManager.AccentDeep : ThemeManager.ButtonSecondaryPressed;
        btn.TextColor = active ? Color.White : ThemeManager.TextMuted;
        btn.BorderColor = active ? ThemeManager.AccentDeep : ThemeManager.InputBorder;
        btn.HoverBorderColor = active ? ThemeManager.AccentDeep : ThemeManager.ButtonSecondaryHoverBorder;
        btn.PressedBorderColor = active ? ThemeManager.AccentDeep : ThemeManager.ButtonSecondaryPressedBorder;
        btn.FocusBorderColor = ThemeManager.InputFocusBorder;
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
        txtCompanyCode = s.RowField(S.CompanyCode, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[2], required: true);
        dtpHire = s.RowField(S.HireDate, UIFactory.OptionalShamsiDateBox(0, 0, ColW), ColW, cols[3]);
        s.EndFieldRow();
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDept.Items.Add(d.Name); } catch { }
        if (cmbDept.Items.Count > 0) cmbDept.SelectedIndex = 0;

        s.Section(S.SectionEducation, s.Width);
        s.BeginFieldRow();
        txtEducation = s.RowField(S.Education, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[0]);
        txtAcademicDegree = s.RowField(S.AcademicDegree, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[1]);
        cmbMilitaryStatus = s.RowField(S.MilitaryStatus, UIFactory.ModernCombo(0, 0, ColW), ColW, cols[2]);
        cmbMilitaryStatus.Items.AddRange(["", S.MilitaryCompleted, S.MilitaryExempt, S.MilitaryServing, S.MilitaryNotApplicable]);
        cmbMilitaryStatus.SelectedIndex = 0;
        txtMilitaryExemption = s.RowField(S.MilitaryExemptionType, UIFactory.ModernTextBox(0, 0, ColW), ColW, cols[3]);
        s.EndFieldRow();
        dtpMilitaryEnd = s.Field(S.MilitaryServiceEndDate, UIFactory.OptionalShamsiDateBox(0, 0, ColW), ColW);

        // Live validation for the single-add form (same rules as the employee dialog).
        LiveValidation.Attach(txtFirst, () =>
            string.IsNullOrWhiteSpace(txtFirst.Text) ? S.FirstNameRequired : null);
        LiveValidation.Attach(txtLast, () =>
            string.IsNullOrWhiteSpace(txtLast.Text) ? S.LastNameRequired : null);
        LiveValidation.Attach(txtNatCode, () =>
        {
            string nc = ImportValidationService.NormalizeNationalCode(txtNatCode.Text);
            if (nc.Length == 0) return S.NCRequired;
            if (!ImportValidationService.IsValidNationalCode(nc)) return S.NC10Digits;
            try
            {
                var dup = EmployeeService.FindByNationalCode(nc);
                if (dup != null) return S.LabelValue(S.DuplicateInSystem, dup.FullName);
            }
            catch { }
            return null;
        });
        LiveValidation.Attach(txtPhone, () =>
            ImportValidationService.IsValidPhone(txtPhone.Text) ? null : S.PhoneInvalid);
        LiveValidation.Attach(txtBankAccount, () =>
            ImportValidationService.IsValidBankAccount(txtBankAccount.Text) ? null : S.BankAccount24Digits);
        LiveValidation.Attach(txtCompanyCode, () =>
        {
            string cc = PersianDigits.ToLatin(txtCompanyCode.Text.Trim());
            if (cc.Length == 0) return S.CompanyCodeRequired;
            return !ImportValidationService.IsValidCompanyCode(cc) ? S.CompanyCodeNumeric : null;
        });

        int full = ColW * 4 + FormKit.ColGap * 3;
        txtAddress = s.Field(S.Address, UIFactory.ModernTextBox(0, 0, full), full);
        txtAddress.PlaceholderText = S.PlaceholderAddress;

        chkActive = new CheckBox
        {
            Text = S.Active, Checked = true, Font = ThemeManager.Body, AutoSize = true,
            ForeColor = ThemeManager.TextSecondary, BackColor = Color.Transparent, RightToLeft = RightToLeft.Yes,
        };
        s.Add(chkActive, gap: 16);

        // Two lines are reserved rather than the one the line has when it is empty: a validation
        // message wraps, and a wrapped second line used to land on the buttons under it.
        lblSingleMsg = Message(host, FormKit.CardPad, s.Y, 480);
        s.Gap(TextLayout.LineHeight(ThemeManager.Small) * 2 + FormKit.RowGapSm);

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
        if (string.IsNullOrWhiteSpace(txtCompanyCode.Text)) { Fail(S.CompanyCodeRequired); txtCompanyCode.Focus(); return; }
        if (cmbDept.SelectedItem == null) { Fail(S.SelectDepartment); return; }

        var nc = ImportValidationService.NormalizeNationalCode(txtNatCode.Text);
        if (nc.Length == 0) { Fail(S.NCRequired); txtNatCode.Focus(); return; }
        if (!ImportValidationService.IsValidNationalCode(nc)) { Fail(S.NC10Digits); txtNatCode.Focus(); return; }

        // National code is the app's only duplicate key — checked before anything is written.
        var existing = EmployeeService.FindByNationalCode(nc);
        if (existing != null) { Fail(S.LabelValue(S.DuplicateInSystem, existing.FullName)); txtNatCode.Focus(); return; }

        string companyCode = PersianDigits.ToLatin(txtCompanyCode.Text.Trim());
        if (companyCode.Length == 0) { Fail(S.CompanyCodeRequired); txtCompanyCode.Focus(); return; }
        if (!ImportValidationService.IsValidCompanyCode(companyCode)) { Fail(S.CompanyCodeNumeric); txtCompanyCode.Focus(); return; }
        if (!ImportValidationService.IsValidPhone(txtPhone.Text))
        { Fail(S.PhoneInvalid); txtPhone.Focus(); return; }
        if (!ImportValidationService.IsValidBankAccount(txtBankAccount.Text))
        { Fail(S.BankAccount24Digits); txtBankAccount.Focus(); return; }
        if (!UIFactory.TryGetShamsiDate(dtpBirth, out DateTime birthDate))
        { Fail(S.EnterDate); dtpBirth.Focus(); return; }
        if (birthDate > DateTime.Today) { Fail(S.BirthInPast); dtpBirth.Focus(); return; }
        if (!UIFactory.TryGetOptionalShamsiDate(dtpHire, out DateTime? hireDate))
        { Fail(S.EnterDate); dtpHire.Focus(); return; }
        if (!UIFactory.TryGetOptionalShamsiDate(dtpMilitaryEnd, out DateTime? militaryEnd))
        { Fail(S.EnterDate); dtpMilitaryEnd.Focus(); return; }

        string[] colors = ["#4A8CDC", "#8A64DC", "#38B464", "#DC8C32", "#C8508C", "#32BED2"];
        var emp = new Employee
        {
            FirstName = txtFirst.Text.Trim(), LastName = txtLast.Text.Trim(),
            FatherName = txtFather.Text.Trim(), NationalCode = nc,
            PassportNumber = txtPassport.Text.Trim(), BirthDate = birthDate,
            Phone = txtPhone.Text.Trim(), BankAccount = txtBankAccount.Text.Trim(),
            Department = cmbDept.Text, Position = txtPosition.Text.Trim(),
            CompanyCode = companyCode, Address = txtAddress.Text.Trim(),
            HireDate = hireDate, IsActive = chkActive.Checked,
            Education = txtEducation.Text.Trim(), AcademicDegree = txtAcademicDegree.Text.Trim(),
            MilitaryServiceStatus = cmbMilitaryStatus.Text,
            MilitaryExemptionType = txtMilitaryExemption.Text.Trim(),
            MilitaryServiceEndDate = militaryEnd,
            AvatarColor = colors[Random.Shared.Next(colors.Length)],
        };

        try
        {
            EmployeeService.Create(emp);
            lblSingleMsg.Text = S.LabelValue(S.ImportComplete, emp.FullName);
            mainForm.RefreshEmployees();
            ClearSingleForm();
        }
        catch (Exception ex) { Fail(S.LabelValue(S.Error, ex.Message)); }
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
        txtEducation.Clear(); txtAcademicDegree.Clear(); txtMilitaryExemption.Clear();
        if (cmbDept.Items.Count > 0) cmbDept.SelectedIndex = 0;
        cmbMilitaryStatus.SelectedIndex = 0;
        dtpHire.Clear(); dtpHire.Tag = null;
        dtpMilitaryEnd.Clear(); dtpMilitaryEnd.Tag = null;
        dtpBirth.Text = ShamsiDate.ToShamsi(new DateTime(1990, 1, 1)); dtpBirth.Tag = new DateTime(1990, 1, 1);
        chkActive.Checked = true;
    }

    // ═══════════════════════════════════════════════════════════
    //   EXCEL IMPORT
    // ═══════════════════════════════════════════════════════════
    private const int ExcelGridMinH = 180;

    private void BuildExcelPanel(Panel host)
    {
        // Three bands: the picker docked on top, the preview grid in what is left in the middle,
        // the import row docked at the bottom. Docking is resolved from the last child backwards,
        // so the control that must take the leftover space — the grid — is added first.
        //
        // Placing the bottom row from host.Height instead (which is what this method used to do)
        // put the import button on the card's title, because a panel is built before it is shown
        // and still reports its 10px designer height; and a Fill grid inside a host with nothing
        // docked above it covered the file row and the column picker. The result message was not
        // even added to the panel, so nothing the tab had to say was visible.
        gridHost = new Panel
        {
            Dock = DockStyle.Fill, BackColor = ThemeManager.BackCard,
            // Inset from the card on both sides, so the table ends on the same two lines as the
            // section rules above it; a rounded-up two-pixel layout inset is left for the 1.5px frame drawn below.
            Margin = new Padding(FormKit.CardPad, 0, FormKit.CardPad, 0),
            Padding = new Padding(FormKit.BorderInset),
            MinimumSize = new Size(0, ExcelGridMinH),
        };
        gridHost.Paint += (s, e) => FormKit.DrawFrame(e.Graphics, ThemeManager.Border, gridHost.ClientRectangle);
        host.Controls.Add(gridHost);

        BuildPreviewGrid();

        importBand = new Panel
        {
            Dock = DockStyle.Bottom, Height = FormKit.ControlH + FormKit.RowGapSm * 2,
            Margin = new Padding(0), BackColor = ThemeManager.BackDark,
        };
        host.Controls.Add(importBand);
        BuildImportBand(importBand);

        excelTop = new Panel
        {
            Dock = DockStyle.Top, Height = 10, Width = Math.Max(FormKit.MinContentW, ContentW),
            Margin = new Padding(0), BackColor = ThemeManager.BackDark,
        };
        BuildExcelTop(excelTop);
        host.Controls.Add(excelTop);   // last in, so it docks first and keeps the top edge

        host.Height = excelTop.Height + ExcelGridMinH + importBand.Height;
    }

    /// <summary>
    /// The preview table: one column per field the importer knows, plus the row number from the
    /// file, the outcome of validating the row and why. It is Fill inside <see cref="gridHost"/>,
    /// so it grows with the card instead of being measured against an unsized host.
    /// </summary>
    private void BuildPreviewGrid()
    {
        previewGrid = UIFactory.ModernGrid();
        // Fitted to their content rather than to the card: fourteen columns squeezed into one
        // width ellipsise every header and truncate every value, which is the opposite of what a
        // validation report is for. A column that does not fit scrolls, and its full text is in
        // the cell tooltip.
        previewGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        // This is intentionally a read-only report. Problem rows are persisted automatically
        // and corrected from the separate «ردیف‌های ذخیره‌شده» page, so importing a new workbook
        // can never accidentally mutate its recovery queue in the middle of a parse.
        previewGrid.ReadOnly = true;
        previewGrid.ShowCellToolTips = true;
        previewGrid.CellToolTipTextNeeded += (s, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            e.ToolTipText = PersianDigits.ToPersian(previewGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString());
        };

        // The outcome first, nearest the reading edge: the row, whether it will be imported and
        // why not. Only then the fields themselves.
        previewGrid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "Sheet",       HeaderText = S.Worksheet,    Width = 115, ReadOnly = true },
            new DataGridViewTextBoxColumn { Name = "Row",         HeaderText = S.RowNum,       Width = 60,  ReadOnly = true },
            new DataGridViewTextBoxColumn { Name = "Status",      HeaderText = S.Status,       Width = 80,  ReadOnly = true },
            new DataGridViewTextBoxColumn { Name = "Errors",      HeaderText = S.ErrorColumn,  Width = 300, ReadOnly = true },
            new DataGridViewTextBoxColumn { Name = "FirstName",   HeaderText = S.FirstName,    Width = 90  },
            new DataGridViewTextBoxColumn { Name = "LastName",    HeaderText = S.LastName,     Width = 110 },
            new DataGridViewTextBoxColumn { Name = "FatherName",  HeaderText = S.FatherName,   Width = 90  },
            new DataGridViewTextBoxColumn { Name = "NatCode",     HeaderText = S.NationalCode, Width = 110 },
            new DataGridViewTextBoxColumn { Name = "Passport",    HeaderText = S.Passport,     Width = 118 },
            new DataGridViewTextBoxColumn { Name = "BirthDate",   HeaderText = S.BirthDate,    Width = 104 },
            new DataGridViewTextBoxColumn { Name = "Phone",       HeaderText = S.Phone,        Width = 118 },
            new DataGridViewTextBoxColumn { Name = "BankAccount", HeaderText = S.BankAccount,  Width = 196 },
            new DataGridViewTextBoxColumn { Name = "Department",  HeaderText = S.Department,   Width = 130 },
            new DataGridViewTextBoxColumn { Name = "Position",    HeaderText = S.Position,     Width = 130 },
            new DataGridViewTextBoxColumn { Name = "CompanyCode", HeaderText = S.CompanyCode,  Width = 110 },
            new DataGridViewTextBoxColumn { Name = "Education",   HeaderText = S.Education,    Width = 160 },
            new DataGridViewTextBoxColumn { Name = "Degree",      HeaderText = S.AcademicDegree, Width = 140 },
            new DataGridViewTextBoxColumn { Name = "Military",    HeaderText = S.MilitaryStatus, Width = 130 },
            new DataGridViewTextBoxColumn { Name = "HireDate",    HeaderText = S.HireDate,     Width = 112 },
            new DataGridViewTextBoxColumn { Name = "ExitDate",    HeaderText = S.ExitDate,     Width = 112 },
            new DataGridViewTextBoxColumn { Name = "Address",     HeaderText = S.Address,      Width = 240 },
        ]);
        previewGrid.CellFormatting += PreviewGrid_CellFormatting;
        // Painted on the grid's own surface because a docked child covers the panel behind it.
        previewGrid.Paint += (s, e) =>
        {
            var g = (DataGridView)s!;
            if (g.Rows.Count > 0) return;
            var rect = new Rectangle(0, g.ColumnHeadersHeight, g.ClientSize.Width,
                Math.Max(0, g.ClientSize.Height - g.ColumnHeadersHeight));
            TextLayout.DrawCentered(e.Graphics, S.ExcelPreviewEmpty, ThemeManager.Body, ThemeManager.TextMuted, rect);
        };
        gridHost.Controls.Add(previewGrid);
    }

    /// <summary>
    /// The picker: which file, which of its columns are read, and which rows the preview shows.
    /// One symmetric inset (CardPad) on the band, so the section rules, the checklist, the grid
    /// and the import button all end on the same two lines.
    /// </summary>
    private void BuildExcelTop(Panel top)
    {
        var s = new Stack(top, FormKit.CardPad, FormKit.CardPad);
        int w = Math.Max(FormKit.MinContentW, top.ClientSize.Width) - FormKit.CardPad * 2;

        s.Title(S.ImportFromExcel);
        s.Note(S.ImportExcelNote, ThemeManager.Small, ThemeManager.TextSecondary, lines: 2);

        // ── File ──
        s.Section(S.SectionFile, w);

        var btnBrowse = UIFactory.AccentButton(S.BrowseFile, 0, 0, 160, FormKit.InputH);
        btnBrowse.Click += BtnBrowseExcel_Click;
        var btnTemplate = UIFactory.GhostButton(S.DownloadTemplate, 0, 0, 180, FormKit.InputH);
        btnTemplate.Click += BtnDownloadTemplate_Click;
        var btnCorrections = UIFactory.GhostButton(S.NavImportCorrections, 0, 0, 205, FormKit.InputH);
        btnCorrections.Click += (s2, e) => mainForm.NavigateToImportCorrections();

        int yFile = s.Y;
        var fileRow = new FormKit.Row(top, FormKit.CardPad, yFile, FormKit.InputH);
        fileRow.Add(btnBrowse, 160);
        fileRow.Add(btnTemplate, 180);
        fileRow.Add(btnCorrections, 205);

        // The path gets exactly what the two buttons leave it, and stops there: the box is that
        // width from the start, so a longer file name ellipsises inside it instead of growing
        // sideways over the buttons next to it.
        int pathW = Math.Max(140, w - fileRow.Used);
        lblFilePath = new ModernTextLabel
        {
            Text = S.NoFileSelected, Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true,
            RightToLeft = RightToLeft.No,   // a path is left-to-right text
            MaximumSize = new Size(pathW, FormKit.CaptionH * 2 + 4),
        };
        FormKit.Right(top, lblFilePath, FormKit.CardPad + fileRow.Used,
            yFile + (FormKit.InputH - FormKit.CaptionH) / 2, pathW);

        s.Gap(FormKit.InputH + FormKit.RowGap);

        // ── Which columns of the file become fields ──
        s.Section(S.ImportPickColumns, w);

        btnColsAll = UIFactory.GhostButton(S.SelectAll, 0, 0, 120, 30);
        btnColsAll.Click += (s2, e) => SetAllImportCols(true);
        btnColsNone = UIFactory.GhostButton(S.SelectNone, 0, 0, 120, 30);
        btnColsNone.Click += (s2, e) => SetAllImportCols(false);
        btnColsAll.Enabled = btnColsNone.Enabled = false;   // no columns until a file is read

        int yPick = s.Y;
        var pickRow = new FormKit.Row(top, FormKit.CardPad, yPick, 30);
        pickRow.Add(btnColsAll, 120);
        pickRow.Add(btnColsNone, 120);

        var lblPickNote = FormKit.Caption(S.ImportColsNote, color: ThemeManager.TextMuted, font: ThemeManager.Small);
        FormKit.Right(top, lblPickNote, FormKit.CardPad + pickRow.Used,
            yPick + (30 - lblPickNote.Height) / 2);

        s.Gap(30 + FormKit.LabelGap);

        int itemH = TextLayout.LineHeight(ThemeManager.Body) + 6;
        int listH = itemH * 3 + FormKit.RowGapSm;
        clbImportCols = new CheckedListBox
        {
            Size = new Size(w, listH),
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            RightToLeft = RightToLeft.Yes, CheckOnClick = true,
            BorderStyle = BorderStyle.None, IntegralHeight = false, ItemHeight = itemH,
        };
        UIFactory.StyleInputList(clbImportCols);
        clbImportCols.ItemCheck += ClbImportCols_ItemCheck;
        FormKit.Right(top, clbImportCols, FormKit.CardPad, s.Y, w);
        clbImportCols.Enabled = false;

        s.Gap(listH + FormKit.RowGap);

        // ── Preview ──
        s.Section(S.Preview, w);
        int yPreview = s.Y;

        // Both filters of the preview are on screen: the count of duplicates is reported, so
        // being unable to jump to them was a dead end. PaintTab marks which one is showing.
        btnShowAll = NewSegBtn(S.ShowAllRows, 150);
        btnShowAll.Click += (s2, e) => { showOnlyDuplicates = false; RenderPreview(); };
        btnShowDupes = NewSegBtn(S.ShowOnlyDuplicates, 190);
        btnShowDupes.Click += (s2, e) => { showOnlyDuplicates = true; RenderPreview(); };
        btnShowDupes.Enabled = false;   // nothing to filter until a file has been read
        PaintTab(btnShowAll, true);
        PaintTab(btnShowDupes, false);

        var segRow = new FormKit.Row(top, FormKit.CardPad, yPreview, FormKit.InputH);
        segRow.Add(btnShowAll, 150);
        segRow.Add(btnShowDupes, 190);

        // Opt-in: rows whose national code already exists in the system UPDATE that
        // employee instead of being skipped as duplicates (see BtnImportAll_Click).
        chkUpdateDuplicates = new CheckBox
        {
            Text = S.UpdateDuplicates, Checked = false, AutoSize = true,
            ForeColor = ThemeManager.TextSecondary, Font = ThemeManager.Small,
            BackColor = Color.Transparent, RightToLeft = RightToLeft.Yes,
        };
        segRow.Space(FormKit.ItemGap);
        segRow.Add(chkUpdateDuplicates);

        // Read off the row's own cursor: the counts sit where the buttons end, not at a fixed
        // 220px that belonged to a second button that was never added.
        lblPreviewCount = FormKit.Note("", ThemeManager.SmallBold, ThemeManager.TextSecondary);
        segRow.At(lblPreviewCount, 0);

        top.Height = yPreview + FormKit.InputH + FormKit.RowGapSm;
    }

    /// <summary>
    /// The card's action row: the import button on the right and the outcome of the last parse
    /// beside it. Both are laid out from the band's own width — the only width here that is known
    /// at build time — and re-laid out whenever the band is resized with the window.
    /// </summary>
    private void BuildImportBand(Panel band)
    {
        btnImportAll = UIFactory.SuccessButton(S.ImportOnlyValid, 0, 0, 290, FormKit.ControlH);
        btnImportAll.Enabled = false;
        btnImportAll.Click += BtnImportAll_Click;
        band.Controls.Add(btnImportAll);

        lblExcelMsg = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = ThemeManager.Success, BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true,
        };
        band.Controls.Add(lblExcelMsg);

        band.Resize += (s, e) => LayoutImportBand();
        LayoutImportBand();
    }

    private void LayoutImportBand()
    {
        if (importBand is null || btnImportAll is null || lblExcelMsg is null) return;

        int bw = importBand.ClientSize.Width, bh = importBand.ClientSize.Height;
        int x = Math.Max(FormKit.CardPad, bw - FormKit.CardPad - btnImportAll.Width);
        btnImportAll.Location = new Point(x, (bh - btnImportAll.Height) / 2);

        int msgW = Math.Max(180, x - FormKit.ItemGap - FormKit.CardPad);
        int msgH = TextLayout.LineHeight(ThemeManager.Small) * 3 + 8;
        lblExcelMsg.MaximumSize = new Size(msgW, msgH);
        lblExcelMsg.Size = new Size(msgW, msgH);
        lblExcelMsg.Location = new Point(FormKit.CardPad, (bh - msgH) / 2);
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

    /// <summary>Uses the durable row identity when available; older staged rows retain a safe fallback.</summary>
    private static string RecoveryKey(ImportValidationService.ImportRow row)
        => !string.IsNullOrWhiteSpace(row.StageId)
            ? row.StageId
            : $"{row.WorksheetName}\u001F{row.RowNumber}";

    private void BtnBrowseExcel_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog
        {
            Title = S.BrowseFile,
            Filter = S.ExcelFileFilter,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };

        if (ofd.ShowDialog() != DialogResult.OK) return;

        lblFilePath.Text = ofd.FileName;
        lblFilePath.ForeColor = ThemeManager.TextSecondary;
        lblExcelMsg.Text = "";
        currentImportPath = ofd.FileName;
        skippedImportFields.Clear();
        importColsKey = "";
        selectedImportSheets = null;
        chooseSheetsOnNextParse = true;   // ask which sheets to import before reading rows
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
            S.Education or "آموزش" => "Education",
            S.AcademicDegree or "مدرک تحصیلی" => "AcademicDegree",
            S.MilitaryStatus or "وضعیت خدمت" => "MilitaryServiceStatus",
            S.MilitaryExemptionType or "نوع معافیت" => "MilitaryExemptionType",
            S.MilitaryServiceEndDate or "تاریخ اتمام خدمت" => "MilitaryServiceEndDate",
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
        lblPreviewCount.Text = "";
        lblExcelMsg.Text = "";
        btnImportAll.Enabled = false;
        btnImportAll.Text = S.ImportOnlyValid;
        showOnlyDuplicates = false;
        btnShowDupes.Enabled = false;
        PaintTab(btnShowAll, true);
        PaintTab(btnShowDupes, false);

        try
        {
            using var workbook = new XLWorkbook(filePath);
            var usableSheets = new List<(IXLWorksheet Sheet, List<(string Raw, string Field, int Col)> Headers, int DataStartRow)>();
            var allHeaders = new List<(string Raw, string Field, int Col)>();

            // Every worksheet gets its own header map. Workbooks often contain an initial cover
            // tab or split a long staff list across tabs, so one sheet's column number must never
            // be reused for another one.
            foreach (IXLWorksheet worksheet in workbook.Worksheets)
            {
                var headers = DetectImportHeaders(worksheet, out int dataStartRow);
                if (!headers.Any(header => header.Field is "FirstName" or "LastName")) continue;

                usableSheets.Add((worksheet, headers, dataStartRow));
                allHeaders.AddRange(headers);
            }

            if (usableSheets.Count == 0)
            {
                ClearImportColumnPicker();
                lblExcelMsg.ForeColor = ThemeManager.Danger;
                lblExcelMsg.Text = S.ImportNeedNameCols;
                return;
            }

            // Before the first read of a newly chosen workbook, let the operator pick
            // which sheets enter the system at all. Re-parses caused by the column
            // picker reuse the same choice silently.
            if (chooseSheetsOnNextParse)
            {
                chooseSheetsOnNextParse = false;
                using var sheetDialog = new ImportSheetSelectionDialog(
                    usableSheets.Select(sheet => (sheet.Sheet.Name ?? string.Empty, sheet.DataStartRow, sheet.Sheet.LastRowUsed()?.RowNumber() ?? sheet.DataStartRow - 1)).ToList());
                if (sheetDialog.ShowDialog(FindForm()) != DialogResult.OK)
                {
                    ClearImportPreview();
                    lblExcelMsg.ForeColor = ThemeManager.TextMuted;
                    lblExcelMsg.Text = S.NoFileSelected;
                    return;
                }
                selectedImportSheets = new HashSet<string>(sheetDialog.SelectedSheets, StringComparer.OrdinalIgnoreCase);
            }
            if (selectedImportSheets is not null)
            {
                usableSheets = usableSheets
                    .Where(sheet => selectedImportSheets.Contains(sheet.Sheet.Name ?? string.Empty))
                    .ToList();
                if (usableSheets.Count == 0)
                {
                    ClearImportPreview();
                    lblExcelMsg.ForeColor = ThemeManager.Danger;
                    lblExcelMsg.Text = S.NoSheetSelected;
                    return;
                }
            }

            // Column picker follows the chosen sheets only.
            allHeaders.Clear();
            foreach (var sheet in usableSheets) allHeaders.AddRange(sheet.Headers);

            // The field picker is intentionally workbook-wide. A field checked here is read
            // from every worksheet that exposes it, even if a tab uses a different column order.
            var pickerHeaders = allHeaders
                .GroupBy(header => header.Field, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();
            RefreshImportColChecklist(pickerHeaders);

            bool anyNameFieldSelected = pickerHeaders.Any(header =>
                header.Field is "FirstName" or "LastName"
                && !skippedImportFields.Contains(header.Field));
            if (!anyNameFieldSelected)
            {
                lblExcelMsg.ForeColor = ThemeManager.Danger;
                lblExcelMsg.Text = S.ImportNeedNameCols;
                ClearImportPreview();
                return;
            }

            string[] avatarCols = ["#4A8CDC", "#8A64DC", "#38B464", "#DC8C32", "#C8508C", "#32BED2"];
            foreach (var (worksheet, headers, initialDataStartRow) in usableSheets)
            {
                var colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var (_, field, column) in headers)
                    if (!skippedImportFields.Contains(field))
                        colMap[field] = column;

                // A sheet can have a useful employee header but no selected employee field after
                // the operator changes the workbook-wide picker. Skip it rather than treating
                // every visual/template row as an invalid employee.
                if (!colMap.ContainsKey("FirstName") && !colMap.ContainsKey("LastName")) continue;

                string sheetName = (worksheet.Name ?? string.Empty).Trim();
                int dataStartRow = initialDataStartRow;
                int lastRow = worksheet.LastRowUsed()?.RowNumber() ?? dataStartRow - 1;
                if (dataStartRow <= lastRow
                    && IsUntouchedTemplatePlaceholderRow(worksheet.Row(dataStartRow), headers.Select(header => header.Col)))
                    dataStartRow++;

                for (int rowNumber = dataStartRow; rowNumber <= lastRow; rowNumber++)
                {
                    var row = worksheet.Row(rowNumber);
                    string Get(string key)
                    {
                        if (!colMap.TryGetValue(key, out int column)) return string.Empty;
                        var cell = row.Cell(column);
                        string value;
                        try
                        {
                            value = cell.DataType == XLDataType.DateTime
                                ? cell.GetDateTime().ToString("yyyy-MM-dd")
                                : cell.GetString().Trim();
                        }
                        catch { value = cell.GetString().Trim(); }
                        return IsTemplatePlaceholder(value) ? string.Empty : value;
                    }

                    string firstName = Get("FirstName");
                    string lastName = Get("LastName");
                    // A row with only a national code/phone/etc. is an invalid employee, not an
                    // empty row. Save it to the separate durable correction queue; only rows with
                    // no selected employee data at all are ignored (the Row/serial column alone is
                    // deliberately not enough to make a template row into an error).
                    bool hasAnyEmployeeValue = colMap
                        .Where(pair => !string.Equals(pair.Key, "Row", StringComparison.OrdinalIgnoreCase))
                        .Any(pair => !string.IsNullOrWhiteSpace(Get(pair.Key)));
                    if (string.IsNullOrWhiteSpace(firstName) && string.IsNullOrWhiteSpace(lastName) && !hasAnyEmployeeValue)
                        continue;

                    var employee = new Employee
                    {
                        FirstName = firstName,
                        LastName = lastName,
                        FatherName = Get("FatherName"),
                        NationalCode = Get("NationalCode"),
                        PassportNumber = Get("PassportNumber"),
                        Phone = Get("Phone"),
                        // The worksheet name IS the department (any "Department" column in
                        // the sheet is ignored on purpose): every employee on this sheet
                        // belongs to the department named after the sheet, and that
                        // department is created at import time when it does not exist.
                        Department = sheetName,
                        Position = Get("Position"),
                        BankAccount = Get("BankAccount"),
                        CompanyCode = Get("CompanyCode"),
                        Address = Get("Address"),
                        Education = Get("Education"),
                        AcademicDegree = Get("AcademicDegree"),
                        MilitaryServiceStatus = Get("MilitaryServiceStatus"),
                        MilitaryExemptionType = Get("MilitaryExemptionType"),
                        AvatarColor = avatarCols[Random.Shared.Next(avatarCols.Length)],
                    };
                    employee.BirthDate = ParseDateCell(Get("BirthDate")) ?? new DateTime(1990, 1, 1);
                    employee.HireDate = ParseDateCell(Get("HireDate"));
                    employee.ExitDate = ParseDateCell(Get("ExitDate"));
                    employee.MilitaryServiceEndDate = ParseDateCell(Get("MilitaryServiceEndDate"));
                    employee.IsActive = IsActiveImportValue(Get("IsActive"));
                    if (int.TryParse(NormalizeDigits(Get("EmployeeNumber")), out int employeeNumber))
                        employee.EmployeeNumber = employeeNumber;

                    parsedEmployees.Add(new EmployeeImportCandidate
                    {
                        // Stable across restarts/re-parses of the same source row. The separate
                        // correction queue can therefore update this row without replacing errors
                        // staged from a different workbook that happens to use the same sheet name.
                        StageId = CreateStageId(filePath, sheetName, rowNumber),
                        WorksheetName = sheetName,
                        RowNumber = rowNumber,
                        Employee = employee,
                    });
                }
            }

            validatedRows = ImportValidationService.ValidateForImport(parsedEmployees);
            // Persist recoverable failures as soon as the workbook is read, not only after the
            // user presses Import. They are merged into the separate durable correction queue,
            // so parsing a new workbook cannot erase unfinished rows from a previous one.
            var problemRows = validatedRows.Where(row => !row.IsValid).ToList();
            if (problemRows.Count > 0)
                EmployeeImportStagingService.Merge(problemRows);
            RenderPreview();
            if (problemRows.Count > 0)
            {
                lblExcelMsg.ForeColor = ThemeManager.Warning;
                lblExcelMsg.Text = $"{lblExcelMsg.Text} — {S.ImportIssuesSaved} {PersianDigits.ToPersian(problemRows.Count.ToString())}";
            }
            if (usableSheets.Count > 1 && validatedRows.Count > 0)
                lblExcelMsg.Text = $"{usableSheets.Count} {S.Worksheet} — {lblExcelMsg.Text}";
            if (validatedRows.Count > 0)
                lblExcelMsg.Text = $"{lblExcelMsg.Text} · {S.SheetIsDepartment}";
        }
        catch (Exception ex)
        {
            lblExcelMsg.ForeColor = ThemeManager.Danger;
            lblExcelMsg.Text = S.LabelValue(S.ParseError, ex.Message);
        }
    }

    /// <summary>Stable source key for a row placed in the durable correction queue.</summary>
    private static string CreateStageId(string filePath, string worksheetName, int rowNumber)
        => $"{Path.GetFullPath(filePath)}\u001F{worksheetName}\u001F{rowNumber}";

    /// <summary>
    /// Finds an employee header row in one worksheet. The normal first row is preferred; the
    /// second-row fallback preserves downloaded templates whose first row is a title.
    /// </summary>
    private static List<(string Raw, string Field, int Col)> DetectImportHeaders(IXLWorksheet worksheet,
        out int dataStartRow)
    {
        int lastColumn = worksheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        var headers = new List<(string Raw, string Field, int Col)>();
        dataStartRow = 2;
        for (int column = 1; column <= lastColumn; column++)
        {
            string raw = worksheet.Cell(1, column).GetString().Trim();
            if (!string.IsNullOrEmpty(raw)) headers.Add((raw, NormalizeHeader(raw), column));
        }

        if (headers.Any(header => header.Field is "FirstName" or "LastName")) return headers;

        headers.Clear();
        for (int column = 1; column <= lastColumn; column++)
        {
            string raw = worksheet.Cell(2, column).GetString().Trim();
            if (!string.IsNullOrEmpty(raw)) headers.Add((raw, NormalizeHeader(raw), column));
        }
        dataStartRow = 3;
        return headers;
    }

    private void ClearImportPreview()
    {
        parsedEmployees.Clear();
        validatedRows.Clear();
        shownRows.Clear();
        previewGrid.Rows.Clear();
        lblPreviewCount.Text = string.Empty;
        btnImportAll.Enabled = false;
    }

    /// <summary>
    /// Reads one date cell. A cell typed as a date in Excel arrives as a real Gregorian date and
    /// is parsed as one; a cell typed by hand in a Persian file is usually Shamsi, and
    /// <see cref="DateTime.TryParse"/> alone would read "1403/07/19" as the year 1403 — so a
    /// year in the Shamsi range is converted first, with Persian digits normalised.
    /// </summary>
    private static DateTime? ParseDateCell(string raw)
    {
        raw = NormalizeDigits(raw ?? "").Trim();
        if (raw.Length == 0) return null;

        var parts = raw.Split('/', '-');
        if (parts.Length == 3 && int.TryParse(parts[0], out int y) && y is >= 1300 and <= 1500)
        {
            var shamsi = ShamsiDate.FromShamsi($"{parts[0]}/{parts[1]}/{parts[2]}");
            if (shamsi.HasValue) return shamsi;
        }
        return DateTime.TryParse(raw, out var g) ? g : null;
    }

    /// <summary>Persian and Arabic digits become ASCII, so a typed ۱۴۰۳/۰۷/۱۹ is readable.</summary>
    private static string NormalizeDigits(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var sb = new System.Text.StringBuilder(value.Length);
        foreach (char c in value)
            sb.Append(c switch
            {
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (c - '\u06F0')),   // ۰-۹
                >= '\u0660' and <= '\u0669' => (char)('0' + (c - '\u0660')),   // ٠-٩
                _ => c,
            });
        return sb.ToString();
    }

    private static bool IsActiveImportValue(string value)
    {
        string normalized = NormalizeDigits(value ?? "").Trim();
        return string.IsNullOrEmpty(normalized) ||
               normalized.Equals("1", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("true", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals(S.Active, StringComparison.Ordinal) ||
               normalized.Equals(S.Yes, StringComparison.Ordinal);
    }

    private static bool IsTemplatePlaceholder(string value)
    {
        value = value.Trim();
        return value.Length > 2 && value.StartsWith("{") && value.EndsWith("}");
    }

    /// <summary>
    /// Returns true when every non-empty detected cell is still a braced template token. This
    /// specifically excludes the instructional row in a fresh downloaded file from the preview.
    /// </summary>
    private static bool IsUntouchedTemplatePlaceholderRow(IXLRow row, IEnumerable<int> columns)
    {
        bool hasValue = false;
        foreach (int column in columns.Distinct())
        {
            string value = row.Cell(column).GetString().Trim();
            if (value.Length == 0) continue;

            hasValue = true;
            if (!IsTemplatePlaceholder(value)) return false;
        }
        return hasValue;
    }

    /// <summary>
    /// Fills the preview and the counts. Duplicates are a first-class outcome: their own row
    /// tint, their own status word, their own count, and they are never imported.
    /// </summary>
    private void RenderPreview()
    {
        int duplicates = validatedRows.Count(r => r.IsDuplicate);
        int invalid = validatedRows.Count(r => !r.IsDuplicate && !r.IsValid);
        int valid = validatedRows.Count(r => r.IsValid);

        // A filter with nothing to show is not a filter — fall back to the whole file rather than
        // leave an empty grid the user has to work out the reason for.
        if (duplicates == 0) showOnlyDuplicates = false;

        previewGrid.SuspendLayout();
        previewGrid.Rows.Clear();

        UpdateShownRows();
        foreach (var vr in shownRows)
        {
            var emp = vr.Employee;
            string status = vr.IsDuplicate ? S.RowDuplicate : vr.IsValid ? S.RowValid : S.RowInvalid;

            string note = vr.IsDuplicate
                ? ImportValidationService.DescribeDuplicate(vr)
                : vr.ErrorSummary;

            previewGrid.Rows.Add(vr.WorksheetName, vr.RowNumber, status, note,
                emp.FirstName, emp.LastName, emp.FatherName,
                ImportValidationService.NormalizeNationalCode(emp.NationalCode),
                emp.PassportNumber, ShamsiDate.ToShamsi(emp.BirthDate), emp.Phone,
                emp.BankAccount, emp.Department, emp.Position, emp.CompanyCode, emp.Education, emp.AcademicDegree, emp.MilitaryServiceStatus,
                ShamsiDate.ToShamsi(emp.HireDate, ""), ShamsiDate.ToShamsi(emp.ExitDate, ""), emp.Address);
        }
        previewGrid.ResumeLayout();
        previewGrid.ClearSelection();

        lblPreviewCount.Text = validatedRows.Count == 0
            ? S.NoRowsInFile
            : string.Join("   ·   ", S.LabelValue(S.ValidRows, valid), S.LabelValue(S.InvalidRows, invalid), S.LabelValue(S.DuplicateRows, duplicates));
        // The count hugs its text, and the text has just changed width: re-apply the row's right
        // offsets so the label does not drift off the line the buttons end on.
        FormKit.AnchorRight(excelTop, FormKit.CardPad);

        // One of the two filters is always marked — painting only the first one active, as this
        // did before, made the highlighted button lie about what the grid was showing.
        PaintTab(btnShowAll, !showOnlyDuplicates);
        PaintTab(btnShowDupes, showOnlyDuplicates);
        btnShowDupes.Enabled = duplicates > 0;

        btnImportAll.Enabled = valid > 0;
        btnImportAll.Text = $"{S.ImportOnlyValid} ({valid})";

        if (duplicates > 0)
        {
            lblExcelMsg.ForeColor = ThemeManager.Warning;
            lblExcelMsg.Text = $"{duplicates} {S.DuplicateRows} ({S.DuplicateByNC}) — {S.ImportOnlyValid}";
        }
        else if (invalid > 0)
        {
            lblExcelMsg.ForeColor = ThemeManager.Danger;
            lblExcelMsg.Text = $"{invalid} {S.InvalidRows} — {S.SeeErrorColumn}";
        }
        else
        {
            lblExcelMsg.ForeColor = ThemeManager.Success;
            lblExcelMsg.Text = validatedRows.Count == 0 ? S.NoRowsInFile : $"{valid} {S.RowValid}";
        }
    }

    // ─── Graphical column picker ─────────────────────────────
    private void ClearImportColumnPicker()
    {
        suppressImportColEvents = true;
        try
        {
            clbImportCols.Items.Clear();
            importCheckFields.Clear();
            importColsKey = "";
        }
        finally { suppressImportColEvents = false; }

        clbImportCols.Enabled = false;
        btnColsAll.Enabled = btnColsNone.Enabled = false;
    }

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
                clbImportCols.Items.Add(PersianDigits.ToPersian(item), !skippedImportFields.Contains(field));
            }
        }
        finally { suppressImportColEvents = false; }

        bool any = clbImportCols.Items.Count > 0;
        clbImportCols.Enabled = any;
        btnColsAll.Enabled = btnColsNone.Enabled = any;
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
        "HireDate" => S.HireDate, "ExitDate" => S.ExitDate, "Education" => S.Education,
        "AcademicDegree" => S.AcademicDegree, "MilitaryServiceStatus" => S.MilitaryStatus,
        "MilitaryExemptionType" => S.MilitaryExemptionType,
        "MilitaryServiceEndDate" => S.MilitaryServiceEndDate, "Address" => S.Address,
        "EmployeeNumber" => S.EmpNumber, "IsActive" => S.Status, "Row" => S.RowNum,
        _ => field,
    };

    private void BtnImportAll_Click(object? sender, EventArgs e)
    {
        int imported = 0, skipped = 0, duplicates = 0, updated = 0;
        string? firstDbError = null;
        var remaining = new List<ImportValidationService.ImportRow>();
        var successfullyImportedIds = new List<string>();

        // A "duplicate" may be updated instead of skipped when: the checkbox is on, the
        // duplicate is against the SYSTEM (not a second copy inside the same file), and
        // the row has no other validation errors.
        bool IsUpdatable(ImportValidationService.ImportRow row)
            => chkUpdateDuplicates is { Checked: true }
               && row.IsDuplicate
               && row.Errors.Count == 0
               && string.Equals(row.DuplicateReason, S.DuplicateInSystem, StringComparison.Ordinal);

        // Sheet name = department: create every department this workbook needs before the
        // first employee is written, so no employee can land in a non-existent department.
        foreach (string sheetDepartment in validatedRows
                     .Where(row => row.IsValid || IsUpdatable(row))
                     .Select(row => row.Employee.Department.Trim())
                     .Where(name => name.Length > 0)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            DepartmentService.EnsureExistsForImport(sheetDepartment);
        }

        foreach (var row in validatedRows)
        {
            if (row.IsDuplicate)
            {
                if (IsUpdatable(row))
                {
                    try
                    {
                        var existing = EmployeeService.FindByNationalCode(row.Employee.NationalCode);
                        // Recycle-bin employees are NOT silently resurrected: restoring is
                        // an explicit action on the deleted-employees screen.
                        if (existing is { IsDeleted: false })
                        {
                            row.Employee.Id = existing.Id;
                            row.Employee.EmployeeNumber = existing.EmployeeNumber;
                            row.Employee.AvatarColor = existing.AvatarColor;
                            EmployeeService.Update(row.Employee);
                            successfullyImportedIds.Add(RecoveryKey(row));
                            updated++;
                            continue;
                        }
                    }
                    catch (Exception ex) { firstDbError ??= ex.Message; }
                }
                duplicates++;
                remaining.Add(row);
                continue;
            }
            if (!row.IsValid)
            {
                skipped++;
                remaining.Add(row);
                continue;
            }

            try
            {
                EmployeeService.Create(row.Employee);
                successfullyImportedIds.Add(RecoveryKey(row));
                imported++;
            }
            catch (Exception ex)
            {
                // A late database constraint/network error is also a correction task. Keep it
                // in the durable queue rather than exposing an editable import preview — but
                // never swallow the real SQL error: on SQL Server this is usually the only
                // place a missing column / permission / truncation problem shows its message.
                firstDbError ??= ex.Message;
                skipped++;
                remaining.Add(row);
            }
        }

        EmployeeImportStagingService.Remove(successfullyImportedIds);
        parsedEmployees = remaining.Select(row => row.ToCandidate()).ToList();
        if (remaining.Count > 0)
        {
            validatedRows = ImportValidationService.ValidateForImport(parsedEmployees);
            // Keep only this workbook's remaining failures up to date; Merge deliberately leaves
            // correction rows from every other workbook alone.
            EmployeeImportStagingService.Merge(validatedRows);
            RenderPreview();
            lblExcelMsg.ForeColor = ThemeManager.Warning;
            lblExcelMsg.Text = S.LabelValue(S.ImportComplete,
                $"{imported} — {skipped} {S.InvalidRows}" + (duplicates > 0 ? $" — {duplicates} {S.DuplicateRows}" : "")
                + (updated > 0 ? $" — {updated} {S.UpdatedRows}" : ""))
                + (firstDbError != null ? $" — {S.LabelValue(S.Error, firstDbError)}" : "")
                + $" — {S.CorrectionsPageHint}";
        }
        else
        {
            parsedEmployees.Clear();
            validatedRows.Clear();
            shownRows.Clear();
            RenderPreview();
            lblExcelMsg.ForeColor = ThemeManager.Success;
            lblExcelMsg.Text = S.LabelValue(S.ImportComplete, imported)
                + (updated > 0 ? $" — {updated} {S.UpdatedRows}" : "");
        }

        mainForm.RefreshEmployees();
    }

    private void BtnDownloadTemplate_Click(object? sender, EventArgs e)
    {
        using var sfd = new SaveFileDialog
        {
            Title = S.DownloadTemplate,
            Filter = S.ExcelFileFilter,
            FileName = S.ImportTemplateFile,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };

        if (sfd.ShowDialog() != DialogResult.OK) return;

        try
        {
            WriteImportTemplate(sfd.FileName);

            var lbl = activeTab == 0 ? lblSingleMsg : lblExcelMsg;
            lbl.ForeColor = ThemeManager.Success;
            lbl.Text = $"{S.TemplateSaved} {Path.GetFileName(sfd.FileName)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(S.LabelValue(S.SaveTemplateError, ex.Message), S.Error,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// Writes the common employee-import template used by both download buttons. Its labels and
    /// Persian braced tokens live in <see cref="S.ImportTemplateColumns"/>, not in this view.
    /// </summary>
    private static void WriteImportTemplate(string path) =>
        TemplateExportService.GenerateExcelImportTemplate(path, S.ImportSheetName);

    /// <summary>Pre-import worksheet picker: which sheets of the workbook enter the system.</summary>
    private sealed class ImportSheetSelectionDialog : Form
    {
        private readonly CheckedListBox list = null!;
        private readonly ModernTextLabel lblInfo = null!;
        public IReadOnlyList<string> SelectedSheets { get; private set; } = [];

        public ImportSheetSelectionDialog(IReadOnlyList<(string Name, int DataStartRow, int LastRow)> sheets)
        {
            Text = S.SelectImportSheets;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            BackColor = ThemeManager.BackDark; ForeColor = ThemeManager.TextPrimary;
            RightToLeft = RightToLeft.Yes;
            ClientSize = new Size(500, 500);

            var stack = new Stack(this, FormKit.CardPad, FormKit.CardPad);
            stack.Title(S.SelectImportSheets);
            stack.Note(S.SelectImportSheetsHint, ThemeManager.Small, ThemeManager.TextSecondary, lines: 2);

            list = new CheckedListBox
            {
                Size = new Size(452, 290), BackColor = ThemeManager.BackInput,
                ForeColor = ThemeManager.TextPrimary, Font = ThemeManager.Body,
                RightToLeft = RightToLeft.Yes, BorderStyle = BorderStyle.None,
                CheckOnClick = true, IntegralHeight = false,
                ItemHeight = TextLayout.LineHeight(ThemeManager.Body) + 6,
            };
            UIFactory.StyleInputList(list);
            foreach (var (name, start, last) in sheets)
            {
                int count = Math.Max(0, last - start + 1);
                list.Items.Add(new SheetOption(name, $"{name} — {PersianDigits.ToPersian(count.ToString())} {S.SheetRows}"), true);
            }
            stack.Add(list, width: 452);

            lblInfo = new ModernTextLabel
            {
                Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight,
            };
            stack.Add(lblInfo, width: 452);

            var btnAll = UIFactory.GhostButton(S.SelectAll, 0, 0, 110, 32);
            btnAll.Click += (s, e) => { for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, true); };
            var btnNone = UIFactory.GhostButton(S.SelectNone, 0, 0, 110, 32);
            btnNone.Click += (s, e) => { for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, false); };
            var pickRow = new FormKit.Row(this, FormKit.CardPad, stack.Y, 32);
            pickRow.Add(btnAll); pickRow.Add(btnNone);
            stack.Gap(32 + FormKit.RowGap);

            var btnOk = UIFactory.AccentButton(S.Confirm, 0, 0, 140, FormKit.ControlH);
            btnOk.Click += (s, e) =>
            {
                SelectedSheets = list.CheckedItems.Cast<SheetOption>().Select(o => o.Name).ToList();
                if (SelectedSheets.Count == 0)
                {
                    lblInfo.ForeColor = ThemeManager.Danger;
                    lblInfo.Text = S.NoSheetSelected;
                    return;
                }
                DialogResult = DialogResult.OK; Close();
            };
            var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 110, FormKit.ControlH);
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            var row = new FormKit.Row(this, FormKit.CardPad, stack.Y, FormKit.ControlH);
            row.Add(btnOk); row.Add(btnCancel);
            ResponsiveDialog.Fit(this, 500, Math.Max(500, stack.Y + FormKit.ControlH + FormKit.CardPad));
        }

        private sealed class SheetOption(string name, string label)
        {
            public string Name { get; } = name;
            private readonly string label = label;
            public override string ToString() => label;
        }
    }
}
