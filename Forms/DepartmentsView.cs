using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

public class DepartmentsView : UserControl
{
    private DataGridView grid = null!;
    private ModernInput txtName = null!, txtHead = null!, txtDeputy = null!, txtManager = null!;
    private ModernTextLabel lblMsg = null!;
    private int? editingId;
    // Colour is no longer part of this screen; an edited department keeps whatever
    // colour it already had in storage, and new ones get the app default.
    private string editingColorHex = "#3778DC";

    public DepartmentsView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        // The form card plus the grid is taller than the content area at the window's minimum
        // height, and without this the bottom of the table could not be reached at all.
        AutoScroll = true;
        BuildUI();
        LoadDepartments();
        // Live refresh: departments created elsewhere (e.g. by an Excel import whose
        // sheet names become departments) appear here without restarting the app.
        DepartmentService.DepartmentsChanged += () =>
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(LoadDepartments));
            else LoadDepartments();
        };
        FormKit.WatchRight(this, FormKit.PagePad);
    }


    /// <summary>Width of the full available page column.</summary>
    private int ContentW => FormKit.FullContentWidth(this, FormKit.PagePad, 1040);

    private void BuildUI()
    {
        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);

        s.Note(S.DeptsNoteNoColor, ThemeManager.Small, ThemeManager.TextSecondary);
        s.Gap(10);

        // ── Form card ──
        // The three-up rows decide the card's width: a 3-column grid needs its columns plus the
        // gaps plus the card padding, and a card narrower than that pushed the third column
        // off its left edge and on top of the first.
        int avail = Math.Min(ContentW, 760);
        int fieldW = Math.Max(150, (avail - FormKit.CardPad * 2 - FormKit.ColGap * 2) / 3);
        int cardW = FormKit.ColumnsWidth(3, fieldW) + FormKit.CardPad * 2;

        var formCard = Card(cardW);
        FormKit.Right(this, formCard, FormKit.PagePad, s.Y, cardW);
        var f = new Stack(formCard, FormKit.CardPad, FormKit.CardPad);

        f.Title(S.AddEditDept);

        var cols = FormKit.Columns(3, fieldW, FormKit.CardPad, FormKit.ColGap);

        f.BeginFieldRow();
        txtName = f.RowField(S.DeptName, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[0], required: true);
        f.EndFieldRow();

        // Live validation: required + duplicate name are flagged while typing.
        LiveValidation.Attach(txtName, () =>
        {
            string name = txtName.Text.Trim();
            if (name.Length == 0) return S.EnterDeptName;
            if (grid is null) return null; // construction has not reached the grid yet
            // Duplicate check against the already-loaded grid (no DB hit per keystroke);
            // the service re-checks on Save as the final gate.
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells["Id"].Value is not null
                    && editingId.HasValue
                    && Convert.ToInt32(row.Cells["Id"].Value) == editingId.Value) continue;
                if (string.Equals(row.Cells["Name"].Value?.ToString()?.Trim(), name, StringComparison.OrdinalIgnoreCase))
                    return $"'{name}' {S.AlreadyExists}";
            }
            return null;
        });

        // Head, deputy and manager share the next.
        f.BeginFieldRow();
        txtHead = f.RowField(S.DeptHead, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[0]);
        txtDeputy = f.RowField(S.DeptDeputy, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[1]);
        txtManager = f.RowField(S.DeptManager, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[2]);
        f.EndFieldRow();

        var btnSave = UIFactory.AccentButton(S.Save, 0, 0, 120, FormKit.ControlH);
        btnSave.Click += BtnSave_Click;
        var btnClear = UIFactory.GhostButton(S.Clear, 0, 0, 90, FormKit.ControlH);
        btnClear.Click += (s2, e) => ClearForm();
        // Deleting used to exist only in the right-click menu — and, because the grid is in
        // CellSelect mode, it silently did nothing (see DeleteSelected). A visible button
        // plus full-row selection makes the action reachable and obvious.
        var btnDelete = UIFactory.DangerButton(S.DeleteButton, 0, 0, 150, FormKit.ControlH);
        btnDelete.Click += (s2, e) => DeleteSelected();

        bool canManageDepartments = AuthorizationService.Can(AppPermission.ManageDepartments);
        txtName.Enabled = txtHead.Enabled = txtDeputy.Enabled = txtManager.Enabled = canManageDepartments;
        btnSave.Enabled = btnClear.Enabled = btnDelete.Enabled = canManageDepartments;
        var saveRow = new FormKit.Row(formCard, FormKit.CardPad, f.Y, FormKit.ControlH);
        saveRow.Add(btnSave);
        saveRow.Add(btnClear);
        saveRow.Add(btnDelete);

        f.Gap(FormKit.ControlH + FormKit.RowGapSm);
        lblMsg = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = ThemeManager.Success, BackColor = Color.Transparent,
            MaximumSize = new Size(cardW - FormKit.CardPad * 2, TextLayout.LineHeight(ThemeManager.Small) * 3 + 6),
        };
        FormKit.Right(formCard, lblMsg, FormKit.CardPad, f.Y, cardW - FormKit.CardPad * 2);
        f.Gap(TextLayout.LineHeight(ThemeManager.Small) * 3 + FormKit.RowGapSm);

        formCard.Height = f.Y + FormKit.CardPad;
        s.Below(formCard);

        // ── Grid ──
        var section = s.Section(S.ExistingDepts, ContentW);
        FormKit.FitFullWidth(this, section, FormKit.PagePad, 1040);
        int y = s.Y;

        var gridBox = new Panel
        {
            Size = new Size(ContentW, 300), BackColor = ThemeManager.BackMedium,
            Padding = new Padding(FormKit.BorderInset),
        };
        FormKit.Right(this, gridBox, FormKit.PagePad, y, ContentW);
        FormKit.FitFullWidth(this, gridBox, FormKit.PagePad, 1040);
        gridBox.Paint += (s2, e) => FormKit.DrawFrame(e.Graphics, ThemeManager.Border, gridBox.ClientRectangle);

        void FitGridHeight()
        {
            int available = ClientSize.Height - y - FormKit.PagePad;
            gridBox.Height = available >= 260 ? available : 300;
        }
        Resize += (s2, e) => FitGridHeight();
        FitGridHeight();

        grid = UIFactory.ModernGrid();
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.Columns.AddRange([
            new DataGridViewTextBoxColumn { Name = "Name",    HeaderText = S.Department,  FillWeight = 20 },
            new DataGridViewTextBoxColumn { Name = "Head",    HeaderText = S.DeptHead,    FillWeight = 18 },
            new DataGridViewTextBoxColumn { Name = "Deputy",  HeaderText = S.DeptDeputy,  FillWeight = 18 },
            new DataGridViewTextBoxColumn { Name = "Manager", HeaderText = S.DeptManager, FillWeight = 18 },
            new DataGridViewTextBoxColumn { Name = "Count",   HeaderText = S.Employees,   FillWeight = 10 },
            new DataGridViewTextBoxColumn { Name = "Id",      HeaderText = "#",           FillWeight = 6  },
        ]);
        gridBox.Controls.Add(grid);

        if (canManageDepartments)
        {
            var ctx = new ContextMenuStrip { BackColor = ThemeManager.BackCard, ForeColor = ThemeManager.TextPrimary, Font = ThemeManager.Body, ShowImageMargin = false };
            ctx.Renderer = new DarkMenuRenderer();
            var miEdit = new ToolStripMenuItem(S.Edit); miEdit.Click += (s2, e) => EditSelected(); ctx.Items.Add(miEdit);
            ctx.Items.Add(new ToolStripSeparator());
            var miDel = new ToolStripMenuItem(S.Delete); miDel.Click += (s2, e) => DeleteSelected(); ctx.Items.Add(miDel);
            grid.ContextMenuStrip = ctx;
        }
    }

    /// <summary>A filled card surface whose content is placed from the right edge.</summary>
    private static Panel Card(int width)
    {
        var card = new DoubleBufferedPanel { Size = new Size(width, 10), BackColor = Color.Transparent };
        card.Paint += (sender, args) =>
        {
            using var path = ThemeManager.RoundRect(new RectangleF(0, 0, card.Width, card.Height), FormKit.RadiusLg);
            using (var fill = new SolidBrush(ThemeManager.BackCard)) args.Graphics.FillPath(fill, path);
            using (var pen = new Pen(ThemeManager.BorderLight, FormKit.BorderWidth)) args.Graphics.DrawPath(pen, path);
            using var accent = new SolidBrush(ThemeManager.Accent);
            args.Graphics.FillRectangle(accent, card.Width - 3, 0, 3, card.Height);
        };
        return card;
    }

    private void LoadDepartments()
    {
        grid.Rows.Clear();
        try
        {
            var depts = EmployeeService.GetDepartments();
            // Also get leadership from DepartmentService
            var allDepts = DepartmentService.GetAll();
            foreach (var d in depts)
            {
                var full = allDepts.FirstOrDefault(x => x.Id == d.Id);
                grid.Rows.Add(d.Name,
                    full?.HeadName ?? "", full?.DeputyName ?? "", full?.ManagerName ?? "",
                    d.EmployeeCount, d.Id);
            }
        }
        catch { }
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        lblMsg.Text = ""; lblMsg.ForeColor = ThemeManager.Success;
        var name = txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) { lblMsg.ForeColor = ThemeManager.Danger; lblMsg.Text = S.EnterDeptName; return; }
        var colorHex = editingColorHex;

        try
        {
            if (editingId.HasValue)
                DepartmentService.Update(editingId.Value, name, colorHex, txtHead.Text.Trim(), txtDeputy.Text.Trim(), txtManager.Text.Trim());
            else
                DepartmentService.Create(name, colorHex, txtHead.Text.Trim(), txtDeputy.Text.Trim(), txtManager.Text.Trim());
            lblMsg.Text = editingId.HasValue ? S.DeptUpdated : S.DeptAdded;
            ClearForm(); LoadDepartments();
        }
        catch (Exception ex) { lblMsg.ForeColor = ThemeManager.Danger; lblMsg.Text = ex.Message; }
    }

    private void ClearForm() { editingId = null; editingColorHex = "#3778DC"; txtName.Clear(); txtHead.Clear(); txtDeputy.Clear(); txtManager.Clear(); }

    private void EditSelected()
    {
        var row = SelectedRow();
        if (row is null) return;
        editingId = Convert.ToInt32(row.Cells["Id"].Value);
        txtName.Text = row.Cells["Name"].Value?.ToString() ?? "";
        txtHead.Text = row.Cells["Head"].Value?.ToString() ?? "";
        txtDeputy.Text = row.Cells["Deputy"].Value?.ToString() ?? "";
        txtManager.Text = row.Cells["Manager"].Value?.ToString() ?? "";
        try
        {
            var full = DepartmentService.GetAll().FirstOrDefault(d => d.Id == editingId.Value);
            editingColorHex = string.IsNullOrWhiteSpace(full?.ColorHex) ? "#3778DC" : full.ColorHex;
        }
        catch { editingColorHex = "#3778DC"; }
    }

    /// <summary>The row the user means: a full selected row, or the row of the selected
    /// cell. Reading only SelectedRows silently did nothing in CellSelect mode, which is
    /// why departments/orders "could not be deleted" from the UI.</summary>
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

    private void DeleteSelected()
    {
        var row = SelectedRow();
        if (row is null) return;
        var id = Convert.ToInt32(row.Cells["Id"].Value);
        var name = row.Cells["Name"].Value?.ToString() ?? string.Empty;
        var cnt = Convert.ToInt32(row.Cells["Count"].Value ?? 0);
        bool deleteMembers = false;
        if (cnt > 0)
        {
            // The operator decides what happens to the members: delete them with the
            // department (recycle bin) or keep them unassigned. Cancel aborts entirely.
            var choice = AskMemberFate(name, cnt);
            if (choice == DialogResult.Cancel) return;
            deleteMembers = choice == DialogResult.Yes;
        }
        else if (MessageBox.Show($"{S.DeleteDept}\n\n{name}", S.Confirm, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            DepartmentService.Delete(id, deleteMembers);
            if (editingId == id) ClearForm();
            LoadDepartments();
            lblMsg.ForeColor = ThemeManager.Success;
            lblMsg.Text = deleteMembers ? S.DeptMembersDeleted : cnt > 0 ? S.DeptDeletedKeptMembers : S.DeptDeletedKeptMembers;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, S.Error, MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    /// <summary>Yes = delete members too, No = keep members unassigned, Cancel = abort.</summary>
    private DialogResult AskMemberFate(string name, int count)
    {
        using var dialog = new Form
        {
            Text = S.DeleteDeptAskMembers,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            BackColor = ThemeManager.BackDark, ForeColor = ThemeManager.TextPrimary,
            RightToLeft = RightToLeft.Yes, ClientSize = new Size(520, 210),
        };
        var stack = new Stack(dialog, FormKit.CardPad, FormKit.CardPad);
        stack.Title(S.DeleteDeptAskMembers);
        stack.Note($"{name} — {PersianDigits.ToPersian(count.ToString())} {S.EmployeeCount}", ThemeManager.Body, ThemeManager.TextSecondary, lines: 2);
        var result = DialogResult.Cancel;
        var btnMembers = UIFactory.DangerButton(S.DeleteDeptAndMembers, 0, 0, 476, FormKit.ControlH);
        btnMembers.Click += (s2, e) => { result = DialogResult.Yes; dialog.Close(); };
        var btnKeep = UIFactory.GhostButton(S.DeleteDeptKeepMembers, 0, 0, 476, FormKit.ControlH);
        btnKeep.Click += (s2, e) => { result = DialogResult.No; dialog.Close(); };
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 476, FormKit.ControlH);
        btnCancel.Click += (s2, e) => { result = DialogResult.Cancel; dialog.Close(); };
        stack.Add(btnMembers, width: 476);
        stack.Add(btnKeep, width: 476);
        stack.Add(btnCancel, width: 476);
        int designHeight = Math.Max(210, stack.Y + FormKit.CardPad);
        dialog.ClientSize = new Size(520, designHeight);
        ResponsiveDialog.Fit(dialog, 520, designHeight);
        dialog.ShowDialog(FindForm());
        return result;
    }
}
