using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

public class EmployeesView : UserControl
{
    private readonly MainForm mainForm;
    private DataGridView grid = null!;
    private FlowLayoutPanel cardsPanel = null!;
    private ModernInput txtSearch = null!;
    private RoundedButton btnClearSearch = null!;
    private ComboBox cmbDept = null!, cmbStatus = null!;
    private Label lblCount = null!;
    private ModernTextLabel lblDeptFilter = null!, lblStatusFilter = null!;
    private Panel toolbar = null!;
    private const int Row2Y = 60;
    private List<Employee> currentEmployees = [];
    private bool showCards = false;
    private Panel gridContainer = null!;

    public EmployeesView(MainForm main) { mainForm = main; DoubleBuffered = true; BackColor = ThemeManager.BackDark;  BuildUI(); LoadEmployees(); }

    private void BuildUI()
    {
        // ══════════════════════════════════════════════════════
        //  TOOLBAR — two rows, both flowed from the RIGHT edge
        //
        //  Both rows and the table below share one inset (FormKit.PagePad), because the
        //  toolbar used to sit 16px from the edge while the grid sat 4px inside a padded
        //  container: the search box and the last table column ended on different edges,
        //  which is the single most visible alignment defect on the screen.
        // ══════════════════════════════════════════════════════
        int row1y = 16;
        int toolbarH = Row2Y + FormKit.InputH + 16;

        var toolbarPanel = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = toolbarH, BackColor = ThemeManager.BackMedium };
        toolbarPanel.Paint += (s, e) =>
        {
            using var p = new Pen(ThemeManager.Border, FormKit.BorderWidth);
            float y = Math.Max(0F, toolbarPanel.Height - FormKit.BorderWidth / 2F);
            e.Graphics.DrawLine(p, 0, y, toolbarPanel.Width, y);
        };
        toolbar = toolbarPanel;
        Controls.Add(toolbarPanel);

        // Row 1: actions, primary on the right
        var btnAdd = MakeBtn($"{S.Add}", ThemeManager.Accent, ThemeManager.AccentHover, Color.White);
        btnAdd.Click += (s, e) => { using var d = new EmployeeDialog(null); if (d.ShowDialog() == DialogResult.OK) LoadEmployees(); };

        var btnExport = MakeBtn(S.Export);
        btnExport.Click += (s, e) => { using var d = new ExportDialog(currentEmployees); d.ShowDialog(); };

        var btnTpl = MakeBtn(S.Templates);
        btnTpl.Click += BtnTemplates_Click;

        var btnToggle = MakeBtn(S.ToggleView);
        btnToggle.Click += (s, e) => { showCards = !showCards; UpdateView(); };

        var actionRow = new FormKit.Row(toolbarPanel, FormKit.PagePad, row1y, FormKit.ControlH);
        if (AuthorizationService.Can(AppPermission.ManageEmployees)) actionRow.Add(btnAdd);
        if (AuthorizationService.Can(AppPermission.ExportData)) actionRow.Add(btnExport);
        if (AuthorizationService.Can(AppPermission.ManageTemplates)) actionRow.Add(btnTpl);
        actionRow.Add(btnToggle);
        FormKit.WatchRight(toolbarPanel, FormKit.PagePad);

        // Row 2: search and filters, search first on the right.
        // Captions are created once and re-placed by BuildFilterRow: creating them per call
        // stacked a new copy on top of the old one every time the row was re-flowed.
        BuildSearchField();

        lblDeptFilter = FormKit.Caption(S.Department);
        lblStatusFilter = FormKit.Caption(S.Status);

