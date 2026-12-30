using System.Drawing.Drawing2D;
using System.ComponentModel;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

public class MainForm : Form
{
    private Panel sideBar = null!, contentArea = null!, headerBar = null!, navPanel = null!, bottom = null!;
    private Label lblPageTitle = null!, lblUserInfo = null!;
    private Label? lblModeBadge;
    private ModernTextLabel? lblHeaderDate;
    private RoundedButton btnFullscreen = null!, chipExitFullscreen = null!, btnLogout = null!;
    private readonly List<NavButton> navButtons = [];
    private DashboardView? v0; private EmployeesView? v1; private DepartmentsView? v2;
    private OrdersHistoryView? v4; private TimeTrackingView? v5; private ImportEmployeesView? v6; private SettingsView? v7; private BackupView? v8; private ExcelMergeView? v9; private DeletedEmployeesView? v10; private ImportRecoveryView? v11;

    /// <summary>
    /// Views whose whole point is a table, so the table can take the whole screen: employees,
    /// departments, order history, attendance and the Excel merge grid. Dashboard and the
    /// forms stay chrome-visible because they are laid out as fixed cards.
    /// </summary>
    private static readonly HashSet<int> FullscreenViews = [1, 2, 4, 5, 6, 7, 10, 11];

    private bool isFullscreen;
    private int pageTitleDesiredWidth;
    private Rectangle restoreBounds;
    private FormWindowState restoreState;
    private FormBorderStyle restoreBorder;

    /// <summary>True while the window covers the whole screen with no chrome.</summary>
    public bool IsFullscreen => isFullscreen;

    public MainForm()
    {
        Icon = AppBranding.LoadApplicationIcon();
        InitializeComponent();
        FormClosing += MainForm_FormClosing;
        NavigateTo(0);
    }

    private bool exitBackupHandled;

    /// <summary>
    /// On exit, offer a database backup under a name the user chooses. This is the last
    /// line of defence for the production database: if the server/database is damaged
    /// later, this .bak is what brings the data back. Users without the backup
    /// permission (and demo mode) close without a prompt.
    /// </summary>
    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (exitBackupHandled || AppSettings.UseMockData) return;
        if (!AuthorizationService.Can(AppPermission.ManageBackup)) return;

        using var dialog = new Form
        {
            Text = S.BackupBeforeExit,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            RightToLeft = RightToLeft.Yes,
            ClientSize = new Size(480, 276),
            BackColor = ThemeManager.BackDark,
            ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
        };

        // Vertical rhythm: hint 12-46, name label 52, name box 70-106, folder label 114,
        // folder box 132-168, buttons 190. The previous layout let the two-line hint run
        // into the "file name" caption, so the caption was painted over the hint text.
        var hint = new Label
        {
            Text = S.BackupBeforeExitHint,
            Location = new Point(16, 12),
            Size = new Size(448, 34),
            ForeColor = ThemeManager.TextSecondary,
        };
        dialog.Controls.Add(hint);

        var txtName = UIFactory.ModernTextBox(16, 70, 448, rtl: false, usePersianDigits: false);
        txtName.Text = BackupService.GenerateBackupFileName();
        dialog.Controls.Add(txtName);
        dialog.Controls.Add(new Label { Text = S.BackupFileName, Location = new Point(16, 52), Size = new Size(448, 18), ForeColor = ThemeManager.TextSecondary });

        var txtFolder = UIFactory.ModernTextBox(16, 134, 348, rtl: false, usePersianDigits: false);
        txtFolder.Text = BackupService.GetBackupFolder();
        dialog.Controls.Add(txtFolder);
        dialog.Controls.Add(new Label { Text = S.BackupFolder, Location = new Point(16, 114), Size = new Size(448, 18), ForeColor = ThemeManager.TextSecondary });

        var btnBrowseFolder = UIFactory.GhostButton(S.Browse, 374, 134, 90, FormKit.InputH);
        btnBrowseFolder.Click += (s2, e2) =>
        {
            using var fbd = new FolderBrowserDialog { InitialDirectory = txtFolder.Text };
            if (fbd.ShowDialog(dialog) == DialogResult.OK) txtFolder.Text = fbd.SelectedPath;
        };
        dialog.Controls.Add(btnBrowseFolder);

