using System.Diagnostics;
using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Lightweight configuration for a user-owned report template. Excel and Word remain the
/// authoring surface for visual design; this dialog stores only the export settings and offers
/// copyable, plain Persian field names.
/// </summary>
public class ReportTemplateDialog : Form
{
    private readonly string reportKey;
    private readonly List<TemplateFieldOption> fieldOptions;
    private ReportTemplateLayout layout;

    private Panel setupPanel = null!;
    private Panel fieldPanel = null!;
    private Panel bottomPanel = null!;

    private ModernInput txtTemplatePath = null!;
    private ModernInput txtStartRow = null!;
    private ModernInput txtStartColumn = null!;
    private ModernInput txtFieldDefinitionRow = null!;
    private ModernInput txtEndRow = null!;
    private ModernInput txtMinimumRows = null!;
    private ModernInput txtMaximumRows = null!;
    private ModernInput txtFieldSearch = null!;
    private ModernInput txtSelectedField = null!;

    private ComboBox cmbSheet = null!;
    private ComboBox cmbField = null!;

    private ModernTextLabel lblTitle = null!;
    private ModernTextLabel lblHint = null!;
    private ModernTextLabel lblPath = null!;
    private ModernTextLabel lblSheet = null!;
    private ModernTextLabel lblStartRow = null!;
    private ModernTextLabel lblStartColumn = null!;
    private ModernTextLabel lblFieldDefinitionRow = null!;
    private ModernTextLabel lblEndRow = null!;
    private ModernTextLabel lblMinimumRows = null!;
    private ModernTextLabel lblMaximumRows = null!;
    private ModernTextLabel lblSheetHint = null!;
    private ModernTextLabel lblFields = null!;
    private ModernTextLabel lblFieldsHint = null!;
    private ModernTextLabel lblFieldSearch = null!;
    private ModernTextLabel lblFieldChoice = null!;
    private ModernTextLabel lblSelectedField = null!;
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
        fieldOptions = fields
            .Concat(ReportTemplateService.GeneralFields)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(field => new TemplateFieldOption(field))
            .ToList();

        layout = ReportTemplateLayoutStore.Load(reportKey);
        layout.FieldPlacements ??= [];

        Text = $"{S.ConfigureTemplate} — {reportTitle}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        // Excel exposes one extra mapping-row setting; leave the compact field selector enough
        // room below the setup area rather than making it overlap the dialog footer.
        ClientSize = new Size(900, 760);
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;

