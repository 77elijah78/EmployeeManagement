using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>Edits one limited account without exposing its password hash.</summary>
public sealed class UserEditorDialog : Form
{
    private readonly AppUser user;
    private ModernInput txtFullName = null!, txtUsername = null!, txtPassword = null!;
    private UIFactory.ModernComboBox cmbRole = null!;
    private CheckedListBox permissions = null!, departments = null!;
    private ModernTextLabel lblInfo = null!;
    private RoundedButton btnSave = null!;

    public bool Saved { get; private set; }

    public UserEditorDialog(AppUser user)
    {
        this.user = user ?? throw new ArgumentNullException(nameof(user));
        BuildUI();
    }

    private sealed class DepartmentChoice
    {
        public string Name { get; }
        public DepartmentChoice(string name) => Name = name;
        public override string ToString() => Name == "*" ? S.AllDepartments : Name;
    }

    private void BuildUI()
    {
        Text = S.EditUser;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = ThemeManager.BackDark;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;

        const int designW = 760;
        ClientSize = new Size(designW, 640);
        int contentWidth = designW - FormKit.CardPad * 2;
        int fieldWidth = (contentWidth - FormKit.ColGap) / 2;
        int[] columns = FormKit.Columns(2, fieldWidth, FormKit.CardPad, FormKit.ColGap);
        var flow = new Stack(this, FormKit.CardPad, FormKit.CardPad);

        flow.Title(S.EditUser);
        flow.Line($"{user.Username} — {user.FullName}", ThemeManager.Small, ThemeManager.TextSecondary);
        flow.Section(S.UserAccount, contentWidth);

        flow.BeginFieldRow();
        txtFullName = flow.RowField(S.UserFullName, UIFactory.ModernTextBox(0, 0, fieldWidth),
            fieldWidth, columns[0], required: true);
        txtFullName.MaxLength = 200;
        txtUsername = flow.RowField(S.Username,
            UIFactory.ModernTextBox(0, 0, fieldWidth, rtl: false, usePersianDigits: false),
            fieldWidth, columns[1], required: true);
        txtUsername.MaxLength = 100;
        flow.EndFieldRow();

        flow.BeginFieldRow();
        cmbRole = flow.RowField(S.UserRole, UIFactory.ModernCombo(0, 0, fieldWidth),
            fieldWidth, columns[0]);
        cmbRole.Items.AddRange([S.RestrictedAdmin, S.RegularUser]);
        cmbRole.SelectedIndex = string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(user.Role, "Root", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
        txtPassword = flow.RowField(S.OptionalPassword,
            UIFactory.ModernTextBox(0, 0, fieldWidth, isPassword: true, rtl: false, usePersianDigits: false),
            fieldWidth, columns[1]);
        txtPassword.MaxLength = 72;
        txtPassword.PlaceholderText = S.OptionalPasswordHint;
        flow.EndFieldRow();

        txtFullName.Text = user.FullName;
        txtUsername.Text = user.Username;
        LiveValidation.Attach(txtFullName, () => string.IsNullOrWhiteSpace(txtFullName.Text)
            ? S.LabelValue(S.UserFullName, S.RequiredField) : null);
        LiveValidation.Attach(txtUsername, () =>
        {
            string value = txtUsername.Text.Trim();
            if (value.Length == 0) return S.LabelValue(S.Username, S.RequiredField);
            return AuthService.IsUsernameValid(value) ? null : S.LabelValue(S.Username, S.UsernameInvalidChars);
        });
        LiveValidation.Attach(txtPassword, () => txtPassword.Text.Length == 0
            || AuthService.IsPasswordValid(txtPassword.Text) ? null : S.PasswordPolicy);

        var btnApplyRole = UIFactory.GhostButton(S.ApplyRolePermissions, 0, 0, 190, FormKit.ControlH);
        btnApplyRole.Click += (sender, args) => ApplyRolePreset();
        var roleRow = new FormKit.Row(this, FormKit.CardPad, flow.Y, FormKit.ControlH);
        roleRow.Add(btnApplyRole);
        flow.Gap(FormKit.ControlH + FormKit.RowGap);

        flow.Section(S.UserPermissions, contentWidth);
        int listWidth = (contentWidth - FormKit.ColGap) / 2;
        int listHeight = 170;
        int labelsTop = flow.Y;
        FormKit.Right(this, FormKit.Caption(S.UserPermissions), FormKit.CardPad, labelsTop);
        FormKit.Right(this, FormKit.Caption(S.DepartmentScope),
            FormKit.CardPad + listWidth + FormKit.ColGap, labelsTop);
        int listsTop = labelsTop + FormKit.CaptionH + FormKit.LabelGap;

        permissions = NewCheckList(listWidth, listHeight);
        foreach (AppPermission permission in AuthorizationService.AssignablePermissions)
            permissions.Items.Add(AuthorizationService.PermissionLabel(permission), false);
        FormKit.Right(this, permissions, FormKit.CardPad, listsTop, listWidth);

        departments = NewCheckList(listWidth, listHeight);
        departments.Items.Add(new DepartmentChoice("*"), false);
        try
        {
            foreach (Department department in EmployeeService.GetDepartments())
                departments.Items.Add(new DepartmentChoice(department.Name), false);
        }
        catch { }
        FormKit.Right(this, departments, FormKit.CardPad + listWidth + FormKit.ColGap,
            listsTop, listWidth);
        flow.Gap(FormKit.CaptionH + FormKit.LabelGap + listHeight + FormKit.RowGap);

        PopulateCurrentGrants();

        var btnAllPermissions = UIFactory.GhostButton(S.SelectAllPermissions, 0, 0, 150, FormKit.ControlH);
        btnAllPermissions.Click += (sender, args) => SetAllChecked(permissions, true);
        var btnNoPermissions = UIFactory.GhostButton(S.SelectNone, 0, 0, 100, FormKit.ControlH);
        btnNoPermissions.Click += (sender, args) => SetAllChecked(permissions, false);
        var btnAllDepartments = UIFactory.GhostButton(S.SelectAllDepartments, 0, 0, 160, FormKit.ControlH);
        btnAllDepartments.Click += (sender, args) => SetAllChecked(departments, true);
        var btnNoDepartments = UIFactory.GhostButton(S.SelectNone, 0, 0, 100, FormKit.ControlH);
        btnNoDepartments.Click += (sender, args) => SetAllChecked(departments, false);
        var grantsRow = new FormKit.Row(this, FormKit.CardPad, flow.Y, FormKit.ControlH);
        grantsRow.Add(btnAllPermissions);
        grantsRow.Add(btnNoPermissions);
        grantsRow.Add(btnAllDepartments);
        grantsRow.Add(btnNoDepartments);
        flow.Gap(FormKit.ControlH + FormKit.RowGap);

        lblInfo = flow.Line(S.UserManagementHint, ThemeManager.Small, ThemeManager.TextSecondary);
        btnSave = UIFactory.AccentButton(S.Save, 0, 0, 150, FormKit.ControlH);
        btnSave.Click += (sender, args) => Save();
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 110, FormKit.ControlH);
        btnCancel.Click += (sender, args) => { DialogResult = DialogResult.Cancel; Close(); };
        var actions = new FormKit.Row(this, FormKit.CardPad, flow.Y, FormKit.ControlH);
        actions.Add(btnSave);
        actions.Add(btnCancel);
        flow.Gap(FormKit.ControlH);

        bool protectedAccount = AuthorizationService.IsRoot(user)
            || string.Equals(user.Username, "admin", StringComparison.OrdinalIgnoreCase);
        btnSave.Enabled = !protectedAccount;
        if (protectedAccount)
        {
            lblInfo.Text = S.RootCannotEdit;
            lblInfo.ForeColor = ThemeManager.Danger;
        }

        int designH = Math.Max(640, flow.Y + FormKit.CardPad);
        ClientSize = new Size(designW, designH);
        ResponsiveDialog.Fit(this, designW, designH);
    }