        // Excel backup too (same base name, .xlsx in the program's ExcelBackups folder).
        var chkExcel = new CheckBox
        {
            Text = S.ExcelBackupAlso, Checked = true, AutoSize = true,
            Location = new Point(16, 178), ForeColor = ThemeManager.TextSecondary,
            Font = ThemeManager.Small, RightToLeft = RightToLeft.Yes,
        };
        dialog.Controls.Add(chkExcel);

        var btnBackupExit = UIFactory.AccentButton(S.BackupAndExit, 16, 214, 170, FormKit.ControlH);
        var btnExit = UIFactory.GhostButton(S.ExitWithoutBackup, 196, 214, 150, FormKit.ControlH);
        var btnCancel = UIFactory.GhostButton(S.Cancel, 356, 214, 108, FormKit.ControlH);
        dialog.Controls.Add(btnBackupExit);
        dialog.Controls.Add(btnExit);
        dialog.Controls.Add(btnCancel);

        var choice = 0; // 0 = cancel closing, 1 = exit without backup, 2 = backup then exit
        btnBackupExit.Click += (s2, e2) => { choice = 2; dialog.Close(); };
        btnExit.Click += (s2, e2) => { choice = 1; dialog.Close(); };
        btnCancel.Click += (s2, e2) => { choice = 0; dialog.Close(); };
        ResponsiveDialog.Fit(dialog, 480, 276);
        dialog.ShowDialog(this);

        if (choice == 0) { e.Cancel = true; return; }
        if (choice == 1) { exitBackupHandled = true; return; }

