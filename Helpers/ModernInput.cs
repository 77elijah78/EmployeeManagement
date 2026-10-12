using System.Runtime.InteropServices;
using System.Text;

namespace EmployeeManagement.Helpers;

/// <summary>
/// The app's outlined text input.
/// <para>
/// A stock WinForms edit control has no reliable vertical-alignment setting. This control uses
/// the native edit surface in multiline mode, limits it to one logical line, and gives that
/// surface an explicit rectangle whose line box — including the insertion caret — is centred
/// inside the field. The native control still owns selection, IME composition and accessibility;
/// only its geometry and outline are app-owned.
/// </para>
/// <para>
/// The built-in <see cref="TextBox.PlaceholderText"/> is an OS cue banner whose position is
/// not tied to the edit rectangle. The replacement below is drawn with the exact same inside
/// bounds as the typed value, so empty and filled fields have one consistent centre line.
/// </para>
/// </summary>
public class ModernInput : TextBox
{
    private const int WM_PAINT = 0x000F;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONDBLCLK = 0x0203;

    private const uint GCS_COMPSTR = 0x0000;

    [DllImport("imm32.dll")] private static extern nint ImmGetContext(nint hWnd);
    [DllImport("imm32.dll", CharSet = CharSet.Unicode, EntryPoint = "ImmGetCompositionStringW")]
    private static extern int ImmGetCompositionString(nint hIMC, uint index, StringBuilder buf, int len);
    [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(nint hWnd, nint hIMC);

    /// <summary>Padding between an input's own outline and its text, in pixels.</summary>
    public const int PadX = FormKit.InputPadX;

    private string _placeholder = "";
    private Color _placeholderColor = ThemeManager.TextSecondary;
    private bool _convertingDigits;
    private bool _useSingleLineLayout = true;
    private TextBox? _passwordEditor;

    /// <summary>
    /// True while either this native editor or its password-only child editor owns the keyboard
    /// focus. A password needs a real single-line Windows edit to keep its masking secure, so it
    /// is hosted in a smaller centred child surface instead of inheriting the outer edit's tall
    /// single-line metrics.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool IsEditorFocused => Focused || (_passwordEditor?.Focused ?? false);

    /// <summary>
    /// Returns the actual editable value. Ordinary fields use this edit control directly;
    /// password fields forward it to the compact child edit that is vertically centred inside
    /// this outlined host.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => _passwordEditor?.Text ?? base.Text;
        set
        {
            if (_passwordEditor is { } editor)
            {
                string next = value ?? string.Empty;
                if (!string.Equals(editor.Text, next, StringComparison.Ordinal)) editor.Text = next;
                return;
            }
            base.Text = value;
        }
    }

    /// <summary>
    /// Keeps this edit control to one logical line centred with its insertion caret. It is true
    /// for ordinary fields and search boxes. Set it to false for a genuine multi-line editor such as an
    /// order description; that editor keeps the same outline and side inset but starts at the
    /// top of its own text rectangle.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UseSingleLineLayout
    {
        get => _useSingleLineLayout;
        set
        {
            if (_useSingleLineLayout == value) return;
            _useSingleLineLayout = value;
            if (value)
            {
                // EM_SETRECT works on a multiline native edit. It is still one logical line:
                // wrapping, scroll bars and Enter are all disabled below.
                Multiline = true;
                WordWrap = false;
                ScrollBars = System.Windows.Forms.ScrollBars.None;
                AcceptsReturn = false;
            }
            UIFactory.RefreshTextMargins(this);
            InvalidateDecorations();
        }
    }

    /// <summary>
    /// Whether the placeholder is anchored to the right edge instead of sharing the centred
    /// field alignment. The default is false: a hint and a typed value occupy the same visual
    /// centre, as in the outlined-field reference.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool PlaceholderOnRight { get; set; }

