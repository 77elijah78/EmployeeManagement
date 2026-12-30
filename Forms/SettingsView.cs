using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;
using EmployeeManagement.Data;

namespace EmployeeManagement.Forms;

/// <summary>
/// Settings screen — company info, template folder, database connection, generate templates.
/// </summary>
public class SettingsView : UserControl
{
    private ModernInput txtTemplatePath = null!;
    private ModernInput txtConnString = null!;
    private Label lblStatus = null!;
    private ListBox lstWordTemplates = null!, lstExcelTemplates = null!;
    private int cardW;

    /// <summary>Content width the current layout was built for; -1 until the first build.</summary>
    private int builtFor = -1;

    public SettingsView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        AutoScroll = true;

        // This view is constructed before it is added to the content area, so its width is
        // still the 150px placeholder at construction time — measuring here would lock the
        // cards to that floor forever. Build once the control has a real size instead, and
        // rebuild only when the width the cards should take actually changes.
        Resize += (s, e) => EnsureBuilt();
        // The user-management card embeds the department list; rebuild when it changes.
        DepartmentService.DepartmentsChanged += () =>
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(() => { builtFor = -1; EnsureBuilt(); }));
            else { builtFor = -1; EnsureBuilt(); }
        };
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        EnsureBuilt();
    }

    private void EnsureBuilt()
    {
        int w = FormKit.FullContentWidth(this);
        if (w == builtFor) return;
        builtFor = w;
        Controls.Clear();
        BuildUI();
    }

    private void BuildUI()
    {
        bool canManageTemplates = AuthorizationService.Can(AppPermission.ManageTemplates);
        // Cards take the full width the window actually offers. A hard-coded width looked
        // right on one monitor and was cut off on a smaller one, because WinForms does not
        // reflow a control that has been placed past the client area.
        cardW = builtFor;
        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);
        int cw = cardW - FormKit.CardPad * 2;

        // Page header: what this screen is and what can be changed here.
        s.Title(S.SettingsTitle);
        s.Note(S.SettingsHint, ThemeManager.Small, ThemeManager.TextSecondary, lines: 2);
        s.Gap(FormKit.RowGapSm);

        // ═══════════════════════════════════════════════════════
        //  COMPANY INFO
        // ═══════════════════════════════════════════════════════
        var companyCard = MakeSection(cardW);
        FormKit.Right(this, companyCard, FormKit.PagePad, s.Y, cardW);
        var c = new Stack(companyCard, FormKit.CardPad, FormKit.PagePad);

        c.Title(S.CompanyInfo);
        c.Line(S.LabelValue(S.CompanyNameLabel, AppSettings.CompanyName), ThemeManager.Body, ThemeManager.TextSecondary);
        c.Line(S.LabelValue(S.AppVersionLabel, AppSettings.AppVersion), ThemeManager.Small, ThemeManager.TextMuted);
        companyCard.Height = c.Y + FormKit.CardPad;
        s.Below(companyCard);

        // ═══════════════════════════════════════════════════════
        //  TEMPLATE FOLDER
        // ═══════════════════════════════════════════════════════
        var templateCard = MakeSection(cardW);
        FormKit.Right(this, templateCard, FormKit.PagePad, s.Y, cardW);
        var t = new Stack(templateCard, FormKit.CardPad, FormKit.PagePad);

        t.Title(S.TemplateManagement);

        txtTemplatePath = t.Field(S.TemplateFolderPath, UIFactory.ModernTextBox(0, 0, 700, rtl: false, usePersianDigits: false), 700, FormKit.CardPad);
        txtTemplatePath.Text = AppSettings.TemplateFolderPath;

        var btnBrowse = UIFactory.GhostButton(S.Browse, 0, 0, 100, FormKit.ControlH);
        btnBrowse.Click += BtnBrowseFolder_Click;
        var btnApply = UIFactory.AccentButton(S.Apply, 0, 0, 90, FormKit.ControlH);
        btnApply.Click += (s2, e) =>
        {
            AuthorizationService.Demand(AppPermission.ManageTemplates);
            AppSettings.TemplateFolderPath = txtTemplatePath.Text.Trim();
            RefreshTemplateLists();
            lblStatus.Text = S.TemplateFolderUpdated; lblStatus.ForeColor = ThemeManager.Success;
        };
        var btnOpen = UIFactory.GhostButton(S.OpenFolder, 0, 0, 110, FormKit.ControlH);
        btnOpen.Click += (s2, e) =>
        {
            AuthorizationService.Demand(AppPermission.ManageTemplates);
            AppSettings.EnsureTemplateFolderExists();
            System.Diagnostics.Process.Start("explorer.exe", AppSettings.TemplateFolderPath);
        };

        var pathRow = new WrapGroup(templateCard, FormKit.CardPad, t.Y, FormKit.ControlH);
        pathRow.Add(btnBrowse);
        pathRow.Add(btnApply);
        pathRow.Add(btnOpen);
        t.Gap(FormKit.ControlH + FormKit.RowGap);

        // Template lists side by side
        int listW = (cw - FormKit.ColGap) / 2;
        int listTop = t.Y + FormKit.CaptionH + FormKit.LabelGap;
        FormKit.Right(templateCard, FormKit.Caption(S.WordTemplates), FormKit.CardPad, t.Y);
        lstWordTemplates = NewList(listW, FormKit.ListH);
        FormKit.Right(templateCard, lstWordTemplates, FormKit.CardPad, listTop, listW);
        FormKit.Right(templateCard, FormKit.Caption(S.ExcelTemplates), FormKit.CardPad + listW + FormKit.ColGap, t.Y);
        lstExcelTemplates = NewList(listW, FormKit.ListH);
        FormKit.Right(templateCard, lstExcelTemplates, FormKit.CardPad + listW + FormKit.ColGap, listTop, listW);
        t.Gap(listTop + FormKit.ListH + FormKit.RowGap);

        // Generate buttons
        var btnGenWord = UIFactory.AccentButton(S.GenerateWordTpl, 0, 0, 230, FormKit.ControlH);
        btnGenWord.Click += BtnGenWord_Click;
        var btnGenExcelEmp = UIFactory.AccentButton(S.GenerateExcelEmpTpl, 0, 0, 230, FormKit.ControlH);
        btnGenExcelEmp.Click += BtnGenExcelEmp_Click;
        var btnGenExcelTime = UIFactory.AccentButton(S.GenerateExcelTimeTpl, 0, 0, 220, FormKit.ControlH);
        btnGenExcelTime.Click += BtnGenExcelTime_Click;
        var btnRefresh = UIFactory.GhostButton(S.Refresh, 0, 0, 100, FormKit.ControlH);
        btnRefresh.Click += (s2, e) => RefreshTemplateLists();

        txtTemplatePath.Enabled = canManageTemplates;
        btnBrowse.Enabled = btnApply.Enabled = btnOpen.Enabled = canManageTemplates;
        btnGenWord.Enabled = btnGenExcelEmp.Enabled = btnGenExcelTime.Enabled = canManageTemplates;

        // Four wide buttons in one hand-placed row need ~900px and run off the left edge on
        // anything narrower, so this group wraps rather than clips.
        var genRow = new WrapGroup(templateCard, FormKit.CardPad, t.Y, FormKit.ControlH, cw);
        genRow.Add(btnGenWord);
        genRow.Add(btnGenExcelEmp);
        genRow.Add(btnGenExcelTime);
        genRow.Add(btnRefresh);
        t.Gap(genRow.Height);

        templateCard.Height = t.Y + FormKit.CardPad;
        s.Below(templateCard);

        // ═══════════════════════════════════════════════════════
        //  DATABASE CONNECTION
        // ═══════════════════════════════════════════════════════
        var dbCard = MakeSection(cardW);
        FormKit.Right(this, dbCard, FormKit.PagePad, s.Y, cardW);
        var d = new Stack(dbCard, FormKit.CardPad, FormKit.PagePad);

        d.Title(S.DatabaseConnection);
        d.Line(AppSettings.UseMockData ? S.DemoModeActive : S.ConnectedToSqlServer,
            ThemeManager.Body, AppSettings.UseMockData ? ThemeManager.Warning : ThemeManager.Success);

        txtConnString = d.Field(S.ConnectionString, UIFactory.ModernTextBox(0, 0, 780, rtl: false, usePersianDigits: false), 780, FormKit.CardPad);
        txtConnString.Text = DatabaseHelper.ConnectionStringForDisplay;
        txtConnString.Enabled = !AppSettings.UseMockData;
        // Never let a user edit a masked value and accidentally persist the mask as a password.
        // Configuration is changed through the local-instance picker or the environment variable.
        txtConnString.ReadOnly = true;
        d.Line(S.ConnectionStringHint, ThemeManager.Tiny, ThemeManager.TextMuted);

        var btnTestConn = UIFactory.AccentButton(S.TestConnection, 0, 0, 170, FormKit.ControlH);
        btnTestConn.Click += (s2, e) =>
        {
            string entered = txtConnString.Text.Trim();
            string? err;
            if (string.Equals(entered, DatabaseHelper.ConnectionStringForDisplay, StringComparison.Ordinal))
            {
                // The displayed value is masked. Test the existing in-memory connection
                // rather than trying to authenticate with the mask as a password.
                err = DatabaseHelper.ConfigurationError ?? DatabaseHelper.TestConnection();
            }
            else
            {
                // A malformed string must show as a failed test, not crash the settings
                // screen (and must not replace the working connection string).
                if (!DatabaseHelper.TryApplyConnectionString(entered, out var applyError))
                {
                    lblStatus.ForeColor = ThemeManager.Danger;
                    lblStatus.Text = S.LabelValue(S.FailedPrefix, applyError);
                    return;
                }
                txtConnString.Text = DatabaseHelper.ConnectionStringForDisplay;
                err = DatabaseHelper.ConfigurationError ?? DatabaseHelper.TestConnection();
            }
            lblStatus.ForeColor = err == null ? ThemeManager.Success : ThemeManager.Danger;
            lblStatus.Text = err == null ? S.ConnectionSuccess : S.LabelValue(S.FailedPrefix, err);
        };
        var connRow = new FormKit.Row(dbCard, FormKit.CardPad, d.Y, FormKit.ControlH);
        connRow.Add(btnTestConn);
        d.Gap(FormKit.ControlH);

        dbCard.Height = d.Y + FormKit.CardPad;
        s.Below(dbCard);

        // ═══════════════════════════════════════════════════════
        //  ROOT-ONLY ACCOUNT / PERMISSION MANAGEMENT
        // ═══════════════════════════════════════════════════════
        if (AuthorizationService.IsRoot())
        {
            var usersCard = BuildUserManagementCard(cardW);
            FormKit.Right(this, usersCard, FormKit.PagePad, s.Y, cardW);
            s.Below(usersCard);
        }

        // ═══════════════════════════════════════════════════════
        //  STATUS
        // ═══════════════════════════════════════════════════════
        lblStatus = new ModernTextLabel
        {
            Font = ThemeManager.Body, ForeColor = ThemeManager.Success, BackColor = ThemeManager.BackMedium,
            Padding = new Padding(FormKit.CellPadX, FormKit.CellPadY, FormKit.CellPadX, FormKit.CellPadY),
            MaximumSize = new Size(cardW, TextLayout.LineHeight(ThemeManager.Body) * 3 + FormKit.CellPadY * 2 + 4),
        };
        FormKit.Right(this, lblStatus, FormKit.PagePad, s.Y, cardW);
        s.Gap(TextLayout.LineHeight(ThemeManager.Body) * 3 + FormKit.CellPadY * 2 + FormKit.CardPad);

        RefreshTemplateLists();
    }

    /// <summary>
    /// Builds the root-only account card. Every permission and department is a checkable value:
    /// an account's role is descriptive, while the selections below are the actual enforcement
    /// data stored with the user.
    /// </summary>
    private Panel BuildUserManagementCard(int width)
    {
        var card = MakeSection(width);
        int contentWidth = width - FormKit.CardPad * 2;
        var flow = new Stack(card, FormKit.CardPad, FormKit.PagePad);
        flow.Title(S.UserManagement);
        flow.Note(S.UserManagementHint, ThemeManager.Small, ThemeManager.TextSecondary, lines: 2);
        flow.Section(S.NewUser, contentWidth);

        int fieldWidth = Math.Max(190, Math.Min(300, (contentWidth - FormKit.ColGap * 2) / 3));
        int[] columns = FormKit.Columns(3, fieldWidth, FormKit.CardPad, FormKit.ColGap);
        flow.BeginFieldRow();
        var txtFullName = flow.RowField(S.UserFullName,
            UIFactory.ModernTextBox(0, 0, fieldWidth), fieldWidth, columns[0], required: true);
        var txtUsername = flow.RowField(S.Username,
            UIFactory.ModernTextBox(0, 0, fieldWidth, rtl: false, usePersianDigits: false), fieldWidth, columns[1], required: true);
        var txtPassword = flow.RowField(S.Password,
            UIFactory.ModernTextBox(0, 0, fieldWidth, isPassword: true, rtl: false, usePersianDigits: false), fieldWidth, columns[2], required: true);
        flow.EndFieldRow();

        // Live validation for the new-user form: required fields, username rules and
        // password strength are flagged while typing (same rules the service enforces).
        LiveValidation.Attach(txtFullName, () =>
            string.IsNullOrWhiteSpace(txtFullName.Text) ? S.LabelValue(S.UserFullName, S.RequiredField) : null);
        LiveValidation.Attach(txtUsername, () =>
        {
            string u = txtUsername.Text.Trim();
            if (u.Length == 0) return S.LabelValue(S.Username, S.RequiredField);
            if (u.Length < 3 || u.Length > 100) return S.LabelValue(S.Username, S.UsernameTooShort);
            if (!u.All(c => char.IsLetterOrDigit(c) || c is '_' or '.' or '-'))
                return S.LabelValue(S.Username, S.UsernameInvalidChars);
            if (string.Equals(u, "admin", StringComparison.OrdinalIgnoreCase))
                return S.LabelValue(S.Username, S.AlreadyExists);
            return null;
        });
        LiveValidation.Attach(txtPassword, () =>
        {
            string p = txtPassword.Text;
            if (p.Length == 0) return S.LabelValue(S.Password, S.RequiredField);
            return AuthService.IsPasswordValid(p) ? null : S.LabelValue(S.Password, S.PasswordPolicy);
        });

        var cmbRole = flow.Field(S.UserRole, UIFactory.ModernCombo(0, 0, 200), 200);
        cmbRole.Items.AddRange([S.RestrictedAdmin, S.RegularUser]);
        cmbRole.SelectedIndex = 1;

        int listWidth = Math.Max(220, (contentWidth - FormKit.ColGap) / 2);
        int listHeight = 150;
        int labelsTop = flow.Y;
        FormKit.Right(card, FormKit.Caption(S.UserPermissions), FormKit.CardPad, labelsTop);
        FormKit.Right(card, FormKit.Caption(S.DepartmentScope), FormKit.CardPad + listWidth + FormKit.ColGap, labelsTop);
        int listsTop = labelsTop + FormKit.CaptionH + FormKit.LabelGap;

        var permissions = new CheckedListBox
        {
            Size = new Size(listWidth, listHeight),
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Small, RightToLeft = RightToLeft.Yes,
            CheckOnClick = true, BorderStyle = BorderStyle.None, IntegralHeight = false,
            ItemHeight = TextLayout.LineHeight(ThemeManager.Small) + 6,
        };
        foreach (AppPermission permission in AuthorizationService.AssignablePermissions)
            permissions.Items.Add(AuthorizationService.PermissionLabel(permission), false);
        UIFactory.StyleInputList(permissions);
        FormKit.Right(card, permissions, FormKit.CardPad, listsTop, listWidth);

        var departments = new CheckedListBox
        {
            Size = new Size(listWidth, listHeight),
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Small, RightToLeft = RightToLeft.Yes,
            CheckOnClick = true, BorderStyle = BorderStyle.None, IntegralHeight = false,
            ItemHeight = TextLayout.LineHeight(ThemeManager.Small) + 6,
        };
        try
        {
            foreach (Department department in EmployeeService.GetDepartments())
                departments.Items.Add(department.Name, false);
        }
        catch { }
        UIFactory.StyleInputList(departments);
        FormKit.Right(card, departments, FormKit.CardPad + listWidth + FormKit.ColGap, listsTop, listWidth);
        flow.Gap(FormKit.CaptionH + FormKit.LabelGap + listHeight + FormKit.RowGap);

        var btnCreate = UIFactory.AccentButton(S.CreateUser, 0, 0, 150, FormKit.ControlH);
        var btnAllPermissions = UIFactory.GhostButton(S.SelectAllPermissions, 0, 0, 150, FormKit.ControlH);
        var btnAllDepartments = UIFactory.GhostButton(S.SelectAllDepartments, 0, 0, 160, FormKit.ControlH);
        var actionRow = new FormKit.Row(card, FormKit.CardPad, flow.Y, FormKit.ControlH);
        actionRow.Add(btnCreate);
        actionRow.Add(btnAllPermissions);
        actionRow.Add(btnAllDepartments);
        flow.Gap(FormKit.ControlH + FormKit.RowGap);

        flow.Section(S.ExistingUsers, contentWidth);
        var users = NewList(contentWidth, FormKit.ListH);
        flow.Add(users, width: contentWidth);

        // The list shows text; keep the accounts beside it so "delete" knows which
        // account the selected line is.
        var shownUsers = new List<AppUser>();
        void RefreshUsers()
        {
            users.Items.Clear();
            shownUsers.Clear();
            try
            {
                foreach (AppUser user in AuthService.GetManagedUsers())
                {
                    shownUsers.Add(user);
                    string root = AuthorizationService.IsRoot(user) ? " — مدیر اصلی" : string.Empty;
                    users.Items.Add($"{user.Username} — {user.FullName} ({user.Role}){root}");
                }
            }
            catch { }
        }

        var btnEditUser = UIFactory.AccentButton(S.EditUser, 0, 0, 170, FormKit.ControlH);
        var editUserRow = new FormKit.Row(card, FormKit.CardPad, flow.Y, FormKit.ControlH);
        editUserRow.Add(btnEditUser);
        flow.Gap(FormKit.ControlH + FormKit.RowGap);
        btnEditUser.Click += (sender, args) =>
        {
            if (users.SelectedIndex < 0 || users.SelectedIndex >= shownUsers.Count) return;
            AppUser target = shownUsers[users.SelectedIndex];
            if (AuthorizationService.IsRoot(target)
                || string.Equals(target.Username, "admin", StringComparison.OrdinalIgnoreCase))
            {
                if (lblStatus is not null) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = S.RootCannotEdit; }
                return;
            }
            using var editor = new UserEditorDialog(target);
            if (editor.ShowDialog(FindForm()) != DialogResult.OK || !editor.Saved) return;
            RefreshUsers();
            if (lblStatus is not null) { lblStatus.ForeColor = ThemeManager.Success; lblStatus.Text = S.UserUpdated; }
        };

        var btnDeleteUser = UIFactory.DangerButton(S.DeleteUser, 0, 0, 190, FormKit.ControlH);
        var deleteUserRow = new FormKit.Row(card, FormKit.CardPad, flow.Y, FormKit.ControlH);
        deleteUserRow.Add(btnDeleteUser);
        flow.Gap(FormKit.ControlH + FormKit.RowGap);
        btnDeleteUser.Click += (sender, args) =>
        {
            if (users.SelectedIndex < 0 || users.SelectedIndex >= shownUsers.Count) return;
            AppUser target = shownUsers[users.SelectedIndex];
            if (AuthorizationService.IsRoot(target)
                || string.Equals(target.Username, "admin", StringComparison.OrdinalIgnoreCase))
            {
                if (lblStatus is not null) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = S.RootCannotDelete; }
                return;
            }
            if (MessageBox.Show($"{S.ConfirmDeleteUser}\n\n{target.Username} — {target.FullName}",
                    S.Confirm, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                if (AuthService.DeleteManagedUser(target.Id))
                {
                    RefreshUsers();
                    if (lblStatus is not null) { lblStatus.ForeColor = ThemeManager.Success; lblStatus.Text = S.UserDeleted; }
                }
            }
            catch (Exception ex)
            {
                if (lblStatus is not null) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = S.LabelValue(S.Error, ex.Message); }
            }
        };

        btnAllPermissions.Click += (sender, args) =>
        {
            for (int index = 0; index < permissions.Items.Count; index++)
                permissions.SetItemChecked(index, true);
        };
        btnAllDepartments.Click += (sender, args) =>
        {
            for (int index = 0; index < departments.Items.Count; index++)
                departments.SetItemChecked(index, true);
        };
        btnCreate.Click += (sender, args) =>
        {
            AppPermission selectedPermissions = AppPermission.None;
            for (int index = 0; index < permissions.Items.Count; index++)
                if (permissions.GetItemChecked(index)) selectedPermissions |= AuthorizationService.AssignablePermissions[index];

            var selectedDepartments = departments.CheckedItems.Cast<object>()
                .Select(item => item?.ToString() ?? string.Empty)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .ToArray();
            bool created;
            try
            {
                created = AuthService.CreateManagedUser(new ManagedUserDraft
                {
                    FullName = txtFullName.Text.Trim(),
                    Username = txtUsername.Text.Trim(),
                    Password = txtPassword.Text,
                    Role = cmbRole.SelectedIndex == 0 ? "Admin" : "User",
                    Permissions = selectedPermissions,
                    DepartmentScopes = selectedDepartments,
                });
            }
            catch { created = false; }

            if (created)
            {
                txtFullName.Clear(); txtUsername.Clear(); txtPassword.Clear();
                RefreshUsers();
                if (lblStatus is not null) { lblStatus.ForeColor = ThemeManager.Success; lblStatus.Text = S.UserCreated; }
            }
            else if (lblStatus is not null)
            {
                lblStatus.ForeColor = ThemeManager.Danger;
                lblStatus.Text = S.UserCreateFailed;
            }
        };

        RefreshUsers();
        card.Height = flow.Y + FormKit.CardPad;
        return card;
    }

    /// <summary>A list box that looks like the text boxes and combos beside it.</summary>
    private static ListBox NewList(int w, int h) => UIFactory.ModernList(w, h);

    private void RefreshTemplateLists()
    {
        lstWordTemplates.Items.Clear();
        lstExcelTemplates.Items.Clear();

        foreach (var f in AppSettings.GetWordTemplates())
            lstWordTemplates.Items.Add(Path.GetFileName(f));

        foreach (var f in AppSettings.GetExcelTemplates())
            lstExcelTemplates.Items.Add(Path.GetFileName(f));
    }

    private void BtnBrowseFolder_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ManageTemplates);
        using var fbd = new FolderBrowserDialog
        {
            Description = S.SelectTemplateFolder,
            InitialDirectory = AppSettings.TemplateFolderPath,
        };
        if (fbd.ShowDialog() == DialogResult.OK)
            txtTemplatePath.Text = fbd.SelectedPath;
    }

    private void BtnGenWord_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ManageTemplates);
        try
        {
            AppSettings.EnsureTemplateFolderExists();
            var path = Path.Combine(AppSettings.TemplateFolderPath, "OrderTemplate.docx");
            TemplateExportService.GenerateWordTemplate(path);
            RefreshTemplateLists();
            lblStatus.ForeColor = ThemeManager.Success;
            lblStatus.Text = S.LabelValue(S.WordTemplateGenerated, path);
        }
        catch (Exception ex) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = ex.Message; }
    }

    private void BtnGenExcelEmp_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ManageTemplates);
        try
        {
            AppSettings.EnsureTemplateFolderExists();
            var path = Path.Combine(AppSettings.TemplateFolderPath, "EmployeeTemplate.xlsx");
            string[] headers = ["EmployeeNumber", "FirstName", "LastName", "FatherName",
                "NationalCode", "Department", "Position", "Phone", "Email",
                "BankAccount", "CompanyCode", "HireDate", "Education", "AcademicDegree",
                "MilitaryServiceStatus", "MilitaryExemptionType", "MilitaryServiceEndDate", "Status"];
            TemplateExportService.GenerateExcelTemplate(path, headers);
            RefreshTemplateLists();
            lblStatus.ForeColor = ThemeManager.Success;
            lblStatus.Text = S.LabelValue(S.EmployeeTemplateGenerated, path);
        }
        catch (Exception ex) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = ex.Message; }
    }

    private void BtnGenExcelTime_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ManageTemplates);
        try
        {
            AppSettings.EnsureTemplateFolderExists();
            var path = Path.Combine(AppSettings.TemplateFolderPath, "TimeRecordTemplate.xlsx");
            string[] headers = ["Employee", "Department", "Type", "Date", "Days", "Notes"];
            TemplateExportService.GenerateExcelTemplate(path, headers);
            RefreshTemplateLists();
            lblStatus.ForeColor = ThemeManager.Success;
            lblStatus.Text = S.LabelValue(S.TimeTemplateGenerated, path);
        }
        catch (Exception ex) { lblStatus.ForeColor = ThemeManager.Danger; lblStatus.Text = ex.Message; }
    }

    /// <summary>
    /// A settings card: filled surface, thin frame and a 3px accent strip on the reading
    /// (right) edge, so each settings group reads as one deliberate block instead of
    /// loose controls floating on the page background.
    /// </summary>
    private static Panel MakeSection(int w)
    {
        var panel = new DoubleBufferedPanel { Size = new Size(w, 10), BackColor = ThemeManager.BackMedium };
        panel.Paint += (sender, args) =>
        {
            FormKit.DrawFrame(args.Graphics, ThemeManager.Border, panel.ClientRectangle);
            using var accent = new SolidBrush(ThemeManager.Accent);
            args.Graphics.FillRectangle(accent, panel.Width - 3, 0, 3, panel.Height);
        };
        return panel;
    }
}
