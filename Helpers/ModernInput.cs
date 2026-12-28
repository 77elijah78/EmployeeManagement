namespace EmployeeManagement.Helpers;

/// <summary>
/// A real outlined input surface with a compact native editor placed inside it.
/// <para>
/// WinForms' stock <see cref="TextBox"/> owns both the outer control height and its caret
/// metrics. For B Yekan this makes a tall, borderless edit paint its insertion caret close to
/// the top edge; <c>EM_SETRECT</c> is not a reliable remedy, and is ignored by a secure
/// single-line password edit. This control separates those responsibilities: the outer surface
/// paints the 1.5px outlined field, while the real Windows edit is given only a tight line-height
/// rectangle that is physically centred inside it. The caret, selection, IME and password mask
/// remain native, but their visual position is no longer dictated by the field's full height.
/// </para>
/// </summary>
public class ModernInput : UserControl
{
    /// <summary>Padding between an input's own outline and its editable content, in pixels.</summary>
    public const int PadX = FormKit.InputPadX;

    private const int MultiLineTopPad = 6;

    private readonly TextBox _editor;
    private string _placeholder = "";
    private Color _placeholderColor = ThemeManager.TextSecondary;
    private bool _convertingDigits;
    private bool _useSingleLineLayout = true;
    private bool _usePersianDigits = true;
    private bool _readOnly;
    // Keep the app-facing alignment physical. WinForms otherwise treats Left/Right as
    // logical Near/Far and reverses the native EDIT style when RightToLeft is Yes.
    private HorizontalAlignment _textAlign = HorizontalAlignment.Center;

    /// <summary>True while the native child editor owns the keyboard focus.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool IsEditorFocused => _editor.Focused;