        cmbDept = UIFactory.ModernCombo(0, 0, 150);
        cmbDept.Items.Add(S.All);
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDept.Items.Add(d.Name); } catch { }
        cmbDept.SelectedIndex = 0; cmbDept.SelectedIndexChanged += (s, e) => FilterEmployees();

        cmbStatus = UIFactory.ModernCombo(0, 0, 120);
        cmbStatus.Items.AddRange([S.All, S.Active, S.Inactive]);
        cmbStatus.SelectedIndex = 0; cmbStatus.SelectedIndexChanged += (s, e) => FilterEmployees();

        lblCount = new ModernTextLabel
        {
            Font = ThemeManager.SmallBold, ForeColor = ThemeManager.TextMuted, BackColor = Color.Transparent,
        };
        toolbarPanel.Controls.Add(lblCount);   // right-aligned by its own width below
        BuildFilterRow();

        // ══════════════════════════════════════════════════════
        //  GRID — RTL so columns read right-to-left
        //  Inset matches the toolbar's (FormKit.PagePad) so the last column lines up with
        //  the search box above it. Both edges, not just the right one: a table flush to one
        //  side and inset on the other reads as a mistake.
        // ══════════════════════════════════════════════════════
        gridContainer = new Panel { Dock = DockStyle.Fill, BackColor = ThemeManager.BackDark, Padding = new Padding(FormKit.PagePad) };
        Controls.Add(gridContainer);

        grid = UIFactory.ModernGrid();

        // Columns in reading order (right to left): FirstName is first column = appears on RIGHT
        grid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "EmpNo",  HeaderText = "#",            FillWeight = 6  },
            new DataGridViewTextBoxColumn { Name = "FName",  HeaderText = S.FirstName,    FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "LName",  HeaderText = S.LastName,     FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "Father", HeaderText = S.FatherName,   FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "NC",     HeaderText = S.NationalCode, FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "Dept",   HeaderText = S.Department,   FillWeight = 11 },
            new DataGridViewTextBoxColumn { Name = "Pos",    HeaderText = S.Position,     FillWeight = 11 },
            new DataGridViewTextBoxColumn { Name = "Code",   HeaderText = S.CompanyCode,  FillWeight = 9  },
            new DataGridViewTextBoxColumn { Name = "Phone",     HeaderText = S.Phone,          FillWeight = 9  },
            new DataGridViewTextBoxColumn { Name = "Education", HeaderText = S.Education,      FillWeight = 12 },
            new DataGridViewTextBoxColumn { Name = "Degree",    HeaderText = S.AcademicDegree, FillWeight = 10 },
            new DataGridViewTextBoxColumn { Name = "Hired",     HeaderText = S.HireDate,       FillWeight = 9  },
            new DataGridViewTextBoxColumn { Name = "Status",    HeaderText = S.Status,         FillWeight = 7  },
        ]);

        // Right-click menu
        var ctx = new ContextMenuStrip { BackColor = ThemeManager.BackCard, ForeColor = ThemeManager.TextPrimary, Font = ThemeManager.Body, ShowImageMargin = false };
        ctx.Renderer = new DarkMenuRenderer();
        if (AuthorizationService.Can(AppPermission.CreateOrders))
            AddCtx(ctx, S.NavCreateOrder, () => { var emp = SelEmp(); if (emp != null) mainForm.NavigateToCreateOrder(emp.Id); });
        if (AuthorizationService.Can(AppPermission.ExportData))
        {
            AddCtx(ctx, S.ExportPDF, () => { var emp = SelEmp(); if (emp != null) { using var d = new ExportDialog([emp]); d.ShowDialog(); } });
            AddCtx(ctx, S.ExportWord, () => { var emp = SelEmp(); if (emp != null) ExportWordTpl(emp); });
        }
        if (AuthorizationService.Can(AppPermission.ManageEmployees) || AuthorizationService.Can(AppPermission.DeleteEmployees))
            ctx.Items.Add(new ToolStripSeparator());
        if (AuthorizationService.Can(AppPermission.ManageEmployees))
            AddCtx(ctx, S.Edit, () => { var emp = SelEmp(); if (emp != null) { using var d = new EmployeeDialog(emp); if (d.ShowDialog() == DialogResult.OK) LoadEmployees(); } });
        if (AuthorizationService.Can(AppPermission.DeleteEmployees))
            AddCtx(ctx, S.Delete, () => { var emp = SelEmp(); if (emp != null && MessageBox.Show(S.ConfirmDelete, S.Confirm, MessageBoxButtons.YesNo) == DialogResult.Yes) { try { EmployeeService.Delete(emp.Id); mainForm.RefreshEmployees(); LoadEmployees(); } catch (Exception ex) { MessageBox.Show(ex.Message); } } });
        if (ctx.Items.Count > 0) grid.ContextMenuStrip = ctx;
        grid.CellDoubleClick += (s, e) =>
        {
            if (!AuthorizationService.Can(AppPermission.ManageEmployees) || e.RowIndex < 0) return;
            var emp = SelEmp();
            if (emp != null) { using var d = new EmployeeDialog(emp); if (d.ShowDialog() == DialogResult.OK) LoadEmployees(); }
        };
        grid.CellFormatting += (s, e) => { if (grid.Columns[e.ColumnIndex].Name == "Status") e.CellStyle!.ForeColor = e.Value?.ToString() == S.Active ? ThemeManager.Success : ThemeManager.Danger; };

        var gridInner = new Panel { Dock = DockStyle.Fill, BackColor = ThemeManager.BackMedium };
        gridInner.Controls.Add(grid); gridContainer.Controls.Add(gridInner);

        // Card view (hidden by default). Same inset as the table, and card margins are the
        // scale's CardGap so the gaps between cards match the gaps between sections elsewhere.
        cardsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, BackColor = ThemeManager.BackDark,
            Padding = new Padding(FormKit.PagePad), WrapContents = true, Visible = false,
            FlowDirection = FlowDirection.RightToLeft,
        };
        Controls.Add(cardsPanel);
        gridContainer.BringToFront();
    }

    /// <summary>
    /// Lays out the filter row from the right edge. Kept as its own method because the count
    /// label changes width as the filter narrows the result set, so the row has to be re-flowed
    /// after every filter change — not just on resize.
    /// </summary>
    private void BuildFilterRow()
    {
        if (toolbar is null || lblCount is null) return;

        var row = new FormKit.Row(toolbar, FormKit.PagePad, Row2Y, FormKit.InputH);
        row.Add(txtSearch);
        // Reserved space either way, so the filters do not shift when the button appears.
        row.Add(btnClearSearch);
        row.Add(lblDeptFilter);
        row.Add(cmbDept);
        row.Add(lblStatusFilter);
        row.Add(cmbStatus);

        // The count is a readout, not a filter: it ends the row on the left, so it summarises
        // what the filters to its right produced. It shares their middle line and the
        // toolbar's inset, so it lines up with the leftmost thing above it.
        int middle = Row2Y + FormKit.InputH / 2;
        lblCount.Location = new Point(FormKit.PagePad, middle - lblCount.Height / 2);
        lblCount.Anchor = AnchorStyles.Top | AnchorStyles.Left;
    }

    /// <summary>Width reserved for the search field's reset button.</summary>
    private const int SearchClearW = 30;

    /// <summary>
    /// The search field: the input, plus a reset button beside it that appears only once there is
    /// something to reset.
    /// <para>
    /// It is given room to be useful rather than room to be tidy: a full name plus a national code
    /// is a long thing to type into a box sized to its own hint, and the hint is short because a
    /// hint listing every field the box searches would be unreadable.
    /// </para>
    /// <para>
    /// The button is a sibling of the box and not a part inside it. A control sharing the box's
    /// interior would have to paint the frame's far edge itself, and a box with a frameless strip
    /// down one side reads as broken. The button's width is reserved whether or not it is showing,
    /// so the filters beside the field stay where they are instead of jumping on every keystroke.
    /// </para>
    /// </summary>
    private void BuildSearchField()
    {
        int hint = TextLayout.MeasureOneLine(S.PlaceholderSearch, ThemeManager.Body).Width;
        int inputInset = ModernInput.PadX + FormKit.BorderInset;
        int width = Math.Min(380, Math.Max(300, hint + inputInset * 2 + 40));

        txtSearch = UIFactory.ModernTextBox(0, 0, width);
        txtSearch.PlaceholderText = S.PlaceholderSearch;
        txtSearch.TextChanged += (s, e) => { btnClearSearch.Visible = txtSearch.Text.Length > 0; FilterEmployees(); };

        // A multiplication sign rather than a word: the control is SearchClearW wide.
        btnClearSearch = UIFactory.GhostButton("×", 0, 0, SearchClearW, FormKit.InputH);
        btnClearSearch.Font = ThemeManager.BodyBold;
        btnClearSearch.Visible = false;
        btnClearSearch.Click += (s, e) => { txtSearch.Clear(); txtSearch.Focus(); };
    }

    private Employee? SelEmp()
    {
        if (grid.SelectedCells.Count == 0) return null;
        int rowIndex = grid.SelectedCells[0].RowIndex;
        return rowIndex >= 0 && rowIndex < grid.Rows.Count ? grid.Rows[rowIndex].Tag as Employee : null;
    }

    private void UpdateView()
    {
        if (showCards) { gridContainer.Visible = false; cardsPanel.Visible = true; cardsPanel.BringToFront(); }
        else { cardsPanel.Visible = false; gridContainer.Visible = true; gridContainer.BringToFront(); }
        FilterEmployees();
    }

    /// <summary>
    /// A toolbar button: same height as a row of inputs above it, width measured from the
    /// label plus the scale's inline padding, so two buttons with similar labels come out
    /// similar widths and nothing is a mystery size.
    /// </summary>
    private static RoundedButton MakeBtn(string text, Color? bg = null, Color? hover = null, Color? fg = null)
    {
        bool isOutlined = !bg.HasValue || bg.Value.A == 0;
        var btn = new RoundedButton
        {
            Text = text, BackgroundColor = bg ?? Color.Transparent,
            HoverColor = hover ?? ThemeManager.ButtonSecondaryHover,
            PressedColor = isOutlined ? ThemeManager.ButtonSecondaryPressed : null,
            TextColor = fg ?? ThemeManager.TextSecondary,
            BorderColor = isOutlined ? ThemeManager.InputBorder : null,
            HoverBorderColor = isOutlined ? ThemeManager.ButtonSecondaryHoverBorder : null,
            PressedBorderColor = isOutlined ? ThemeManager.ButtonSecondaryPressedBorder : null,
            FocusBorderColor = ThemeManager.InputFocusBorder,
        };
        var sz = TextRenderer.MeasureText(text, ThemeManager.BodyBold);
        btn.Size = new Size(Math.Max(FormKit.IconBtnW, sz.Width + FormKit.CellPadX * 3), FormKit.ControlH);
        return btn;
    }

    /// <summary>
    /// Square icon-only button — same height as its neighbours, fixed width.
    /// <para>
    /// For a button that shows a glyph rather than a word. A label needs
    /// <see cref="MakeBtn"/> instead: a fixed icon width clips any word longer than about four
    /// characters, and the icon font has no Persian letters to fall back on.
    /// </para>
    /// </summary>
    private static RoundedButton MakeIconBtn(string text)
    {
        var btn = new RoundedButton
        {
            Text = text, Font = ThemeManager.IconFont, BackgroundColor = Color.Transparent,
            HoverColor = ThemeManager.ButtonSecondaryHover, PressedColor = ThemeManager.ButtonSecondaryPressed,
            TextColor = ThemeManager.TextSecondary, BorderColor = ThemeManager.InputBorder,
            HoverBorderColor = ThemeManager.ButtonSecondaryHoverBorder,
            PressedBorderColor = ThemeManager.ButtonSecondaryPressedBorder,
            FocusBorderColor = ThemeManager.InputFocusBorder,
        };
        btn.Size = new Size(FormKit.IconBtnW, FormKit.ControlH);
        return btn;
    }

    public void LoadEmployees() { try { currentEmployees = EmployeeService.GetAll(); } catch { currentEmployees = []; } FilterEmployees(); }

    private void FilterEmployees()
    {
        var list = currentEmployees.AsEnumerable();
        // ModernInput displays Persian digits, while persisted identifiers stay canonical Latin.
        var s = PersianDigits.ToLatin(txtSearch.Text.Trim());
        if (s.Length > 0)
            list = list.Where(e => e.FullName.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                                   PersianDigits.Contains(e.NationalCode, s) ||
                                   e.EmployeeNumber.ToString().Contains(s) ||
                                   e.Department.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                                   e.Education.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                                   e.AcademicDegree.Contains(s, StringComparison.OrdinalIgnoreCase));
        if (cmbDept.SelectedIndex > 0) list = list.Where(e => e.Department == cmbDept.Text);
        if (cmbStatus.SelectedIndex == 1) list = list.Where(e => e.IsActive);
        else if (cmbStatus.SelectedIndex == 2) list = list.Where(e => !e.IsActive);
        var filtered = list.ToList();
        lblCount.Text = $"{filtered.Count} {S.EmployeeCount}";
        BuildFilterRow(); // the count label re-fits to its new text, so re-flow the row
        if (showCards) RenderCards(filtered); else RenderGrid(filtered);
    }

    private void RenderGrid(List<Employee> emps)
    {
        grid.Rows.Clear();
        foreach (var e in emps)
        {
            int row = grid.Rows.Add(e.EmployeeNumber, e.FirstName, e.LastName, e.FatherName, e.NationalCode,
                e.Department, e.Position, e.CompanyCode, e.Phone, e.Education, e.AcademicDegree,
                ShamsiDate.ToShamsi(e.HireDate, ""), e.IsActive ? S.Active : S.Inactive);
            grid.Rows[row].Tag = e;
        }
    }

    private void RenderCards(List<Employee> emps)
    {
        cardsPanel.SuspendLayout(); cardsPanel.Controls.Clear();
        Color[] ac = [ThemeManager.CatBlue, ThemeManager.CatPurple, ThemeManager.CatGreen, ThemeManager.CatOrange, ThemeManager.CatPink, ThemeManager.CatCyan];
        for (int i = 0; i < emps.Count; i++)
        {
            var le = emps[i]; var lc = ac[i % ac.Length];
            var card = new DoubleBufferedPanel { Size = new Size(240, 110), Margin = new Padding(FormKit.CardGap / 2), BackColor = Color.Transparent, Cursor = Cursors.Hand };
            bool hov = false;
            card.MouseEnter += (s2, e2) => { hov = true; card.Invalidate(); };
            card.MouseLeave += (s2, e2) => { hov = false; card.Invalidate(); };
            card.Paint += (s2, e2) =>
            {
                var g = e2.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using var lp = new Pen(ThemeManager.Border, FormKit.BorderWidth);
                float dividerY = Math.Max(0F, card.Height - FormKit.BorderWidth / 2F);
                g.DrawLine(lp, 0, dividerY, card.Width, dividerY);
                if (hov) { using var ab = new SolidBrush(ThemeManager.Accent); g.FillRectangle(ab, card.Width - 3, 0, 3, card.Height); }
                // RTL parent mirrors Paint coordinates: x=14 = 14px from RIGHT edge
                int py = 12;
                PaintHelper.DrawRight(g, le.FullName, ThemeManager.BodyBold, hov ? ThemeManager.Accent : ThemeManager.TextPrimary, card.Width, 14, py); py += 22;
                PaintHelper.DrawRight(g, $"{S.CardFather} {le.FatherName}", ThemeManager.Small, ThemeManager.TextSecondary, card.Width, 14, py); py += 20;
                PaintHelper.DrawRight(g, $"{S.CardNC} {le.NationalCode}", ThemeManager.Small, ThemeManager.TextMuted, card.Width, 14, py); py += 20;
                if (!string.IsNullOrEmpty(le.CompanyCode))
                    PaintHelper.DrawRight(g, $"{S.CardCode} {le.CompanyCode}", ThemeManager.Small, ThemeManager.TextMuted, card.Width, 14, py);
            };
            if (AuthorizationService.Can(AppPermission.ManageEmployees))
                card.DoubleClick += (s2, e2) => { using var d = new EmployeeDialog(le); if (d.ShowDialog() == DialogResult.OK) LoadEmployees(); };
            cardsPanel.Controls.Add(card);
        }
        cardsPanel.ResumeLayout();
    }

    private static void AddCtx(ContextMenuStrip ctx, string text, Action action) { var mi = new ToolStripMenuItem(text); mi.Click += (s, e) => action(); ctx.Items.Add(mi); }

    private void BtnTemplates_Click(object? sender, EventArgs e)
    {
        if (!AuthorizationService.Can(AppPermission.ManageTemplates)) return;
        var menu = new ContextMenuStrip { BackColor = ThemeManager.BackCard, ForeColor = ThemeManager.TextPrimary, Font = ThemeManager.Body, ShowImageMargin = false };
        menu.Renderer = new DarkMenuRenderer();
        AddCtx(menu, S.ConfigureTemplate, () =>
        {
            using var designer = new ReportTemplateDialog(ReportTemplateService.EmployeesReportKey, S.Employees, ReportTemplateService.EmployeeFields);
            designer.ShowDialog(FindForm());
        });
        menu.Items.Add(new ToolStripSeparator());
        AddCtx(menu, S.DownloadWordTpl, () => SaveTpl("docx", f => TemplateExportService.GenerateWordTemplate(f)));
        AddCtx(menu, S.DownloadExcelEmpTpl, () => SaveTpl("xlsx", f => TemplateExportService.GenerateExcelTemplate(f, ["EmployeeNumber", "FirstName", "LastName", "FatherName", "NationalCode", "Department", "Position", "Phone", "HireDate", "Education", "AcademicDegree", "MilitaryServiceStatus", "MilitaryExemptionType", "MilitaryServiceEndDate"])));
        AddCtx(menu, S.DownloadExcelTimeTpl, () => SaveTpl("xlsx", f => TemplateExportService.GenerateExcelTemplate(f, ["Employee", "Department", "Type", "Date", "Days", "Notes"])));
        if (sender is Control c) menu.Show(c, new Point(0, c.Height));
    }

    private static void SaveTpl(string ext, Action<string> gen)
    { using var sfd = new SaveFileDialog { Filter = $"{ext.ToUpper()} (*.{ext})|*.{ext}", FileName = $"Template.{ext}" }; if (sfd.ShowDialog() == DialogResult.OK) { try { gen(sfd.FileName); MessageBox.Show(S.TemplateSaved, S.Success); } catch (Exception ex) { MessageBox.Show(ex.Message); } } }

    private static void ExportWordTpl(Employee emp)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var ofd = new OpenFileDialog { Title = S.SelectWordTemplate, Filter = "Word (*.doc;*.docx)|*.doc;*.docx" };
        if (ofd.ShowDialog() != DialogResult.OK) return;
        string extension = ReportTemplateService.GetOutputExtension(ofd.FileName);
        using var sfd = new SaveFileDialog
        {
            Filter = ReportTemplateService.GetOutputFilter(ofd.FileName),
            FileName = $"Export_{emp.LastName}{extension}",
            AddExtension = true,
            DefaultExt = extension.TrimStart('.'),
        };
        if (sfd.ShowDialog() != DialogResult.OK) return;
        try { TemplateExportService.ExportWordFromTemplate(ofd.FileName, sfd.FileName, emp); MessageBox.Show(S.Exported, S.Success); } catch (Exception ex) { MessageBox.Show(ex.Message); }
    }
}

public class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkMenuColorTable()) { }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = ThemeManager.TextPrimary; base.OnRenderItemText(e); }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { using var b = new SolidBrush(e.Item.Selected ? ThemeManager.BackCardHover : ThemeManager.BackCard); e.Graphics.FillRectangle(b, e.Item.ContentRectangle); }
}
public class DarkMenuColorTable : ProfessionalColorTable
{
    public override Color MenuBorder => ThemeManager.Border; public override Color MenuItemBorder => ThemeManager.Border; public override Color MenuItemSelected => ThemeManager.BackCardHover;
    public override Color MenuStripGradientBegin => ThemeManager.BackCard; public override Color MenuStripGradientEnd => ThemeManager.BackCard; public override Color ToolStripDropDownBackground => ThemeManager.BackCard;
    public override Color ImageMarginGradientBegin => ThemeManager.BackCard; public override Color ImageMarginGradientMiddle => ThemeManager.BackCard; public override Color ImageMarginGradientEnd => ThemeManager.BackCard;
    public override Color SeparatorDark => ThemeManager.Border; public override Color SeparatorLight => ThemeManager.Border;
}
