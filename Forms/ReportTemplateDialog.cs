using System.Diagnostics;
using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Lets a user choose a Word/Excel report template, inspect the real source layout, and define a
/// precise repeating Excel data region. Excel mappings are stored beside the layout rather than
/// rewriting the user's original file; Word/Excel can be opened in their native application for
/// pixel-accurate graphical personalisation.
/// </summary>
public class ReportTemplateDialog : Form
{
    private readonly string reportKey;
    private readonly IReadOnlyList<string> fields;
    private ReportTemplateLayout layout;

    private Panel top = null!, previewPanel = null!;
    private ModernInput txtTemplatePath = null!, txtStartRow = null!, txtStartColumn = null!, txtMinimumRows = null!, txtMaximumRows = null!;
    private ComboBox cmbSheet = null!, cmbField = null!;
    private ModernTextLabel lblHint = null!, lblPreviewInfo = null!, lblStatus = null!, lblSelectedCell = null!;
    private Label lblSheet = null!, lblStart = null!, lblStartColumn = null!, lblMinimum = null!, lblMaximum = null!, lblField = null!;
    private RoundedButton btnOpenEditor = null!, btnReload = null!, btnPlaceField = null!, btnRemoveField = null!, btnCopyField = null!;
    private DataGridView excelPreview = null!;
    private RichTextBox wordPreview = null!;

    /// <summary>Set only after the user confirms a valid template layout.</summary>
    public ReportTemplateLayout SelectedLayout { get; private set; } = new();

    public ReportTemplateDialog(string reportKey, string reportTitle, IReadOnlyList<string> fields)
    {
        this.reportKey = reportKey;
        this.fields = fields
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        layout = ReportTemplateLayoutStore.Load(reportKey);
        layout.FieldPlacements ??= [];

        Text = $"{S.ConfigureTemplate} — {reportTitle}";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(840, 620);
        Size = new Size(1100, 780);
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;
        BuildUI(reportTitle);
        ApplyLayoutToInputs();
        if (File.Exists(layout.TemplatePath)) LoadTemplatePreview();
    }

