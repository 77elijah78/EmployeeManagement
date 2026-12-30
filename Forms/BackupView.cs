using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

public class BackupView : UserControl
{
    private ListBox lstBackups = null!;
    private Label lblMsg = null!;
    private ModernInput txtFolder = null!;

    public BackupView() { DoubleBuffered = true; BackColor = ThemeManager.BackDark; AutoScroll = true; BuildUI(); FormKit.WatchRight(this, FormKit.PagePad); }

    private void BuildUI()
    {
        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);
        // Use the full page width while still falling back to a practical size before the view
        // receives its final docked bounds.
        int cardW = FormKit.FullContentWidth(this, FormKit.PagePad, 1040);
        int cw = cardW - FormKit.CardPad * 2;

        // ── Backup actions card ──
        var card = new Panel { Size = new Size(cardW, 10), BackColor = Color.Transparent };
        FormKit.Right(this, card, FormKit.PagePad, s.Y, cardW);
        FormKit.FitFullWidth(this, card, FormKit.PagePad, 1040);
        var c = new Stack(card, FormKit.CardPad, 18);

        c.Title(S.Backup);
        // A filesystem path is technical text: keep its digits and LTR ordering intact while the
        // control itself still uses the standard right-aligned, padded input treatment.
        txtFolder = c.Field(S.BackupFolder, UIFactory.ModernTextBox(0, 0, 400, rtl: false, usePersianDigits: false), 400, FormKit.CardPad);
        txtFolder.Text = BackupService.GetBackupFolder();
        LiveValidation.Attach(txtFolder, () =>
        {
            string path = txtFolder.Text.Trim();
            if (path.Length == 0) return S.LabelValue(S.BackupFolder, S.RequiredField);
            try { _ = Path.GetFullPath(path); return null; }
            catch { return S.LabelValue(S.BackupFolder, S.InvalidPath); }
        });

        var btnBrowse = UIFactory.GhostButton(S.Browse, 0, 0, 90, FormKit.ControlH);
        btnBrowse.Click += (s2, e) =>
        {
            using var fbd = new FolderBrowserDialog { InitialDirectory = txtFolder.Text };
            if (fbd.ShowDialog() == DialogResult.OK) { txtFolder.Text = fbd.SelectedPath; BackupService.RememberBackupFolder(fbd.SelectedPath); RefreshList(); }
        };

        var btnOpen = UIFactory.GhostButton(S.OpenFolder, 0, 0, 110, FormKit.ControlH);
        btnOpen.Click += (s2, e) => { try { System.Diagnostics.Process.Start("explorer.exe", txtFolder.Text); } catch { } };

        var pathRow = new FormKit.Row(card, FormKit.CardPad, c.Y, FormKit.ControlH);
        pathRow.Add(btnBrowse);
        pathRow.Add(btnOpen);
        c.Gap(FormKit.ControlH + FormKit.RowGap);

        var btnBackup = UIFactory.AccentButton(S.BackupNow, 0, 0, 150, FormKit.ControlH);
        btnBackup.Click += BtnBackup_Click;
        var btnRestore = UIFactory.DangerButton(S.RestoreBackup, 0, 0, 130, FormKit.ControlH);
        btnRestore.Click += BtnRestore_Click;
        var btnClean = UIFactory.GhostButton(S.CleanOldBackups, 0, 0, 200, FormKit.ControlH);
        btnClean.Click += (s2, e) => { BackupService.CleanOldBackups(txtFolder.Text, 10); RefreshList(); lblMsg.ForeColor = ThemeManager.Success; lblMsg.Text = $"{S.CleanOldBackups} ({S.KeepLast} 10)"; };

        // Readable Excel backup (one sheet per department + all other data), always
        // written to the ExcelBackups folder next to the program.
        var btnExcelBackup = UIFactory.AccentButton(S.ExcelBackup, 0, 0, 150, FormKit.ControlH);
        btnExcelBackup.Click += (s2, e) =>
        {
            try
            {
                string path = ExcelBackupService.CreateExcelBackup(ExcelBackupService.GenerateExcelBackupFileName());
                lblMsg.ForeColor = ThemeManager.Success;
                lblMsg.Text = S.LabelValue(S.ExcelBackupDone, Path.GetFileName(path));
            }
            catch (Exception ex) { lblMsg.ForeColor = ThemeManager.Danger; lblMsg.Text = S.LabelValue(S.Error, ex.Message); }
        };

