using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Selects a Persian month and the structural rows of an attendance-grid workbook. The same
/// compact dialog is used for import and export so a workbook's day headers are interpreted
/// identically in both directions.
/// </summary>
public sealed class MonthlyAttendanceExcelDialog : Form
{
    private const int ContentW = 620;

    private readonly bool exportMode;
    private readonly List<ShamsiMonth> months;
    private readonly MonthlyAttendanceExcelLayout initialLayout;

    private ModernInput txtPath = null!, txtHeaderRow = null!, txtDataStartRow = null!, txtDataEndRow = null!, txtInfo = null!;
    private ComboBox cmbSheet = null!, cmbMonth = null!;
    private RoundedButton btnConfirm = null!;

    public MonthlyAttendanceExcelLayout SelectedLayout { get; private set; } = new();
    public ShamsiMonth SelectedMonth { get; private set; }

    public MonthlyAttendanceExcelDialog(bool exportMode, MonthlyAttendanceExcelLayout? initialLayout = null)
    {
        this.exportMode = exportMode;
        this.initialLayout = (initialLayout ?? MonthlyAttendanceExcelLayoutStore.Load()).Clone();
        months = ShamsiDate.GetSelectableMonths().ToList();
        var (currentYear, currentMonth, _) = ShamsiDate.GetParts(DateTime.Today);
        SelectedMonth = months.FirstOrDefault(month => month.Year == currentYear && month.Month == currentMonth);
        BuildUI();
        ApplyInitialLayout();
    }

    private void BuildUI()
    {
        string title = exportMode ? S.MonthlyAttendanceExcelExport : S.MonthlyAttendanceExcelImport;
        Text = $"{title} — {AppSettings.CompanyName}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        RightToLeft = RightToLeft.Yes;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;

        int y = FormKit.CardPad;
        var heading = FormKit.Title(title);
        Place(heading, y, ContentW);
        y += heading.Height + FormKit.RowGapSm;

        var hint = FormKit.Note(exportMode ? S.MonthlyAttendanceLayoutHint : S.MonthlyAttendanceImportHint,
            ThemeManager.Small, ThemeManager.TextSecondary, ContentW);
        Place(hint, y, ContentW);
        y += hint.Height + FormKit.RowGap;

        var pathLabel = AddCaption(exportMode ? S.TemplateFile : S.ImportExcel, y);
        txtPath = UIFactory.ModernTextBox(0, 0, 360, rtl: false, usePersianDigits: false);
        txtPath.ReadOnly = true;
        txtPath.PlaceholderText = "C:\\Templates\\Attendance.xlsx";
        var btnBrowse = UIFactory.GhostButton(S.BrowseFile, 0, 0, 118, FormKit.InputH);
        btnBrowse.Click += BtnBrowse_Click;
        int pathTop = y + pathLabel.Height + FormKit.LabelGap;
        Place(btnBrowse, pathTop, 118);
        if (exportMode)
        {
            var btnStandard = UIFactory.GhostButton(S.MonthlyAttendanceStandardTemplate, 0, 0, 118, FormKit.InputH);
            btnStandard.Click += (sender, args) => UseStandardTemplate();
            int standardMargin = FormKit.CardPad + btnBrowse.Width + FormKit.ColGap;
            Place(btnStandard, pathTop, 118, standardMargin);
            int inputMargin = standardMargin + btnStandard.Width + FormKit.ColGap;
            Place(txtPath, pathTop, ContentW - (inputMargin - FormKit.CardPad), inputMargin);
        }
        else
        {
            Place(txtPath, pathTop, ContentW - btnBrowse.Width - FormKit.ColGap,
                FormKit.CardPad + btnBrowse.Width + FormKit.ColGap);
        }
        y += pathLabel.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        var sheetLabel = AddCaption(S.TemplateSheet, y);
        cmbSheet = UIFactory.ModernCombo(0, 0, 280);
        var btnSheets = UIFactory.GhostButton(S.LoadTemplateSheets, 0, 0, 158, FormKit.InputH);
        btnSheets.Click += (sender, args) => LoadSheets();
        Place(btnSheets, y + sheetLabel.Height + FormKit.LabelGap, 158);
        Place(cmbSheet, y + sheetLabel.Height + FormKit.LabelGap, ContentW - btnSheets.Width - FormKit.ColGap,
            FormKit.CardPad + btnSheets.Width + FormKit.ColGap);
        y += sheetLabel.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        int third = (ContentW - FormKit.ColGap * 2) / 3;
        int middleMargin = FormKit.CardPad + third + FormKit.ColGap;
        int leftMargin = FormKit.CardPad + (third + FormKit.ColGap) * 2;
        var headerLabel = AddCaption(S.HeaderRowNum, y, FormKit.CardPad);
        var dataLabel = AddCaption(S.DataStartRow, y, middleMargin);
        var endLabel = AddCaption(S.MonthlyAttendanceDataEndRow, y, leftMargin);
        txtHeaderRow = NumericInput();
        txtDataStartRow = NumericInput();
        txtDataEndRow = NumericInput();
        txtDataEndRow.PlaceholderText = "خالی";
        Place(txtHeaderRow, y + headerLabel.Height + FormKit.LabelGap, third, FormKit.CardPad);
        Place(txtDataStartRow, y + dataLabel.Height + FormKit.LabelGap, third, middleMargin);
        Place(txtDataEndRow, y + endLabel.Height + FormKit.LabelGap, third, leftMargin);
        LiveValidation.Attach(txtHeaderRow, () =>
            !TryParseOptionalPositive(txtHeaderRow.Text, out int value) || value <= 0
                ? S.InvalidPositiveNumber : null, showMessage: false);
        LiveValidation.Attach(txtDataStartRow, () =>
            !TryParseOptionalPositive(txtDataStartRow.Text, out int value) || value <= 0
                ? S.InvalidPositiveNumber : null, showMessage: false);
        LiveValidation.Attach(txtDataEndRow, () =>
            !TryParseOptionalPositive(txtDataEndRow.Text, out _)
                ? S.MonthlyAttendanceInvalidEndRow : null, showMessage: false);
        y += Math.Max(headerLabel.Height, Math.Max(dataLabel.Height, endLabel.Height))
             + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        var monthLabel = AddCaption(S.AttendanceMonth, y);
        cmbMonth = UIFactory.ModernCombo(0, 0, ContentW);
        foreach (ShamsiMonth month in months) cmbMonth.Items.Add(month);
        int selectedMonthIndex = months.FindIndex(month => month.Equals(SelectedMonth));
        cmbMonth.SelectedIndex = selectedMonthIndex >= 0 ? selectedMonthIndex : (months.Count == 0 ? -1 : 0);
        Place(cmbMonth, y + monthLabel.Height + FormKit.LabelGap, ContentW);
        y += monthLabel.Height + FormKit.LabelGap + FormKit.InputH + FormKit.RowGap;

        txtInfo = UIFactory.ModernTextBox(0, 0, ContentW);
        txtInfo.ReadOnly = true;
        txtInfo.Multiline = true;
        txtInfo.UseSingleLineLayout = false;
        txtInfo.WordWrap = true;
        txtInfo.ScrollBars = ScrollBars.Vertical;
        txtInfo.TextAlign = HorizontalAlignment.Right;
        txtInfo.Size = new Size(ContentW, 56);
        Place(txtInfo, y, ContentW);
        y += txtInfo.Height + FormKit.RowGapSm;

        btnConfirm = UIFactory.AccentButton(exportMode ? S.ExportMonthlyAttendance : S.ImportExcel,
            0, 0, 180, FormKit.ControlH);
        btnConfirm.Click += BtnConfirm_Click;
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 110, FormKit.ControlH);
        btnCancel.Click += (sender, args) => Close();
        var actions = new FormKit.Row(this, FormKit.CardPad, y, FormKit.ControlH);
        actions.Add(btnConfirm);
        actions.Add(btnCancel);

