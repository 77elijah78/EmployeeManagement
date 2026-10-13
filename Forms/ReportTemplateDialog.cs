using System.Diagnostics;
using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Lightweight configuration for a user-owned report template. The document is deliberately not
/// rendered in this dialog: Excel and Word remain the authoring surface for all visual design,
/// while this form only stores the small set of export settings and provides copyable Persian
/// tokens.
/// </summary>
public class ReportTemplateDialog : Form
{
    private readonly string reportKey;
    private readonly IReadOnlyList<string> fields;
    private readonly List<TemplateFieldOption> fieldOptions;
    private ReportTemplateLayout layout;

    private Panel setupPanel = null!;
    private Panel tokenPanel = null!;
    private Panel bottomPanel = null!;

    private ModernInput txtTemplatePath = null!;
    private ModernInput txtStartRow = null!;
    private ModernInput txtStartColumn = null!;
    private ModernInput txtEndRow = null!;
    private ModernInput txtMinimumRows = null!;
    private ModernInput txtMaximumRows = null!;
    private ModernInput txtFieldSearch = null!;
    private ModernInput txtSelectedToken = null!;

    private ComboBox cmbSheet = null!;
    private ListBox lstFields = null!;

    private ModernTextLabel lblTitle = null!;
    private ModernTextLabel lblHint = null!;
    private ModernTextLabel lblPath = null!;
    private ModernTextLabel lblSheet = null!;
    private ModernTextLabel lblStartRow = null!;
    private ModernTextLabel lblStartColumn = null!;
    private ModernTextLabel lblEndRow = null!;
    private ModernTextLabel lblMinimumRows = null!;
    private ModernTextLabel lblMaximumRows = null!;
    private ModernTextLabel lblSheetHint = null!;
    private ModernTextLabel lblFields = null!;
    private ModernTextLabel lblFieldsHint = null!;
    private ModernTextLabel lblFieldSearch = null!;
    private ModernTextLabel lblSelectedToken = null!;
    private ModernTextLabel lblStatus = null!;

    private RoundedButton btnBrowse = null!;
    private RoundedButton btnOpenEditor = null!;
    private RoundedButton btnLoadSheets = null!;
    private RoundedButton btnCopyField = null!;
    private RoundedButton btnSave = null!;
    private RoundedButton btnCancel = null!;

    /// <summary>Set only after the user confirms a valid template layout.</summary>
    public ReportTemplateLayout SelectedLayout { get; private set; } = new();

    public ReportTemplateDialog(string reportKey, string reportTitle, IReadOnlyList<string> fields)
    {
        this.reportKey = reportKey;
        this.fields = fields
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        fieldOptions = this.fields
            .Concat(ReportTemplateService.GeneralFields)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(field => new TemplateFieldOption(field))
            .ToList();

        layout = ReportTemplateLayoutStore.Load(reportKey);
        layout.FieldPlacements ??= [];

        Text = $"{S.ConfigureTemplate} — {reportTitle}";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(820, 620);
        Size = new Size(960, 720);
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;

        BuildUI(reportTitle);
        ApplyLayoutToInputs();
    }

    private void BuildUI(string reportTitle)
    {
        // Add the fill region first. The top and bottom regions are then laid out around it by
        // WinForms without loading, parsing, or drawing any part of the selected document.
        tokenPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(FormKit.PagePad),
            BackColor = ThemeManager.BackCard,
        };
        tokenPanel.Paint += (sender, args) => FormKit.DrawFrame(args.Graphics, ThemeManager.Border, tokenPanel.ClientRectangle);
        Controls.Add(tokenPanel);

        bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = FormKit.ControlH + FormKit.PagePad * 2,
            BackColor = ThemeManager.BackDark,
        };
        Controls.Add(bottomPanel);

        setupPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 332,
            BackColor = ThemeManager.BackDark,
        };
        Controls.Add(setupPanel);

        BuildSetupPanel(reportTitle);
        BuildTokenPanel();
        BuildBottomPanel();

        // Docking can raise Resize while a panel is being created. Subscribe only once every
        // referenced child exists, which makes opening the dialog deterministic and immediate.
        setupPanel.Resize += (sender, args) => LayoutSetupPanel();
        tokenPanel.Resize += (sender, args) => LayoutTokenPanel();
        bottomPanel.Resize += (sender, args) => LayoutBottomPanel();
        LayoutSetupPanel();
        LayoutTokenPanel();
        LayoutBottomPanel();
    }

    private void BuildSetupPanel(string reportTitle)
    {
        lblTitle = FormKit.Title($"{S.ConfigureTemplate} — {reportTitle}");
        setupPanel.Controls.Add(lblTitle);

        lblHint = new ModernTextLabel
        {
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.TextSecondary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        setupPanel.Controls.Add(lblHint);

        lblPath = FormKit.Caption(S.TemplateFile);
        setupPanel.Controls.Add(lblPath);
        txtTemplatePath = UIFactory.ModernTextBox(0, 0, 300, rtl: false, usePersianDigits: false);
        txtTemplatePath.PlaceholderText = "C:\\Templates\\Report.xlsx";
        txtTemplatePath.Leave += (sender, args) => RefreshTemplateKind();
        setupPanel.Controls.Add(txtTemplatePath);

        btnBrowse = UIFactory.GhostButton(S.BrowseFile, 0, 0, 112, FormKit.InputH);
        btnBrowse.Click += BtnBrowse_Click;
        setupPanel.Controls.Add(btnBrowse);

        btnOpenEditor = UIFactory.GhostButton(S.OpenTemplateEditor, 0, 0, 174, FormKit.InputH);
        btnOpenEditor.Click += BtnOpenEditor_Click;
        setupPanel.Controls.Add(btnOpenEditor);

        lblSheet = FormKit.Caption(S.TemplateSheet);
        setupPanel.Controls.Add(lblSheet);
        cmbSheet = UIFactory.ModernCombo(0, 0, 180);
        setupPanel.Controls.Add(cmbSheet);
        btnLoadSheets = UIFactory.GhostButton(S.LoadTemplateSheets, 0, 0, 138, FormKit.InputH);
        btnLoadSheets.Click += BtnLoadSheets_Click;
        setupPanel.Controls.Add(btnLoadSheets);

        lblStartRow = FormKit.Caption(S.DataStartRow);
        setupPanel.Controls.Add(lblStartRow);
        txtStartRow = NumericInput();
        setupPanel.Controls.Add(txtStartRow);

        lblStartColumn = FormKit.Caption(S.DataStartColumn);
        setupPanel.Controls.Add(lblStartColumn);
        txtStartColumn = ColumnInput();
        setupPanel.Controls.Add(txtStartColumn);

        lblEndRow = FormKit.Caption(S.DataEndRow);
        setupPanel.Controls.Add(lblEndRow);
        txtEndRow = NumericInput();
        setupPanel.Controls.Add(txtEndRow);

        lblMinimumRows = FormKit.Caption(S.MinimumRowsPerSheet);
        setupPanel.Controls.Add(lblMinimumRows);
        txtMinimumRows = NumericInput();
        setupPanel.Controls.Add(txtMinimumRows);

        lblMaximumRows = FormKit.Caption(S.MaximumRowsPerSheet);
        setupPanel.Controls.Add(lblMaximumRows);
        txtMaximumRows = NumericInput();
        setupPanel.Controls.Add(txtMaximumRows);

        lblSheetHint = new ModernTextLabel
        {
            Text = S.DataEndRowHint,
            Font = ThemeManager.Tiny,
            ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        setupPanel.Controls.Add(lblSheetHint);
    }

    private void BuildTokenPanel()
    {
        lblFields = FormKit.Caption(S.TemplateFields, color: ThemeManager.TextPrimary, font: ThemeManager.BodyBold);
        tokenPanel.Controls.Add(lblFields);

        lblFieldsHint = new ModernTextLabel
        {
            Text = S.TemplateWorkflowHint,
            Font = ThemeManager.Tiny,
            ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        tokenPanel.Controls.Add(lblFieldsHint);

        lblFieldSearch = FormKit.Caption(S.TemplateFieldSearch);
        tokenPanel.Controls.Add(lblFieldSearch);
        txtFieldSearch = UIFactory.ModernTextBox(0, 0, 300);
        txtFieldSearch.PlaceholderText = S.TemplateFieldSearch;
        txtFieldSearch.TextChanged += (sender, args) => PopulateFieldList();
        tokenPanel.Controls.Add(txtFieldSearch);

        lstFields = UIFactory.ModernList(300, FormKit.ListH);
        lstFields.SelectedIndexChanged += (sender, args) => UpdateSelectedToken();
        tokenPanel.Controls.Add(lstFields);

        lblSelectedToken = FormKit.Caption(S.SelectedTemplateToken);
        tokenPanel.Controls.Add(lblSelectedToken);
        txtSelectedToken = UIFactory.ModernTextBox(0, 0, 300);
        txtSelectedToken.ReadOnly = true;
        txtSelectedToken.TabStop = false;
        tokenPanel.Controls.Add(txtSelectedToken);

        btnCopyField = UIFactory.AccentButton(S.CopyTemplateField, 0, 0, 126, FormKit.InputH);
        btnCopyField.Click += BtnCopyField_Click;
        tokenPanel.Controls.Add(btnCopyField);

        PopulateFieldList();
    }

    private void BuildBottomPanel()
    {
        lblStatus = new ModernTextLabel
        {
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.Danger,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        bottomPanel.Controls.Add(lblStatus);

        btnSave = UIFactory.AccentButton(S.SaveAndUseTemplate, 0, 0, 190, FormKit.ControlH);
        btnSave.Click += BtnSave_Click;
        bottomPanel.Controls.Add(btnSave);

        btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 115, FormKit.ControlH);
        btnCancel.Click += (sender, args) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        bottomPanel.Controls.Add(btnCancel);
    }

    private static ModernInput NumericInput()
    {
        var input = UIFactory.ModernTextBox(0, 0, 150, rtl: false);
        input.TextAlign = HorizontalAlignment.Center;
        return input;
    }

    private static ModernInput ColumnInput()
    {
        var input = UIFactory.ModernTextBox(0, 0, 150, rtl: false, usePersianDigits: false);
        input.TextAlign = HorizontalAlignment.Center;
        return input;
    }

    private void LayoutSetupPanel()
    {
        const int margin = FormKit.PagePad;
        const int gap = FormKit.ColGap;
        int width = Math.Max(1, setupPanel.ClientSize.Width);
        int contentWidth = Math.Max(1, width - margin * 2);

        lblTitle.Location = new Point(width - margin - lblTitle.Width, 12);
        lblHint.MaximumSize = new Size(contentWidth, 44);
        lblHint.Location = new Point(margin, 40);
        lblHint.Size = new Size(contentWidth, 44);

        lblPath.Location = new Point(width - margin - lblPath.Width, 91);
        int pathTop = 112;
        int right = width - margin;
        btnBrowse.Location = new Point(right - btnBrowse.Width, pathTop);
        right = btnBrowse.Left - gap;
        btnOpenEditor.Location = new Point(right - btnOpenEditor.Width, pathTop);
        txtTemplatePath.Location = new Point(margin, pathTop);
        txtTemplatePath.Width = Math.Max(160, btnOpenEditor.Left - gap - margin);

        if (!txtStartRow.Visible) return;

        int fieldWidth = Math.Max(150, (contentWidth - gap * 2) / 3);
        const int firstCaptionTop = 173;
        LayoutSheetField(fieldWidth, firstCaptionTop, width, margin, gap);
        LayoutField(lblStartRow, txtStartRow, 1, fieldWidth, firstCaptionTop, width, margin, gap);
        LayoutField(lblStartColumn, txtStartColumn, 2, fieldWidth, firstCaptionTop, width, margin, gap);

        const int secondCaptionTop = 245;
        LayoutField(lblEndRow, txtEndRow, 0, fieldWidth, secondCaptionTop, width, margin, gap);
        LayoutField(lblMinimumRows, txtMinimumRows, 1, fieldWidth, secondCaptionTop, width, margin, gap);
        LayoutField(lblMaximumRows, txtMaximumRows, 2, fieldWidth, secondCaptionTop, width, margin, gap);

        lblSheetHint.MaximumSize = new Size(contentWidth, 32);
        lblSheetHint.Location = new Point(margin, 315);
        lblSheetHint.Size = new Size(contentWidth, 32);
    }

    private void LayoutSheetField(int fieldWidth, int captionTop, int panelWidth, int margin, int gap)
    {
        int right = panelWidth - margin;
        lblSheet.Location = new Point(right - lblSheet.Width, captionTop);

        int inputTop = captionTop + lblSheet.Height + FormKit.LabelGap;
        btnLoadSheets.Location = new Point(right - btnLoadSheets.Width, inputTop);
        cmbSheet.Location = new Point(right - fieldWidth, inputTop);
        cmbSheet.Width = Math.Max(80, btnLoadSheets.Left - gap - cmbSheet.Left);
    }

    private static void LayoutField(Control caption, Control input, int index, int fieldWidth,
        int captionTop, int panelWidth, int margin, int gap)
    {
        int right = panelWidth - margin - index * (fieldWidth + gap);
        caption.Location = new Point(right - caption.Width, captionTop);
        input.Location = new Point(right - fieldWidth, captionTop + caption.Height + FormKit.LabelGap);
        input.Width = fieldWidth;
    }

    private void LayoutTokenPanel()
    {
        const int margin = FormKit.PagePad;
        int width = Math.Max(1, tokenPanel.ClientSize.Width);
        int height = Math.Max(1, tokenPanel.ClientSize.Height);
        int contentWidth = Math.Max(1, width - margin * 2);

        lblFields.Location = new Point(width - margin - lblFields.Width, 12);
        lblFieldsHint.Location = new Point(margin, 39);
        lblFieldsHint.Size = new Size(contentWidth, 28);

        lblFieldSearch.Location = new Point(width - margin - lblFieldSearch.Width, 74);
        txtFieldSearch.Location = new Point(margin, 95);
        txtFieldSearch.Width = contentWidth;

        int tokenCaptionTop = height - margin - FormKit.ControlH - FormKit.LabelGap - lblSelectedToken.Height;
        lblSelectedToken.Location = new Point(width - margin - lblSelectedToken.Width, tokenCaptionTop);
        btnCopyField.Location = new Point(width - margin - btnCopyField.Width, tokenCaptionTop + lblSelectedToken.Height + FormKit.LabelGap);
        txtSelectedToken.Location = new Point(margin, btnCopyField.Top);
        txtSelectedToken.Width = Math.Max(160, btnCopyField.Left - FormKit.ColGap - margin);

        int listTop = txtFieldSearch.Bottom + FormKit.RowGapSm;
        lstFields.Location = new Point(margin, listTop);
        lstFields.Size = new Size(contentWidth, Math.Max(64, lblSelectedToken.Top - FormKit.RowGapSm - listTop));
    }

    private void LayoutBottomPanel()
    {
        const int margin = FormKit.PagePad;
        btnSave.Location = new Point(bottomPanel.ClientSize.Width - margin - btnSave.Width, margin);
        btnCancel.Location = new Point(btnSave.Left - FormKit.ItemGap - btnCancel.Width, margin);
        lblStatus.Location = new Point(margin, margin);
        lblStatus.Size = new Size(Math.Max(1, btnCancel.Left - FormKit.ItemGap - margin), FormKit.ControlH);
    }

    private void ApplyLayoutToInputs()
    {
        txtTemplatePath.Text = layout.TemplatePath;
        txtStartRow.Text = PersianDigits.ToPersian(layout.DataStartRow.ToString());
        txtStartColumn.Text = ExcelColumnName(Math.Max(1, layout.DataStartColumn));
        txtEndRow.Text = layout.DataEndRow > 0 ? PersianDigits.ToPersian(layout.DataEndRow.ToString()) : string.Empty;
        txtMinimumRows.Text = PersianDigits.ToPersian(layout.MinimumRowsPerSheet.ToString());
        txtMaximumRows.Text = PersianDigits.ToPersian(layout.MaximumRowsPerSheet.ToString());

        if (!string.IsNullOrWhiteSpace(layout.SheetName))
        {
            cmbSheet.Items.Add(layout.SheetName);
            cmbSheet.SelectedIndex = 0;
        }
        RefreshTemplateKind();
    }

    private void RefreshTemplateKind()
    {
        string path = txtTemplatePath.Text.Trim();
        bool isExcel = ReportTemplateService.IsExcelTemplate(path);
        bool isWord = WordTemplateSupport.IsWordTemplate(path);

        lblHint.Text = isExcel
            ? S.TemplateLayoutHint
            : isWord
                ? S.WordTemplateLayoutHint
                : S.TemplateWorkflowHint;
        UpdateFormatVisibility(isExcel);
    }

    private void UpdateFormatVisibility(bool isExcel)
    {
        lblSheet.Visible = cmbSheet.Visible = btnLoadSheets.Visible = isExcel;
        lblStartRow.Visible = txtStartRow.Visible = isExcel;
        lblStartColumn.Visible = txtStartColumn.Visible = isExcel;
        lblEndRow.Visible = txtEndRow.Visible = isExcel;
        lblMinimumRows.Visible = txtMinimumRows.Visible = isExcel;
        lblMaximumRows.Visible = txtMaximumRows.Visible = isExcel;
        lblSheetHint.Visible = isExcel;

        int wantedHeight = isExcel ? 352 : 170;
        if (setupPanel.Height != wantedHeight) setupPanel.Height = wantedHeight;
        LayoutSetupPanel();
    }

    private void PopulateFieldList()
    {
        if (lstFields is null) return;

        string selectedField = (lstFields.SelectedItem as TemplateFieldOption)?.Field ?? string.Empty;
        string query = txtFieldSearch?.Text.Trim() ?? string.Empty;
        var matches = fieldOptions.Where(option => option.Matches(query)).ToList();

        lstFields.BeginUpdate();
        try
        {
            lstFields.Items.Clear();
            foreach (var option in matches) lstFields.Items.Add(option);

            int preferredIndex = matches.FindIndex(option => string.Equals(option.Field, selectedField, StringComparison.OrdinalIgnoreCase));
            lstFields.SelectedIndex = preferredIndex >= 0 ? preferredIndex : (matches.Count > 0 ? 0 : -1);
        }
        finally
        {
            lstFields.EndUpdate();
        }
        UpdateSelectedToken();
    }

    private void UpdateSelectedToken()
    {
        txtSelectedToken.Text = lstFields.SelectedItem is TemplateFieldOption option
            ? ReportTemplateService.DisplayToken(option.Field)
            : string.Empty;
    }

    private void BtnBrowse_Click(object? sender, EventArgs e)
    {
        using var picker = new OpenFileDialog
        {
            Title = S.TemplateFile,
            Filter = "Excel (*.xlsx)|*.xlsx|Word (*.doc;*.docx)|*.doc;*.docx",
            InitialDirectory = AppSettings.TemplateFolderPath,
        };
        if (picker.ShowDialog() != DialogResult.OK) return;

        if (!PathsEqual(picker.FileName, txtTemplatePath.Text))
        {
            // A legacy visual mapping points at coordinates in a particular workbook. Keep it
            // when the same file is reselected, but never apply it to a newly selected template.
            layout.FieldPlacements.Clear();
            layout.SheetName = string.Empty;
            cmbSheet.Items.Clear();
        }

        txtTemplatePath.Text = picker.FileName;
        RefreshTemplateKind();
    }

    private void BtnOpenEditor_Click(object? sender, EventArgs e)
    {
        string path = txtTemplatePath.Text.Trim();
        if (!File.Exists(path))
        {
            SetStatus(S.TemplateFileRequired);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            ShowStatus(S.TemplateOpenedInEditor, ThemeManager.Success);
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message);
        }
    }

    private void BtnLoadSheets_Click(object? sender, EventArgs e)
    {
        string path = txtTemplatePath.Text.Trim();
        if (!File.Exists(path) || !ReportTemplateService.IsExcelTemplate(path))
        {
            SetStatus(S.TemplateFileRequired);
            return;
        }

        try
        {
            string wanted = cmbSheet.Text;
            if (string.IsNullOrWhiteSpace(wanted)) wanted = layout.SheetName;
            var sheets = ReportTemplateService.GetExcelSheetNames(path);

            cmbSheet.BeginUpdate();
            try
            {
                cmbSheet.Items.Clear();
                foreach (string sheet in sheets) cmbSheet.Items.Add(sheet);
                int selected = sheets.Select((sheet, index) => new { sheet, index })
                    .FirstOrDefault(item => string.Equals(item.sheet, wanted, StringComparison.OrdinalIgnoreCase))?.index ?? -1;
                cmbSheet.SelectedIndex = selected >= 0 ? selected : 0;
            }
            finally
            {
                cmbSheet.EndUpdate();
            }
            ShowStatus(S.TemplateSheetHint, ThemeManager.Success);
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message);
        }
    }

    private void BtnCopyField_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txtSelectedToken.Text)) return;
        try
        {
            Clipboard.SetText(txtSelectedToken.Text);
            ShowStatus(S.TemplateFieldCopied, ThemeManager.Success);
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message);
        }
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        string path = txtTemplatePath.Text.Trim();
        if (!File.Exists(path) || !ReportTemplateService.IsSupportedTemplatePath(path))
        {
            SetStatus(S.TemplateFileRequired);
            return;
        }

        bool isExcel = ReportTemplateService.IsExcelTemplate(path);
        int startRow = ParsePositive(txtStartRow.Text, 2);
        int startColumn = ParseColumn(txtStartColumn.Text, 1);
        int minimum = ParsePositive(txtMinimumRows.Text, 1);
        int maximum = ParsePositive(txtMaximumRows.Text, 50);
        int endRow = 0;

        if (isExcel && !TryParseOptionalPositive(txtEndRow.Text, out endRow))
        {
            SetStatus(S.InvalidTemplateDataEnd);
            return;
        }
        if (isExcel && endRow > 0 && endRow < startRow)
        {
            SetStatus(S.InvalidTemplateDataEnd);
            return;
        }
        if (isExcel && maximum < minimum)
        {
            SetStatus(S.InvalidTemplateRows);
            return;
        }
        if (isExcel && endRow > 0 && minimum > endRow - startRow + 1)
        {
            SetStatus(S.DataRegionTooSmall);
            return;
        }

        bool pathChanged = !PathsEqual(path, layout.TemplatePath);
        layout = new ReportTemplateLayout
        {
            TemplatePath = path,
            SheetName = isExcel ? cmbSheet.Text : string.Empty,
            DataStartRow = startRow,
            DataStartColumn = startColumn,
            DataEndRow = isExcel ? endRow : 0,
            MinimumRowsPerSheet = minimum,
            MaximumRowsPerSheet = maximum,
            // Mappings made by the former visual editor remain export-compatible. New templates
            // use the token workflow above and intentionally do not require a cell map.
            FieldPlacements = isExcel && !pathChanged
                ? layout.FieldPlacements.Select(placement => placement.Clone()).ToList()
                : [],
        };

        try
        {
            ReportTemplateLayoutStore.Save(reportKey, layout);
            SelectedLayout = layout.Clone();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message);
        }
    }

    private void SetStatus(string text) => ShowStatus(text, ThemeManager.Danger);

    private void ShowStatus(string text, Color color)
    {
        lblStatus.ForeColor = color;
        lblStatus.Text = text;
    }

    private static int ParsePositive(string? text, int fallback)
        => int.TryParse(PersianDigits.ToLatin(text).Trim(), out int value) && value > 0 ? value : fallback;

    private static bool TryParseOptionalPositive(string? text, out int value)
    {
        string raw = PersianDigits.ToLatin(text).Trim();
        if (raw.Length == 0)
        {
            value = 0;
            return true;
        }
        return int.TryParse(raw, out value) && value > 0;
    }

    private static int ParseColumn(string? text, int fallback)
    {
        string raw = PersianDigits.ToLatin(text).Trim().ToUpperInvariant();
        if (int.TryParse(raw, out int numeric) && numeric > 0) return numeric;
        int result = 0;
        foreach (char character in raw)
        {
            if (character is < 'A' or > 'Z') return fallback;
            result = checked(result * 26 + (character - 'A' + 1));
        }
        return result > 0 ? result : fallback;
    }

    private static string ExcelColumnName(int index)
    {
        var name = new System.Text.StringBuilder();
        while (index > 0)
        {
            index--;
            name.Insert(0, (char)('A' + index % 26));
            index /= 26;
        }
        return name.ToString();
    }

    private static bool PathsEqual(string left, string right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        try
        {
            return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }
    }

    private sealed class TemplateFieldOption
    {
        public TemplateFieldOption(string field) => Field = field;

        public string Field { get; }

        public bool Matches(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            return ReportTemplateService.FriendlyFieldName(Field).Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || ReportTemplateService.DisplayToken(Field).Contains(query, StringComparison.CurrentCultureIgnoreCase);
        }

        public override string ToString()
            => $"{ReportTemplateService.FriendlyFieldName(Field)} — {ReportTemplateService.DisplayToken(Field)}";
    }
}