        var btnRow = new FormKit.Row(card, FormKit.CardPad, c.Y, FormKit.ControlH);
        btnRow.Add(btnBackup);
        btnRow.Add(btnExcelBackup);
        btnRow.Add(btnRestore);
        btnRow.Add(btnClean);
        c.Gap(FormKit.ControlH + FormKit.RowGap);

        lblMsg = new ModernTextLabel
        {
            Font = ThemeManager.Body, ForeColor = ThemeManager.Success, BackColor = Color.Transparent,
            MaximumSize = new Size(cw, TextLayout.LineHeight(ThemeManager.Body) * 3 + 6),
        };
        FormKit.Right(card, lblMsg, FormKit.CardPad, c.Y);
        c.Gap(FormKit.SectionGap);

        card.Height = c.Y + FormKit.CardPad;
        s.Below(card);

        // ── Backup history ──
        var section = s.Section(S.BackupHistory, cardW);
        FormKit.FitFullWidth(this, section, FormKit.PagePad, 1040);
        int y = s.Y;

        var listHost = new Panel
        {
            Size = new Size(cardW, 300), BackColor = ThemeManager.BackMedium,
            // Keep the docked native list inside the 1.5px outline instead of painting over it.
            Padding = new Padding(FormKit.BorderInset),
        };
        listHost.Paint += (s2, e) => FormKit.DrawFrame(e.Graphics, ThemeManager.Border, listHost.ClientRectangle);
        FormKit.Right(this, listHost, FormKit.PagePad, y, cardW);
        FormKit.FitFullWidth(this, listHost, FormKit.PagePad, 1040);

        lstBackups = new ListBox
        {
            Dock = DockStyle.Fill,
            RightToLeft = RightToLeft.Yes,
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            // The host panel above already draws the frame; a second border inside it reads as
            // a double edge, and the stock one is a sunken 3D line in a colour the theme owns.
            BorderStyle = BorderStyle.None,
        };
        listHost.Controls.Add(lstBackups);

        RefreshList();
    }

    private void RefreshList()
    {
        lstBackups.Items.Clear();
        var files = BackupService.GetBackupFiles(txtFolder.Text);
        if (files.Length == 0) { lstBackups.Items.Add(S.NoBackupsFound); return; }
        foreach (var f in files)
        {
            var info = new FileInfo(f);
            lstBackups.Items.Add(PersianDigits.ToPersian($"{info.Name}    |    {info.CreationTime:yyyy-MM-dd HH:mm}    |    {info.Length / 1024:N0} KB"));
        }
    }

    private void BtnBackup_Click(object? sender, EventArgs e)
    {
        lblMsg.Text = "";
        if (AppSettings.UseMockData) { lblMsg.ForeColor = ThemeManager.Warning; lblMsg.Text = S.BackupNotAvailable; return; }

        try
        {
            BackupService.RememberBackupFolder(txtFolder.Text.Trim());
            var path = Path.Combine(txtFolder.Text, BackupService.GenerateBackupFileName());
            BackupService.BackupSqlDatabase(path);
            lblMsg.ForeColor = ThemeManager.Success; lblMsg.Text = S.LabelValue(S.BackupSuccess, Path.GetFileName(path));
            RefreshList();
        }
        catch (Exception ex) { lblMsg.ForeColor = ThemeManager.Danger; lblMsg.Text = S.LabelValue(S.Error, ex.Message); }
    }

    private void BtnRestore_Click(object? sender, EventArgs e)
    {
        lblMsg.Text = "";
        if (AppSettings.UseMockData) { lblMsg.ForeColor = ThemeManager.Warning; lblMsg.Text = S.BackupNotAvailable; return; }

        using var ofd = new OpenFileDialog { Title = S.RestoreBackup, Filter = "Backup (*.bak)|*.bak", InitialDirectory = txtFolder.Text };
        if (ofd.ShowDialog() != DialogResult.OK) return;

        if (MessageBox.Show(S.RestoreWarning, S.Confirm, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        try
        {
            BackupService.RestoreSqlDatabase(ofd.FileName);
            lblMsg.ForeColor = ThemeManager.Success; lblMsg.Text = S.RestoreSuccess;
        }
        catch (Exception ex) { lblMsg.ForeColor = ThemeManager.Danger; lblMsg.Text = S.LabelValue(S.Error, ex.Message); }
    }
}
