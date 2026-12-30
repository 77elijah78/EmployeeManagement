using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Shows all non-fatal monthly-attendance Excel import issues in a contained, copyable area.
/// Unknown national codes must be visible without preventing valid employee rows from importing.
/// </summary>
public sealed class MonthlyAttendanceImportResultDialog : Form
{
    private const int ContentW = 660;

    public MonthlyAttendanceImportResultDialog(MonthlyAttendanceImportResult result, ShamsiMonth month)
    {
        Text = $"{S.MonthlyAttendanceExcelImport} — {AppSettings.CompanyName}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        RightToLeft = RightToLeft.Yes;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        BuildUI(result, month);
    }

    private void BuildUI(MonthlyAttendanceImportResult result, ShamsiMonth month)
    {
        int y = FormKit.CardPad;
        var title = FormKit.Title(S.MonthlyAttendanceExcelImport);
        FormKit.Right(this, title, FormKit.CardPad, y);
        y += title.Height + FormKit.RowGapSm;

        var summary = new ModernTextLabel
        {
            Text = $"{month.Display} — {result.Summary}",
            Font = ThemeManager.BodyBold,
            ForeColor = result.ErrorCount == 0 ? ThemeManager.Success : ThemeManager.Warning,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
            Size = new Size(ContentW, FormKit.ControlH),
        };
        FormKit.Right(this, summary, FormKit.CardPad, y, ContentW);
        y += summary.Height + FormKit.RowGapSm;

        string details = result.Issues.Count == 0
            ? S.Success
            : string.Join(Environment.NewLine, result.Issues.Select(issue => issue.ToString()));
        var text = UIFactory.ModernTextBox(0, 0, ContentW);
        text.ReadOnly = true;
        text.Multiline = true;
        text.UseSingleLineLayout = false;
        text.WordWrap = true;
        text.ScrollBars = ScrollBars.Vertical;
        text.TextAlign = HorizontalAlignment.Right;
        text.Text = details;
        text.Size = new Size(ContentW, 260);
        FormKit.Right(this, text, FormKit.CardPad, y, ContentW);
        y += text.Height + FormKit.RowGapSm;

        var close = UIFactory.AccentButton(S.Confirm, 0, 0, 120, FormKit.ControlH);
        close.Click += (sender, args) => Close();
        FormKit.Right(this, close, FormKit.CardPad, y);
        y += close.Height + FormKit.CardPad;

        int designWidth = ContentW + FormKit.CardPad * 2;
        int designHeight = y;
        ClientSize = new Size(designWidth, designHeight);
        ResponsiveDialog.Fit(this, designWidth, designHeight);
    }
}