    /// <summary>Hint shown while the box is empty. Shadows the OS cue banner.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public new string PlaceholderText
    {
        get => _placeholder;
        set
        {
            _placeholder = value ?? "";
            // The password editor is a separate, compact native surface so its cue banner must
            // be assigned there rather than painted behind an opaque child window.
            if (_passwordEditor is not null) _passwordEditor.PlaceholderText = _placeholder;
            InvalidateDecorations();
        }
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color PlaceholderColor
    {
        get => _placeholderColor;
        set { _placeholderColor = value; InvalidateDecorations(); }
    }

    /// <summary>Unfocused outline colour. Defaults to the theme's soft violet input border.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = ThemeManager.InputBorder;

    /// <summary>Focused outline colour, matching the violet outlined-field cue.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color FocusBorderColor { get; set; } = ThemeManager.InputFocusBorder;

    /// <summary>
    /// Converts typed and programmatic Latin/Arabic-Indic digits to Persian glyphs while keeping
    /// the rest of the value untouched. Turn this off only for technical values such as a path,
    /// connection string, username, or password.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UsePersianDigits { get; set; } = true;

    /// <summary>
    /// Switches this field to a composed password editor. Windows documents password masking as
    /// a single-line-only feature, whereas the normal ModernInput uses a multiline edit solely
    /// to control its vertical formatting rectangle. A tight single-line child keeps the native
    /// mask secure and is physically centred inside the outlined host, so its caret cannot
    /// touch the host's upper frame.
    /// </summary>
    public void EnablePasswordMasking()
    {
        if (_passwordEditor is not null) return;

        string existingText = base.Text;
        base.Text = string.Empty;
        UsePersianDigits = false;
        // The outer native edit is now only a themed host; the child below owns text, selection,
        // keyboard input and the native password mask.
        ReadOnly = true;

        var editor = new TextBox
        {
            AutoSize = false,
            BorderStyle = BorderStyle.None,
            BackColor = BackColor,
            ForeColor = ForeColor,
            Font = Font,
            RightToLeft = RightToLeft,
            TextAlign = TextAlign,
            Multiline = false,
            WordWrap = false,
            UseSystemPasswordChar = true,
            PlaceholderText = _placeholder,
            // The outer ModernInput remains the tab stop and immediately redirects focus here,
            // so this internal child cannot create a second stop in the login sequence.
            TabStop = false,
        };
        editor.TextChanged += PasswordEditorTextChanged;
        editor.GotFocus += PasswordEditorGotFocus;
        editor.LostFocus += PasswordEditorLostFocus;
        editor.KeyDown += PasswordEditorKeyDown;
        editor.KeyPress += PasswordEditorKeyPress;
        // A single-line edit can reassert its preferred height when its HWND is created.
        // Reapply our measured bounds afterwards so the caret remains centred at every DPI.
        editor.HandleCreated += (s, e) => LayoutPasswordEditor();

        _passwordEditor = editor;
        Controls.Add(editor);
        if (!string.IsNullOrEmpty(existingText)) editor.Text = existingText;
        LayoutPasswordEditor();
    }

    public ModernInput()
    {
        // TextBox otherwise resizes itself to the font's line box as soon as its handle exists.
        AutoSize = false;
        BorderStyle = BorderStyle.None;
        BackColor = ThemeManager.BackInput;

        // A multiline native edit is required for a controllable formatting rectangle. The
        // public surface remains a normal one-line field unless a caller deliberately changes
        // UseSingleLineLayout for a long-form editor.
        Multiline = true;
        WordWrap = false;
        ScrollBars = System.Windows.Forms.ScrollBars.None;
        AcceptsReturn = false;

        // Centre in both axes inside the field itself. Side margins remain symmetric so typing,
        // hit-testing and the custom placeholder all use the same interior rectangle.
        TextAlign = HorizontalAlignment.Center;
        UIFactory.SetTextMargins(this, PadX + FormKit.BorderInset);
    }

    private void PasswordEditorTextChanged(object? sender, EventArgs e)
    {
        // Raise the outer field's normal event too: consumers continue to interact with a
        // ModernInput rather than learning that its password surface happens to be composed.
        OnTextChanged(EventArgs.Empty);
    }

    private void PasswordEditorGotFocus(object? sender, EventArgs e) => OnGotFocus(EventArgs.Empty);
    private void PasswordEditorLostFocus(object? sender, EventArgs e) => OnLostFocus(EventArgs.Empty);
    private void PasswordEditorKeyDown(object? sender, KeyEventArgs e) => OnKeyDown(e);
    private void PasswordEditorKeyPress(object? sender, KeyPressEventArgs e) => OnKeyPress(e);

    /// <summary>Centres the compact native password edit in the larger outlined host.</summary>
    private void LayoutPasswordEditor()
    {
        if (_passwordEditor is not { } editor) return;

        int insetX = FormKit.BorderInset + PadX;
        int availableHeight = Math.Max(1, ClientSize.Height - FormKit.BorderInset * 2);
        int preferredHeight = TextLayout.LineHeight(Font) + 4;
        int editorHeight = Math.Clamp(preferredHeight, 1, availableHeight);
        int top = Math.Max(FormKit.BorderInset, (ClientSize.Height - editorHeight) / 2);
        editor.Bounds = new Rectangle(insetX, top,
            Math.Max(1, ClientSize.Width - insetX * 2), editorHeight);
        editor.BringToFront();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        BackColor = Enabled ? ThemeManager.BackInput : ThemeManager.BackSurface;
        ForeColor = Enabled ? ThemeManager.TextPrimary : ThemeManager.TextMuted;
        if (_passwordEditor is { } editor)
        {
            editor.Enabled = Enabled;
            editor.BackColor = BackColor;
            editor.ForeColor = ForeColor;
        }
        InvalidateDecorations();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutPasswordEditor();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (_passwordEditor is { } editor) editor.Font = Font;
        LayoutPasswordEditor();
    }

    protected override void OnForeColorChanged(EventArgs e)
    {
        base.OnForeColorChanged(e);
        if (_passwordEditor is { } editor) editor.ForeColor = ForeColor;
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        if (_passwordEditor is { } editor) editor.BackColor = BackColor;
    }

    protected override void OnRightToLeftChanged(EventArgs e)
    {
        base.OnRightToLeftChanged(e);
        if (_passwordEditor is { } editor) editor.RightToLeft = RightToLeft;
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        if (_passwordEditor is { } editor && !editor.Focused) editor.Focus();
        InvalidateDecorations();
    }

    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); InvalidateDecorations(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        // A click in the outlined margin (rather than directly on the compact child) still
        // belongs to the password field and should give its real masked editor keyboard focus.
        if (_passwordEditor is { } editor && !editor.Focused) editor.Focus();
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // Raise KeyDown first: existing forms use Enter on a login/password field to submit.
        base.OnKeyDown(e);
        if (UseSingleLineLayout && e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
        }
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        if (UseSingleLineLayout && (e.KeyChar == '\r' || e.KeyChar == '\n'))
        {
            e.Handled = true;
            return;
        }
        base.OnKeyPress(e);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        if (_passwordEditor is not null)
        {
            // The child owns text in password mode. It already masks its glyphs natively, so do
            // not run the display-digit conversion or touch the outer edit's empty text buffer.
            base.OnTextChanged(e);
            InvalidateDecorations();
            return;
        }

        // A native edit control draws its real value itself, so digit localisation has to happen
        // before it paints — unlike labels, where TextLayout can translate during drawing. The
        // conversion is one-to-one, which means the saved selection/caret position stays valid.
        if (UsePersianDigits && !UseSystemPasswordChar && !_convertingDigits)
        {
            string persian = PersianDigits.ToPersian(Text);
            if (!string.Equals(persian, Text, StringComparison.Ordinal))
            {
                int start = IsHandleCreated ? SelectionStart : TextLength;
                int length = IsHandleCreated ? SelectionLength : 0;
                _convertingDigits = true;
                try
                {
                    Text = persian;
                    if (IsHandleCreated)
                    {
                        SelectionStart = Math.Min(start, TextLength);
                        SelectionLength = Math.Min(length, TextLength - SelectionStart);
                    }
                }
                finally { _convertingDigits = false; }
                return; // The nested TextChanged completed the public event and repaint.
            }
        }

        base.OnTextChanged(e);
        InvalidateDecorations();
    }