    private static CheckedListBox NewCheckList(int width, int height) => new()
    {
        Size = new Size(width, height),
        BackColor = ThemeManager.BackInput,
        ForeColor = ThemeManager.TextPrimary,
        Font = ThemeManager.Small,
        RightToLeft = RightToLeft.Yes,
        CheckOnClick = true,
        BorderStyle = BorderStyle.None,
        IntegralHeight = false,
        ItemHeight = TextLayout.LineHeight(ThemeManager.Small) + 6,
    };

    private void PopulateCurrentGrants()
    {
        AppPermission current = AuthorizationService.ParsePermissions(user.Permissions);
        for (int index = 0; index < permissions.Items.Count; index++)
        {
            AppPermission permission = AuthorizationService.AssignablePermissions[index];
            permissions.SetItemChecked(index, (current & permission) == permission);
        }

        IReadOnlyCollection<string> scopes = AuthorizationService.GetDepartmentScopes(user);
        for (int index = 0; index < departments.Items.Count; index++)
        {
            var choice = (DepartmentChoice)departments.Items[index]!;
            departments.SetItemChecked(index, scopes.Contains(choice.Name, StringComparer.OrdinalIgnoreCase));
        }
    }

    private void ApplyRolePreset()
    {
        lblInfo.ForeColor = ThemeManager.TextSecondary;
        lblInfo.Text = S.UserManagementHint;
        FormKit.AnchorRight(this);
        SetAllChecked(permissions, false);
        if (cmbRole.SelectedIndex == 0)
        {
            SetAllChecked(permissions, true);
            return;
        }
        for (int index = 0; index < permissions.Items.Count; index++)
        {
            AppPermission permission = AuthorizationService.AssignablePermissions[index];
            if (permission is AppPermission.ViewDashboard or AppPermission.ViewEmployees)
                permissions.SetItemChecked(index, true);
        }
    }

