using EmployeeManagement.Helpers;
using System.Drawing.Drawing2D;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>Shows orders with time-range tab bar (Today, Week, Month, Year, Custom).</summary>
public class OrdersHistoryView : UserControl
{
    private DataGridView grid = null!;
    private ComboBox cmbStatus = null!;
private ModernInput dtpFrom = null!, dtpTo = null!;
    private readonly List<Control> dateParts = [];
    private ModernTextLabel lblCount = null!;

    private readonly string[] tabLabels = [S.All, S.Today, S.ThisWeek, S.ThisMonth, S.ThisYear, S.Custom];
    private readonly List<RoundedButton> tabButtons = [];
    private int activeTab = 0;
    private List<Order> loadedOrders = [];

    public OrdersHistoryView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        BuildUI();
        FormKit.WatchRight(this, FormKit.PagePad);
        LoadOrders();
    }

    private void BuildUI()
    {
        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);

        // ─── Tab bar ────────────────────────────────────────────
        var tabBar = new Panel { Size = new Size(760, FormKit.InputH), BackColor = Color.Transparent };
        FormKit.Right(this, tabBar, FormKit.PagePad, s.Y, 760);
        var tabs = new FormKit.Row(tabBar, 0, 0, FormKit.InputH);
        for (int i = 0; i < tabLabels.Length; i++)
        {
            int bw = tabLabels[i].Length * 11 + 30;
            var localI = i;
            var btn = new RoundedButton
            {
                Text = tabLabels[i], Size = new Size(bw, FormKit.InputH),
                Font = ThemeManager.SmallBold,
                BackgroundColor = Color.Transparent,
                HoverColor = ThemeManager.ButtonSecondaryHover,
                PressedColor = ThemeManager.ButtonSecondaryPressed,
                TextColor = ThemeManager.TextMuted,
                BorderColor = ThemeManager.InputBorder,
                HoverBorderColor = ThemeManager.ButtonSecondaryHoverBorder,
                PressedBorderColor = ThemeManager.ButtonSecondaryPressedBorder,
                FocusBorderColor = ThemeManager.InputFocusBorder,
                Radius = FormKit.Radius,
            };
            btn.Click += (s2, e) => { activeTab = localI; UpdateTabState(); LoadOrders(); };
            tabButtons.Add(btn);
            tabs.Add(btn);
        }
        s.Gap(FormKit.InputH + FormKit.RowGap);