    private void BuildUI(string reportTitle)
    {
        top = new Panel { Dock = DockStyle.Top, Height = 370, BackColor = ThemeManager.BackDark };
        Controls.Add(top);

        var title = FormKit.Title($"{S.ConfigureTemplate} — {reportTitle}");
        title.Name = "Title";
        top.Controls.Add(title);

        lblHint = new ModernTextLabel
        {
            Name = "Hint",
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.TextSecondary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        top.Controls.Add(lblHint);

        var pathCaption = FormKit.Caption(S.TemplateFile);
        pathCaption.Name = "PathCaption";
        top.Controls.Add(pathCaption);

        txtTemplatePath = UIFactory.ModernTextBox(0, 0, 300, rtl: false, usePersianDigits: false);
        txtTemplatePath.Name = "TemplatePath";
        txtTemplatePath.PlaceholderText = "C:\\Templates\\Report.xlsx";
        txtTemplatePath.Leave += (sender, args) => LoadTemplatePreview();
        top.Controls.Add(txtTemplatePath);

        var browse = UIFactory.GhostButton(S.BrowseFile, 0, 0, 108, FormKit.InputH);
        browse.Name = "Browse";
        browse.Click += BtnBrowse_Click;
        top.Controls.Add(browse);

        btnOpenEditor = UIFactory.GhostButton(S.OpenTemplateEditor, 0, 0, 154, FormKit.InputH);
        btnOpenEditor.Name = "OpenEditor";
        btnOpenEditor.Click += BtnOpenEditor_Click;
        top.Controls.Add(btnOpenEditor);

        btnReload = UIFactory.GhostButton(S.RefreshPreview, 0, 0, 128, FormKit.InputH);
        btnReload.Name = "Reload";
        btnReload.Click += (sender, args) => LoadTemplatePreview();
        top.Controls.Add(btnReload);

        lblSheet = FormKit.Caption(S.TemplateSheet);
        lblSheet.Name = "SheetCaption";
        top.Controls.Add(lblSheet);
        cmbSheet = UIFactory.ModernCombo(0, 0, 180);
        cmbSheet.Name = "Sheet";
        cmbSheet.SelectedIndexChanged += CmbSheet_SelectedIndexChanged;
        top.Controls.Add(cmbSheet);

        lblStart = FormKit.Caption(S.DataStartRow);
        lblStart.Name = "StartCaption";
        top.Controls.Add(lblStart);
        txtStartRow = NumericInput();
        txtStartRow.Name = "Start";
        txtStartRow.TextChanged += (sender, args) => HighlightConfiguredRegion();
        top.Controls.Add(txtStartRow);

        lblStartColumn = FormKit.Caption(S.DataStartColumn);
        lblStartColumn.Name = "StartColumnCaption";
        top.Controls.Add(lblStartColumn);
        txtStartColumn = ColumnInput();
        txtStartColumn.Name = "StartColumn";
        txtStartColumn.TextChanged += (sender, args) => HighlightConfiguredRegion();
        top.Controls.Add(txtStartColumn);

        lblMinimum = FormKit.Caption(S.MinimumRowsPerSheet);
        lblMinimum.Name = "MinimumCaption";
        top.Controls.Add(lblMinimum);
        txtMinimumRows = NumericInput();
        txtMinimumRows.Name = "Minimum";
        top.Controls.Add(txtMinimumRows);

        lblMaximum = FormKit.Caption(S.MaximumRowsPerSheet);
        lblMaximum.Name = "MaximumCaption";
        top.Controls.Add(lblMaximum);
        txtMaximumRows = NumericInput();
        txtMaximumRows.Name = "Maximum";
        top.Controls.Add(txtMaximumRows);

        lblField = FormKit.Caption(S.SelectTemplateField, color: ThemeManager.TextMuted, font: ThemeManager.SmallBold);
        lblField.Name = "FieldCaption";
        top.Controls.Add(lblField);
        cmbField = UIFactory.ModernCombo(0, 0, 280);
        cmbField.Name = "Field";
        foreach (string field in this.fields.Concat(ReportTemplateService.GeneralFields)
            .Distinct(StringComparer.OrdinalIgnoreCase))
            cmbField.Items.Add(new TemplateFieldOption(field));
        if (cmbField.Items.Count > 0) cmbField.SelectedIndex = 0;
        top.Controls.Add(cmbField);

        btnPlaceField = UIFactory.AccentButton(S.PlaceTemplateField, 0, 0, 134, FormKit.InputH);
        btnPlaceField.Name = "PlaceField";
        btnPlaceField.Click += BtnPlaceField_Click;
        top.Controls.Add(btnPlaceField);

        btnRemoveField = UIFactory.GhostButton(S.RemoveTemplateField, 0, 0, 132, FormKit.InputH);
        btnRemoveField.Name = "RemoveField";
        btnRemoveField.Click += BtnRemoveField_Click;
        top.Controls.Add(btnRemoveField);

        btnCopyField = UIFactory.GhostButton(S.CopyTemplateField, 0, 0, 108, FormKit.InputH);
        btnCopyField.Name = "CopyField";
        btnCopyField.Click += BtnCopyField_Click;
        top.Controls.Add(btnCopyField);

        lblSelectedCell = new ModernTextLabel
        {
            Name = "SelectedCell",
            Font = ThemeManager.Tiny,
            ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        top.Controls.Add(lblSelectedCell);

        // Subscribe only after every control used by LayoutTopControls exists. Docking the panel
        // can raise Resize immediately, before the form has finished creating its children.
        top.Resize += (sender, args) => LayoutTopControls();

        previewPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(FormKit.PagePad), BackColor = ThemeManager.BackDark };
        Controls.Add(previewPanel);
        var previewTitle = FormKit.Caption(S.TemplatePreview, color: ThemeManager.TextPrimary, font: ThemeManager.BodyBold);
        previewTitle.Dock = DockStyle.Top;
        previewTitle.Height = FormKit.CaptionH + 4;
        previewPanel.Controls.Add(previewTitle);

        lblPreviewInfo = new ModernTextLabel
        {
            Dock = DockStyle.Top,
            Height = FormKit.CaptionH + 4,
            Font = ThemeManager.Tiny,
            ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        previewPanel.Controls.Add(lblPreviewInfo);

        var previewFrame = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(FormKit.BorderInset),
            BackColor = ThemeManager.BackMedium,
        };
        previewFrame.Paint += (sender, args) => FormKit.DrawFrame(args.Graphics, ThemeManager.Border, previewFrame.ClientRectangle);
        previewPanel.Controls.Add(previewFrame);

        excelPreview = UIFactory.ModernGrid();
        excelPreview.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        excelPreview.RowHeadersVisible = true;
        excelPreview.RowHeadersWidth = 54;
        excelPreview.ReadOnly = true;
        excelPreview.MultiSelect = false;
        excelPreview.SelectionMode = DataGridViewSelectionMode.CellSelect;
        excelPreview.Visible = false;
        excelPreview.SelectionChanged += (sender, args) => UpdateSelectedCellLabel();
        previewFrame.Controls.Add(excelPreview);

        // The native editor button is intentionally offered alongside this bounded structural
        // preview. Word's floating shapes, section geometry, headers and other drawing features
        // can then be seen and edited exactly rather than approximated by a plain text control.
        wordPreview = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(252, 252, 250),
            ForeColor = Color.FromArgb(32, 39, 52),
            Font = ThemeManager.Body,
            RightToLeft = RightToLeft.Yes,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            WordWrap = true,
            DetectUrls = false,
            Visible = false,
        };
        previewFrame.Controls.Add(wordPreview);

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = FormKit.ControlH + FormKit.PagePad * 2, BackColor = ThemeManager.BackDark };
        Controls.Add(bottom);
        lblStatus = new ModernTextLabel
        {
            Name = "Status",
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.Danger,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        bottom.Controls.Add(lblStatus);
        var save = UIFactory.AccentButton(S.SaveAndUseTemplate, 0, 0, 190, FormKit.ControlH);
        save.Name = "Save";
        save.Click += BtnSave_Click;
        bottom.Controls.Add(save);
        var cancel = UIFactory.GhostButton(S.Cancel, 0, 0, 115, FormKit.ControlH);
        cancel.Name = "Cancel";
        cancel.Click += (sender, args) => Close();
        bottom.Controls.Add(cancel);
        // The bottom panel can also resize as soon as it is docked, so attach after Save/Cancel
        // have been created and lay it out once explicitly.
        bottom.Resize += (sender, args) => LayoutBottomControls(bottom);

        LayoutTopControls();
        LayoutBottomControls(bottom);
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

    private void LayoutTopControls()
    {
        const int margin = FormKit.PagePad;
        const int gap = FormKit.ColGap;
        int width = Math.Max(1, top.ClientSize.Width);
        int contentWidth = Math.Max(1, width - margin * 2);
        if (top.Controls["Title"] is not Control title ||
            top.Controls["PathCaption"] is not Control pathCaption ||
            top.Controls["Browse"] is not Control browse ||
            top.Controls["OpenEditor"] is not Control openEditor ||
            top.Controls["Reload"] is not Control reload)
            return;

        title.Location = new Point(width - margin - title.Width, 12);

        lblHint.Location = new Point(margin, 39);
        lblHint.Size = new Size(contentWidth, 39);

        pathCaption.Location = new Point(width - margin - pathCaption.Width, 82);
        int right = width - margin;
        browse.Location = new Point(right - browse.Width, 104);
        right = browse.Left - gap;
        openEditor.Location = new Point(right - openEditor.Width, 104);
        right = openEditor.Left - gap;
        reload.Location = new Point(right - reload.Width, 104);
        txtTemplatePath.Location = new Point(margin, 104);
        txtTemplatePath.Width = Math.Max(150, reload.Left - gap - margin);

        const int firstRowTop = 157;
        int fieldWidth = Math.Max(130, (contentWidth - gap * 2) / 3);
        PlaceField(lblSheet, cmbSheet, 0, fieldWidth, firstRowTop, width, margin, gap);
        PlaceField(lblStart, txtStartRow, 1, fieldWidth, firstRowTop, width, margin, gap);
        PlaceField(lblStartColumn, txtStartColumn, 2, fieldWidth, firstRowTop, width, margin, gap);

        const int secondRowTop = 226;
        PlaceField(lblMinimum, txtMinimumRows, 0, fieldWidth, secondRowTop, width, margin, gap);
        PlaceField(lblMaximum, txtMaximumRows, 1, fieldWidth, secondRowTop, width, margin, gap);

        const int fieldTop = 295;
        lblField.Location = new Point(width - margin - lblField.Width, fieldTop);
        lblSelectedCell.Location = new Point(margin, fieldTop);
        lblSelectedCell.Size = new Size(Math.Max(1, width - margin - lblField.Width - gap - margin), FormKit.CaptionH);

        right = width - margin;
        btnCopyField.Location = new Point(right - btnCopyField.Width, fieldTop + lblField.Height + FormKit.LabelGap);
        right = btnCopyField.Left - gap;
        btnRemoveField.Location = new Point(right - btnRemoveField.Width, fieldTop + lblField.Height + FormKit.LabelGap);
        right = btnRemoveField.Left - gap;
        btnPlaceField.Location = new Point(right - btnPlaceField.Width, fieldTop + lblField.Height + FormKit.LabelGap);
        cmbField.Location = new Point(margin, fieldTop + lblField.Height + FormKit.LabelGap);
        cmbField.Width = Math.Max(150, btnPlaceField.Left - gap - margin);
    }

    private static void PlaceField(Control label, Control input, int index, int fieldWidth, int top, int panelWidth, int margin, int gap)
    {
        int right = panelWidth - margin - index * (fieldWidth + gap);
        label.Location = new Point(right - label.Width, top);
        input.Location = new Point(right - fieldWidth, top + label.Height + FormKit.LabelGap);
        input.Width = fieldWidth;
    }

    private void LayoutBottomControls(Panel bottom)
    {
        const int margin = FormKit.PagePad;
        if (bottom.Controls["Save"] is not Control save || bottom.Controls["Cancel"] is not Control cancel)
            return;

        save.Location = new Point(bottom.ClientSize.Width - margin - save.Width, margin);
        cancel.Location = new Point(save.Left - FormKit.ItemGap - cancel.Width, margin);
        lblStatus.Location = new Point(margin, margin);
        lblStatus.Size = new Size(Math.Max(1, cancel.Left - FormKit.ItemGap - margin), FormKit.ControlH);
    }

    private void ApplyLayoutToInputs()
    {
        txtTemplatePath.Text = layout.TemplatePath;
        txtStartRow.Text = PersianDigits.ToPersian(layout.DataStartRow.ToString());
        txtStartColumn.Text = ExcelColumnName(Math.Max(1, layout.DataStartColumn));
        txtMinimumRows.Text = PersianDigits.ToPersian(layout.MinimumRowsPerSheet.ToString());
        txtMaximumRows.Text = PersianDigits.ToPersian(layout.MaximumRowsPerSheet.ToString());
    }

    private void BtnBrowse_Click(object? sender, EventArgs e)
    {
        using var picker = new OpenFileDialog
        {
            Title = S.TemplateFile,
            Filter = "Excel (*.xlsx)|*.xlsx|Word (*.doc;*.docx)|*.doc;*.docx",
            InitialDirectory = File.Exists(txtTemplatePath.Text) ? Path.GetDirectoryName(txtTemplatePath.Text) : AppSettings.TemplateFolderPath,
        };
        if (picker.ShowDialog() != DialogResult.OK) return;
        if (!PathsEqual(picker.FileName, layout.TemplatePath))
        {
            layout.TemplatePath = picker.FileName;
            layout.SheetName = string.Empty;
            layout.FieldPlacements.Clear();
        }
        txtTemplatePath.Text = picker.FileName;
        LoadTemplatePreview();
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

    private void LoadTemplatePreview()
    {
        lblStatus.Text = string.Empty;
        string path = txtTemplatePath.Text.Trim();
        if (!File.Exists(path))
        {
            excelPreview.Visible = false;
            wordPreview.Visible = false;
            lblPreviewInfo.Text = string.Empty;
            return;
        }

        if (!PathsEqual(layout.TemplatePath, path))
        {
            layout.TemplatePath = path;
            layout.SheetName = string.Empty;
            layout.FieldPlacements.Clear();
        }

        try
        {
            if (ReportTemplateService.IsExcelTemplate(path))
            {
                lblHint.Text = S.TemplateLayoutHint;
                PopulateSheets(path);
                UpdateFormatVisibility(isExcel: true);
                LoadExcelPreview();
            }
            else if (WordTemplateSupport.IsWordTemplate(path))
            {
                lblHint.Text = S.WordTemplateLayoutHint;
                cmbSheet.Items.Clear();
                UpdateFormatVisibility(isExcel: false);
                wordPreview.Text = LocalizeTemplateText(ReportTemplateService.ReadWordPreview(path));
                wordPreview.Visible = true;
                excelPreview.Visible = false;
                lblPreviewInfo.Text = Path.GetFileName(path);
            }
            else
            {
                throw new InvalidOperationException(S.TemplateFileRequired);
            }
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message);
        }
    }

    private void PopulateSheets(string path)
    {
        string current = cmbSheet.Text;
        var sheets = ReportTemplateService.GetExcelSheetNames(path);
        cmbSheet.SelectedIndexChanged -= CmbSheet_SelectedIndexChanged;
        cmbSheet.Items.Clear();
        foreach (var sheet in sheets) cmbSheet.Items.Add(sheet);
        string wanted = string.IsNullOrWhiteSpace(current) ? layout.SheetName : current;
        int selected = sheets.Select((sheet, index) => new { sheet, index })
            .FirstOrDefault(item => string.Equals(item.sheet, wanted, StringComparison.OrdinalIgnoreCase))?.index ?? -1;
        cmbSheet.SelectedIndex = selected >= 0 ? selected : 0;
        cmbSheet.SelectedIndexChanged += CmbSheet_SelectedIndexChanged;
    }

    private void CmbSheet_SelectedIndexChanged(object? sender, EventArgs e) => LoadExcelPreview();

    private void LoadExcelPreview()
    {
        string path = txtTemplatePath.Text.Trim();
        if (!File.Exists(path) || !ReportTemplateService.IsExcelTemplate(path)) return;
        try
        {
            var preview = ReportTemplateService.ReadExcelPreview(path, cmbSheet.Text);
            excelPreview.SuspendLayout();
            excelPreview.Columns.Clear();
            excelPreview.Rows.Clear();
            int columns = Math.Max(1, preview.ColumnWidths.Count);
            for (int column = 0; column < columns; column++)
            {
                int width = column < preview.ColumnWidths.Count ? preview.ColumnWidths[column] : 130;
                excelPreview.Columns.Add(new DataGridViewTextBoxColumn
                {
                    Name = "C" + column,
                    HeaderText = ExcelColumnName(column + 1),
                    Width = width,
                });
            }
            for (int row = 0; row < preview.Rows.Count; row++)
            {
                object[] values = new object[columns];
                for (int column = 0; column < preview.Rows[row].Count; column++)
                {
                    string text = preview.Rows[row][column].Text;
                    string? mappedField = GetPlacement(cmbSheet.Text, row + 1, column + 1);
                    values[column] = mappedField is null
                        ? LocalizeTemplateText(text)
                        : ReportTemplateService.DisplayToken(mappedField);
                }
                int index = excelPreview.Rows.Add(values);
                var previewRow = excelPreview.Rows[index];
                previewRow.Height = row < preview.RowHeights.Count ? preview.RowHeights[row] : FormKit.InputH - 4;
                previewRow.HeaderCell.Value = PersianDigits.ToPersian((row + 1).ToString());
                for (int column = 0; column < preview.Rows[row].Count; column++)
                {
                    var sourceCell = preview.Rows[row][column];
                    var targetCell = previewRow.Cells[column];
                    targetCell.Style.BackColor = sourceCell.BackgroundColor ?? ThemeManager.BackInput;
                    targetCell.Style.ForeColor = sourceCell.ForegroundColor ?? ThemeManager.TextSecondary;
                    if (sourceCell.Bold) targetCell.Style.Font = ThemeManager.BodyBold;
                    string? mappedField = GetPlacement(cmbSheet.Text, row + 1, column + 1);
                    if (mappedField is not null)
                    {
                        targetCell.Style.BackColor = ThemeManager.BackCardHover;
                        targetCell.Style.ForeColor = ThemeManager.Accent;
                        targetCell.Style.Font = ThemeManager.BodyBold;
                        targetCell.ToolTipText = $"{S.SelectTemplateField}: {ReportTemplateService.DisplayToken(mappedField)}";
                    }
                }
            }
            excelPreview.ResumeLayout();
            HighlightConfiguredRegion();
            excelPreview.Visible = true;
            wordPreview.Visible = false;
            lblPreviewInfo.Text = $"{Path.GetFileName(path)}  ·  {S.TemplateSheet}: {cmbSheet.Text}";
            UpdateSelectedCellLabel();
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message);
        }
    }