        // choice == 2: run the backup under the user-chosen name before letting go.
        string fileName = txtName.Text.Trim();
        if (fileName.Length == 0) fileName = BackupService.GenerateBackupFileName();
        if (!fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) fileName += ".bak";
        string folder = txtFolder.Text.Trim();
        if (folder.Length == 0) folder = BackupService.GetBackupFolder();
        try
        {
            BackupService.BackupSqlDatabase(Path.Combine(folder, fileName));
            BackupService.RememberBackupFolder(folder);
            // The Excel twin of this backup: same base name, in the program's own
            // ExcelBackups folder, one sheet per department + all remaining data.
            // A failure here does not cancel a backup that already succeeded — it is
            // reported through the same "exit anyway?" prompt below only when the
            // SQL backup itself failed; an Excel-only failure shows as a warning.
            if (chkExcel.Checked)
            {
                try { ExcelBackupService.CreateExcelBackup(fileName); }
                catch (Exception excelEx)
                {
                    MessageBox.Show(S.LabelValue(S.Error, excelEx.Message), S.ExcelBackup,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            exitBackupHandled = true;
        }
        catch (Exception ex)
        {
            bool exitAnyway = MessageBox.Show(
                $"{S.LabelValue(S.Error, ex.Message)}\n\n{S.BackupFailedExitAnyway}",
                S.BackupBeforeExit, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
            if (exitAnyway) exitBackupHandled = true;
            else e.Cancel = true;
        }
    }

    private void InitializeComponent()
    {
        Text = S.AppTitle;
        // Fit the actual screen: a fixed 1440x870 window with a 1200px minimum used to
        // push chrome off smaller displays. The shell now starts inside the working
        // area and may shrink much further; the sidebar scrolls when it must.
        var working = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1440, 870);
        if (working.Width <= 0 || working.Height <= 0) working = new Rectangle(0, 0, 1440, 870);
        int initialWidth = Math.Min(1440, Math.Max(1, working.Width));
        int initialHeight = Math.Min(870, Math.Max(1, working.Height));
        Size = new Size(initialWidth, initialHeight);
        MinimumSize = new Size(Math.Min(720, initialWidth), Math.Min(520, initialHeight));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = ThemeManager.BackSurface; ForeColor = ThemeManager.TextPrimary; DoubleBuffered = true;
        

        // Docking is resolved from the LAST child backwards, so the control that should get the
        // leftover space has to be added FIRST. contentArea is Dock.Fill and must sit at index 0;
        // adding it last (and calling BringToFront on it) made it dock before the header and the
        // sidebar, so the page stretched underneath them and appeared to be behind the nav.
        contentArea = new DoubleBufferedPanel { Dock = DockStyle.Fill, BackColor = ThemeManager.BackSurface };
        Controls.Add(contentArea);

        sideBar = new DoubleBufferedPanel { Dock = DockStyle.Right, Width = 174, BackColor = ThemeManager.Sidebar };
        sideBar.Paint += (s, e) =>
        {
            using var p = new Pen(ThemeManager.SidebarBorder, FormKit.BorderWidth);
            e.Graphics.DrawLine(p, FormKit.BorderWidth / 2, 0, FormKit.BorderWidth / 2, sideBar.Height);
        };
        Controls.Add(sideBar);

        var logo = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 64, BackColor = Color.Transparent };
        logo.Paint += (s, e) =>
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            // The two name lines are a stacked lockup pinned to their tops; only the
            // badge centres its text.
            const TextFormatFlags right = TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            const TextFormatFlags rightEllipsis = right | TextFormatFlags.EndEllipsis;
            int LW = logo.Width;
            var badge = new Rectangle(LW - 48, 12, 34, 34);
            // A soft tile gives the application mark a modern Persian-dashboard focal point.
            using (var badgePath = ThemeManager.RoundRect(
                       new RectangleF(badge.X, badge.Y, badge.Width, badge.Height), 12F))
            {
                using (var badgeBrush = new SolidBrush(ThemeManager.Accent))
                    g.FillPath(badgeBrush, badgePath);
                using (var badgePen = new Pen(ThemeManager.AccentHover, 1F))
                    g.DrawPath(badgePen, badgePath);
            }
            // Draw the same icon embedded in the executable. Changing Assets/app.ico updates
            // the sidebar and the Windows title bar together; no second NX badge can go stale.
            if (Icon is { } brandIcon)
                g.DrawIcon(brandIcon, badge);
            using var nf = ThemeManager.CreateFont(10, FontStyle.Bold);
            string companyName = PersianDigits.ToPersian(AppSettings.CompanyName);
            string companyTagline = PersianDigits.ToPersian(AppSettings.CompanyTagline);
            var nameSize = TextRenderer.MeasureText(companyName, nf, new Size(10000, 10000), right);
            TextRenderer.DrawText(g, companyName, nf, new Rectangle(0, 12, LW - 56, nameSize.Height), ThemeManager.SidebarText, rightEllipsis);
            var titleSize = TextRenderer.MeasureText(companyTagline, ThemeManager.Tiny, new Size(10000, 10000), right);
            TextRenderer.DrawText(g, companyTagline, ThemeManager.Tiny, new Rectangle(0, 34, LW - 56, titleSize.Height), ThemeManager.SidebarMuted, rightEllipsis);
        };
        sideBar.Controls.Add(logo);

        var navItems = new[] {
            (Index: 0, Text: S.NavDashboard, Title: $"{S.NavDashboard} {AppSettings.CompanyName}"), (Index: 1, Text: S.NavEmployees, Title: S.NavEmployees),
            (Index: 2, Text: S.NavDepartments, Title: S.NavDepartments), (Index: 3, Text: S.NavCreateOrder, Title: S.NavCreateOrder),
            (Index: 4, Text: S.NavOrderHistory, Title: S.NavOrderHistory), (Index: 5, Text: S.NavTimeTracking, Title: S.NavTimeTracking),
            (Index: 6, Text: S.NavImport, Title: S.NavImport), (Index: 7, Text: S.NavExcelMerge, Title: S.NavExcelMerge),
            (Index: 8, Text: S.NavBackup, Title: S.NavBackup),
            (Index: 9, Text: S.NavSettings, Title: S.NavSettings), (Index: 10, Text: S.NavDeletedEmployees, Title: S.NavDeletedEmployees),
        };
        navPanel = new DoubleBufferedPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = ThemeManager.Sidebar };
        sideBar.Controls.Add(navPanel); navPanel.BringToFront();

        for (int i = 0; i < navItems.Length; i++)
        {
            var nb = new NavButton(navItems[i].Text, navItems[i].Index, navItems[i].Title, ThemeManager.Sidebar);
            // Nav items are buttons: same height and same horizontal inset as every other
            // button in the app, pitched by one gap. They were 36px tall on a 42px pitch,
            // which made the sidebar the one place with its own control metrics.
            nb.Location = new Point(8, 8 + i * 40);
            nb.Size = new Size(Math.Max(110, sideBar.Width - 16), 34);
            nb.Click += (s, _) => { if (s is NavButton n) NavigateTo(n.Index); };
            navPanel.Controls.Add(nb); navButtons.Add(nb);
        }
        navPanel.Resize += (s, e) => LayoutNavButtons();
        ApplyNavigationPermissions();

