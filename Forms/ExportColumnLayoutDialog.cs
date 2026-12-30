using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Assigns every exported field an explicit 1-based Excel column number. Fields keep
/// that absolute column in .xlsx output (unassigned columns stay blank); in PDF/Word
/// output the numbers simply define the field order. Shared by every non-template
/// export dialog so the rule is identical everywhere.
/// </summary>
public sealed class ExportColumnLayoutDialog : Form
{
    private readonly List<(string Field, string Label)> fields;
    private readonly DataGridView grid = null!;
    private readonly ModernTextLabel lblInfo = null!;

    /// <summary>Field → 1-based column number, valid after DialogResult.OK.</summary>
    public Dictionary<string, int> Positions { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public ExportColumnLayoutDialog(IReadOnlyList<(string Field, string Label)> fields,
        IReadOnlyDictionary<string, int>? current = null)
    {
        this.fields = fields.ToList();
        Text = S.ColumnLayoutTitle;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        BackColor = ThemeManager.BackDark; ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;
        ClientSize = new Size(480, 540);

        var stack = new Stack(this, FormKit.CardPad, FormKit.CardPad);
        stack.Title(S.ColumnLayoutTitle);
        stack.Note(S.ColumnLayoutHint, ThemeManager.Small, ThemeManager.TextSecondary, lines: 2);

        grid = UIFactory.ModernGrid();
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.ReadOnly = false;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.MultiSelect = false;
        grid.Size = new Size(432, 340);
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Field", HeaderText = S.FieldName, ReadOnly = true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Column", HeaderText = S.ExcelColumnNumber, ReadOnly = false });
        for (int i = 0; i < this.fields.Count; i++)
        {
            int position = current is not null && current.TryGetValue(this.fields[i].Field, out int saved) ? saved : i + 1;
            int row = grid.Rows.Add(this.fields[i].Label, PersianDigits.ToPersian(position.ToString()));
            grid.Rows[row].Tag = this.fields[i].Field;
        }
        stack.Add(grid, width: 432);

        lblInfo = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight,
        };
        stack.Add(lblInfo, width: 432);

        var btnOk = UIFactory.AccentButton(S.Confirm, 0, 0, 130, FormKit.ControlH);
        btnOk.Click += (s, e) => TryConfirm();
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 110, FormKit.ControlH);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
        var row2 = new FormKit.Row(this, FormKit.CardPad, stack.Y, FormKit.ControlH);
        row2.Add(btnOk); row2.Add(btnCancel);
        ResponsiveDialog.Fit(this, 480, Math.Max(540, stack.Y + FormKit.ControlH + FormKit.CardPad));
    }

    private void TryConfirm()
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<int>();
        foreach (DataGridViewRow row in grid.Rows)
        {
            string field = row.Tag as string ?? "";
            string raw = PersianDigits.ToLatin(row.Cells["Column"].Value?.ToString()).Trim();
            if (field.Length == 0 || !int.TryParse(raw, out int position) || position < 1 || position > 200 || !used.Add(position))
            {
                lblInfo.ForeColor = ThemeManager.Danger;
                lblInfo.Text = S.ColumnLayoutInvalid;
                return;
            }
            result[field] = position;
        }
        Positions = result;
        DialogResult = DialogResult.OK;
        Close();
    }
}

/// <summary>Ordering helpers derived from an explicit column assignment.</summary>
public static class ExportColumnLayout
{
    /// <summary>Fields sorted by their assigned column number.</summary>
    public static List<string> OrderedFields(IEnumerable<string> fields, IReadOnlyDictionary<string, int>? positions)
    {
        var list = fields.ToList();
        if (positions is null || positions.Count == 0) return list;
        return list.OrderBy(f => positions.TryGetValue(f, out int p) ? p : int.MaxValue).ToList();
    }

    /// <summary>1-based Excel column for a field: its assignment, or its sequence index.</summary>
    public static int ColumnOf(string field, int sequenceIndex, IReadOnlyDictionary<string, int>? positions)
        => positions is not null && positions.TryGetValue(field, out int p) ? p : sequenceIndex + 1;
}