        int designWidth = ContentW + FormKit.CardPad * 2;
        int designHeight = y + FormKit.ControlH + FormKit.CardPad;
        ClientSize = new Size(designWidth, designHeight);
        ResponsiveDialog.Fit(this, designWidth, designHeight);
    }

    private void ApplyInitialLayout()
    {
        txtPath.Text = initialLayout.TemplatePath;
        txtHeaderRow.Text = PersianDigits.ToPersian(Math.Max(1, initialLayout.HeaderRow).ToString());
        txtDataStartRow.Text = PersianDigits.ToPersian(Math.Max(2, initialLayout.DataStartRow).ToString());
        txtDataEndRow.Text = initialLayout.DataEndRow > 0
            ? PersianDigits.ToPersian(initialLayout.DataEndRow.ToString())
            : string.Empty;

        if (!string.IsNullOrWhiteSpace(initialLayout.SheetName))
        {
            cmbSheet.Items.Add(initialLayout.SheetName);
            cmbSheet.SelectedIndex = 0;
        }
        if (File.Exists(txtPath.Text)) LoadSheets();
    }

    private void UseStandardTemplate()
    {
        txtPath.Clear();
        cmbSheet.Items.Clear();
        ShowInfo(S.MonthlyAttendanceLayoutHint, ThemeManager.Success);
    }

    private void BtnBrowse_Click(object? sender, EventArgs e)
    {
        using var picker = new OpenFileDialog
        {
            Title = exportMode ? S.TemplateFile : S.ImportExcel,
            Filter = "Excel (*.xlsx)|*.xlsx",
            InitialDirectory = File.Exists(txtPath.Text)
                ? Path.GetDirectoryName(txtPath.Text) ?? AppSettings.TemplateFolderPath
                : AppSettings.TemplateFolderPath,
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        txtPath.Text = picker.FileName;
        cmbSheet.Items.Clear();
        LoadSheets();
    }

    private void LoadSheets()
    {
        string path = txtPath.Text.Trim();
        if (!File.Exists(path))
        {
            ShowInfo(S.MonthlyAttendanceTemplateRequired, ThemeManager.Danger);
            return;
        }

        try
        {
            string wanted = cmbSheet.Text;
            IReadOnlyList<string> sheets = MonthlyAttendanceExcelService.GetSheetNames(path);
            cmbSheet.BeginUpdate();
            try
            {
                cmbSheet.Items.Clear();
                foreach (string sheet in sheets) cmbSheet.Items.Add(sheet);
                int selected = sheets.ToList().FindIndex(sheet =>
                    string.Equals(sheet, wanted, StringComparison.OrdinalIgnoreCase));
                cmbSheet.SelectedIndex = selected >= 0 ? selected : 0;
            }
            finally
            {
                cmbSheet.EndUpdate();
            }
            ShowInfo(S.TemplateSheetHint, ThemeManager.Success);
        }
        catch (Exception exception)
        {
            ShowInfo(exception.Message, ThemeManager.Danger);
        }
    }

    private void BtnConfirm_Click(object? sender, EventArgs e)
    {
        string path = txtPath.Text.Trim();
        bool hasTemplate = !string.IsNullOrWhiteSpace(path);
        if ((!exportMode && !hasTemplate)
            || (hasTemplate && (!File.Exists(path)
                || !string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase))))
        {
            ShowInfo(S.MonthlyAttendanceTemplateRequired, ThemeManager.Danger);
            return;
        }
        if (cmbMonth.SelectedItem is not ShamsiMonth month)
        {
            ShowInfo(S.AttendanceMonth, ThemeManager.Danger);
            return;
        }

        if (!TryParseOptionalPositive(txtHeaderRow.Text, out int headerRow) || headerRow <= 0)
        {
            ShowInfo(S.InvalidPositiveNumber, ThemeManager.Danger);
            txtHeaderRow.Focus();
            return;
        }
        if (!TryParseOptionalPositive(txtDataStartRow.Text, out int dataStartRow) || dataStartRow <= 0)
        {
            ShowInfo(S.InvalidPositiveNumber, ThemeManager.Danger);
            txtDataStartRow.Focus();
            return;
        }
        if (!TryParseOptionalPositive(txtDataEndRow.Text, out int dataEndRow))
        {
            ShowInfo(S.MonthlyAttendanceInvalidEndRow, ThemeManager.Danger);
            return;
        }
        if (dataStartRow <= headerRow)
        {
            ShowInfo(S.MonthlyAttendanceInvalidRows, ThemeManager.Danger);
            return;
        }
        if (dataEndRow > 0 && dataEndRow < dataStartRow)
        {
            ShowInfo(S.MonthlyAttendanceInvalidEndRow, ThemeManager.Danger);
            return;
        }

        SelectedLayout = new MonthlyAttendanceExcelLayout
        {
            TemplatePath = path,
            SheetName = hasTemplate ? cmbSheet.Text : S.MonthlyAttendanceDefaultSheet,
            HeaderRow = headerRow,
            DataStartRow = dataStartRow,
            DataEndRow = dataEndRow,
        };
        SelectedMonth = month;

        if (exportMode)
        {
            try { MonthlyAttendanceExcelLayoutStore.Save(SelectedLayout); }
            catch (Exception exception)
            {
                ShowInfo(exception.Message, ThemeManager.Danger);
                return;
            }
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private ModernTextLabel AddCaption(string text, int top, int margin = FormKit.CardPad)
    {
        var label = FormKit.Caption(text);
        FormKit.Right(this, label, margin, top);
        return label;
    }

    private void Place(Control control, int top, int width, int margin = FormKit.CardPad)
        => FormKit.Right(this, control, margin, top, width);

    private static ModernInput NumericInput()
    {
        var input = UIFactory.ModernTextBox(0, 0, 120, rtl: false);
        input.TextAlign = HorizontalAlignment.Center;
        return input;
    }

    private static bool TryParseOptionalPositive(string? value, out int parsed)
    {
        string raw = PersianDigits.ToLatin(value).Trim();
        if (raw.Length == 0)
        {
            parsed = 0;
            return true;
        }
        return int.TryParse(raw, out parsed) && parsed > 0;
    }

    private void ShowInfo(string text, Color color)
    {
        txtInfo.ForeColor = color;
        txtInfo.Text = text;
    }
}