        bottom = new DoubleBufferedPanel { Dock = DockStyle.Bottom, Height = 64, BackColor = Color.Transparent };
        bottom.Paint += (s, e) =>
        {
            using var p = new Pen(ThemeManager.SidebarBorder, FormKit.BorderWidth);
            e.Graphics.DrawLine(p, 12, FormKit.BorderWidth / 2, bottom.Width - 12, FormKit.BorderWidth / 2);
            using var sfB = new StringFormat { Alignment = StringAlignment.Far };
            using var brush = new SolidBrush(ThemeManager.SidebarMuted);
            e.Graphics.DrawString(PersianDigits.ToPersian($"{S.Version} {AppSettings.AppVersion}"),
                ThemeManager.Tiny, brush, bottom.Width - 12, 48, sfB);
        };
        btnLogout = UIFactory.GhostButton(S.SignOut, 10, 10, Math.Max(80, sideBar.Width - 20), 34);
        btnLogout.BackgroundColor = ThemeManager.SidebarHover;
        btnLogout.HoverColor = ThemeManager.SidebarPressed;
        btnLogout.PressedColor = ThemeManager.SidebarPressed;
        btnLogout.TextColor = ThemeManager.SidebarText;
        btnLogout.BorderColor = ThemeManager.SidebarBorder;
        btnLogout.HoverBorderColor = ThemeManager.SidebarMuted;
        btnLogout.PressedBorderColor = ThemeManager.Accent;
        btnLogout.Radius = FormKit.Radius + 2;
        // Sign-out closes without the exit-backup prompt: cancelling that prompt after
        // Logout() would leave a signed-out main window open.
        btnLogout.Click += (s, e) => { exitBackupHandled = true; AuthService.Logout(); Close(); };
        bottom.Controls.Add(btnLogout); sideBar.Controls.Add(bottom);
        LayoutNavButtons();