    /// <summary>Returns or changes the value in the actual native edit control.</summary>
    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => _editor.Text;
        set
        {
            string next = value ?? string.Empty;
            if (!string.Equals(_editor.Text, next, StringComparison.Ordinal)) _editor.Text = next;
        }
    }

    /// <summary>
    /// True for normal fields and search boxes. Their compact native edit is centred vertically.
    /// Set false for a genuine multi-line editor; it then fills the input interior from the top.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UseSingleLineLayout
    {
        get => _useSingleLineLayout;
        set
        {
            if (_useSingleLineLayout == value) return;
            _useSingleLineLayout = value;
            _editor.Multiline = !value;
            if (value)
            {
                _editor.WordWrap = false;
                _editor.ScrollBars = System.Windows.Forms.ScrollBars.None;
            }
            LayoutEditor();
        }
    }

    /// <summary>Whether the native child is a genuine multi-line editor.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Multiline
    {
        get => _editor.Multiline;
        set
        {
            if (_editor.Multiline == value) return;
            _editor.Multiline = value;
            _useSingleLineLayout = !value;
            LayoutEditor();
        }
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool WordWrap
    {
        get => _editor.WordWrap;
        set => _editor.WordWrap = value;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public ScrollBars ScrollBars
    {
        get => _editor.ScrollBars;
        set => _editor.ScrollBars = value;
    }

    /// <summary>
    /// Physical horizontal placement inside the input's own editable rectangle. In particular,
    /// <see cref="HorizontalAlignment.Right"/> always paints at the visible right edge, even
    /// when the editor uses RTL shaping.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public HorizontalAlignment TextAlign
    {
        get => _textAlign;
        set
        {
            if (_textAlign == value) return;
            if (value is not HorizontalAlignment.Left and not HorizontalAlignment.Center and not HorizontalAlignment.Right)
                throw new System.ComponentModel.InvalidEnumArgumentException(nameof(value), (int)value, typeof(HorizontalAlignment));

            // Store first: setting TextBox.TextAlign can recreate its HWND synchronously, and
            // that recreation re-applies the requested physical alignment below.
            _textAlign = value;
            _editor.TextAlign = NativeTextAlignment(value);
        }
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int MaxLength
    {
        get => _editor.MaxLength;
        set => _editor.MaxLength = Math.Max(0, value);
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectionStart
    {
        get => _editor.SelectionStart;
        set => _editor.SelectionStart = Math.Clamp(value, 0, _editor.TextLength);
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectionLength
    {
        get => _editor.SelectionLength;
        set => _editor.SelectionLength = Math.Clamp(value, 0, _editor.TextLength - _editor.SelectionStart);
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string SelectedText
    {
        get => _editor.SelectedText;
        set => _editor.SelectedText = value ?? string.Empty;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int TextLength => _editor.TextLength;

    /// <summary>
    /// Retained for compatibility with the earlier input API. The app now centres hints with the
    /// same <see cref="TextAlign"/> as real text, which is the requested default.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool PlaceholderOnRight { get; set; }

    /// <summary>Hint shown by the native editor while its value is empty.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string PlaceholderText
    {
        get => _placeholder;
        set
        {
            _placeholder = value ?? "";
            ApplyPlaceholderText();
            Invalidate();
        }
    }

    /// <summary>
    /// The requested hint colour. Windows' native cue banner does not expose a colour hook, so
    /// this is retained as a theme-facing property while the OS draws the appropriately muted
    /// placeholder in the compact native editor.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color PlaceholderColor
    {
        get => _placeholderColor;
        set { _placeholderColor = value; Invalidate(); }
    }

    /// <summary>Unfocused outline colour. Defaults to the theme's formal slate-blue input border.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = ThemeManager.InputBorder;

    /// <summary>Focused outline colour, matching the formal navy outlined-field cue.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color FocusBorderColor { get; set; } = ThemeManager.InputFocusBorder;

    /// <summary>
    /// Live-validation state: while true the frame is drawn in the danger colour
    /// (focused or not) so the user sees the problem <em>inside the field they are
    /// typing in</em>, instead of only after pressing Save. Set by
    /// <see cref="LiveValidation"/>; never set directly by forms.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool HasError
    {
        get => _hasError;
        set
        {
            if (_hasError == value) return;
            _hasError = value;
            if (!value) _errorText = string.Empty;
            LayoutEditor();
            Invalidate();
        }
    }

    private bool _hasError;
    private string _errorText = string.Empty;

    /// <summary>
    /// The validation message drawn inside the input's own frame. Keeping this text in the
    /// control (rather than only in a label below it) makes the feedback visible at the point
    /// where the user is typing, including in compact dialogs.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string ErrorText
    {
        get => _errorText;
        set
        {
            string next = value ?? string.Empty;
            if (string.Equals(_errorText, next, StringComparison.Ordinal)) return;
            _errorText = next;
            _hasError = next.Length > 0;
            LayoutEditor();
            Invalidate();
        }
    }

    /// <summary>
    /// Converts typed and programmatic Latin/Arabic-Indic digits to Persian glyphs while keeping
    /// the rest of the value untouched. Turn this off only for technical values such as a path,
    /// connection string, username, or password.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UsePersianDigits
    {
        get => _usePersianDigits;
        set
        {
            if (_usePersianDigits == value) return;
            _usePersianDigits = value;
            ApplyPlaceholderText();
        }
    }

    /// <summary>Whether the native editor draws password bullets instead of its value.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UseSystemPasswordChar
    {
        get => _editor.UseSystemPasswordChar;
        set
        {
            _editor.UseSystemPasswordChar = value;
            if (value) UsePersianDigits = false;
        }
    }

    /// <summary>Whether the native editor can be changed by the user.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool ReadOnly
    {
        get => _readOnly;
        set
        {
            if (_readOnly == value) return;
            _readOnly = value;
            _editor.ReadOnly = value;
            Invalidate();
        }
    }

    public ModernInput()
    {
        AutoSize = false;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);

        // Assign the child before changing inherited colours: those changes synchronise to the
        // editor in the overridden colour handlers below.
        _editor = new TextBox
        {
            AutoSize = false,
            BorderStyle = BorderStyle.None,
            Multiline = false,
            WordWrap = false,
            ScrollBars = System.Windows.Forms.ScrollBars.None,
            TextAlign = HorizontalAlignment.Center,
            TabStop = false,
        };

        BackColor = ThemeManager.BackInput;
        ForeColor = ThemeManager.TextPrimary;
        _editor.Font = Font;
        _editor.RightToLeft = RightToLeft;
        TabStop = true;

        _editor.TextChanged += EditorTextChanged;
        _editor.GotFocus += EditorGotFocus;
        _editor.LostFocus += EditorLostFocus;
        _editor.Leave += EditorLeave;
        _editor.KeyDown += EditorKeyDown;
        _editor.KeyPress += EditorKeyPress;
        _editor.HandleCreated += (s, e) =>
        {
            // TextBox recreates its HWND for some formatting changes; restore the physical
            // alignment mapping after each recreation before applying its bounds.
            ApplyTextAlignment();
            LayoutEditor();
        };
        Controls.Add(_editor);
        LayoutEditor();
    }

    private HorizontalAlignment NativeTextAlignment(HorizontalAlignment requested)
        => RightToLeft == RightToLeft.Yes
            ? requested switch
            {
                HorizontalAlignment.Left => HorizontalAlignment.Right,
                HorizontalAlignment.Right => HorizontalAlignment.Left,
                _ => HorizontalAlignment.Center,
            }
            : requested;

    private void ApplyTextAlignment()
    {
        if (_editor is null) return;
        _editor.TextAlign = NativeTextAlignment(_textAlign);
    }

    /// <summary>Enables secure, native password masking without losing centred caret geometry.</summary>
    public void EnablePasswordMasking()
    {
        UsePersianDigits = false;
        UseSystemPasswordChar = true;
    }

    /// <summary>Clears the actual editable value.</summary>
    public void Clear() => Text = string.Empty;

    /// <summary>Focuses the compact native editor instead of the decorative outlined host.</summary>
    public new bool Focus() => _editor.Focus();

    /// <summary>Appends text to the real native editor.</summary>
    public void AppendText(string? text) => _editor.AppendText(text);

    private void ApplyPlaceholderText()
    {
        if (_editor is null) return;
        _editor.PlaceholderText = _usePersianDigits
            ? PersianDigits.ToPersian(_placeholder)
            : _placeholder;
    }

    private void EditorTextChanged(object? sender, EventArgs e)
    {
        if (UsePersianDigits && !_editor.UseSystemPasswordChar && !_convertingDigits)
        {
            string persian = PersianDigits.ToPersian(_editor.Text);
            if (!string.Equals(persian, _editor.Text, StringComparison.Ordinal))
            {
                int start = _editor.SelectionStart;
                int length = _editor.SelectionLength;
                _convertingDigits = true;
                try
                {
                    _editor.Text = persian;
                    _editor.SelectionStart = Math.Min(start, _editor.TextLength);
                    _editor.SelectionLength = Math.Min(length, _editor.TextLength - _editor.SelectionStart);
                }
                finally { _convertingDigits = false; }
                return; // The nested event publishes the converted value once.
            }
        }

        OnTextChanged(EventArgs.Empty);
        Invalidate();
    }

    private void EditorGotFocus(object? sender, EventArgs e)
    {
        // Bubble focus to consumers such as the floating-caption helper.
        OnGotFocus(EventArgs.Empty);
        Invalidate();
    }

    private void EditorLostFocus(object? sender, EventArgs e)
    {
        OnLostFocus(EventArgs.Empty);
        Invalidate();
    }

    private void EditorLeave(object? sender, EventArgs e) => OnLeave(EventArgs.Empty);
    private void EditorKeyDown(object? sender, KeyEventArgs e) => OnKeyDown(e);
    private void EditorKeyPress(object? sender, KeyPressEventArgs e) => OnKeyPress(e);

    /// <summary>
    /// Gives the real native editor a tight rectangle around one line, then centres that
    /// rectangle in the outer input. It is the physical separation that keeps the caret clear
    /// of the outlined frame at every focus state.
    /// </summary>
    private void LayoutEditor()
    {
        // A base Control constructor may raise a layout-related virtual callback before this
        // derived constructor has created its editor. There is nothing to lay out yet.
        if (_editor is null) return;

        int insetX = FormKit.BorderInset + PadX;
        int width = Math.Max(1, ClientSize.Width - insetX * 2);

        // Reserve a real line inside the frame for ErrorText. The native editor never paints
        // over that line, so the message is visible even though the editor is a child control.
        int errorHeight = string.IsNullOrEmpty(_errorText)
            ? 0
            : Math.Min(FormKit.CaptionH, Math.Max(1, ClientSize.Height - FormKit.BorderInset * 2 - 1));
        int contentBottom = Math.Max(FormKit.BorderInset,
            ClientSize.Height - FormKit.BorderInset - errorHeight);

        if (!_useSingleLineLayout || _editor.Multiline)
        {
            int top = Math.Min(Math.Max(FormKit.BorderInset + MultiLineTopPad, FormKit.BorderInset),
                Math.Max(FormKit.BorderInset, contentBottom - 1));
            _editor.Bounds = new Rectangle(insetX, top, width,
                Math.Max(1, contentBottom - top));
            return;
        }

        int availableHeight = Math.Max(1, contentBottom - FormKit.BorderInset);
        // Use the native edit's own preferred one-line height, not a generic font measurement.
        // That keeps its internal text/caret metrics at the height Windows actually centres.
        int preferredHeight = Math.Max(1, _editor.PreferredHeight);
        int height = Math.Min(preferredHeight, availableHeight);
        int y = FormKit.BorderInset + Math.Max(0, (availableHeight - height) / 2);
        _editor.Bounds = new Rectangle(insetX, y, width, height);
        _editor.BringToFront();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var background = new SolidBrush(Enabled ? BackColor : ThemeManager.BackSurface))
            e.Graphics.FillRectangle(background, ClientRectangle);

        Color frame = HasError
            ? ThemeManager.Danger
            : !Enabled || ReadOnly
                ? ThemeManager.Border
                : IsEditorFocused ? FocusBorderColor : BorderColor;
        FormKit.DrawInputFrame(e.Graphics, frame, ClientRectangle);

        if (!string.IsNullOrEmpty(_errorText))
        {
            int errorHeight = Math.Min(FormKit.CaptionH,
                Math.Max(1, ClientSize.Height - FormKit.BorderInset * 2 - 1));
            var errorBounds = new Rectangle(
                FormKit.BorderInset + PadX,
                ClientSize.Height - FormKit.BorderInset - errorHeight,
                Math.Max(1, ClientSize.Width - (FormKit.BorderInset + PadX) * 2),
                errorHeight);
            TextRenderer.DrawText(
                e.Graphics, _errorText, ThemeManager.Tiny, errorBounds, ThemeManager.Danger,
                TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix | TextFormatFlags.RightToLeft);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutEditor();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (_editor is null) return;
        _editor.Font = Font;
        LayoutEditor();
    }

    protected override void OnForeColorChanged(EventArgs e)
    {
        base.OnForeColorChanged(e);
        if (_editor is null) return;
        _editor.ForeColor = ForeColor;
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        if (_editor is null) return;
        _editor.BackColor = BackColor;
        Invalidate();
    }

    protected override void OnRightToLeftChanged(EventArgs e)
    {
        base.OnRightToLeftChanged(e);
        if (_editor is null) return;
        _editor.RightToLeft = RightToLeft;
        ApplyTextAlignment();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        if (_editor is null) return;
        _editor.Enabled = Enabled;
        _editor.BackColor = Enabled ? BackColor : ThemeManager.BackSurface;
        _editor.ForeColor = Enabled ? ForeColor : ThemeManager.TextMuted;
        Invalidate();
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        if (!_editor.Focused) _editor.Focus();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (!_editor.Focused) _editor.Focus();
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // Existing forms use Enter on login fields to advance/submit rather than insert text.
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
}