    private void HighlightConfiguredRegion()
    {
        if (excelPreview is null || !excelPreview.Visible) return;
        int startRow = ParsePositive(txtStartRow.Text, 2);
        int startColumn = ParseColumn(txtStartColumn.Text, 1);
        foreach (DataGridViewRow row in excelPreview.Rows)
        {
            bool isStart = row.Index == startRow - 1;
            // Keep the actual Excel fills visible. The coloured row-number gutter identifies the
            // configured data row without washing out a carefully designed template.
            row.HeaderCell.Value = PersianDigits.ToPersian((row.Index + 1).ToString());
            row.HeaderCell.Style.BackColor = isStart ? ThemeManager.Accent : ThemeManager.BackMedium;
            row.HeaderCell.Style.ForeColor = isStart ? Color.White : ThemeManager.TextMuted;
        }
        foreach (DataGridViewColumn column in excelPreview.Columns)
        {
            bool isStart = column.Index == startColumn - 1;
            column.HeaderCell.Style.BackColor = isStart ? ThemeManager.Accent : ThemeManager.BackMedium;
            column.HeaderCell.Style.ForeColor = isStart ? Color.White : ThemeManager.TextMuted;
        }
    }

    private void UpdateSelectedCellLabel()
    {
        if (excelPreview is null || !excelPreview.Visible || excelPreview.CurrentCell is null)
        {
            lblSelectedCell.Text = string.Empty;
            return;
        }

        int row = excelPreview.CurrentCell.RowIndex + 1;
        int column = excelPreview.CurrentCell.ColumnIndex + 1;
        lblSelectedCell.Text = $"{S.SelectedTemplateCell}: {ExcelColumnName(column)}{PersianDigits.ToPersian(row.ToString())}";
    }

