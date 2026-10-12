using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Lets a user choose a Word/Excel report template, visually inspect it, and define how a
/// repeated Excel data block should be laid out. The stored layout is keyed to the report area so
/// employee and attendance exports can each keep their own template settings.
/// </summary>
public class ReportTemplateDialog : Form
{
    private readonly string reportKey;
    private readonly IReadOnlyList<string> fields;
    private ReportTemplateLayout layout;

    private Panel top = null!, previewPanel = null!;
    private ModernInput txtTemplatePath = null!, txtStartRow = null!, txtMinimumRows = null!, txtMaximumRows = null!;
    private ComboBox cmbSheet = null!;
    private ModernTextLabel lblHint = null!, lblPreviewInfo = null!, lblStatus = null!;
    private Label lblSheet = null!, lblStart = null!, lblMinimum = null!, lblMaximum = null!;
    private DataGridView excelPreview = null!;
    private RichTextBox wordPreview = null!;

    /// <summary>Set only after the user confirms a valid template layout.</summary>
    public ReportTemplateLayout SelectedLayout { get; private set; } = new();

    public ReportTemplateDialog(string reportKey, string reportTitle, IReadOnlyList<string> fields)
    {
        this.reportKey = reportKey;
        this.fields = fields;
        layout = ReportTemplateLayoutStore.Load(reportKey);

        Text = $"{S.ConfigureTemplate} — {reportTitle}";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(840, 620);
        Size = new Size(1080, 760);
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;
        BuildUI(reportTitle);
        ApplyLayoutToInputs();
        if (File.Exists(layout.TemplatePath)) LoadTemplatePreview();
    }

