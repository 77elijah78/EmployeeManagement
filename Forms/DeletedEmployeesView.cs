using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Recycle-bin screen for employees. Normal deletion only moves an employee here; a destructive
/// operation is available only from this explicit screen and removes dependent orders/time logs
/// in the same transaction.
/// </summary>
public class DeletedEmployeesView : UserControl
{
    private readonly MainForm mainForm;
    private readonly List<Employee> deletedEmployees = [];
    private DataGridView grid = null!;
    private ModernInput txtSearch = null!;
    private ModernTextLabel lblCount = null!;

    public DeletedEmployeesView(MainForm main)
    {
        mainForm = main;
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        BuildUI();
        LoadDeletedEmployees();
    }

    private void BuildUI()
    {
        // Docking is resolved from the LAST added control backwards (the same rule MainForm
        // documents for its own layout). The grid host must therefore be added BEFORE the
        // toolbar: added after it, the Fill host docked first, took the whole client area,
        // and the toolbar was painted over the top of the grid — which hid the header and
        // the first one or two rows, so a recycle bin with only a couple of employees
        // looked completely empty. Keep this order: Fill first, Top toolbar last.
        var gridHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = ThemeManager.BackDark,
            Padding = new Padding(FormKit.PagePad),
        };
        Controls.Add(gridHost);