    private void BtnPlaceField_Click(object? sender, EventArgs e)
    {
        if (excelPreview.CurrentCell is null)
        {
            SetStatus(S.TemplateCellRequired);
            return;
        }
        if (cmbField.SelectedItem is not TemplateFieldOption option) return;

        int row = excelPreview.CurrentCell.RowIndex + 1;
        int column = excelPreview.CurrentCell.ColumnIndex + 1;
        int startRow = ParsePositive(txtStartRow.Text, 2);
        int startColumn = ParseColumn(txtStartColumn.Text, 1);
        if (row != startRow)
        {
            SetStatus(S.TemplateCellMustBeInDataRow);
            return;
        }
        if (column < startColumn)
        {
            SetStatus(S.TemplateCellMustBeInDataRegion);
            return;
        }

        layout.FieldPlacements.RemoveAll(placement => placement.Row == row
            && placement.Column == column
            && string.Equals(placement.SheetName, cmbSheet.Text, StringComparison.OrdinalIgnoreCase));
        layout.FieldPlacements.Add(new ReportTemplateFieldPlacement
        {
            SheetName = cmbSheet.Text,
            Row = row,
            Column = column,
            Field = option.Field,
        });
        LoadExcelPreview();
    }

    private void BtnRemoveField_Click(object? sender, EventArgs e)
    {
        if (excelPreview.CurrentCell is null)
        {
            SetStatus(S.TemplateCellRequired);
            return;
        }

        int row = excelPreview.CurrentCell.RowIndex + 1;
        int column = excelPreview.CurrentCell.ColumnIndex + 1;
        int removed = layout.FieldPlacements.RemoveAll(placement => placement.Row == row
            && placement.Column == column
            && string.Equals(placement.SheetName, cmbSheet.Text, StringComparison.OrdinalIgnoreCase));
        if (removed > 0) LoadExcelPreview();
    }