    private static void SetAllChecked(CheckedListBox list, bool value)
    {
        for (int index = 0; index < list.Items.Count; index++) list.SetItemChecked(index, value);
    }

    private void Save()
    {
        if (AuthorizationService.IsRoot(user)
            || string.Equals(user.Username, "admin", StringComparison.OrdinalIgnoreCase))
        {
            ShowError(S.RootCannotEdit);
            return;
        }
        if (!AuthService.IsUsernameValid(txtUsername.Text) || string.IsNullOrWhiteSpace(txtFullName.Text))
        {
            ShowError(S.UserUpdateFailed);
            return;
        }
        if (txtPassword.Text.Length > 0 && !AuthService.IsPasswordValid(txtPassword.Text))
        {
            ShowError(S.PasswordPolicy);
            return;
        }

        AppPermission selectedPermissions = AppPermission.None;
        for (int index = 0; index < permissions.Items.Count; index++)
            if (permissions.GetItemChecked(index)) selectedPermissions |= AuthorizationService.AssignablePermissions[index];
        if (selectedPermissions == AppPermission.None)
        {
            ShowError(S.UserUpdateFailed);
            return;
        }
        string[] scopes = departments.CheckedItems.Cast<DepartmentChoice>()
            .Select(choice => choice.Name).ToArray();

        try
        {
            bool updated = AuthService.UpdateManagedUser(new ManagedUserUpdate
            {
                UserId = user.Id,
                Username = txtUsername.Text.Trim(),
                FullName = txtFullName.Text.Trim(),
                Password = txtPassword.Text,
                Role = cmbRole.SelectedIndex == 0 ? "Admin" : "User",
                Permissions = selectedPermissions,
                DepartmentScopes = scopes,
            });
            if (!updated)
            {
                ShowError(S.UserUpdateFailed);
                return;
            }
            Saved = true;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void ShowError(string message)
    {
        lblInfo.ForeColor = ThemeManager.Danger;
        lblInfo.Text = message;
        FormKit.AnchorRight(this);
    }
}
