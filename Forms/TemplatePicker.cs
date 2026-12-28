using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// Reusable dialog that shows templates from the configured folder.
/// User selects one and clicks OK.
/// </summary>
public class TemplatePicker : Form
{
    public string? SelectedTemplate { get; private set; }
    private ListBox lstTemplates = null!;

    public TemplatePicker(string title, string[] templatePaths)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;

        const int listW = 446;
        var f = new Stack(this, FormKit.CardPad, FormKit.CardPad);

        f.Title(title);
        f.Line($"Folder: {AppSettings.TemplateFolderPath}", ThemeManager.Tiny, ThemeManager.TextMuted);

        lstTemplates = UIFactory.ModernList(listW, 200);

        foreach (var path in templatePaths)
            lstTemplates.Items.Add(Path.GetFileName(path));

        if (lstTemplates.Items.Count > 0) lstTemplates.SelectedIndex = 0;
        f.Add(lstTemplates, width: listW);

        // Primary action sits on the right, folder access on the left.
        var btnOk = UIFactory.AccentButton(S.Apply, 0, 0, 160, FormKit.ControlH);
        btnOk.Click += (s, e) =>
        {
            if (lstTemplates.SelectedIndex >= 0)
            {
                SelectedTemplate = templatePaths[lstTemplates.SelectedIndex];
                DialogResult = DialogResult.OK;
                Close();
            }
        };
        var btnOpenFolder = UIFactory.GhostButton(S.OpenFolder, 0, 0, 140, FormKit.ControlH);
        btnOpenFolder.Click += (s, e) =>
        {
            System.Diagnostics.Process.Start("explorer.exe", AppSettings.TemplateFolderPath);
        };
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 110, FormKit.ControlH);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        var row = new FormKit.Row(this, FormKit.CardPad, f.Y, FormKit.ControlH);
        row.Add(btnOk);
        row.Add(btnCancel);
        row.Add(btnOpenFolder);
        f.Gap(FormKit.ControlH);

        int designW = listW + FormKit.CardPad * 2;
        int designH = f.Y + FormKit.CardPad;
        ClientSize = new Size(designW, designH);
        ResponsiveDialog.Fit(this, designW, designH);
    }
}