// ─── Filters ────────────────────────────────────────────
        // One band, one packer: the status filter is always present and the custom range
        // sits to its left, revealed by its tab. Two panels sharing a spot used to overlap
        // the moment "بازه دلخواه" was selected.
        var filterBar = new Panel { Size = new Size(940, FormKit.InputH), BackColor = Color.Transparent };
        FormKit.Right(this, filterBar, FormKit.PagePad, s.Y, 940);
        var filters = new FormKit.Row(filterBar, 0, 0, FormKit.InputH);

        cmbStatus = UIFactory.ModernCombo(0, 0, 130);
        cmbStatus.Items.AddRange([S.All, S.Pending, S.InProgress, S.Completed, S.Cancelled]);
        cmbStatus.SelectedIndex = 0;
        cmbStatus.SelectedIndexChanged += (s2, e) => LoadOrders();
        lblCount = FormKit.Note("0 orders", ThemeManager.SmallBold, ThemeManager.TextMuted);
        filters.Inline(S.WithColon(S.Status), cmbStatus, 130);
        filters.Space(FormKit.ItemGap + 6);
        filters.Add(lblCount);

        filters.Space(FormKit.ItemGap + 10);
        dateParts.Clear();
        filters.Inline(S.WithColon(S.From), DatePart(dtpFrom = UIFactory.ShamsiDateBox(0, 0, 140, DateTime.Now.AddMonths(-1))), 140);
        filters.Space(FormKit.ItemGap);
        filters.Inline(S.WithColon(S.To), DatePart(dtpTo = UIFactory.ShamsiDateBox(0, 0, 140)), 140);
        filters.Space(FormKit.ItemGap);
        var btnApply = DatePart(UIFactory.AccentButton(S.Apply, 0, 0, 90, FormKit.InputH));
        filters.Add(btnApply);
        btnApply.Click += (s2, e) => LoadOrders();

        // Visible delete: this action used to exist only in the right-click menu.
        if (AuthorizationService.Can(AppPermission.CreateOrders))
        {
            filters.Space(FormKit.ItemGap);
            var btnDeleteOrder = UIFactory.DangerButton(S.DeleteButton, 0, 0, 150, FormKit.InputH);
            filters.Add(btnDeleteOrder);
            btnDeleteOrder.Click += (s2, e) => DeleteSelected();
        }

        s.Gap(FormKit.InputH + FormKit.RowGap);


        // ─── Grid ───────────────────────────────────────────────
        var gridPanel = new Panel
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            BackColor = ThemeManager.BackMedium,
            Padding = new Padding(FormKit.BorderInset),
        };
        gridPanel.Paint += (s2, e) => FormKit.DrawFrame(e.Graphics, ThemeManager.Border, gridPanel.ClientRectangle);
        FormKit.Right(this, gridPanel, FormKit.PagePad, s.Y, FormKit.FullContentWidth(this, FormKit.PagePad, 1040));

        grid = UIFactory.ModernGrid();
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "EmpNo",    HeaderText = "#",                FillWeight = 6  },
            new DataGridViewTextBoxColumn { Name = "Employee", HeaderText = S.Employee,          FillWeight = 16 },
            new DataGridViewTextBoxColumn { Name = "Title",    HeaderText = S.OrderTitle,        FillWeight = 22 },
            new DataGridViewTextBoxColumn { Name = "Priority", HeaderText = S.OrderPriority,     FillWeight = 9  },
            new DataGridViewTextBoxColumn { Name = "Status",   HeaderText = S.Status,            FillWeight = 9  },
            new DataGridViewTextBoxColumn { Name = "Created",  HeaderText = S.From,              FillWeight = 13 },
            new DataGridViewTextBoxColumn { Name = "Due",      HeaderText = S.DueDate,           FillWeight = 11 },
            new DataGridViewTextBoxColumn { Name = "Id",       HeaderText = "ID",                FillWeight = 5  },
        ]);
        gridPanel.Controls.Add(grid);

        // Right-click menu
        var gridMenu = new ContextMenuStrip
        {
            BackColor = ThemeManager.BackCard, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body, ShowImageMargin = false,
        };
        gridMenu.Renderer = new DarkMenuRenderer();
        if (AuthorizationService.Can(AppPermission.ExportData))
        {
            var miPdf = new ToolStripMenuItem(S.GeneratePDF);
            miPdf.Click += (s, e) => GenerateSelectedOrderPdf();
            var miTemplate = new ToolStripMenuItem(S.ExportWithTemplate);
            miTemplate.Click += (s, e) => ExportSelectedOrderWithTemplate();
            gridMenu.Items.Add(miPdf);
            gridMenu.Items.Add(miTemplate);
        }
        if (AuthorizationService.Can(AppPermission.CreateOrders))
        {
            if (gridMenu.Items.Count > 0) gridMenu.Items.Add(new ToolStripSeparator());
            var miComplete = new ToolStripMenuItem(S.MarkCompleted);
            miComplete.Click += (s, e) => UpdateSelectedStatus(S.Completed);
            var miInProgress = new ToolStripMenuItem(S.MarkInProgress);
            miInProgress.Click += (s, e) => UpdateSelectedStatus(S.InProgress);
            var miCancel = new ToolStripMenuItem(S.CancelOrder);
            miCancel.Click += (s, e) => UpdateSelectedStatus(S.Cancelled);
            var miDelete = new ToolStripMenuItem(S.DeleteOrder);
            miDelete.Click += (s, e) => DeleteSelected();
            gridMenu.Items.AddRange([miComplete, miInProgress, miCancel, new ToolStripSeparator(), miDelete]);
        }
        if (gridMenu.Items.Count > 0) grid.ContextMenuStrip = gridMenu;

        grid.CellFormatting += Grid_CellFormatting;

        // The grid takes whatever space is left between the filter band and the page edges.
        // Fitted once here as well as on resize: starting at a fixed size meant the table was
        // the wrong width until the user happened to resize the window.
        int gridTop = s.Y;
        Resize += (s2, e) => FitGrid(gridPanel, gridTop);
        FitGrid(gridPanel, gridTop);

        UpdateTabState();
    }

    /// <summary>Sizes the grid to the space between the filter band and the page edges.</summary>
    private void FitGrid(Panel gridPanel, int gridTop)
    {
        gridPanel.Size = new Size(
            FormKit.FullContentWidth(this, FormKit.PagePad, 1040),
            Math.Max(FormKit.MinContentW / 2, ClientSize.Height - gridTop - FormKit.PagePad));
    }