    protected override void WndProc(ref Message m)
    {
        // The 1.5px outline is not part of the editable rectangle. Nudge a click that lands in
        // its rounded edge into the usable interior so caret placement honours the same padding
        // that the text and placeholder use.
        if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK)
        {
            long lp = m.LParam;
            int x = (short)(lp & 0xFFFF);
            int frame = FormKit.BorderInset;
            if (x < frame || x >= Width - frame)
            {
                int contentX = Math.Clamp(x, frame, Math.Max(frame, Width - frame - 1));
                m.LParam = (nint)((lp & ~0xFFFFL) | (ushort)(short)contentX);
            }
        }

        base.WndProc(ref m);

        if (m.Msg == WM_PAINT) PaintDecorations();
    }

    private void InvalidateDecorations()
    {
        if (IsHandleCreated) Invalidate();
    }

    /// <summary>Paints the 1.5px rounded outline and, when empty, the centred placeholder.</summary>
    private void PaintDecorations()
    {
        using var g = CreateGraphics();

        bool visualReadOnly = ReadOnly && _passwordEditor is null;
        Color frame = !Enabled || visualReadOnly
            ? ThemeManager.Border
            : IsEditorFocused ? FocusBorderColor : BorderColor;
        FormKit.DrawInputFrame(g, frame, ClientRectangle);

        // The child password editor owns its own cue banner and text surface. Drawing a parent
        // hint behind that opaque native child would only make its baseline disagree with the
        // secure editor's deliberately centred caret.
        if (_passwordEditor is not null) return;
        if (string.IsNullOrEmpty(_placeholder)) return;
        if (!string.IsNullOrEmpty(Text)) return;
        if (Composing) return; // an IME candidate window is open — its text is not ours to cover

        int insetX = FormKit.BorderInset + PadX;
        var area = new Rectangle(insetX, FormKit.BorderInset,
            Math.Max(1, Width - insetX * 2), Math.Max(1, Height - FormKit.BorderInset * 2));
        string placeholder = PersianDigits.ToPersian(_placeholder);

        if (!UseSingleLineLayout)
        {
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis
                      | (PlaceholderOnRight ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter)
                      | TextFormatFlags.WordBreak;
            TextRenderer.DrawText(g, placeholder, Font, area, _placeholderColor, flags);
        }
        else
        {
            // Use the very same native-line top as EM_SETRECT. TextLayout applies an optical
            // ink lift for labels, but applying that lift here would put an empty hint above the
            // insertion caret that replaces it once the user starts typing.
            int lineTop = UIFactory.CenteredInputTextTop(this);
            int lineHeight = Math.Max(1, TextLayout.LineHeight(Font));
            var lineArea = new Rectangle(insetX, lineTop, Math.Max(1, Width - insetX * 2),
                Math.Max(1, Math.Min(lineHeight, Height - lineTop - FormKit.BorderInset)));
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis
                      | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                      | (PlaceholderOnRight ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, placeholder, Font, lineArea, _placeholderColor, flags);
        }
    }

    /// <summary>True while an IME composition string is being edited in this control.</summary>
    private bool Composing
    {
        get
        {
            nint h = Handle;
            if (h == 0) return false;
            nint ctx = ImmGetContext(h);
            if (ctx == 0) return false;
            try { return ImmGetCompositionString(ctx, GCS_COMPSTR, new StringBuilder(32), 32) > 0; }
            finally { ImmReleaseContext(h, ctx); }
        }
    }
}
