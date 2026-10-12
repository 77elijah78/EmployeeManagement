using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Merge multiple Excel files into ONE Excel file.
/// Pick sheets, pick columns (graphical checklist), pick rows (graphical checkboxes),
/// and optionally append new files into an existing merged file later.
/// </summary>
public class ExcelMergeView : UserControl
{
    private class MergeFileItem
    {
        public string Path = "";
        public string Name = "";
        public List<MergeSheetItem> Sheets = [];
    }

    private class MergeSheetItem
    {
        public string Name = "";
        public int Index;
        public List<string> Headers = [];
        public int RowCount;
        public bool Selected = true;
    }

    private readonly List<MergeFileItem> mergeFiles = [];
    private readonly Dictionary<string, bool> columnChecks = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> unionColumns = [];
    private readonly List<int> colVisibleIdx = [];
    private readonly List<MergeSheetItem> currentSheetItems = [];
    private List<ExcelMergeService.PreviewRowRec> previewRows = [];
    private int previewTotalRows;
    private int previewSheetsCount;
    private bool hadPreview;
    private string appendBasePath = "";
    private bool suppressEvents = false;

    private Panel filesCard = null!, colsCard = null!, rowsCard = null!, mergeCard = null!;
    private ListBox lstFiles = null!;
    private CheckedListBox clbSheets = null!, clbCols = null!;
    private Label lblFilesInfo = null!, lblColsTitle = null!;
    private Label lblRowsInfo = null!, lblRowsNote = null!, lblStatus = null!;
    private Label lblBasePath = null!, lblBaseNote = null!;
    private ModernInput txtHeaderRow = null!, txtSheetName = null!;
    private ModernInput txtColSearch = null!, txtRowSearch = null!;
    private CheckBox chkMatchHeader = null!, chkHeaderOnce = null!;
    private CheckBox chkSourceCol = null!, chkFormatting = null!, chkAppend = null!;
    private RadioButton rbRowsMode = null!, rbSheetsMode = null!;
    private RoundedButton btnBrowseBase = null!;
    private ComboBox cmbRowFile = null!;
    private DataGridView previewGrid = null!;
    private readonly ToolTip pathTip = new();

    // The card column keeps one design width instead of tracking the window. Its panels are
    // painted to fixed heights with content laid out across the full column, so reflowing them
    // on every resize would mean re-authoring five panels; the view is AutoScroll, so a window
    // narrower than the column gets a horizontal scrollbar rather than clipped cards.
    private const int CardW = 1040;
    private static int RM => FormKit.PagePad;