    private void BtnCopyField_Click(object? sender, EventArgs e)
    {
        if (cmbField.SelectedItem is not TemplateFieldOption option) return;
        try
        {
            Clipboard.SetText(ReportTemplateService.DisplayToken(option.Field));
            ShowStatus(S.TemplateFieldCopied, ThemeManager.Success);
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message);
        }
    }

    private string? GetPlacement(string sheetName, int row, int column)
        => layout.FieldPlacements
            .LastOrDefault(placement => placement.Row == row
                && placement.Column == column
                && (string.IsNullOrWhiteSpace(placement.SheetName)
                    || string.Equals(placement.SheetName, sheetName, StringComparison.OrdinalIgnoreCase)))
            ?.Field;

    private static string LocalizeTemplateText(string text)
    {
        string localized = text;
        foreach (string field in ReportTemplateService.EmployeeFields
            .Concat(ReportTemplateService.AttendanceFields)
            .Concat(ReportTemplateService.OrderFields)
            .Concat(ReportTemplateService.GeneralFields)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            localized = localized.Replace("{" + field + "}", ReportTemplateService.DisplayToken(field), StringComparison.OrdinalIgnoreCase);
            if (string.Equals(localized.Trim(), field, StringComparison.OrdinalIgnoreCase))
                localized = ReportTemplateService.FriendlyFieldName(field);
        }
        return localized;
    }

    private void UpdateFormatVisibility(bool isExcel)
    {
        lblSheet.Visible = cmbSheet.Visible = isExcel;
        lblStart.Visible = txtStartRow.Visible = isExcel;
        lblStartColumn.Visible = txtStartColumn.Visible = isExcel;
        lblMinimum.Visible = txtMinimumRows.Visible = isExcel;
        lblMaximum.Visible = txtMaximumRows.Visible = isExcel;
        btnPlaceField.Visible = isExcel;
        btnRemoveField.Visible = isExcel;
        lblSelectedCell.Visible = isExcel;
        lblField.Text = isExcel ? S.SelectTemplateField : S.TemplateFields;
        LayoutTopControls();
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
        int start = ParsePositive(txtStartRow.Text, 2);
        int startColumn = ParseColumn(txtStartColumn.Text, 1);
        int minimum = ParsePositive(txtMinimumRows.Text, 1);
        int maximum = ParsePositive(txtMaximumRows.Text, 50);
        if (isExcel && maximum < minimum)
        {
            SetStatus(S.InvalidTemplateRows);
            return;
        }

        layout = new ReportTemplateLayout
        {
            TemplatePath = path,
            SheetName = isExcel ? cmbSheet.Text : string.Empty,
            DataStartRow = start,
            DataStartColumn = startColumn,
            MinimumRowsPerSheet = minimum,
            MaximumRowsPerSheet = maximum,
            FieldPlacements = isExcel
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

        public override string ToString()
            => $"{ReportTemplateService.FriendlyFieldName(Field)} — {ReportTemplateService.DisplayToken(Field)}";
    }
}
