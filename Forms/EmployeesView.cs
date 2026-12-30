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
    private ModernTextLabel lblTitle = null!;
    private ModernTextLabel lblDeptFilter = null!, lblStatusFilter = null!;
    private Panel toolbar = null!;
    private const int Row2Y = 108;
    private List<Employee> currentEmployees = [];
    private bool showCards = false;
    private Panel gridContainer = null!;

    // ── Grid personalisation (persisted locally, never in the database) ──
    private sealed class ColumnDef(string name, string header, Func<Employee, string> value, int width)
    {
        public string Name { get; } = name;
        public string Header { get; } = header;
        public Func<Employee, string> Value { get; } = value;
        public int DefaultWidth { get; } = width;
    }

    private static readonly string[] DefaultVisibleColumns =
        ["FirstName", "LastName", "NationalCode", "Department", "Position", "Phone", "Status"];

    private static readonly ColumnDef[] ColumnCatalog =
    [
        new("FirstName", S.FirstName, e => e.FirstName, 120),
        new("LastName", S.LastName, e => e.LastName, 140),
        new("NationalCode", S.NationalCode, e => e.NationalCode, 120),
        new("FatherName", S.FatherName, e => e.FatherName, 120),
        new("Phone", S.Phone, e => e.Phone, 130),
        new("CompanyCode", S.CompanyCode, e => e.CompanyCode, 110),
        new("Status", S.Status, e => e.IsActive ? S.Active : S.Inactive, 85),
        new("EmployeeNumber", S.EmpNumber, e => e.EmployeeNumber.ToString(), 95),
        new("Department", S.Department, e => e.Department, 140),
        new("Position", S.Position, e => e.Position, 140),
        new("PassportNumber", S.Passport, e => e.PassportNumber, 120),
        new("BirthDate", S.BirthDate, e => ShamsiDate.ToShamsi(e.BirthDate), 110),
        new("BankAccount", S.BankAccount, e => e.BankAccount, 190),
        new("Education", S.Education, e => e.Education, 150),
        new("AcademicDegree", S.AcademicDegree, e => e.AcademicDegree, 130),
        new("HireDate", S.HireDate, e => ShamsiDate.ToShamsi(e.HireDate, ""), 110),
        new("ExitDate", S.ExitDate, e => ShamsiDate.ToShamsi(e.ExitDate, ""), 110),
        new("MilitaryServiceStatus", S.MilitaryStatus, e => e.MilitaryServiceStatus, 130),
        new("Address", S.Address, e => e.Address, 220),
        new("Email", S.Email, e => e.Email, 170),
    ];

    private static readonly Dictionary<string, ColumnDef> ColumnsByName =
        ColumnCatalog.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);

    private EmployeeGridLayoutService.Layout gridLayout = new();
    private bool applyingGridLayout;
    private readonly HashSet<int> checkedEmployeeIds = [];
    private List<Employee> filteredEmployees = [];

    public EmployeesView(MainForm main)
    {
        mainForm = main; DoubleBuffered = true; BackColor = ThemeManager.BackDark;
        BuildUI(); LoadEmployees();
        DepartmentService.DepartmentsChanged += () =>
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(RefreshDepartmentFilter));
            else RefreshDepartmentFilter();
        };
    }

    /// <summary>Rebuilds the department filter after departments change elsewhere.</summary>
    public void RefreshDepartmentFilter()
    {
        if (cmbDept is null) return;
        string selected = cmbDept.Text;
        cmbDept.Items.Clear();
        cmbDept.Items.Add(S.All);
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDept.Items.Add(d.Name); } catch { }
        int index = cmbDept.Items.IndexOf(selected);
        cmbDept.SelectedIndex = index >= 0 ? index : 0;
    }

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
        int row1y = 52;
        int toolbarH = Row2Y + FormKit.InputH + 20;

        var toolbarPanel = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = toolbarH, BackColor = ThemeManager.BackMedium };
        toolbarPanel.Paint += (s, e) =>
        {
            using var p = new Pen(ThemeManager.Border, FormKit.BorderWidth);
            float y = Math.Max(0F, toolbarPanel.Height - FormKit.BorderWidth / 2F);
            e.Graphics.DrawLine(p, 0, y, toolbarPanel.Width, y);
        };
        toolbar = toolbarPanel;
        Controls.Add(toolbarPanel);

        lblTitle = UIFactory.ModernLabel(S.Employees, 0, 14, ThemeManager.HeadingMedium, ThemeManager.TextPrimary);
        lblTitle.AccessibleDescription = S.EmployeesPageHint;
        FormKit.Right(toolbarPanel, lblTitle, FormKit.PagePad, 14);

        // Row 1: actions, primary on the right
        var btnAdd = MakeBtn(S.AddEmployee, ThemeManager.Accent, ThemeManager.AccentHover, Color.White);
        btnAdd.Click += (s, e) => { using var d = new EmployeeDialog(null); if (d.ShowDialog() == DialogResult.OK) LoadEmployees(); };

        var btnExport = MakeBtn(S.Export);
        btnExport.Click += (s, e) => { using var d = new ExportDialog(currentEmployees, allowScopeSelection: true); d.ShowDialog(); };

        var btnTpl = MakeBtn(S.Templates);
        btnTpl.Click += BtnTemplates_Click;

        var btnToggle = MakeBtn(S.ToggleView);
        btnToggle.Click += (s, e) => { showCards = !showCards; UpdateView(); };

        var btnColumns = MakeBtn(S.CustomizeColumns);
        btnColumns.Click += (s, e) => ShowColumnsDialog();

        var btnBulkDelete = MakeBtn(S.BulkDeleteEmployees);
        btnBulkDelete.Click += (s, e) => BulkDeleteChecked();

        var actionRow = new FormKit.Row(toolbarPanel, FormKit.PagePad, row1y, FormKit.ControlH);
        if (AuthorizationService.Can(AppPermission.ManageEmployees)) actionRow.Add(btnAdd);
        if (AuthorizationService.Can(AppPermission.ExportData)) actionRow.Add(btnExport);
        if (AuthorizationService.Can(AppPermission.ManageTemplates)) actionRow.Add(btnTpl);
        actionRow.Add(btnToggle);
        actionRow.Add(btnColumns);
        if (AuthorizationService.Can(AppPermission.DeleteEmployees)) actionRow.Add(btnBulkDelete);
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
            Font = ThemeManager.SmallBold, ForeColor = ThemeManager.AccentDeep,
            BackColor = ThemeManager.AccentSoft, Padding = new Padding(10, 4, 10, 4),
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
        // Columns come from the personalised layout: by default only the seven columns
        // needed day to day are shown; the rest can be added from «ستون‌ها». Widths and
        // order changed by the user are saved locally and restored on the next launch.
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.ReadOnly = false; // only the selection checkbox is editable (see ApplyGridColumns)
        grid.AllowUserToOrderColumns = true;
        gridLayout = EmployeeGridLayoutService.Load(DefaultVisibleColumns);
        ApplyGridColumns();
        grid.ColumnWidthChanged += (s, e) => SaveGridLayout();
        grid.ColumnDisplayIndexChanged += (s, e) => SaveGridLayout();
        grid.CellContentClick += (s, e) =>
        {
            if (e.RowIndex < 0 || grid.Columns[e.ColumnIndex].Name != "Select") return;
            grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            if (grid.Rows[e.RowIndex].Tag is not Employee emp) return;
            if (grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value is true) checkedEmployeeIds.Add(emp.Id);
            else checkedEmployeeIds.Remove(emp.Id);
        };
        grid.CellValueChanged += (s, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != "Select") return;
            if (grid.Rows[e.RowIndex].Tag is not Employee emp) return;
            if (grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value is true) checkedEmployeeIds.Add(emp.Id);
            else checkedEmployeeIds.Remove(emp.Id);
        };
        grid.ColumnHeaderMouseClick += (s, e) =>
        {
            if (grid.Columns[e.ColumnIndex].Name != "Select") return;
            bool allChecked = filteredEmployees.Count > 0 && filteredEmployees.All(emp => checkedEmployeeIds.Contains(emp.Id));
            foreach (var emp in filteredEmployees)
            {
                if (allChecked) checkedEmployeeIds.Remove(emp.Id);
                else checkedEmployeeIds.Add(emp.Id);
            }
            FilterEmployees();
        };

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

        var gridInner = new Panel { Dock = DockStyle.Fill, BackColor = ThemeManager.BackCard, Padding = new Padding(2) };
        gridInner.Paint += (s, e) =>
        {
            using var path = ThemeManager.RoundRect(FormKit.FrameBounds(gridInner.ClientRectangle), FormKit.RadiusLg);
            using var pen = new Pen(ThemeManager.BorderLight, FormKit.BorderWidth);
            e.Graphics.DrawPath(pen, path);
        };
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
        if (cmbDept.SelectedIndex > 0) list = list.Where(e => string.Equals(e.Department?.Trim(), cmbDept.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        if (cmbStatus.SelectedIndex == 1) list = list.Where(e => e.IsActive);
        else if (cmbStatus.SelectedIndex == 2) list = list.Where(e => !e.IsActive);
        var filtered = list.ToList();
        filteredEmployees = filtered;
        lblCount.Text = $"{filtered.Count} {S.EmployeeCount}";
        BuildFilterRow(); // the count label re-fits to its new text, so re-flow the row
        if (showCards) RenderCards(filtered); else RenderGrid(filtered);
    }

    private void RenderGrid(List<Employee> emps)
    {
        grid.Rows.Clear();
        var defs = grid.Columns.Cast<DataGridViewColumn>()
            .Where(c => c.Name != "Select")
            .Select(c => ColumnsByName.TryGetValue(c.Name, out var d) ? d : null)
            .ToList();
        bool hasSelect = grid.Columns.Cast<DataGridViewColumn>().Any(c => c.Name == "Select");
        foreach (var e in emps)
        {
            var values = defs.Select(d => (object)(d?.Value(e) ?? "")).ToList();
            if (hasSelect) values.Insert(0, checkedEmployeeIds.Contains(e.Id));
            int row = grid.Rows.Add(values.ToArray());
            grid.Rows[row].Tag = e;
        }
    }

    /// <summary>Rebuilds the grid columns from the saved layout (visible set, order, widths).</summary>
    private void ApplyGridColumns()
    {
        applyingGridLayout = true;
        try
        {
            var visible = gridLayout.VisibleColumns
                .Where(ColumnsByName.ContainsKey)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (visible.Count == 0) visible = DefaultVisibleColumns.ToList();

            var ordered = gridLayout.ColumnOrder
                .Where(visible.Contains)
                .Concat(visible.Where(name => !gridLayout.ColumnOrder.Contains(name, StringComparer.OrdinalIgnoreCase)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            grid.Columns.Clear();
            // Fixed selection column for bulk delete; not part of the personalised set.
            grid.Columns.Add(new DataGridViewCheckBoxColumn
            {
                Name = "Select", HeaderText = "✓", Width = 42,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            });
            foreach (string name in ordered)
            {
                var def = ColumnsByName[name];
                int width = gridLayout.Widths.TryGetValue(name, out int saved) && saved >= 40 ? saved : def.DefaultWidth;
                grid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    Name = def.Name,
                    HeaderText = def.Header,
                    Width = width,
                    ReadOnly = true,
                    SortMode = DataGridViewColumnSortMode.Automatic,
                });
            }
        }
        finally { applyingGridLayout = false; }
    }

    private void SaveGridLayout()
    {
        if (applyingGridLayout || grid.Columns.Count == 0) return;
        var orderedColumns = grid.Columns.Cast<DataGridViewColumn>()
            .Where(c => c.Name != "Select").OrderBy(c => c.DisplayIndex).ToList();
        foreach (var column in orderedColumns)
            gridLayout.Widths[column.Name] = Math.Max(40, column.Width);
        gridLayout.VisibleColumns = orderedColumns.Select(c => c.Name).ToList();
        gridLayout.ColumnOrder = orderedColumns.Select(c => c.Name).ToList();
        EmployeeGridLayoutService.Save(gridLayout);
    }

    /// <summary>Moves every ticked employee to the recycle bin in one confirmed action.</summary>
    private void BulkDeleteChecked()
    {
        var targets = filteredEmployees.Where(emp => checkedEmployeeIds.Contains(emp.Id)).ToList();
        if (targets.Count == 0)
        {
            // Fall back to the multi-selected rows so the button also works for users
            // who select rows instead of ticking them.
            targets = grid.SelectedRows.Cast<DataGridViewRow>()
                .Select(r => r.Tag as Employee).Where(emp => emp is not null).Cast<Employee>()
                .DistinctBy(emp => emp.Id).ToList();
        }
        if (targets.Count == 0) { MessageBox.Show(S.NoCheckedRows, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (MessageBox.Show($"{S.ConfirmBulkDeleteEmployees} ({PersianDigits.ToPersian(targets.Count.ToString())})",
                S.Confirm, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        int deleted = 0;
        string? firstError = null;
        foreach (var emp in targets)
        {
            try { EmployeeService.Delete(emp.Id); checkedEmployeeIds.Remove(emp.Id); deleted++; }
            catch (Exception ex) { firstError ??= ex.Message; }
        }
        mainForm.RefreshEmployees();
        LoadEmployees();
        if (firstError is not null) MessageBox.Show(firstError, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        else lblCount.Text = $"{PersianDigits.ToPersian(deleted.ToString())} {S.EmployeesDeletedBulk}";
    }

    private void ShowColumnsDialog()
    {
        using var dialog = new ColumnsDialog(gridLayout.VisibleColumns);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        gridLayout.VisibleColumns = dialog.SelectedColumns.ToList();
        // Keep the previous on-screen order for columns that stay; new ones append.
        gridLayout.ColumnOrder = gridLayout.ColumnOrder
            .Where(gridLayout.VisibleColumns.Contains)
            .Concat(gridLayout.VisibleColumns.Where(name => !gridLayout.ColumnOrder.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .ToList();
        ApplyGridColumns();
        SaveGridLayout();
        FilterEmployees();
    }

    /// <summary>Checkbox picker for the optional grid columns.</summary>
    private sealed class ColumnsDialog : Form
    {
        private readonly CheckedListBox list = null!;
        public IReadOnlyList<string> SelectedColumns { get; private set; } = [];

        public ColumnsDialog(IReadOnlyList<string> visible)
        {
            Text = S.CustomizeColumnsTitle;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            BackColor = ThemeManager.BackDark; ForeColor = ThemeManager.TextPrimary;
            RightToLeft = RightToLeft.Yes;
            ClientSize = new Size(460, 520);

            var stack = new Stack(this, FormKit.CardPad, FormKit.CardPad);
            stack.Title(S.CustomizeColumnsTitle);
            stack.Note(S.CustomizeColumnsHint, ThemeManager.Small, ThemeManager.TextSecondary, lines: 2);

            list = new CheckedListBox
            {
                Size = new Size(412, 330), BackColor = ThemeManager.BackInput,
                ForeColor = ThemeManager.TextPrimary, Font = ThemeManager.Body,
                RightToLeft = RightToLeft.Yes, BorderStyle = BorderStyle.None,
                CheckOnClick = true, IntegralHeight = false,
                ItemHeight = TextLayout.LineHeight(ThemeManager.Body) + 6,
            };
            UIFactory.StyleInputList(list);
            foreach (var def in ColumnCatalog)
                list.Items.Add(new ColumnOption(def), visible.Contains(def.Name, StringComparer.OrdinalIgnoreCase));
            stack.Add(list, width: 412);

            var btnOk = UIFactory.AccentButton(S.Confirm, 0, 0, 130, FormKit.ControlH);
            btnOk.Click += (s, e) =>
            {
                SelectedColumns = list.CheckedItems.Cast<ColumnOption>().Select(o => o.Def.Name).ToList();
                if (SelectedColumns.Count == 0) SelectedColumns = DefaultVisibleColumns.ToList();
                DialogResult = DialogResult.OK; Close();
            };
            var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 110, FormKit.ControlH);
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            var row = new FormKit.Row(this, FormKit.CardPad, stack.Y, FormKit.ControlH);
            row.Add(btnOk); row.Add(btnCancel);
            ResponsiveDialog.Fit(this, 460, Math.Max(520, stack.Y + FormKit.ControlH + FormKit.CardPad));
        }

        private sealed class ColumnOption(ColumnDef def)
        {
            public ColumnDef Def { get; } = def;
            public override string ToString() => Def.Header;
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
                // A real card surface (fill + frame) instead of a lone divider line on
                // the page background, matching the dashboard/settings cards.
                using (var path = ThemeManager.RoundRect(new RectangleF(0, 0, card.Width, card.Height), FormKit.RadiusLg))
                {
                    using var fill = new SolidBrush(hov ? ThemeManager.BackCardHover : ThemeManager.BackCard);
                    g.FillPath(fill, path);
                    using var lp = new Pen(hov ? ThemeManager.Accent : ThemeManager.BorderLight, FormKit.BorderWidth);
                    g.DrawPath(lp, path);
                }
                if (hov) { using var ab = new SolidBrush(ThemeManager.Accent); g.FillRectangle(ab, card.Width - 3, 6, 3, card.Height - 12); }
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