        var toolbar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = FormKit.PagePad + FormKit.ControlH * 2 + FormKit.ItemGap + FormKit.PagePad,
            BackColor = ThemeManager.BackMedium,
        };
        toolbar.Paint += (sender, args) =>
        {
            using var pen = new Pen(ThemeManager.Border, FormKit.BorderWidth);
            float y = Math.Max(0F, toolbar.Height - FormKit.BorderWidth / 2F);
            args.Graphics.DrawLine(pen, 0, y, toolbar.Width, y);
        };
        Controls.Add(toolbar);

        var restore = UIFactory.AccentButton(S.Restore, 0, 0, 120, FormKit.ControlH);
        restore.Click += (sender, args) => RestoreSelected();
        var permanentDelete = UIFactory.DangerButton(S.PermanentlyDelete, 0, 0, 145, FormKit.ControlH);
        permanentDelete.Click += (sender, args) => PermanentlyDeleteSelected();
        var clearAll = UIFactory.GhostButton(S.ClearDeletedEmployees, 0, 0, 190, FormKit.ControlH);
        clearAll.Click += (sender, args) => PermanentlyDeleteAll();
        var actionRow = new FormKit.Row(toolbar, FormKit.PagePad, FormKit.PagePad, FormKit.ControlH);
        actionRow.Add(restore);
        actionRow.Add(permanentDelete);
        actionRow.Add(clearAll);

        txtSearch = UIFactory.ModernTextBox(0, 0, 360);
        txtSearch.PlaceholderText = S.SearchNameNC;
        txtSearch.TextChanged += (sender, args) => RenderGrid();
        FormKit.Right(toolbar, txtSearch, FormKit.PagePad, FormKit.PagePad + FormKit.ControlH + FormKit.ItemGap, 360);

        lblCount = new ModernTextLabel
        {
            Font = ThemeManager.SmallBold,
            ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            Size = new Size(250, FormKit.InputH),
        };
        lblCount.Location = new Point(FormKit.PagePad, txtSearch.Top);
        toolbar.Controls.Add(lblCount);
        FormKit.WatchRight(toolbar, FormKit.PagePad);

        grid = UIFactory.ModernGrid();
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "EmpNo", HeaderText = "#", FillWeight = 7 },
            new DataGridViewTextBoxColumn { Name = "Name", HeaderText = S.Employee, FillWeight = 17 },
            new DataGridViewTextBoxColumn { Name = "NationalCode", HeaderText = S.NationalCode, FillWeight = 13 },
            new DataGridViewTextBoxColumn { Name = "Department", HeaderText = S.Department, FillWeight = 14 },
            new DataGridViewTextBoxColumn { Name = "Education", HeaderText = S.Education, FillWeight = 16 },
            new DataGridViewTextBoxColumn { Name = "Degree", HeaderText = S.AcademicDegree, FillWeight = 13 },
            new DataGridViewTextBoxColumn { Name = "HireDate", HeaderText = S.HireDate, FillWeight = 10 },
            new DataGridViewTextBoxColumn { Name = "DeletedAt", HeaderText = S.DeletedAt, FillWeight = 13 },
        ]);
        grid.CellDoubleClick += (sender, args) => { if (args.RowIndex >= 0) RestoreSelected(); };

        var context = new ContextMenuStrip
        {
            BackColor = ThemeManager.BackCard,
            ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            ShowImageMargin = false,
            Renderer = new DarkMenuRenderer(),
        };
        AddMenuItem(context, S.RestoreEmployee, RestoreSelected);
        context.Items.Add(new ToolStripSeparator());
        AddMenuItem(context, S.PermanentlyDelete, PermanentlyDeleteSelected);
        grid.ContextMenuStrip = context;

        gridHost.Controls.Add(grid);
    }

    private void LoadDeletedEmployees()
    {
        try
        {
            deletedEmployees.Clear();
            deletedEmployees.AddRange(EmployeeService.GetDeleted());
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        RenderGrid();
    }

    private void RenderGrid()
    {
        if (grid is null) return;
        string search = PersianDigits.ToLatin(txtSearch.Text.Trim());
        IEnumerable<Employee> source = deletedEmployees;
        if (search.Length > 0)
        {
            source = source.Where(employee =>
                employee.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                PersianDigits.Contains(employee.NationalCode, search) ||
                employee.EmployeeNumber.ToString().Contains(search) ||
                employee.Department.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                employee.Education.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                employee.AcademicDegree.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var rows = source.ToList();
        grid.Rows.Clear();
        foreach (var employee in rows)
        {
            int index = grid.Rows.Add(
                employee.EmployeeNumber,
                employee.FullName,
                employee.NationalCode,
                employee.Department,
                employee.Education,
                employee.AcademicDegree,
                ShamsiDate.ToShamsi(employee.HireDate, ""),
                ShamsiDate.ToShamsi(employee.DeletedAt, ""));
            grid.Rows[index].Tag = employee;
        }

        lblCount.Text = rows.Count == 0 ? S.NoDeletedEmployees : S.LabelValue(S.DeletedEmployees, rows.Count);
    }

    private Employee? SelectedEmployee()
    {
        if (grid.SelectedCells.Count == 0) return null;
        int rowIndex = grid.SelectedCells[0].RowIndex;
        return rowIndex >= 0 && rowIndex < grid.Rows.Count ? grid.Rows[rowIndex].Tag as Employee : null;
    }

    private void RestoreSelected()
    {
        var employee = SelectedEmployee();
        if (employee == null) return;
        try
        {
            EmployeeService.Restore(employee.Id);
            mainForm.RefreshEmployees();
            LoadDeletedEmployees();
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void PermanentlyDeleteSelected()
    {
        var employee = SelectedEmployee();
        if (employee == null) return;
        if (MessageBox.Show(S.ConfirmPermanentDelete, S.Confirm, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            EmployeeService.PermanentlyDelete(employee.Id);
            mainForm.RefreshEmployees();
            LoadDeletedEmployees();
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void PermanentlyDeleteAll()
    {
        if (deletedEmployees.Count == 0) return;
        if (MessageBox.Show(S.ConfirmClearDeleted, S.Confirm, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            EmployeeService.PermanentlyDeleteAll();
            mainForm.RefreshEmployees();
            LoadDeletedEmployees();
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void AddMenuItem(ContextMenuStrip menu, string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (sender, args) => action();
        menu.Items.Add(item);
    }
}