        headerBar = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 72, BackColor = ThemeManager.BackHeader };
        headerBar.Paint += (s, e) =>
        {
            using var p = new Pen(ThemeManager.BorderLight, FormKit.BorderWidth);
            float y = Math.Max(0F, headerBar.Height - FormKit.BorderWidth / 2F);
            e.Graphics.DrawLine(p, 0, y, headerBar.Width, y);
            using var accent = new Pen(ThemeManager.Accent, 3F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            e.Graphics.DrawLine(accent, headerBar.Width - 82, y, headerBar.Width - 24, y);
        };
        Controls.Add(headerBar);

        lblPageTitle = new ModernTextLabel { Text = S.NavDashboard, Location = new Point(20, 0), Font = ThemeManager.HeadingMedium, ForeColor = ThemeManager.TextPrimary, BackColor = Color.Transparent, AutoEllipsis = true };
        pageTitleDesiredWidth = TextLayout.MeasureOneLine(lblPageTitle.Text, ThemeManager.HeadingMedium).Width;
        headerBar.Controls.Add(lblPageTitle);
        headerBar.Resize += (s, e) => PositionHeaderTitle();

        if (AppSettings.UseMockData)
        { lblModeBadge = new ModernTextLabel { Text = $" {S.Demo} ", Font = ThemeManager.Tiny, ForeColor = ThemeManager.Warning, BackColor = Color.FromArgb(30, 191, 144, 0), Padding = new Padding(4, 2, 4, 2), Location = new Point(200, 0) }; headerBar.Controls.Add(lblModeBadge); }

        lblUserInfo = new ModernTextLabel
        {
            Text = $"{AuthService.CurrentUser?.FullName ?? S.User}  ·  {AuthService.CurrentUser?.Role ?? ""}",
            Font = ThemeManager.SmallBold, ForeColor = ThemeManager.TextSecondary,
            BackColor = Color.Transparent, Padding = new Padding(6, 2, 6, 2),
            Location = new Point(20, 0), AutoEllipsis = true,
        };
        headerBar.Controls.Add(lblUserInfo);

        lblHeaderDate = new ModernTextLabel
        {
            Text = ShamsiDate.ToShamsiLong(DateTime.Now),
            Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted,
            BackColor = Color.Transparent, AutoEllipsis = true,
            Size = new Size(220, 22),
        };
        headerBar.Controls.Add(lblHeaderDate);

        // Fullscreen: one control for every table screen, left of the user info (RTL chrome
        // is pinned right, so the far end of the header bar is the only free space).
        btnFullscreen = UIFactory.GhostButton(S.Fullscreen, 0, 0, 104, 32);
        btnFullscreen.Font = ThemeManager.SmallBold;
        btnFullscreen.Radius = btnFullscreen.Height / 2;   // pill
        btnFullscreen.Click += (s, e) => ToggleFullscreen();
        headerBar.Controls.Add(btnFullscreen);

        // Shown only while fullscreen, because the header that owns it is hidden then.
        chipExitFullscreen = UIFactory.GhostButton(S.ExitFullscreen, 0, 0, 170, 34);
        chipExitFullscreen.Font = ThemeManager.SmallBold;
        chipExitFullscreen.Radius = chipExitFullscreen.Height / 2;   // pill
        chipExitFullscreen.BackgroundColor = ThemeManager.BackCard;
        chipExitFullscreen.Click += (s, e) => ExitFullscreen();
        chipExitFullscreen.Visible = false;
        Controls.Add(chipExitFullscreen);

        PositionHeaderTitle();
    }

    private void PositionHeaderTitle()
    {
        if (headerBar is null || lblPageTitle is null) return;
        int desiredWidth = pageTitleDesiredWidth > 0
            ? pageTitleDesiredWidth
            : TextLayout.MeasureOneLine(lblPageTitle.Text, ThemeManager.HeadingMedium).Width;
        int titleWidth = Math.Min(desiredWidth, Math.Max(120, headerBar.Width - 500));
        lblPageTitle.Size = new Size(titleWidth, 28);
        int midY = (headerBar.Height - lblPageTitle.Height) / 2;
        lblPageTitle.Location = new Point(headerBar.Width - lblPageTitle.Width - 20, midY);

        int rightCursor = lblPageTitle.Left - 12;
        if (lblModeBadge is not null)
        {
            lblModeBadge.Visible = rightCursor - lblModeBadge.Width >= 300;
            if (lblModeBadge.Visible)
            {
                lblModeBadge.Location = new Point(rightCursor - lblModeBadge.Width, (headerBar.Height - lblModeBadge.Height) / 2);
                rightCursor = lblModeBadge.Left - 12;
            }
        }

        int leftCursor = 16;
        bool allowed = CanFullscreen(currentView);
        if (btnFullscreen is not null)
        {
            btnFullscreen.Visible = allowed && headerBar.Width >= 480;
            if (btnFullscreen.Visible)
            {
                btnFullscreen.Location = new Point(leftCursor, (headerBar.Height - btnFullscreen.Height) / 2);
                leftCursor += btnFullscreen.Width + 12;
            }
            btnFullscreen.BorderColor = allowed ? ThemeManager.InputBorder : ThemeManager.Border;
            btnFullscreen.TextColor = allowed ? ThemeManager.TextSecondary : ThemeManager.TextMuted;
        }

        if (lblUserInfo is not null)
        {
            lblUserInfo.Visible = headerBar.Width >= 560;
            if (lblUserInfo.Visible)
            {
                lblUserInfo.Location = new Point(leftCursor, (headerBar.Height - lblUserInfo.Height) / 2);
                leftCursor += lblUserInfo.Width + 12;
            }
        }

        if (lblHeaderDate is not null)
        {
            int available = rightCursor - leftCursor - 12;
            lblHeaderDate.Visible = headerBar.Width >= 850 && available >= lblHeaderDate.Width;
            if (lblHeaderDate.Visible)
                lblHeaderDate.Location = new Point(rightCursor - lblHeaderDate.Width, (headerBar.Height - lblHeaderDate.Height) / 2);
        }
    }

    private int currentView;

    private bool CanFullscreen(int index) => FullscreenViews.Contains(index);

    /// <summary>Enters or leaves fullscreen. Only table screens support it.</summary>
    public void ToggleFullscreen()
    {
        if (!CanFullscreen(currentView)) return;
        if (isFullscreen) ExitFullscreen(); else EnterFullscreen();
    }

    private void EnterFullscreen()
    {
        if (isFullscreen) return;

        restoreBounds = Bounds;
        restoreState = WindowState;
        restoreBorder = FormBorderStyle;
        isFullscreen = true;

        sideBar.Visible = false;
        headerBar.Visible = false;
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Normal;
        TopMost = true;
        Bounds = Screen.FromControl(this).Bounds;

        chipExitFullscreen.Visible = true;
        chipExitFullscreen.BringToFront();
        PositionExitChip();
        contentArea.Focus();
    }

    public void ExitFullscreen()
    {
        if (!isFullscreen) return;
        isFullscreen = false;

        chipExitFullscreen.Visible = false;
        FormBorderStyle = restoreBorder;
        TopMost = false;
        sideBar.Visible = true;
        headerBar.Visible = true;
        WindowState = restoreState == FormWindowState.Minimized ? FormWindowState.Normal : restoreState;
        Bounds = restoreBounds;
        PositionHeaderTitle();
    }

    private void PositionExitChip()
    {
        // The window is sized before the chip exists, and every resize passes through here.
        if (chipExitFullscreen is not { Visible: true }) return;
        chipExitFullscreen.Location = new Point(16, 12);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        PositionExitChip();
        if (sideBar is not null && navButtons is not null)
        {
            int desiredSidebar = ClientSize.Width < 800 ? 140 : ClientSize.Width < 1100 ? 156 : 174;
            if (sideBar.Width != desiredSidebar)
            {
                sideBar.Width = desiredSidebar;
                LayoutNavButtons();
            }
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (isFullscreen && (keyData == Keys.Escape || keyData == Keys.F11)) { ExitFullscreen(); return true; }
        if (keyData == Keys.F11) { ToggleFullscreen(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static AppPermission NavigationPermission(int index) => index switch
    {
        0 => AppPermission.ViewDashboard,
        1 => AppPermission.ViewEmployees,
        2 => AppPermission.ViewDepartments,
        3 => AppPermission.CreateOrders,
        4 => AppPermission.ViewOrders,
        5 => AppPermission.ManageAttendance,
        6 => AppPermission.ImportData,
        7 => AppPermission.UseExcelMerge,
        8 => AppPermission.ManageBackup,
        9 => AppPermission.ManageSettings,
        10 => AppPermission.DeleteEmployees,
        11 => AppPermission.ImportData,
        _ => AppPermission.ViewDashboard,
    };

    private bool CanNavigateTo(int index)
        => index is >= 0 and <= 11 && AuthorizationService.Can(NavigationPermission(index));

    /// <summary>Hides inaccessible destinations and compacts the sidebar instead of leaving dead gaps.</summary>
    private void ApplyNavigationPermissions()
    {
        if (navPanel is null) return;
        foreach (NavButton button in navButtons)
        {
            bool allowed = AuthorizationService.Can(NavigationPermission(button.Index));
            button.Visible = allowed;
            button.Enabled = allowed;
        }
        LayoutNavButtons();
    }

    /// <summary>
    /// Keeps navigation buttons at a readable height. On a short screen the sidebar scrolls
    /// instead of shrinking every destination into a tiny, difficult-to-click target.
    /// </summary>
    private void LayoutNavButtons()
    {
        if (navPanel is null) return;
        const int navHeight = 34;
        const int navGap = 6;
        const int navPad = 8;
        var visible = navButtons.Where(b => b.Visible).ToList();
        int availH = navPanel.ClientSize.Height - navPad * 2;
        int availW = navPanel.ClientSize.Width;

        if (btnLogout is not null && bottom is not null)
        {
            btnLogout.Location = new Point(10, 10);
            btnLogout.Size = new Size(Math.Max(80, bottom.Width - 20), 34);
        }
        if (visible.Count == 0 || availH <= 0 || availW <= 0) return;

        int fullHeight = visible.Count * navHeight + (visible.Count - 1) * navGap;
        bool fits = fullHeight <= availH;
        int btnH = fits ? navHeight : 30;
        int gap = fits ? navGap : 4;
        int total = visible.Count * btnH + (visible.Count - 1) * gap;
        navPanel.AutoScrollMinSize = new Size(0, Math.Max(0, total + navPad * 2));

        int y = fits ? Math.Max(navPad, (navPanel.ClientSize.Height - total) / 2) : navPad;
        int w = Math.Max(90, availW - 16);
        int x = Math.Max(0, (availW - w) / 2);
        foreach (var button in visible)
        {
            button.Location = new Point(x, y);
            button.Size = new Size(w, btnH);
            y += btnH + gap;
        }
    }

    private int FirstAllowedNavigationIndex()
        => navButtons.FirstOrDefault(button => CanNavigateTo(button.Index))?.Index ?? 0;

    public void NavigateTo(int index, int? empId = null)
    {
        if (!CanNavigateTo(index)) index = FirstAllowedNavigationIndex();
        if (isFullscreen) ExitFullscreen();
        currentView = index;
        foreach (var nb in navButtons) nb.IsActive = nb.Index == index;
        lblPageTitle.Text = navButtons.FirstOrDefault(button => button.Index == index)?.PageTitle ?? S.NavImportCorrections;
        pageTitleDesiredWidth = TextLayout.MeasureOneLine(lblPageTitle.Text, ThemeManager.HeadingMedium).Width;
        if (lblHeaderDate is not null) lblHeaderDate.Text = ShamsiDate.ToShamsiLong(DateTime.Now);
        PositionHeaderTitle();
        contentArea.Controls.Clear();
        if (index == 11 && v11 is not null) v11.RefreshQueue();
        Control view = index switch
        {
            0 => v0 ??= new DashboardView(), 1 => v1 ??= new EmployeesView(this), 2 => v2 ??= new DepartmentsView(),
            3 => new CreateOrderView(empId), 4 => v4 ??= new OrdersHistoryView(), 5 => v5 ??= new TimeTrackingView(),
            6 => v6 ??= new ImportEmployeesView(this), 7 => v9 ??= new ExcelMergeView(), 8 => v8 ??= new BackupView(), 9 => v7 ??= new SettingsView(),
            10 => v10 ??= new DeletedEmployeesView(this), 11 => v11 ??= new ImportRecoveryView(this),
            _ => v0 ??= new DashboardView(),
        };
        view.Dock = DockStyle.Fill; contentArea.Controls.Add(view);
    }

    public void NavigateToCreateOrder(int empId) => NavigateTo(3, empId);
    /// <summary>Opens the durable correction queue from the Excel-import page.</summary>
    public void NavigateToImportCorrections() => NavigateTo(11);
    public void RefreshEmployees() { v1 = null; v0 = null; v10 = null; }
}

public class NavButton : Control
{
    public int Index { get; }
    public string PageTitle { get; }

    private readonly Color _background;
    private bool _isActive;
    private bool _isHovered;
    private bool _isPressed;
    private bool _keyboardPressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value) return;
            _isActive = value;
            Invalidate();
        }
    }

    public NavButton(string text, int idx, string title, Color background)
    {
        Text = text;
        Index = idx;
        PageTitle = title;
        _background = background;
        BackColor = background;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        TabStop = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    private bool PressedVisual => _keyboardPressed || (_isPressed && _isHovered);
    private bool DarkSurface => _background.GetBrightness() < 0.45F;
    private string IconGlyph => Index switch
    {
        0 => "⌂", 1 => "♟", 2 => "▦", 3 => "✎", 4 => "▤", 5 => "◷",
        6 => "⇩", 7 => "▦", 8 => "↻", 9 => "⚙", 10 => "♲", _ => "•",
    };

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // The complete surface is painted below so selected rounded corners cannot retain the
        // previous navigation item's pixels.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var oldSmoothing = g.SmoothingMode;
        var oldPixelOffset = g.PixelOffsetMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        try
        {
            using (var background = new SolidBrush(_background))
                g.FillRectangle(background, ClientRectangle);

            float width = Math.Max(1F, ClientSize.Width);
            float height = Math.Max(1F, ClientSize.Height);
            float radius = Math.Min(FormKit.Radius + 2F, Math.Min(width, height) / 2F);
            bool pressed = PressedVisual;
            Color fill;
            if (DarkSurface)
            {
                fill = _isActive
                    ? pressed ? ThemeManager.AccentHover : ThemeManager.Accent
                    : pressed ? ThemeManager.SidebarPressed
                    : _isHovered ? ThemeManager.SidebarHover
                    : Color.Transparent;
            }
            else
            {
                fill = _isActive
                    ? pressed ? ThemeManager.ButtonSecondaryPressed : ThemeManager.ButtonSelected
                    : pressed ? ThemeManager.ButtonSecondaryPressed
                    : _isHovered ? ThemeManager.ButtonSecondaryHover
                    : Color.Transparent;
            }

            if (fill.A != 0)
            {
                using var fillPath = ThemeManager.RoundRect(new RectangleF(0, 0, width, height), radius);
                using var brush = new SolidBrush(fill);
                g.FillPath(brush, fillPath);
            }

            Color? border = !Enabled
                ? DarkSurface ? ThemeManager.SidebarBorder : ThemeManager.Border
                : _isActive
                    ? DarkSurface ? ThemeManager.Accent : ThemeManager.AccentSoft
                : Focused
                    ? DarkSurface ? ThemeManager.Accent : ThemeManager.InputFocusBorder
                : pressed
                    ? DarkSurface ? ThemeManager.SidebarMuted : ThemeManager.ButtonSecondaryPressedBorder
                : _isHovered
                    ? DarkSurface ? ThemeManager.SidebarMuted : ThemeManager.ButtonSecondaryHoverBorder
                : null;
            if (border is { } outlineColor)
            {
                using var outlinePath = ThemeManager.RoundRect(FormKit.FrameBounds(ClientRectangle),
                    Math.Max(0F, radius - FormKit.BorderWidth / 2F));
                using var pen = new Pen(outlineColor, FormKit.BorderWidth);
                g.DrawPath(pen, outlinePath);
            }

            // A compact right-hand rule identifies the selected destination without relying on
            // a heavy, full-blue pill. It also keeps the active edge visually deliberate in RTL.
            if (_isActive)
            {
                float x = Math.Max(FormKit.BorderInset + 1F, width - FormKit.BorderInset - 2F);
                float insetY = Math.Min(radius + 2F, Math.Max(4F, height / 3F));
                using var activeRule = new Pen(DarkSurface ? Color.FromArgb(219, 234, 254) : ThemeManager.Accent, 3F)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                };
                g.DrawLine(activeRule, x, insetY, x, Math.Max(insetY, height - insetY));
            }

            Color textColor = !Enabled
                ? DarkSurface ? ThemeManager.SidebarMuted : ThemeManager.TextMuted
                : _isActive
                    ? DarkSurface ? Color.White : ThemeManager.AccentDeep
                : _isHovered
                    ? DarkSurface ? Color.White : ThemeManager.TextPrimary
                : DarkSurface ? ThemeManager.SidebarText : ThemeManager.TextSecondary;
            TextLayout.DrawCentered(g, Text, _isActive ? ThemeManager.BodyBold : ThemeManager.Body,
                textColor, new Rectangle(8, 0, Math.Max(1, Width - 50), Height), TextFormatFlags.Right);
            DrawNavIcon(g, textColor);
        }
        finally
        {
            g.SmoothingMode = oldSmoothing;
            g.PixelOffsetMode = oldPixelOffset;
        }
    }

    private void DrawNavIcon(Graphics g, Color color)
    {
        const int size = 24;
        var icon = new Rectangle(Width - size - 10, (Height - size) / 2, size, size);
        using (var path = ThemeManager.RoundRect(icon, 7F))
        using (var brush = new SolidBrush(_isActive ? ThemeManager.AccentSoft : ThemeManager.BackSurface))
            g.FillPath(brush, path);
        TextLayout.DrawCentered(g, IconGlyph, ThemeManager.IconFont, color, icon);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _isHovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _isHovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_isPressed)
        {
            bool overButton = ClientRectangle.Contains(e.Location);
            if (_isHovered != overButton)
            {
                _isHovered = overButton;
                Invalidate();
            }
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (Enabled && e.Button == MouseButtons.Left)
        {
            _isPressed = true;
            _isHovered = true;
            Capture = true;
            Focus();
            Invalidate();
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool releaseCapture = e.Button == MouseButtons.Left && _isPressed;
        if (releaseCapture)
        {
            _isPressed = false;
            _isHovered = ClientRectangle.Contains(e.Location);
        }

        // Preserve Control's normal Click dispatch before capture is released.
        base.OnMouseUp(e);
        if (releaseCapture) Capture = false;
        Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture && _isPressed)
        {
            _isPressed = false;
            Invalidate();
        }
        base.OnMouseCaptureChanged(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        _keyboardPressed = false;
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled)
        {
            _isHovered = false;
            _isPressed = false;
            _keyboardPressed = false;
        }
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        return key is Keys.Space or Keys.Enter || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Enabled && e.KeyCode is Keys.Space or Keys.Enter)
        {
            _keyboardPressed = true;
            e.Handled = true;
            e.SuppressKeyPress = true;
            Invalidate();
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        bool activate = Enabled && _keyboardPressed && e.KeyCode is Keys.Space or Keys.Enter;
        _keyboardPressed = false;
        base.OnKeyUp(e);
        if (activate)
        {
            e.Handled = true;
            OnClick(EventArgs.Empty);
        }
        Invalidate();
    }
}