    public ExcelMergeView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        AutoScroll = true;
        BuildUI();
        PositionRight();
        Resize += (s, e) => PositionRight();
    }

    private void BuildUI()
    {
        int cw = CardW, m = 20;

        // ─── Header description (right aligned) ───
        var header = new DoubleBufferedPanel { Size = new Size(CardW, 56), BackColor = Color.Transparent };
        header.Paint += (s, e) =>
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int W = header.Width;
            PaintHelper.DrawRight(g, S.MergeExcel, ThemeManager.HeadingMedium, ThemeManager.TextPrimary, W, 4, 2);
            PaintHelper.DrawRight(g, S.MergeExcelDesc, ThemeManager.Small, ThemeManager.TextSecondary, W, 4, 30);
        };
        Controls.Add(header);

        // ═══════════════════════════════════════════════════════
        //  CARD 1: Files + Sheets
        // ═══════════════════════════════════════════════════════
        filesCard = new DoubleBufferedPanel { Size = new Size(CardW, 320), BackColor = Color.Transparent };
        Controls.Add(filesCard);

        // Vertical rhythm comes from the real line heights, so the card still lays out
        // correctly when the theme font changes.
        int headBoxH = LineH(ThemeManager.HeadingMedium);
        int smallH = TextLayout.LineHeight(ThemeManager.Small);
        int btnH = 36;

        filesCard.Controls.Add(RightLabel(S.MergeFiles, ThemeManager.HeadingMedium, ThemeManager.TextPrimary, cw - m - 300, 10, 300));

        int yBtn = 10 + headBoxH + 12;
        int bx = cw - m;
        var btnAdd = UIFactory.AccentButton(S.AddFiles, 0, yBtn, 150, btnH);
        bx -= btnAdd.Width; btnAdd.Location = new Point(bx, yBtn);
        btnAdd.Click += BtnAddFiles_Click;
        filesCard.Controls.Add(btnAdd);

        bx -= 12;
        var btnRemove = UIFactory.GhostButton(S.RemoveSelected, 0, yBtn, 150, btnH);
        bx -= btnRemove.Width; btnRemove.Location = new Point(bx, yBtn);
        btnRemove.Click += BtnRemove_Click;
        filesCard.Controls.Add(btnRemove);

        bx -= 12;
        var btnClear = UIFactory.GhostButton(S.ClearAll, 0, yBtn, 120, btnH);
        bx -= btnClear.Width; btnClear.Location = new Point(bx, yBtn);
        btnClear.Click += (s, e) =>
        {
            mergeFiles.Clear();
            columnChecks.Clear();
            RefreshFilesList();
            RefreshFilesInfo();
            RefreshUnionColumns();
        };
        filesCard.Controls.Add(btnClear);

        bx -= 12;
        var btnUp = UIFactory.GhostButton(S.MoveUp, 0, yBtn, 100, btnH);
        bx -= btnUp.Width; btnUp.Location = new Point(bx, yBtn);
        btnUp.Click += (s, e) => MoveSelected(-1);
        filesCard.Controls.Add(btnUp);

        bx -= 12;
        var btnDown = UIFactory.GhostButton(S.MoveDown, 0, yBtn, 100, btnH);
        bx -= btnDown.Width; btnDown.Location = new Point(bx, yBtn);
        btnDown.Click += (s, e) => MoveSelected(1);
        filesCard.Controls.Add(btnDown);

        // Files list (right) + Sheets checklist (left)
        int ySub = yBtn + btnH + 12;
        filesCard.Controls.Add(RightLabel(S.MergeFilesList, ThemeManager.SmallBold, ThemeManager.TextSecondary, cw - m - 490, ySub, 490));
        filesCard.Controls.Add(RightLabel(S.MergeSheetsOfFile, ThemeManager.SmallBold, ThemeManager.TextSecondary, m, ySub, 270));

        var btnSheetsAll = UIFactory.GhostButton(S.SelectAll, 300, ySub - 2, 100, smallH + 6);
        btnSheetsAll.Click += (s, e) => SetAllSheets(true);
        filesCard.Controls.Add(btnSheetsAll);
        var btnSheetsNone = UIFactory.GhostButton(S.SelectNone, 410, ySub - 2, 100, smallH + 6);
        btnSheetsNone.Click += (s, e) => SetAllSheets(false);
        filesCard.Controls.Add(btnSheetsNone);

        int yList = ySub + smallH + 12;
        lstFiles = new ListBox
        {
            Location = new Point(cw - m - 490, yList),
            Size = new Size(490, 136),
            BackColor = ThemeManager.BackInput,
            ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            BorderStyle = BorderStyle.None,
            RightToLeft = RightToLeft.Yes,
            HorizontalScrollbar = true,
            SelectionMode = SelectionMode.MultiExtended,
        };
        UIFactory.StyleInputList(lstFiles);
        lstFiles.SelectedIndexChanged += (s, e) => { if (!suppressEvents) LoadSheetsForSelected(); };
        filesCard.Controls.Add(lstFiles);

        clbSheets = new CheckedListBox
        {
            Location = new Point(m, yList),
            Size = new Size(490, 136),
            BackColor = ThemeManager.BackInput,
            ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            BorderStyle = BorderStyle.None,
            RightToLeft = RightToLeft.Yes,
            CheckOnClick = true,
        };
        UIFactory.StyleInputList(clbSheets);
        clbSheets.ItemCheck += ClbSheets_ItemCheck;
        filesCard.Controls.Add(clbSheets);

        int yInfo = yList + 136 + 10;
        lblFilesInfo = RightLabel(S.NoFilesAdded, ThemeManager.Small, ThemeManager.TextMuted, m, yInfo, cw - m * 2);
        filesCard.Controls.Add(lblFilesInfo);
        filesCard.Height = yInfo + smallH + 10;

        // ═══════════════════════════════════════════════════════
        //  CARD 2: Columns picker (graphical)
        // ═══════════════════════════════════════════════════════
        colsCard = new DoubleBufferedPanel { Size = new Size(CardW, 268), BackColor = Color.Transparent };
        Controls.Add(colsCard);

        int tinyH = LineH(ThemeManager.Tiny);
        int checkH = CheckH();

        lblColsTitle = RightLabel(S.MergeColumnsPicker, ThemeManager.HeadingMedium, ThemeManager.TextPrimary, cw - m - 500, 10, 500);
        colsCard.Controls.Add(lblColsTitle);

        // Column search + bulk filter buttons
        int ySearch = 10 + headBoxH + 12;
        colsCard.Controls.Add(RightLabel(S.ColSearchLabel, ThemeManager.Small, ThemeManager.TextMuted, 240, ySearch, 170));
        txtColSearch = UIFactory.ModernTextBox(cw - m - 300, ySearch, 300);
        txtColSearch.PlaceholderText = S.ColSearchPh;
        txtColSearch.TextChanged += (s, e) => ApplyColFilter();
        colsCard.Controls.Add(txtColSearch);

        var btnColFilterSel = UIFactory.GhostButton(S.ColFilterSel, 578, ySearch, 130, btnH);
        btnColFilterSel.Click += (s, e) => SetVisibleCols(true);
        colsCard.Controls.Add(btnColFilterSel);
        var btnColFilterDesel = UIFactory.GhostButton(S.ColFilterDesel, 416, ySearch, 150, btnH);
        btnColFilterDesel.Click += (s, e) => SetVisibleCols(false);
        colsCard.Controls.Add(btnColFilterDesel);

        int yCols = ySearch + btnH + 10;
        int colsListH = 150;
        clbCols = new CheckedListBox
        {
            Location = new Point(cw - m - 640, yCols),
            Size = new Size(640, colsListH),
            BackColor = ThemeManager.BackInput,
            ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            BorderStyle = BorderStyle.None,
            RightToLeft = RightToLeft.Yes,
            CheckOnClick = true,
        };
        UIFactory.StyleInputList(clbCols);
        clbCols.ItemCheck += ClbCols_ItemCheck;
        colsCard.Controls.Add(clbCols);

        // Left options: header row number then the two matching switches.
        // The caption spans its input so the two read as one unit and the caption's text lands
        // on the input's right edge instead of floating at the far left of the card.
        int yHeaderRow = yCols + smallH + 8;
        txtHeaderRow = UIFactory.ModernTextBox(m, yHeaderRow, 140, rtl: false);
        txtHeaderRow.Text = "1";
        txtHeaderRow.Leave += (s, e) => RescanAll();
        colsCard.Controls.Add(txtHeaderRow);
        colsCard.Controls.Add(FormKit.CaptionFor(txtHeaderRow, S.HeaderRowNum, font: ThemeManager.Small, color: ThemeManager.TextMuted));

        int yChk = yHeaderRow + btnH + 10;
        chkMatchHeader = MakeCheck(S.MatchByHeaderName, m, yChk, 330, true);
        chkMatchHeader.CheckedChanged += (s, e) => { if (!suppressEvents) ClearPreview(true); };
        colsCard.Controls.Add(chkMatchHeader);

        chkHeaderOnce = MakeCheck(S.HeaderOnlyOnce, m, yChk + checkH + 8, 330, true);
        colsCard.Controls.Add(chkHeaderOnce);

        int yColsBtns = Math.Max(yCols + colsListH, yChk + checkH * 2 + 8) + 12;
        int colsBtnH = 30;
        var btnColsAll = UIFactory.GhostButton(S.SelectAll, 0, yColsBtns, 140, colsBtnH);
        btnColsAll.Location = new Point(cw - m - 140, yColsBtns);
        btnColsAll.Click += (s, e) => SetAllCols(true);
        colsCard.Controls.Add(btnColsAll);

        var btnColsNone = UIFactory.GhostButton(S.SelectNone, 0, yColsBtns, 140, colsBtnH);
        btnColsNone.Location = new Point(cw - m - 292, yColsBtns);
        btnColsNone.Click += (s, e) => SetAllCols(false);
        colsCard.Controls.Add(btnColsNone);

        var btnColsInv = UIFactory.GhostButton(S.MergeInvert, 0, yColsBtns, 110, colsBtnH);
        btnColsInv.Location = new Point(cw - m - 414, yColsBtns);
        btnColsInv.Click += (s, e) => InvertCols();
        colsCard.Controls.Add(btnColsInv);

        var btnColsCommon = UIFactory.GhostButton(S.ColCommonOnly, 0, yColsBtns, 130, colsBtnH);
        btnColsCommon.Location = new Point(cw - m - 556, yColsBtns);
        btnColsCommon.Click += (s, e) => SelectCommonColsOnly();
        colsCard.Controls.Add(btnColsCommon);

        var lblHint = UIFactory.ModernLabel(S.MergeHint, m, yColsBtns, ThemeManager.Tiny, ThemeManager.TextMuted);
        lblHint.MaximumSize = new Size(340, tinyH * 2);
        colsCard.Controls.Add(lblHint);

        colsCard.Height = yColsBtns + Math.Max(colsBtnH, tinyH * 2) + 12;

        // ═══════════════════════════════════════════════════════
        //  CARD 3: Rows picker (graphical checkboxes)
        // ═══════════════════════════════════════════════════════
        rowsCard = new DoubleBufferedPanel { Size = new Size(CardW, 360), BackColor = Color.Transparent };
        Controls.Add(rowsCard);

        rowsCard.Controls.Add(RightLabel(S.MergeRowsPick, ThemeManager.HeadingMedium, ThemeManager.TextPrimary, cw - m - 400, 10, 400));
        int yRowsInfo = 10 + headBoxH + 8;
        lblRowsInfo = RightLabel("", ThemeManager.Small, ThemeManager.TextSecondary, cw - m - 700, yRowsInfo, 700);
        rowsCard.Controls.Add(lblRowsInfo);

        // Row bulk-filter tools: by file + by text
        int yRowFilter = yRowsInfo + smallH + 10;
        rowsCard.Controls.Add(RightLabel(S.RowFilterLabel, ThemeManager.Small, ThemeManager.TextMuted, m, yRowFilter, 200));
        cmbRowFile = UIFactory.ModernCombo(cw - m - 220, yRowFilter, 220);
        cmbRowFile.RightToLeft = RightToLeft.Yes;
        cmbRowFile.Items.Add(S.RowFilterAll);
        cmbRowFile.SelectedIndex = 0;
        rowsCard.Controls.Add(cmbRowFile);

        txtRowSearch = UIFactory.ModernTextBox(568, yRowFilter, 220);
        txtRowSearch.PlaceholderText = S.RowSearchPh;
        rowsCard.Controls.Add(txtRowSearch);

        var btnRowsMatchSel = UIFactory.GhostButton(S.RowFilterSel, 406, yRowFilter, 150, btnH);
        btnRowsMatchSel.Click += (s, e) => ApplyRowFilterSel(true);
        rowsCard.Controls.Add(btnRowsMatchSel);
        var btnRowsMatchDesel = UIFactory.GhostButton(S.RowFilterDesel, 224, yRowFilter, 170, btnH);
        btnRowsMatchDesel.Click += (s, e) => ApplyRowFilterSel(false);
        rowsCard.Controls.Add(btnRowsMatchDesel);

        int yGrid = yRowFilter + btnH + 12;
        int gridH = 190;
        var gridContainer = new Panel
        {
            Location = new Point(m, yGrid),
            Size = new Size(cw - m * 2, gridH),
            BackColor = ThemeManager.BackMedium,
        };
        rowsCard.Controls.Add(gridContainer);
        previewGrid = UIFactory.ModernGrid();
        previewGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        previewGrid.ReadOnly = false;
        previewGrid.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (previewGrid.IsCurrentCellDirty)
                previewGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        previewGrid.CellValueChanged += (s, e) =>
        {
            if (e.ColumnIndex == 0 && e.RowIndex >= 0) UpdateRowsCheckedCount();
        };
        gridContainer.Controls.Add(previewGrid);

        int rowBtnH = 42;
        int py = yGrid + gridH + 12;
        int px = cw - m;
        var btnPreview = UIFactory.AccentButton(S.Preview, 0, py, 150, rowBtnH);
        px -= btnPreview.Width; btnPreview.Location = new Point(px, py);
        btnPreview.Click += BtnPreview_Click;
        rowsCard.Controls.Add(btnPreview);

        px -= 12;
        var btnRowsAll = UIFactory.GhostButton(S.SelectAll, 0, py, 130, rowBtnH);
        px -= btnRowsAll.Width; btnRowsAll.Location = new Point(px, py);
        btnRowsAll.Click += (s, e) => SetAllRows(true);
        rowsCard.Controls.Add(btnRowsAll);

        px -= 12;
        var btnRowsNone = UIFactory.GhostButton(S.SelectNone, 0, py, 130, rowBtnH);
        px -= btnRowsNone.Width; btnRowsNone.Location = new Point(px, py);
        btnRowsNone.Click += (s, e) => SetAllRows(false);
        rowsCard.Controls.Add(btnRowsNone);

        px -= 12;
        var btnInvert = UIFactory.GhostButton(S.MergeInvert, 0, py, 110, rowBtnH);
        px -= btnInvert.Width; btnInvert.Location = new Point(px, py);
        btnInvert.Click += (s, e) => InvertRows();
        rowsCard.Controls.Add(btnInvert);

        lblRowsNote = UIFactory.ModernLabel("", m, py + (rowBtnH - tinyH * 2) / 2, ThemeManager.Tiny, ThemeManager.Warning);
        lblRowsNote.MaximumSize = new Size(px - m - 16, tinyH * 2);
        rowsCard.Controls.Add(lblRowsNote);

        rowsCard.Height = py + rowBtnH + 12;

        // ═══════════════════════════════════════════════════════
        //  CARD 4: Mode + Append + Merge
        // ═══════════════════════════════════════════════════════
        mergeCard = new DoubleBufferedPanel { Size = new Size(CardW, 232), BackColor = Color.Transparent };
        Controls.Add(mergeCard);

        mergeCard.Controls.Add(RightLabel(S.MergeOutputTitle, ThemeManager.HeadingMedium, ThemeManager.TextPrimary, cw - m - 400, 10, 400));

        int yOpt = 10 + headBoxH + 12;
        int radioH = LineH(ThemeManager.BodyBold);

        // Mode radios (right column)
        rbRowsMode = new RadioButton
        {
            Text = S.ModeRowsOneSheet, Location = new Point(cw - m - 300, yOpt), Size = new Size(300, radioH),
            ForeColor = ThemeManager.TextPrimary, Font = ThemeManager.BodyBold,
            BackColor = Color.Transparent, RightToLeft = RightToLeft.Yes, Checked = true,
        };
        rbRowsMode.CheckedChanged += (s, e) => UpdateOptionsVisibility();
        mergeCard.Controls.Add(rbRowsMode);
        mergeCard.Controls.Add(RightLabel(S.ModeRowsOneSheetDesc, ThemeManager.Tiny, ThemeManager.TextMuted, cw - m - 320, yOpt + radioH + 6, 320));

        int yMode2 = yOpt + radioH + tinyH + 20;
        rbSheetsMode = new RadioButton
        {
            Text = S.ModeAllSheets, Location = new Point(cw - m - 300, yMode2), Size = new Size(300, radioH),
            ForeColor = ThemeManager.TextPrimary, Font = ThemeManager.BodyBold,
            BackColor = Color.Transparent, RightToLeft = RightToLeft.Yes,
        };
        mergeCard.Controls.Add(rbSheetsMode);
        mergeCard.Controls.Add(RightLabel(S.ModeAllSheetsDesc, ThemeManager.Tiny, ThemeManager.TextMuted, cw - m - 320, yMode2 + radioH + 6, 320));

        // Output options (middle column)
        int ySheetName = yOpt + smallH + 8;
        txtSheetName = UIFactory.ModernTextBox(400, ySheetName, 240);
        txtSheetName.Text = "Merged";
        txtSheetName.Leave += (s, e) => RefreshUnionColumns();
        mergeCard.Controls.Add(txtSheetName);
        mergeCard.Controls.Add(FormKit.CaptionFor(txtSheetName, S.OutputSheetName, font: ThemeManager.Small, color: ThemeManager.TextMuted));

        int yChkOut = ySheetName + btnH + 10;
        chkSourceCol = MakeCheck(S.AddSourceFileCol, 400, yChkOut, 300, false);
        mergeCard.Controls.Add(chkSourceCol);
        chkFormatting = MakeCheck(S.CopyFormatting, 400, yChkOut + checkH + 8, 300, true);
        mergeCard.Controls.Add(chkFormatting);

        // Append (left column)
        chkAppend = MakeCheck(S.MergeAppend, m, yOpt, 360, false);
        chkAppend.CheckedChanged += (s, e) =>
        {
            if (suppressEvents) return;
            btnBrowseBase.Enabled = rbRowsMode.Checked && chkAppend.Checked;
            RefreshUnionColumns();
        };
        mergeCard.Controls.Add(chkAppend);

        int yBrowse = yOpt + checkH + 10;
        btnBrowseBase = UIFactory.GhostButton(S.MergeBrowseBase, m, yBrowse, 170, 32);
        btnBrowseBase.Enabled = false;
        btnBrowseBase.Click += BtnBrowseBase_Click;
        mergeCard.Controls.Add(btnBrowseBase);

        int yBasePath = yBrowse + 32 + 10;
        lblBasePath = UIFactory.ModernLabel(S.MergeNoBase, m, yBasePath, ThemeManager.Small, ThemeManager.TextMuted);
        lblBasePath.Size = new Size(360, smallH);
        lblBasePath.AutoSize = false;
        lblBasePath.TextAlign = ContentAlignment.MiddleRight;
        lblBasePath.AutoEllipsis = true;
        mergeCard.Controls.Add(lblBasePath);

        int yBaseNote = yBasePath + smallH + 6;
        lblBaseNote = UIFactory.ModernLabel(S.MergeBaseKeptNote, m, yBaseNote, ThemeManager.Tiny, ThemeManager.TextMuted);
        lblBaseNote.MaximumSize = new Size(360, tinyH * 2);
        mergeCard.Controls.Add(lblBaseNote);

        // Merge row
        int mergeBtnH = 42;
        int yMerge = Math.Max(yChkOut + checkH * 2 + 8, yBaseNote + tinyH * 2) + 14;
        var btnMerge = UIFactory.SuccessButton(S.MergeAndSave, 0, yMerge, 200, mergeBtnH);
        btnMerge.Location = new Point(cw - m - 200, yMerge);
        btnMerge.Click += BtnMerge_Click;
        mergeCard.Controls.Add(btnMerge);

        lblStatus = new ModernTextLabel
        {
            Location = new Point(m, yMerge + (mergeBtnH - smallH) / 2),
            Size = new Size(cw - m * 2 - 216, smallH),
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.Success,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };
        mergeCard.Controls.Add(lblStatus);

        mergeCard.Height = yMerge + mergeBtnH + 12;

        // Stack sections vertically with dividers (flat style, no cards)
        int y = 16;
        header.Location = new Point(0, y); y += 62;
        filesCard.Location = new Point(0, y); y += filesCard.Height + 8;
        AddDivider(y); y += 9;
        colsCard.Location = new Point(0, y); y += colsCard.Height + 8;
        AddDivider(y); y += 9;
        rowsCard.Location = new Point(0, y); y += rowsCard.Height + 8;
        AddDivider(y); y += 9;
        mergeCard.Location = new Point(0, y);

        UpdateOptionsVisibility();
        PositionRight();
    }

    /// <summary>Height a single line of <paramref name="font"/> needs, plus a little breathing room.</summary>
    private static int LineH(Font font) => TextLayout.LineHeight(font) + 4;

    /// <summary>
    /// A right-aligned single-line caption. ModernTextLabel rather than <see cref="Label"/> so
    /// every heading and status line on this screen renders with the same Persian shaping and
    /// optical centring as the rest of the app.
    /// </summary>
    private static ModernTextLabel RightLabel(string text, Font font, Color color, int x, int y, int w)
        => new()
        {
            Text = text, Location = new Point(x, y), Size = new Size(w, LineH(font)),
            Font = font, ForeColor = color, BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
        };

    private static CheckBox MakeCheck(string text, int x, int y, int w, bool chk)
        => new()
        {
            Text = text, Location = new Point(x, y), Size = new Size(w, CheckH()),
            ForeColor = ThemeManager.TextSecondary, Font = ThemeManager.Body,
            BackColor = Color.Transparent, RightToLeft = RightToLeft.Yes,
            Checked = chk, AutoEllipsis = true,
        };

    /// <summary>Row height for a checkbox, so stacked checks never touch each other.</summary>
    private static int CheckH() => TextLayout.LineHeight(ThemeManager.Body) + 10;


    private void AddDivider(int y)
    {
        Controls.Add(UIFactory.Divider(0, y, CardW));
    }

    private void PositionRight()
    {
        int W = ClientSize.Width;
        if (W <= 0) return;
        foreach (Control c in Controls)
        {
            if (c is Panel)
                c.Location = new Point(Math.Max(0, W - c.Width - RM), c.Location.Y);
        }
    }

    private void UpdateOptionsVisibility()
    {
        bool rowsMode = rbRowsMode.Checked;
        colsCard.Enabled = rowsMode;
        rowsCard.Enabled = rowsMode;
        txtSheetName.Enabled = rowsMode;
        chkSourceCol.Enabled = rowsMode;
        chkFormatting.Enabled = !rowsMode;
        chkAppend.Enabled = rowsMode;
        btnBrowseBase.Enabled = rowsMode && chkAppend.Checked;
    }

    // ═══════════════════════════════════════════════════════════
    //  FILES + SHEETS
    // ═══════════════════════════════════════════════════════════
    private int ParseHeaderRow()
    {
        if (int.TryParse(PersianDigits.ToLatin(txtHeaderRow.Text.Trim()), out int hr) && hr >= 1 && hr <= 20)
            return hr;
        return 1;
    }

    private static MergeFileItem ScanOneFile(string path, int hr)
    {
        var item = new MergeFileItem { Path = path, Name = System.IO.Path.GetFileName(path) };
        foreach (var sc in ExcelMergeService.ScanSheets(path, hr))
            item.Sheets.Add(new MergeSheetItem
            {
                Name = sc.Name, Index = sc.Index,
                Headers = new List<string>(sc.Headers),
                RowCount = sc.RowCount, Selected = true,
            });
        return item;
    }

    private void BtnAddFiles_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog
        {
            Title = S.AddFiles,
            Filter = "Excel Files (*.xlsx;*.xlsm)|*.xlsx;*.xlsm",
            Multiselect = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };
        if (ofd.ShowDialog() != DialogResult.OK) return;

        int added = 0, skipped = 0;
        foreach (var fn in ofd.FileNames)
        {
            if (mergeFiles.Any(f => string.Equals(f.Path, fn, StringComparison.OrdinalIgnoreCase)))
                continue;
            try { mergeFiles.Add(ScanOneFile(fn, ParseHeaderRow())); added++; }
            catch { skipped++; }
        }

        RefreshFilesList();
        if (lstFiles.SelectedIndex < 0 && mergeFiles.Count > 0)
            lstFiles.SelectedIndex = lstFiles.Items.Count - 1;
        else
            LoadSheetsForSelected();
        RefreshFilesInfo();
        RefreshUnionColumns();

        lblStatus.ForeColor = skipped > 0 ? ThemeManager.Warning : ThemeManager.Success;
        lblStatus.Text = skipped > 0 ? string.Join("  ·  ", S.LabelValue(S.AddFiles, added) + " ✓", S.LabelValue(S.Error, skipped)) : "";
    }

    private void BtnRemove_Click(object? sender, EventArgs e)
    {
        var toRemove = lstFiles.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
        foreach (var i in toRemove)
            if (i >= 0 && i < mergeFiles.Count)
                mergeFiles.RemoveAt(i);
        RefreshFilesList();
        if (lstFiles.SelectedIndex < 0 && mergeFiles.Count > 0)
            lstFiles.SelectedIndex = 0;
        RefreshFilesInfo();
        RefreshUnionColumns();
    }

    private void MoveSelected(int dir)
    {
        if (lstFiles.SelectedIndex < 0) return;
        int i = lstFiles.SelectedIndex;
        int j = i + dir;
        if (j < 0 || j >= mergeFiles.Count) return;
        (mergeFiles[i], mergeFiles[j]) = (mergeFiles[j], mergeFiles[i]);
        RefreshFilesList();
        lstFiles.SelectedIndex = j;
        RefreshUnionColumns();
    }

    private void RefreshFilesList()
    {
        string? sel = (lstFiles.SelectedIndex >= 0 && lstFiles.SelectedIndex < mergeFiles.Count)
            ? mergeFiles[lstFiles.SelectedIndex].Path : null;
        suppressEvents = true;
        lstFiles.Items.Clear();
        foreach (var f in mergeFiles)
            lstFiles.Items.Add(PersianDigits.ToPersian($"{f.Name}  ({f.Sheets.Count} {S.MergeSheetCol})"));
        suppressEvents = false;
        int idx = sel != null ? mergeFiles.FindIndex(f => f.Path == sel) : -1;
        lstFiles.SelectedIndex = idx;
        if (idx < 0) LoadSheetsForSelected();
    }

    private void LoadSheetsForSelected()
    {
        currentSheetItems.Clear();
        suppressEvents = true;
        clbSheets.Items.Clear();
        if (lstFiles.SelectedIndex >= 0 && lstFiles.SelectedIndex < mergeFiles.Count)
        {
            foreach (var s in mergeFiles[lstFiles.SelectedIndex].Sheets)
            {
                currentSheetItems.Add(s);
                clbSheets.Items.Add(PersianDigits.ToPersian($"{s.Name}  ({s.RowCount} {S.MergeRowUnit})"), s.Selected);
            }
        }
        suppressEvents = false;
    }

    private void ClbSheets_ItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (suppressEvents) return;
        if (e.Index < 0 || e.Index >= currentSheetItems.Count) return;
        int idx = e.Index;
        var item = currentSheetItems[idx];
        BeginInvoke(() =>
        {
            item.Selected = clbSheets.GetItemChecked(idx);
            RefreshFilesInfo();
            RefreshUnionColumns();
        });
    }

    private void SetAllSheets(bool sel)
    {
        if (lstFiles.SelectedIndex < 0 || lstFiles.SelectedIndex >= mergeFiles.Count) return;
        foreach (var s in mergeFiles[lstFiles.SelectedIndex].Sheets) s.Selected = sel;
        LoadSheetsForSelected();
        RefreshFilesInfo();
        RefreshUnionColumns();
    }

    private void RefreshFilesInfo()
    {
        if (mergeFiles.Count == 0) { lblFilesInfo.Text = S.NoFilesAdded; return; }
        int selSheets = mergeFiles.Sum(f => f.Sheets.Count(s => s.Selected));
        int totSheets = mergeFiles.Sum(f => f.Sheets.Count);
        int estRows = mergeFiles.Sum(f => f.Sheets.Where(s => s.Selected).Sum(s => s.RowCount));
        lblFilesInfo.Text = string.Join("  ·  ", S.LabelValue(S.FilesCount, mergeFiles.Count), S.LabelValue(S.SheetsCount, $"{selSheets}/{totSheets}"), S.LabelValue(S.TotalRowsMerged, estRows));
    }

    private void RescanAll()
    {
        int hr = ParseHeaderRow();
        foreach (var f in mergeFiles)
        {
            try
            {
                var old = f.Sheets.ToDictionary(s => s.Name, s => s.Selected);
                f.Sheets.Clear();
                foreach (var sc in ExcelMergeService.ScanSheets(f.Path, hr))
                    f.Sheets.Add(new MergeSheetItem
                    {
                        Name = sc.Name, Index = sc.Index,
                        Headers = new List<string>(sc.Headers), RowCount = sc.RowCount,
                        Selected = old.TryGetValue(sc.Name, out bool sel) ? sel : true,
                    });
            }
            catch { }
        }
        LoadSheetsForSelected();
        RefreshFilesInfo();
        RefreshUnionColumns();
    }

    // ═══════════════════════════════════════════════════════════
    //  COLUMNS (graphical picker)
    // ═══════════════════════════════════════════════════════════
    private List<string> GetBaseHeaders()
    {
        var list = new List<string>();
        if (!chkAppend.Checked || !File.Exists(appendBasePath)) return list;
        try
        {
            var scans = ExcelMergeService.ScanSheets(appendBasePath, ParseHeaderRow());
            if (scans.Count == 0) return list;
            string want = txtSheetName.Text.Trim();
            var sc = scans.FirstOrDefault(s => string.Equals(s.Name, want, StringComparison.OrdinalIgnoreCase)) ?? scans[0];
            list.AddRange(sc.Headers);
        }
        catch { }
        return list;
    }

    private void RefreshUnionColumns()
    {
        unionColumns.Clear();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in mergeFiles)
            foreach (var sh in f.Sheets.Where(s => s.Selected))
                foreach (var h in sh.Headers)
                    if (seen.Add(h))
                    {
                        unionColumns.Add(h);
                        if (!columnChecks.ContainsKey(h)) columnChecks[h] = true;
                    }
        foreach (var h in GetBaseHeaders())
            if (seen.Add(h))
            {
                unionColumns.Add(h);
                if (!columnChecks.ContainsKey(h)) columnChecks[h] = true;
            }

        ApplyColFilter();
        ClearPreview(true);
    }

    private void UpdateColsTitle()
    {
        int sel = unionColumns.Count(h => columnChecks.TryGetValue(h, out bool c) ? c : true);
        lblColsTitle.Text = unionColumns.Count == 0
            ? S.MergeColumnsPicker
            : $"{S.MergeColumnsPicker} ({sel}/{unionColumns.Count})";
    }

    private void ClbCols_ItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (suppressEvents) return;
        if (e.Index < 0 || e.Index >= colVisibleIdx.Count) return;
        int idx = e.Index;
        string col = unionColumns[colVisibleIdx[idx]];
        BeginInvoke(() =>
        {
            columnChecks[col] = clbCols.GetItemChecked(idx);
            UpdateColsTitle();
            ClearPreview(true);
        });
    }

    private void SetAllCols(bool check)
    {
        if (unionColumns.Count == 0) return;
        foreach (var h in unionColumns) columnChecks[h] = check;
        ApplyColFilter();
        ClearPreview(true);
    }

    private void InvertCols()
    {
        if (unionColumns.Count == 0) return;
        foreach (var h in unionColumns)
            columnChecks[h] = !(columnChecks.TryGetValue(h, out bool c) ? c : true);
        ApplyColFilter();
        ClearPreview(true);
    }

    /// <summary>Rebuild visible column items from search filter (checks preserved).</summary>
    private void ApplyColFilter()
    {
        string f = PersianDigits.ToLatin(txtColSearch.Text.Trim());
        colVisibleIdx.Clear();
        suppressEvents = true;
        clbCols.Items.Clear();
        for (int i = 0; i < unionColumns.Count; i++)
        {
            if (f != "" && !PersianDigits.Contains(unionColumns[i], f)) continue;
            colVisibleIdx.Add(i);
            string h = unionColumns[i];
            clbCols.Items.Add(PersianDigits.ToPersian(h), columnChecks.TryGetValue(h, out bool c) ? c : true);
        }
        suppressEvents = false;
        UpdateColsTitle();
    }

    /// <summary>Check/uncheck only the filtered (visible) columns.</summary>
    private void SetVisibleCols(bool check)
    {
        if (colVisibleIdx.Count == 0) return;
        foreach (int ui in colVisibleIdx) columnChecks[unionColumns[ui]] = check;
        ApplyColFilter();
        ClearPreview(true);
    }

    /// <summary>Keep only columns present in ALL selected sheets (+ base columns).</summary>
    private void SelectCommonColsOnly()
    {
        var selSheets = mergeFiles.SelectMany(f => f.Sheets).Where(s => s.Selected).ToList();
        if (selSheets.Count == 0) return;
        var common = new HashSet<string>(selSheets[0].Headers, StringComparer.OrdinalIgnoreCase);
        foreach (var sh in selSheets.Skip(1)) common.IntersectWith(sh.Headers);
        var baseSet = new HashSet<string>(GetBaseHeaders(), StringComparer.OrdinalIgnoreCase);
        foreach (var h in unionColumns)
            columnChecks[h] = common.Contains(h) || baseSet.Contains(h);
        ApplyColFilter();
        ClearPreview(true);
    }

    private List<string> GetCheckedColumns()
        => unionColumns.Where(h => columnChecks.TryGetValue(h, out bool c) ? c : true).ToList();

    private List<ExcelMergeService.SheetSel> GetSelectedSheetSels()
    {
        var sels = new List<ExcelMergeService.SheetSel>();
        foreach (var f in mergeFiles)
            foreach (var s in f.Sheets.Where(x => x.Selected))
                sels.Add(new ExcelMergeService.SheetSel { File = f.Path, SheetIndex = s.Index, SheetName = s.Name });
        return sels;
    }

    private ExcelMergeService.MergeRowsOptions BuildRowsOptions()
        => new()
        {
            HeaderRow = ParseHeaderRow(),
            HeaderOnce = chkHeaderOnce.Checked,
            MatchByHeaderName = chkMatchHeader.Checked,
            AllSheets = false,
            AddSourceColumn = chkSourceCol.Checked,
            SourceColumnName = S.SourceFile,
            SheetName = string.IsNullOrWhiteSpace(txtSheetName.Text) ? "Merged" : txtSheetName.Text.Trim(),
        };

    // ═══════════════════════════════════════════════════════════
    //  ROWS (graphical picker)
    // ═══════════════════════════════════════════════════════════
    private void ClearPreview(bool staleNote)
    {
        bool had = hadPreview && previewGrid.Rows.Count > 0;
        previewRows = [];
        previewTotalRows = 0;
        hadPreview = false;
        previewGrid.Columns.Clear();
        previewGrid.Rows.Clear();
        lblRowsInfo.Text = "";
        lblRowsNote.Text = (staleNote && had) ? S.MergePreviewStale : "";
    }

    private void BtnPreview_Click(object? sender, EventArgs e)
    {
        lblStatus.Text = "";
        var sels = GetSelectedSheetSels();
        if (sels.Count == 0)
        {
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = S.MergeNoSheetsSel;
            return;
        }
        var cols = GetCheckedColumns();
        if (cols.Count == 0)
        {
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = S.MergeNoColsSel;
            return;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            RefreshRowFileCombo();
            var only = new HashSet<string>(cols, StringComparer.OrdinalIgnoreCase);
            var (headers, rows, total, sheets) =
                ExcelMergeService.PreviewRowsDetailed(sels, BuildRowsOptions(), only, 1000);
            previewRows = rows;
            previewTotalRows = total;
            previewSheetsCount = sheets;
            FillRowsGrid(headers, rows);
            hadPreview = true;
            UpdateRowsCheckedCount();
            lblRowsNote.Text = total > rows.Count ? S.LabelValue(S.Preview, $"{rows.Count}/{total}") : "";
            lblStatus.ForeColor = ThemeManager.Success;
            lblStatus.Text = S.LabelValue(S.Preview, $"{rows.Count} / {total}");
        }
        catch (Exception ex)
        {
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = S.LabelValue(S.Error, ex.Message);
        }
        finally { Cursor = Cursors.Default; }
    }

    private void FillRowsGrid(List<string> headers, List<ExcelMergeService.PreviewRowRec> rows)
    {
        previewGrid.Columns.Clear();
        previewGrid.Rows.Clear();

        if (headers.Count == 0)
        {
            var c0 = new DataGridViewTextBoxColumn { Name = "C0", HeaderText = S.NoDataFound, Width = 300 };
            c0.ReadOnly = true;
            c0.SortMode = DataGridViewColumnSortMode.NotSortable;
            previewGrid.Columns.Add(c0);
            return;
        }

        var chk = new DataGridViewCheckBoxColumn
        {
            Name = "Sel", HeaderText = "✓", Width = 42,
            Resizable = DataGridViewTriState.False, ReadOnly = false,
            SortMode = DataGridViewColumnSortMode.NotSortable, Frozen = true,
        };
        previewGrid.Columns.Add(chk);

        void AddTextCol(string name, string header, int w, bool frozen = false)
        {
            var c = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = w };
            c.ReadOnly = true;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            c.Frozen = frozen;
            previewGrid.Columns.Add(c);
        }

        AddTextCol("RN", S.RowNum, 60, true);
        AddTextCol("F", S.MergeFileCol, 150, true);
        AddTextCol("SH", S.MergeSheetCol, 120, true);
        for (int i = 0; i < headers.Count; i++)
            AddTextCol("C" + i, string.IsNullOrWhiteSpace(headers[i]) ? "—" : headers[i], 120);

        foreach (var r in rows)
        {
            var cells = new object[4 + headers.Count];
            cells[0] = true;
            cells[1] = r.RowNum;
            cells[2] = r.File;
            cells[3] = r.Sheet;
            for (int i = 0; i < headers.Count; i++)
                cells[4 + i] = i < r.Values.Count ? r.Values[i] : "";
            previewGrid.Rows.Add(cells);
        }
    }

    private void SetAllRows(bool check)
    {
        foreach (DataGridViewRow r in previewGrid.Rows)
            r.Cells[0].Value = check;
        previewGrid.EndEdit();
        UpdateRowsCheckedCount();
    }

    private void InvertRows()
    {
        foreach (DataGridViewRow r in previewGrid.Rows)
        {
            bool cur = r.Cells[0].Value is bool b ? b : true;
            r.Cells[0].Value = !cur;
        }
        previewGrid.EndEdit();
        UpdateRowsCheckedCount();
    }

    private void UpdateRowsCheckedCount()
    {
        if (!hadPreview) return;
        int chkCount = 0;
        foreach (DataGridViewRow r in previewGrid.Rows)
            if (r.Cells[0].Value is bool b && b) chkCount++;
        lblRowsInfo.Text = string.Join("  ·  ", S.LabelValue(S.TotalRowsMerged, previewTotalRows), S.LabelValue(S.SheetsCount, previewSheetsCount), S.LabelValue(S.Preview, previewRows.Count), $"✓ {chkCount}");
    }

    private void RefreshRowFileCombo()
    {
        string? keep = cmbRowFile.SelectedIndex > 0 ? cmbRowFile.SelectedItem?.ToString() : null;
        cmbRowFile.Items.Clear();
        cmbRowFile.Items.Add(S.RowFilterAll);
        foreach (var f in mergeFiles)
            cmbRowFile.Items.Add(f.Name);
        int idx = keep != null ? cmbRowFile.Items.IndexOf(keep) : 0;
        cmbRowFile.SelectedIndex = idx >= 0 ? idx : 0;
    }

    /// <summary>Check/uncheck shown rows matching file + text filter (bulk, all files).</summary>
    private void ApplyRowFilterSel(bool check)
    {
        if (!hadPreview || previewRows.Count != previewGrid.Rows.Count) return;
        bool allFiles = cmbRowFile.SelectedIndex <= 0;
        string f = cmbRowFile.SelectedItem?.ToString() ?? "";
        string t = PersianDigits.ToLatin(txtRowSearch.Text.Trim());
        for (int i = 0; i < previewGrid.Rows.Count; i++)
        {
            var r = previewRows[i];
            if (!allFiles && r.File != f) continue;
            if (t != "" && !RowMatchesText(r, t)) continue;
            previewGrid.Rows[i].Cells[0].Value = check;
        }
        previewGrid.EndEdit();
        UpdateRowsCheckedCount();
    }

    private static bool RowMatchesText(ExcelMergeService.PreviewRowRec r, string t)
    {
        if (PersianDigits.Contains(r.RowNum.ToString(), t)) return true;
        if (PersianDigits.Contains(r.File, t)) return true;
        if (PersianDigits.Contains(r.Sheet, t)) return true;
        foreach (var v in r.Values)
            if (PersianDigits.Contains(v, t)) return true;
        return false;
    }

    private HashSet<string> CollectExcludedKeys()
    {
        var set = new HashSet<string>();
        if (!hadPreview || previewRows.Count != previewGrid.Rows.Count) return set;
        for (int i = 0; i < previewGrid.Rows.Count; i++)
        {
            bool inc = previewGrid.Rows[i].Cells[0].Value is bool b ? b : true;
            if (!inc) set.Add(previewRows[i].Key);
        }
        return set;
    }

    // ═══════════════════════════════════════════════════════════
    //  APPEND + MERGE
    // ═══════════════════════════════════════════════════════════
    private void BtnBrowseBase_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog
        {
            Title = S.MergeBrowseBase,
            Filter = "Excel Files (*.xlsx;*.xlsm)|*.xlsx;*.xlsm",
            Multiselect = false,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };
        if (ofd.ShowDialog() != DialogResult.OK) return;
        appendBasePath = ofd.FileName;
        lblBasePath.Text = ofd.FileName;
        pathTip.SetToolTip(lblBasePath, ofd.FileName);
        lblBasePath.ForeColor = ThemeManager.TextSecondary;
        RefreshUnionColumns();
    }

    private void BtnMerge_Click(object? sender, EventArgs e)
    {
        lblStatus.Text = "";

        // ── Sheets mode: copy all sheets ──
        if (!rbRowsMode.Checked)
        {
            if (mergeFiles.Count == 0)
            {
                lblStatus.ForeColor = ThemeManager.Danger;
                lblStatus.Text = S.SelectAtLeastOneFile;
                return;
            }
            using var sfd0 = new SaveFileDialog
            {
                Title = S.MergeAndSave,
                Filter = "Excel Files (*.xlsx)|*.xlsx",
                FileName = "Merged.xlsx",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            };
            if (sfd0.ShowDialog() != DialogResult.OK) return;
            try
            {
                Cursor = Cursors.WaitCursor;
                var files = mergeFiles.Select(f => f.Path).ToList();
                var res = ExcelMergeService.MergeSheetsToOneWorkbook(files, sfd0.FileName, chkFormatting.Checked);
                lblStatus.ForeColor = ThemeManager.Success;
                lblStatus.Text = $"{S.MergedSavedTo} {System.IO.Path.GetFileName(sfd0.FileName)}  ({S.LabelValue(S.SheetsCount, res.TotalSheets)})";
                MessageBox.Show($"{S.Exported}\n{sfd0.FileName}", S.Success,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                lblStatus.ForeColor = ThemeManager.Danger;
                lblStatus.Text = S.LabelValue(S.MergeFailed, ex.Message);
            }
            finally { Cursor = Cursors.Default; }
            return;
        }

        // ── Rows mode: selective merge ──
        var sels = GetSelectedSheetSels();
        if (sels.Count == 0)
        {
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = S.MergeNoSheetsSel;
            return;
        }
        var cols = GetCheckedColumns();
        if (cols.Count == 0)
        {
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = S.MergeNoColsSel;
            return;
        }

        string? basePath = null;
        if (chkAppend.Checked)
        {
            if (!File.Exists(appendBasePath))
            {
                lblStatus.ForeColor = ThemeManager.Danger;
                lblStatus.Text = S.MergeNoBase;
                return;
            }
            basePath = appendBasePath;
        }

        var excluded = CollectExcludedKeys();
        if (hadPreview && previewGrid.Rows.Count > 0
            && excluded.Count == previewGrid.Rows.Count
            && previewTotalRows <= previewGrid.Rows.Count)
        {
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = S.MergeNoRowsSel;
            return;
        }

        string initDir, initName;
        if (basePath != null)
        {
            initDir = System.IO.Path.GetDirectoryName(basePath)
                ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            initName = System.IO.Path.GetFileName(basePath);
        }
        else
        {
            initDir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            initName = "Merged.xlsx";
        }

        using var sfd = new SaveFileDialog
        {
            Title = S.MergeAndSave,
            Filter = "Excel Files (*.xlsx)|*.xlsx",
            FileName = initName,
            InitialDirectory = initDir,
        };
        if (sfd.ShowDialog() != DialogResult.OK) return;

        try
        {
            Cursor = Cursors.WaitCursor;
            var only = new HashSet<string>(cols, StringComparer.OrdinalIgnoreCase);
            var res = ExcelMergeService.MergeRowsSelective(
                sels, only, excluded, sfd.FileName, BuildRowsOptions(), basePath);
            lblStatus.ForeColor = ThemeManager.Success;
            lblStatus.Text = basePath != null
                ? $"{S.MergedSavedTo} {System.IO.Path.GetFileName(sfd.FileName)}  (+{res.TotalRows} {S.MergeRowUnit})"
                : $"{S.MergedSavedTo} {System.IO.Path.GetFileName(sfd.FileName)}  ({S.LabelValue(S.TotalRowsMerged, res.TotalRows)})";
            MessageBox.Show($"{S.Exported}\n{sfd.FileName}", S.Success,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            lblStatus.ForeColor = ThemeManager.Danger;
            lblStatus.Text = S.LabelValue(S.MergeFailed, ex.Message);
            MessageBox.Show(S.WithColon(S.MergeFailed) + Environment.NewLine + ex.Message, S.Error,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { Cursor = Cursors.Default; }
    }
}