        BuildUI(reportTitle);
        ApplyLayoutToInputs();
        ResponsiveDialog.Fit(this, 900, 760);
    }

    /// <summary>
    /// A saved template is applied before the dialog has a native handle. Reflow once the dialog
    /// is actually visible as well, so a preselected .xlsx gets the exact same layout as a file
    /// chosen through Browse after the window opens.
    /// </summary>
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        BeginInvoke((MethodInvoker)(() =>
        {
            if (IsDisposed) return;
            RefreshTemplateKind();
            LayoutSetupPanel();
            LayoutFieldPanel();
            LayoutBottomPanel();
        }));
    }

    private void BuildUI(string reportTitle)
    {
        // The fill panel is added first, then the fixed top and bottom regions. No document is
        // opened, rendered, or scanned while this dialog is being constructed.
        fieldPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(FormKit.PagePad),
            BackColor = ThemeManager.BackCard,
        };
        fieldPanel.Paint += (sender, args) => FormKit.DrawFrame(args.Graphics, ThemeManager.Border, fieldPanel.ClientRectangle);
        Controls.Add(fieldPanel);

        bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            BackColor = ThemeManager.BackDark,
        };
        Controls.Add(bottomPanel);

        setupPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 360,
            BackColor = ThemeManager.BackDark,
        };
        Controls.Add(setupPanel);

        BuildSetupPanel(reportTitle);
        BuildFieldPanel();
        BuildBottomPanel();

        // Subscribe after every referenced child exists. Docking may resize a panel while it is
        // being created, and an early layout was the cause of saved-template controls drifting.
        setupPanel.Resize += (sender, args) => LayoutSetupPanel();
        fieldPanel.Resize += (sender, args) => LayoutFieldPanel();
        bottomPanel.Resize += (sender, args) => LayoutBottomPanel();
        LayoutSetupPanel();
        LayoutFieldPanel();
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

        lblFieldDefinitionRow = FormKit.Caption(S.TemplateFieldRow);
        setupPanel.Controls.Add(lblFieldDefinitionRow);
        txtFieldDefinitionRow = NumericInput();
        txtFieldDefinitionRow.PlaceholderText = "خالی = خودکار";
        setupPanel.Controls.Add(txtFieldDefinitionRow);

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

        // Compact layout: use the red in-field frame and tooltip rather than labels that
        // would overlap the adjacent setup controls.
        LiveValidation.Attach(txtTemplatePath, () =>
        {
            string path = txtTemplatePath.Text.Trim();
            if (path.Length == 0) return S.TemplateFileRequired;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension is ".xlsx" or ".doc" or ".docx"
                ? null : S.TemplateFileRequired;
        }, showMessage: false);
        LiveValidation.Attach(txtStartRow, () =>
            !TryParseOptionalPositive(txtStartRow.Text, out int value) || value <= 0
                ? S.InvalidPositiveNumber : null, showMessage: false);
        LiveValidation.Attach(txtStartColumn, () =>
            !TryParseColumn(txtStartColumn.Text, out _) ? S.InvalidPositiveNumber : null, showMessage: false);
        LiveValidation.Attach(txtFieldDefinitionRow, () =>
            !TryParseOptionalPositive(txtFieldDefinitionRow.Text, out _)
                ? S.InvalidTemplateFieldRow : null, showMessage: false);
        LiveValidation.Attach(txtEndRow, () =>
            !TryParseOptionalPositive(txtEndRow.Text, out _)
                ? S.InvalidTemplateDataEnd : null, showMessage: false);
        LiveValidation.Attach(txtMinimumRows, () =>
            !TryParseOptionalPositive(txtMinimumRows.Text, out int value) || value <= 0
                ? S.InvalidPositiveNumber : null, showMessage: false);
        LiveValidation.Attach(txtMaximumRows, () =>
            !TryParseOptionalPositive(txtMaximumRows.Text, out int value) || value <= 0
                ? S.InvalidPositiveNumber : null, showMessage: false);
    }

    private void BuildFieldPanel()
    {
        lblFields = FormKit.Caption(S.TemplateFields, color: ThemeManager.TextPrimary, font: ThemeManager.BodyBold);
        fieldPanel.Controls.Add(lblFields);

        lblFieldsHint = new ModernTextLabel
        {
            Text = S.TemplateWorkflowHint,
            Font = ThemeManager.Tiny,
            ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        fieldPanel.Controls.Add(lblFieldsHint);

        lblFieldSearch = FormKit.Caption(S.TemplateFieldSearch);
        fieldPanel.Controls.Add(lblFieldSearch);
        txtFieldSearch = UIFactory.ModernTextBox(0, 0, 300);
        txtFieldSearch.PlaceholderText = S.TemplateFieldSearch;
        txtFieldSearch.TextChanged += (sender, args) => PopulateFieldChoices();
        fieldPanel.Controls.Add(txtFieldSearch);

        lblFieldChoice = FormKit.Caption(S.SelectTemplateField);
        fieldPanel.Controls.Add(lblFieldChoice);
        cmbField = UIFactory.ModernCombo(0, 0, 300);
        cmbField.SelectedIndexChanged += (sender, args) => UpdateSelectedField();
        fieldPanel.Controls.Add(cmbField);

        lblSelectedField = FormKit.Caption(S.SelectedTemplateToken);
        fieldPanel.Controls.Add(lblSelectedField);
        txtSelectedField = UIFactory.ModernTextBox(0, 0, 300);
        txtSelectedField.ReadOnly = true;
        txtSelectedField.TabStop = false;
        fieldPanel.Controls.Add(txtSelectedField);

        btnCopyField = UIFactory.AccentButton(S.CopyTemplateField, 0, 0, 138, FormKit.InputH);
        btnCopyField.Click += BtnCopyField_Click;
        fieldPanel.Controls.Add(btnCopyField);

        PopulateFieldChoices();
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

        lblTitle.Location = new Point(width - margin - lblTitle.Width, 10);
        lblHint.MaximumSize = new Size(contentWidth, 26);
        lblHint.Location = new Point(margin, 39);
        lblHint.Size = new Size(contentWidth, 26);

        lblPath.Location = new Point(width - margin - lblPath.Width, 69);
        const int pathTop = 88;
        int right = width - margin;
        btnBrowse.Location = new Point(right - btnBrowse.Width, pathTop);
        right = btnBrowse.Left - gap;
        btnOpenEditor.Location = new Point(right - btnOpenEditor.Width, pathTop);
        txtTemplatePath.Location = new Point(margin, pathTop);
        txtTemplatePath.Width = Math.Max(160, btnOpenEditor.Left - gap - margin);

        if (!txtStartRow.Visible) return;

        int fieldWidth = Math.Max(150, (contentWidth - gap * 2) / 3);
        const int firstCaptionTop = 137;
        LayoutSheetField(fieldWidth, firstCaptionTop, width, margin, gap);
        LayoutField(lblStartRow, txtStartRow, 1, fieldWidth, firstCaptionTop, width, margin, gap);
        LayoutField(lblFieldDefinitionRow, txtFieldDefinitionRow, 2, fieldWidth, firstCaptionTop, width, margin, gap);

        const int secondCaptionTop = 205;
        LayoutField(lblStartColumn, txtStartColumn, 0, fieldWidth, secondCaptionTop, width, margin, gap);
        LayoutField(lblEndRow, txtEndRow, 1, fieldWidth, secondCaptionTop, width, margin, gap);
        LayoutField(lblMinimumRows, txtMinimumRows, 2, fieldWidth, secondCaptionTop, width, margin, gap);

        const int thirdCaptionTop = 273;
        LayoutField(lblMaximumRows, txtMaximumRows, 0, fieldWidth, thirdCaptionTop, width, margin, gap);

        lblSheetHint.MaximumSize = new Size(contentWidth, 26);
        lblSheetHint.Location = new Point(margin, 332);
        lblSheetHint.Size = new Size(contentWidth, 26);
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

    private void LayoutFieldPanel()
    {
        const int margin = FormKit.PagePad;
        int width = Math.Max(1, fieldPanel.ClientSize.Width);
        int contentWidth = Math.Max(1, width - margin * 2);

        lblFields.Location = new Point(width - margin - lblFields.Width, 12);
        lblFieldsHint.MaximumSize = new Size(contentWidth, 20);
        lblFieldsHint.Location = new Point(margin, 39);
        lblFieldsHint.Size = new Size(contentWidth, 20);

        lblFieldSearch.Location = new Point(width - margin - lblFieldSearch.Width, 66);
        txtFieldSearch.Location = new Point(margin, 84);
        txtFieldSearch.Width = contentWidth;

        lblFieldChoice.Location = new Point(width - margin - lblFieldChoice.Width, 134);
        cmbField.Location = new Point(margin, 152);
        cmbField.Width = contentWidth;

        lblSelectedField.Location = new Point(width - margin - lblSelectedField.Width, 202);
        btnCopyField.Location = new Point(width - margin - btnCopyField.Width, 220);
        txtSelectedField.Location = new Point(margin, btnCopyField.Top);
        txtSelectedField.Width = Math.Max(160, btnCopyField.Left - FormKit.ColGap - margin);
    }

    private void LayoutBottomPanel()
    {
        const int margin = FormKit.PagePad;
        const int top = 16;
        btnSave.Location = new Point(bottomPanel.ClientSize.Width - margin - btnSave.Width, top);
        btnCancel.Location = new Point(btnSave.Left - FormKit.ItemGap - btnCancel.Width, top);
        lblStatus.Location = new Point(margin, top);
        lblStatus.Size = new Size(Math.Max(1, btnCancel.Left - FormKit.ItemGap - margin), FormKit.ControlH);
    }

    private void ApplyLayoutToInputs()
    {
        txtTemplatePath.Text = layout.TemplatePath;
        txtStartRow.Text = PersianDigits.ToPersian(layout.DataStartRow.ToString());
        txtStartColumn.Text = ExcelColumnName(Math.Max(1, layout.DataStartColumn));
        txtFieldDefinitionRow.Text = layout.FieldDefinitionRow > 0
            ? PersianDigits.ToPersian(layout.FieldDefinitionRow.ToString())
            : string.Empty;
        txtEndRow.Text = layout.DataEndRow > 0 ? PersianDigits.ToPersian(layout.DataEndRow.ToString()) : string.Empty;
        txtMinimumRows.Text = PersianDigits.ToPersian(layout.MinimumRowsPerSheet.ToString());
        txtMaximumRows.Text = PersianDigits.ToPersian(layout.MaximumRowsPerSheet.ToString());

        if (!string.IsNullOrWhiteSpace(layout.SheetName))
        {
            cmbSheet.Items.Clear();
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
        lblFieldDefinitionRow.Visible = txtFieldDefinitionRow.Visible = isExcel;
        lblEndRow.Visible = txtEndRow.Visible = isExcel;
        lblMinimumRows.Visible = txtMinimumRows.Visible = isExcel;
        lblMaximumRows.Visible = txtMaximumRows.Visible = isExcel;
        lblSheetHint.Visible = isExcel;

        int wantedHeight = isExcel ? 360 : 156;
        if (setupPanel.Height != wantedHeight) setupPanel.Height = wantedHeight;
        LayoutSetupPanel();
    }

    private void PopulateFieldChoices()
    {
        if (cmbField is null) return;

        string selectedField = (cmbField.SelectedItem as TemplateFieldOption)?.Field ?? string.Empty;
        string query = txtFieldSearch?.Text.Trim() ?? string.Empty;
        var matches = fieldOptions.Where(option => option.Matches(query)).ToList();

        cmbField.BeginUpdate();
        try
        {
            cmbField.Items.Clear();
            foreach (TemplateFieldOption option in matches) cmbField.Items.Add(option);

            int preferredIndex = matches.FindIndex(option => string.Equals(option.Field, selectedField, StringComparison.OrdinalIgnoreCase));
            cmbField.SelectedIndex = preferredIndex >= 0 ? preferredIndex : (matches.Count > 0 ? 0 : -1);
        }
        finally
        {
            cmbField.EndUpdate();
        }
        UpdateSelectedField();
    }

    private void UpdateSelectedField()
    {
        if (cmbField.SelectedItem is TemplateFieldOption option)
        {
            txtSelectedField.Text = ReportTemplateService.FriendlyFieldName(option.Field);
            btnCopyField.Enabled = true;
            return;
        }

        txtSelectedField.Text = string.Empty;
        btnCopyField.Enabled = false;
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
            // A legacy mapping targets coordinates in a particular workbook. Keep it for the
            // same template, but never silently apply it to a newly chosen file.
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
            string wanted = string.IsNullOrWhiteSpace(cmbSheet.Text) ? layout.SheetName : cmbSheet.Text;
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
        string fieldName = txtSelectedField.Text.Trim();
        if (fieldName.Length == 0) return;

        try
        {
            // Replace the clipboard data object with plain Unicode/text data. This removes a
            // previous Excel range from the clipboard, so Excel always treats Paste as one text
            // value rather than trying to paste a differently sized copied range.
            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, fieldName);
            data.SetData(DataFormats.Text, fieldName);
            Clipboard.SetDataObject(data, copy: true);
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
        int startRow = 2;
        int startColumn = 1;
        int minimum = 1;
        int maximum = 50;
        int fieldDefinitionRow = 0;
        int endRow = 0;

        if (isExcel)
        {
            if (!TryParseOptionalPositive(txtStartRow.Text, out startRow) || startRow <= 0)
            { SetStatus(S.InvalidPositiveNumber); txtStartRow.Focus(); return; }
            if (!TryParseColumn(txtStartColumn.Text, out startColumn))
            { SetStatus(S.InvalidPositiveNumber); txtStartColumn.Focus(); return; }
            if (!TryParseOptionalPositive(txtMinimumRows.Text, out minimum) || minimum <= 0)
            { SetStatus(S.InvalidPositiveNumber); txtMinimumRows.Focus(); return; }
            if (!TryParseOptionalPositive(txtMaximumRows.Text, out maximum) || maximum <= 0)
            { SetStatus(S.InvalidPositiveNumber); txtMaximumRows.Focus(); return; }
        }

        if (isExcel && !TryParseOptionalPositive(txtFieldDefinitionRow.Text, out fieldDefinitionRow))
        {
            SetStatus(S.InvalidTemplateFieldRow);
            return;
        }
        if (isExcel && !TryParseOptionalPositive(txtEndRow.Text, out endRow))
        {
            SetStatus(S.InvalidTemplateDataEnd);
            return;
        }
        if (isExcel && fieldDefinitionRow > 0 && fieldDefinitionRow >= startRow)
        {
            SetStatus(S.TemplateFieldRowBeforeData);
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
            FieldDefinitionRow = isExcel ? fieldDefinitionRow : 0,
            DataEndRow = isExcel ? endRow : 0,
            MinimumRowsPerSheet = minimum,
            MaximumRowsPerSheet = maximum,
            // Mappings from the former visual editor remain export-compatible. New templates use
            // the plain field-name workflow above and do not need a coordinate map.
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

    private static bool TryParseColumn(string? text, out int value)
    {
        value = 0;
        string raw = PersianDigits.ToLatin(text).Trim().ToUpperInvariant();
        if (raw.Length == 0) return false;
        if (int.TryParse(raw, out int numeric) && numeric > 0)
        {
            value = numeric;
            return true;
        }

        try
        {
            int result = 0;
            foreach (char character in raw)
            {
                if (character is < 'A' or > 'Z') return false;
                result = checked(result * 26 + (character - 'A' + 1));
            }
            if (result <= 0) return false;
            value = result;
            return true;
        }
        catch (OverflowException) { return false; }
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
                || Field.Contains(query, StringComparison.OrdinalIgnoreCase);
        }

        public override string ToString() => ReportTemplateService.FriendlyFieldName(Field);
    }
}
