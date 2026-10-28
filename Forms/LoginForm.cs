using EmployeeManagement.Data;
using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

public class LoginForm : Form
{
    // Typed as ModernInput rather than TextBox because the outlined host owns the frame while
    // its compact native child owns the text, cue banner and centred insertion caret. The proxy
    // properties below must therefore target ModernInput, not an unrelated full-height edit.
    private ModernInput txtUser = null!, txtPass = null!;
    private UIFactory.ModernComboBox cmbInstance = null!;
    private RoundedButton btnLogin = null!;
    private Label lblError = null!;

    public LoginForm()
    {
        Icon = AppBranding.LoadApplicationIcon();
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = $"{AppSettings.CompanyName} — {S.Login}";
        StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false; BackColor = ThemeManager.BackDark; DoubleBuffered = true;

        const int w = 320;
        const int margin = FormKit.PagePad;

        // Size the window BEFORE building its content. Everything below is placed from the
        // right edge of the client area, and a form that is still at its default width while
        // it is being built puts every control at x=0 — which is why the sign-in button used
        // to sit off the left edge of the dialog.
        int titleTop = FormKit.PagePad + 8;
        int titleH = TextLayout.LineHeight(ThemeManager.HeadingLarge) + 6 + TextLayout.LineHeight(ThemeManager.Small);
        int bodyTop = titleTop + titleH + FormKit.SectionGap;
        int fieldsH = FormKit.FieldH * 3 + FormKit.RowGap * 2;
        int errorH = TextLayout.LineHeight(ThemeManager.Small) * 4 + 6;
        int btnTop = bodyTop + fieldsH + TextLayout.LineHeight(ThemeManager.Tiny) * 2 + 4 + errorH + FormKit.SectionGap / 2;
        int footTop = btnTop + FormKit.ControlH + FormKit.SectionGap / 2;

        ClientSize = new Size(w + margin * 2, footTop + TextLayout.LineHeight(ThemeManager.Tiny) + FormKit.PagePad);

        // Title block, centred — the only things here that are not right-anchored.
        var t1 = UIFactory.ModernLabel(AppSettings.CompanyName, 0, titleTop, ThemeManager.HeadingLarge, ThemeManager.Accent);
        FormKit.Centered(this, t1);

        var t2 = UIFactory.ModernLabel(AppSettings.CompanyTagline, 0, t1.Bottom + 6, ThemeManager.Small, ThemeManager.TextMuted);
        FormKit.Centered(this, t2);

        // Fields, captioned and flush right, exactly like every other form in the app.
        var f = new Stack(this, margin, bodyTop);

        // Credentials still use LTR bidi shaping, but their text and hints share every other
        // field's right edge, vertical centre and own-frame inset.
        txtUser = f.Field(S.Username, UIFactory.ModernTextBox(0, 0, w, rtl: false, usePersianDigits: false), w);
        txtUser.PlaceholderText = S.PlaceholderUsername;
        txtPass = f.Field(S.Password, UIFactory.ModernTextBox(0, 0, w, isPassword: true, rtl: false, usePersianDigits: false), w);
        txtPass.PlaceholderText = S.PlaceholderPassword;

        // Server/instance picker: a drop-down of the usual instances that also accepts a
        // typed "host", "host\INSTANCE" or "host,port". The choice is persisted by
        // DatabaseHelper, so switching servers never needs a code change or a rebuild.
        cmbInstance = f.Field(S.ServerInstance, UIFactory.ModernCombo(0, 0, w), w);
        cmbInstance.DropDownStyle = ComboBoxStyle.DropDown;
        cmbInstance.RightToLeft = RightToLeft.No;
        cmbInstance.Items.AddRange(DatabaseHelper.KnownInstances.Cast<object>().ToArray());
        cmbInstance.Text = AppSettings.UseMockData ? "" : DatabaseHelper.ServerInstance;
        cmbInstance.Leave += (_, _) => ApplyInstance();
        var instanceHint = UIFactory.ModernLabel(S.ServerInstanceHint, 0, f.Y, ThemeManager.Tiny, ThemeManager.TextMuted);
        // Give the hint the field's width so it wraps inside the form instead of running
        // off the left edge (it is longer than the 320px field at Tiny size), and reserve
        // two lines for it so the error label below can never paint over its second line.
        instanceHint.MaximumSize = new Size(w, TextLayout.LineHeight(ThemeManager.Tiny) * 2 + 2);
        instanceHint.Size = new Size(w, TextLayout.LineHeight(ThemeManager.Tiny) * 2 + 2);
        FormKit.Right(this, instanceHint, margin, f.Y);
        f.Gap(TextLayout.LineHeight(ThemeManager.Tiny) * 2 + 4);

        lblError = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = ThemeManager.Danger, BackColor = Color.Transparent,
            MaximumSize = new Size(w, errorH),
        };
        FormKit.Right(this, lblError, margin, f.Y);
        f.Gap(errorH);

        btnLogin = UIFactory.AccentButton(S.SignIn, 0, 0, w, FormKit.ControlH);
        FormKit.Centered(this, btnLogin, btnTop);
        FormKit.WatchCenter(this, btnLogin);

        var lc = UIFactory.ModernLabel($"© {AppSettings.CopyrightYear} {AppSettings.CompanyName}", 0, footTop, ThemeManager.Tiny, ThemeManager.TextMuted);
        FormKit.Centered(this, lc);

        btnLogin.Click += BtnLogin_Click;
        txtPass.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) BtnLogin_Click(s, e); };
        txtUser.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) txtPass.Focus(); };

        if (!AppSettings.UseMockData) ReportConnectionProblem();
        if (AppSettings.UseMockData) { txtUser.Text = "admin"; txtPass.Text = "demo"; cmbInstance.Enabled = false; }
    }

    /// <summary>Applies the typed/selected instance (persisted) and re-checks reachability.</summary>
    private void ApplyInstance()
    {
        if (AppSettings.UseMockData) return;
        string instance = cmbInstance.Text.Trim();
        if (instance.Length == 0 || string.Equals(instance, DatabaseHelper.ServerInstance, StringComparison.OrdinalIgnoreCase)) return;
        DatabaseHelper.SetServerInstance(instance);
        ReportConnectionProblem();
    }

    private void ReportConnectionProblem()
    {
        var err = DatabaseHelper.TestConnection();
        if (err != null) { lblError.Text = S.LabelValue(S.ConnectionError, err); return; }
        // Connecting is not enough: a database built with old scripts can accept logins and
        // then fail on every INSERT with "Invalid column name". Name the missing pieces here
        // instead of letting the first data-entry attempt fail mysteriously.
        var missing = DatabaseHelper.GetMissingSchemaObjects();
        lblError.Text = missing.Count > 0 ? S.LabelValue(S.SchemaIncomplete, string.Join("، ", missing.Take(4))) : "";
    }

    private void BtnLogin_Click(object? sender, EventArgs e)
    {
        ApplyInstance();
        lblError.Text = "";
        if (string.IsNullOrWhiteSpace(txtUser.Text) || string.IsNullOrWhiteSpace(txtPass.Text)) { lblError.Text = S.EnterUsernamePass; return; }
        try
        {
            var user = AuthService.Login(txtUser.Text.Trim(), txtPass.Text);
            if (user is null) { lblError.Text = S.InvalidCredentials; txtPass.Clear(); txtPass.Focus(); return; }
            Hide(); var m = new MainForm(); m.FormClosed += (_, _) => Close(); m.Show();
        }
        catch (Exception ex) { lblError.Text = S.LabelValue(S.ConnectionError, ex.Message); }
    }
}