    private void BuildUI(string reportTitle)
    {
        top = new Panel { Dock = DockStyle.Top, Height = 258, BackColor = ThemeManager.BackDark };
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

        var browse = UIFactory.GhostButton(S.BrowseFile, 0, 0, 120, FormKit.InputH);
        browse.Name = "Browse";
        browse.Click += BtnBrowse_Click;
        top.Controls.Add(browse);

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
        txtStartRow.TextChanged += (sender, args) => HighlightConfiguredRow();
        top.Controls.Add(txtStartRow);

        lblMinimum = FormKit.Caption(S.MinimumRowsPerSheet);
        lblMinimum.Name = "MinimumCaption";
        top.Controls.Add(lblMinimum);
        txtMinimumRows = NumericInput();
        txtMinimumRows.Name = "Minimum";
        top.Controls.Add(txtMinimumRows);

        lblMaximum = FormKit.Caption(S.MaximumRowsPerSheet);
        lblMaximum.Name = "MaximumCaption";
        txtMaximumRows = NumericInput();
        txtMaximumRows.Name = "Maximum";
        top.Controls.Add(txtMaximumRows);

        var fieldsCaption = FormKit.Caption(S.TemplateFields, color: ThemeManager.TextMuted, font: ThemeManager.SmallBold);
        fieldsCaption.Name = "FieldsCaption";
        top.Controls.Add(fieldsCaption);
        var fieldValues = new ModernTextLabel
        {
            Name = "Fields",
            Font = ThemeManager.Tiny,
            ForeColor = ThemeManager.Accent,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleRight,
            Text = string.Join("   ", fields.Select(field => "{" + field + "}")),
        };
        top.Controls.Add(fieldValues);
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
        excelPreview.Visible = false;
        previewFrame.Controls.Add(excelPreview);

        // A paper-coloured, read-only document surface makes the structural Word preview
        // recognisably distinct from the surrounding application chrome.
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

    private void LayoutTopControls()
    {
        const int margin = FormKit.PagePad;
        const int gap = FormKit.ColGap;
        int width = Math.Max(1, top.ClientSize.Width);
        int contentWidth = Math.Max(1, width - margin * 2);
        if (top.Controls["Title"] is not Control title ||
            top.Controls["PathCaption"] is not Control pathCaption ||
            top.Controls["Browse"] is not Control browse ||
            top.Controls["FieldsCaption"] is not Control fieldsCaption ||
            top.Controls["Fields"] is not Control fieldValues)
            return;

        title.Location = new Point(width - margin - title.Width, 12);

        lblHint.Location = new Point(margin, 39);
        lblHint.Size = new Size(contentWidth, 34);

        pathCaption.Location = new Point(width - margin - pathCaption.Width, 78);
        int browseWidth = browse.Width;
        browse.Location = new Point(width - margin - browseWidth, 100);
        txtTemplatePath.Location = new Point(margin, 100);
        txtTemplatePath.Width = Math.Max(180, contentWidth - browseWidth - gap);

        int rowTop = 150;
        int fieldWidth = Math.Max(130, (contentWidth - gap * 3) / 4);
        PlaceField(lblSheet, cmbSheet, 0, fieldWidth, rowTop, width, margin, gap);
        PlaceField(lblStart, txtStartRow, 1, fieldWidth, rowTop, width, margin, gap);
        PlaceField(lblMinimum, txtMinimumRows, 2, fieldWidth, rowTop, width, margin, gap);
        PlaceField(lblMaximum, txtMaximumRows, 3, fieldWidth, rowTop, width, margin, gap);

        fieldsCaption.Location = new Point(width - margin - fieldsCaption.Width, 229);
        fieldValues.Location = new Point(margin, 228);
        fieldValues.Size = new Size(Math.Max(1, contentWidth - fieldsCaption.Width - gap), FormKit.CaptionH);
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
        txtMinimumRows.Text = PersianDigits.ToPersian(layout.MinimumRowsPerSheet.ToString());
        txtMaximumRows.Text = PersianDigits.ToPersian(layout.MaximumRowsPerSheet.ToString());
    }

    private void BtnBrowse_Click(object? sender, EventArgs e)
    {
        using var picker = new OpenFileDialog
        {
            Title = S.TemplateFile,
            Filter = "Excel (*.xlsx)|*.xlsx|Word (*.docx)|*.docx",
            InitialDirectory = File.Exists(txtTemplatePath.Text) ? Path.GetDirectoryName(txtTemplatePath.Text) : AppSettings.TemplateFolderPath,
        };
        if (picker.ShowDialog() != DialogResult.OK) return;
        txtTemplatePath.Text = picker.FileName;
        LoadTemplatePreview();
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

        try
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".xlsx")
            {
                lblHint.Text = S.TemplateLayoutHint;
                PopulateSheets(path);
                UpdateFormatVisibility(isExcel: true);
                LoadExcelPreview();
            }
            else if (extension == ".docx")
            {
                lblHint.Text = S.WordTemplateLayoutHint;
                cmbSheet.Items.Clear();
                UpdateFormatVisibility(isExcel: false);
                wordPreview.Text = ReportTemplateService.ReadWordPreview(path);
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
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = exception.Message;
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
        if (!File.Exists(path) || !string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase)) return;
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
                for (int column = 0; column < preview.Rows[row].Count; column++) values[column] = preview.Rows[row][column].Text;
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
                }
            }
            excelPreview.ResumeLayout();
            HighlightConfiguredRow();
            excelPreview.Visible = true;
            wordPreview.Visible = false;
            lblPreviewInfo.Text = $"{Path.GetFileName(path)}  ·  {S.TemplateSheet}: {cmbSheet.Text}";
        }
        catch (Exception exception)
        {
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = exception.Message;
        }
    }

    private void HighlightConfiguredRow()
    {
        if (excelPreview is null || !excelPreview.Visible) return;
        int start = ParsePositive(txtStartRow.Text, 2);
        foreach (DataGridViewRow row in excelPreview.Rows)
        {
            bool isStart = row.Index == start - 1;
            // Keep the actual Excel fills visible. The coloured row-number gutter identifies the
            // configured data row without washing out a carefully designed template.
            row.HeaderCell.Value = PersianDigits.ToPersian((row.Index + 1).ToString());
            row.HeaderCell.Style.BackColor = isStart ? ThemeManager.Accent : ThemeManager.BackMedium;
            row.HeaderCell.Style.ForeColor = isStart ? Color.White : ThemeManager.TextMuted;
        }
    }

    private void UpdateFormatVisibility(bool isExcel)
    {
        lblSheet.Visible = cmbSheet.Visible = isExcel;
        lblStart.Visible = txtStartRow.Visible = isExcel;
        lblMinimum.Visible = txtMinimumRows.Visible = isExcel;
        lblMaximum.Visible = txtMaximumRows.Visible = isExcel;
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        string path = txtTemplatePath.Text.Trim();
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (!File.Exists(path) || (extension != ".xlsx" && extension != ".docx"))
        {
            SetStatus(S.TemplateFileRequired);
            return;
        }

        int start = ParsePositive(txtStartRow.Text, 2);
        int minimum = ParsePositive(txtMinimumRows.Text, 1);
        int maximum = ParsePositive(txtMaximumRows.Text, 50);
        if (extension == ".xlsx" && maximum < minimum)
        {
            SetStatus(S.InvalidTemplateRows);
            return;
        }

        layout = new ReportTemplateLayout
        {
            TemplatePath = path,
            SheetName = extension == ".xlsx" ? cmbSheet.Text : string.Empty,
            DataStartRow = start,
            MinimumRowsPerSheet = minimum,
            MaximumRowsPerSheet = maximum,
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

    private void SetStatus(string text)
    {
        lblStatus.ForeColor = ThemeManager.Danger;
        lblStatus.Text = text;
    }

    private static int ParsePositive(string? text, int fallback)
        => int.TryParse(PersianDigits.ToLatin(text).Trim(), out int value) && value > 0 ? value : fallback;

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
}
