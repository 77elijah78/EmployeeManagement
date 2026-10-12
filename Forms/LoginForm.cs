using EmployeeManagement.Data;
using EmployeeManagement.Helpers;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

public class LoginForm : Form
{
    // Typed as ModernInput, not TextBox: the placeholder these boxes show is the one the
    // control paints itself (PlaceholderText / PlaceholderOnRight), not the OS cue banner,
    // and it only lines up with the typed text because ModernInput draws it with the app's
    // own metrics. Declared as TextBox the assignments below resolve to the base class's
    // members — PlaceholderOnRight does not exist there, and PlaceholderText would set the
    // OS banner the custom painting is meant to replace.
    private ModernInput txtUser = null!, txtPass = null!;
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
        int fieldsH = FormKit.FieldH * 2 + FormKit.RowGap;
        int errorH = FormKit.CaptionH * 2 + 4;
        int btnTop = bodyTop + fieldsH + errorH + FormKit.SectionGap / 2;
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

        if (!AppSettings.UseMockData) { var err = DatabaseHelper.TestConnection(); if (err != null) lblError.Text = S.LabelValue(S.ConnectionError, err); }
        if (AppSettings.UseMockData) { txtUser.Text = "admin"; txtPass.Text = "demo"; }
    }

    private void BtnLogin_Click(object? sender, EventArgs e)
    {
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