private void UpdateTabState()
    {
        for (int i = 0; i < tabButtons.Count; i++)
        {
            bool active = i == activeTab;
            var tab = tabButtons[i];
            // A selected tab owns a navy edge matching its fill. Keeping the old pale frame
            // around a blue fill was what made its rounded sides look broken when selected.
            tab.BackgroundColor = active ? ThemeManager.Accent : Color.Transparent;
            tab.HoverColor = active ? ThemeManager.AccentHover : ThemeManager.ButtonSecondaryHover;
            tab.PressedColor = active ? ThemeManager.AccentDeep : ThemeManager.ButtonSecondaryPressed;
            tab.TextColor = active ? Color.White : ThemeManager.TextMuted;
            tab.BorderColor = active ? ThemeManager.AccentDeep : ThemeManager.InputBorder;
            tab.HoverBorderColor = active ? ThemeManager.AccentDeep : ThemeManager.ButtonSecondaryHoverBorder;
            tab.PressedBorderColor = active ? ThemeManager.AccentDeep : ThemeManager.ButtonSecondaryPressedBorder;
            tab.FocusBorderColor = ThemeManager.InputFocusBorder;
        }
        foreach (var c in dateParts) c.Visible = activeTab == 5;
    }

    /// <summary>Registers a control that only belongs to the custom-range tab.</summary>
    private T DatePart<T>(T control) where T : Control
    {
        control.Visible = false;
        dateParts.Add(control);
        return control;
    }


    private (DateTime from, DateTime to) GetDateRange(DateTime customFrom, DateTime customTo) => activeTab switch
    {
        0 => (DateTime.MinValue, DateTime.MaxValue),
        1 => (DateTime.Today, DateTime.Today.AddDays(1).AddSeconds(-1)),
        2 => (DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Now),
        3 => (new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1), DateTime.Now),
        4 => (new DateTime(DateTime.Now.Year, 1, 1), DateTime.Now),
        5 => (customFrom, customTo.AddDays(1).AddSeconds(-1)),
        _ => (DateTime.MinValue, DateTime.MaxValue),
    };

    private void LoadOrders()
    {
        try
        {
            loadedOrders = [];
            grid.Rows.Clear();
            DateTime customFrom = default;
            DateTime customTo = default;
            if (activeTab == 5)
            {
                if (!UIFactory.TryGetShamsiDate(dtpFrom, out customFrom))
                {
                    lblCount.Text = S.EnterDate;
                    LiveValidation.SetError(dtpFrom, S.EnterDate);
                    dtpFrom.Focus();
                    return;
                }
                if (!UIFactory.TryGetShamsiDate(dtpTo, out customTo))
                {
                    lblCount.Text = S.EnterDate;
                    LiveValidation.SetError(dtpTo, S.EnterDate);
                    dtpTo.Focus();
                    return;
                }
                if (customFrom.Date > customTo.Date)
                {
                    lblCount.Text = S.InvalidDateRange;
                    LiveValidation.SetError(dtpFrom, S.InvalidDateRange);
                    LiveValidation.SetError(dtpTo, S.InvalidDateRange);
                    return;
                }
            }

            var (from, to) = GetDateRange(customFrom, customTo);
            var orders = activeTab == 0 ? OrderService.GetAll() : OrderService.GetByDateRange(from, to);
            if (cmbStatus.SelectedIndex > 0)
            {
                string wantedStatus = OrderService.NormalizeStatus(cmbStatus.Text);
                orders = orders.Where(o => OrderService.NormalizeStatus(o.Status) == wantedStatus).ToList();
            }
            loadedOrders = orders;

            // Build employee number lookup
            var empLookup = new Dictionary<int, int>();
            try { foreach (var emp in EmployeeService.GetAll()) empLookup[emp.Id] = emp.EmployeeNumber; } catch { }

            grid.Rows.Clear();
            foreach (var o in orders)
            {
                var empNo = empLookup.TryGetValue(o.EmployeeId, out var n) ? n : 0;
                grid.Rows.Add(empNo, o.EmployeeName, o.Title, OrderService.PriorityLabel(o.Priority), OrderService.StatusLabel(o.Status),
                    ShamsiDate.ToShamsiDateTime(o.CreatedAt), ShamsiDate.ToShamsi(o.DueDate), o.Id);
            }
            lblCount.Text = $"{orders.Count} {S.EmployeeCount}";
        }
        catch (Exception ex) { lblCount.Text = S.LabelValue(S.Error, ex.Message); }
    }

    private void Grid_CellFormatting(object? s, DataGridViewCellFormattingEventArgs e)
    {
        if (e.Value is null) return;
        if (grid.Columns[e.ColumnIndex].Name == "Priority")
            e.CellStyle!.ForeColor = OrderService.NormalizePriority(e.Value?.ToString()) switch
            { "Low" => ThemeManager.CatCyan, "High" => ThemeManager.Warning, "Urgent" => ThemeManager.Danger, _ => ThemeManager.TextPrimary };
        else if (grid.Columns[e.ColumnIndex].Name == "Status")
            e.CellStyle!.ForeColor = OrderService.NormalizeStatus(e.Value?.ToString()) switch
            { "Pending" => ThemeManager.Warning, "InProgress" => ThemeManager.CatBlue, "Completed" => ThemeManager.Success, "Cancelled" => ThemeManager.Danger, _ => ThemeManager.TextPrimary };
    }

    /// <summary>The row the user means: a full selected row, or the row of the selected
    /// cell. Reading only SelectedRows silently did nothing in CellSelect mode, which is
    /// why orders "could not be deleted" from this screen.</summary>
    private DataGridViewRow? SelectedRow()
    {
        if (grid.SelectedRows.Count > 0) return grid.SelectedRows[0];
        if (grid.SelectedCells.Count > 0)
        {
            int index = grid.SelectedCells[0].RowIndex;
            if (index >= 0 && index < grid.Rows.Count) return grid.Rows[index];
        }
        return grid.CurrentRow;
    }

    private void UpdateSelectedStatus(string status)
    {
        var row = SelectedRow();
        if (row is null) return;
        try { OrderService.UpdateStatus(Convert.ToInt32(row.Cells["Id"].Value), status); LoadOrders(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, S.Error); }
    }

    private void DeleteSelected()
    {
        var row = SelectedRow();
        if (row is null) return;
        if (MessageBox.Show(S.DeleteThisOrder, S.Confirm, MessageBoxButtons.YesNo) == DialogResult.Yes)
        {
            try { OrderService.Delete(Convert.ToInt32(row.Cells["Id"].Value)); LoadOrders(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, S.Error); }
        }
    }

    private void ExportSelectedOrderWithTemplate()
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        var row = SelectedRow();
        if (row is null) return;
        int orderId = Convert.ToInt32(row.Cells["Id"].Value);
        var order = loadedOrders.FirstOrDefault(item => item.Id == orderId);
        if (order == null) return;
        var employee = EmployeeService.GetById(order.EmployeeId);
        if (employee == null) { MessageBox.Show(S.EmpNotFound, S.Error); return; }

        using var designer = new ReportTemplateDialog(
            ReportTemplateService.OrdersReportKey,
            S.OrderHistory,
            ReportTemplateService.OrderFields);
        if (designer.ShowDialog(FindForm()) != DialogResult.OK) return;

        string extension = ReportTemplateService.GetOutputExtension(designer.SelectedLayout.TemplatePath);
        using var save = new SaveFileDialog
        {
            Title = S.ExportWithTemplate,
            Filter = ReportTemplateService.GetOutputFilter(designer.SelectedLayout.TemplatePath),
            FileName = $"حکم-{order.Id:D5}{extension}",
            AddExtension = true,
            DefaultExt = extension.TrimStart('.'),
        };
        if (save.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            ReportTemplateService.ExportOrders(designer.SelectedLayout, save.FileName, [employee], order);
            MessageBox.Show($"{S.Exported} {Path.GetFileName(save.FileName)}", S.Success,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void GenerateSelectedOrderPdf()
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        var row = SelectedRow();
        if (row is null) return;
        var orderId = Convert.ToInt32(row.Cells["Id"].Value);
        var order = loadedOrders.FirstOrDefault(o => o.Id == orderId);
        if (order == null) return;

        var employee = EmployeeService.GetById(order.EmployeeId);
        if (employee == null) { MessageBox.Show(S.EmpNotFound, S.Error); return; }

        using var sfd = new SaveFileDialog
        {
            Title = S.GeneratePDF,
            Filter = "PDF (*.pdf)|*.pdf",
            FileName = $"Order_{order.Id:D5}_{employee.LastName}.pdf",
        };
        if (sfd.ShowDialog() != DialogResult.OK) return;

        try
        {
            ExportService.GenerateOrderPdf(sfd.FileName, order, employee);
            MessageBox.Show($"Order PDF saved:\n{sfd.FileName}", S.Success, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show($"Error: {ex.Message}", S.Error); }
    }
}
