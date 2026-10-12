using System.Runtime.InteropServices;
using System.Text;

namespace EmployeeManagement.Helpers;

/// <summary>
/// The app's text input: a flat black two-pixel frame and a placeholder that sits exactly
/// where the text it stands in for will appear.
/// <para>
/// The built-in <see cref="TextBox.PlaceholderText"/> is the OS cue banner: its colour is
/// whatever the system theme picked, it disappears the moment the box takes focus, and its
/// position is decided by the edit control rather than by this app's metrics — which is why
/// placeholders drifted away from the text baseline in the RTL forms. Drawing the hint here,
/// with <see cref="TextLayout"/> and the same insets the edit control uses for real text, makes
/// the two identical by construction.
/// </para>
/// <para>
/// The frame is painted too, so <see cref="BorderStyle"/> is <see cref="System.Windows.Forms.BorderStyle.None"/>
/// and the control looks like the hand-drawn combo next to it instead of carrying a sunken
/// 3D edge the flat theme does not have.
/// </para>
/// <para>
/// Painting happens after the native control has painted (WM_PAINT is forwarded first), which
/// is why the text, caret and IME composition stay untouched. Text insets are
/// <see cref="PadX"/> plus the two-pixel frame, applied through the same EM_SETMARGINS call the
/// rest of the app uses, so a click also puts the caret where the glyphs are.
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

    /// <summary>Padding between an input's own frame and its text, in pixels.</summary>
    public const int PadX = FormKit.InputPadX;

    private string _placeholder = "";
    private Color _placeholderColor = ThemeManager.TextSecondary;
    private bool _convertingDigits;

    /// <summary>
    /// Whether the placeholder is right-aligned rather than following the input's direction.
    /// <para>
    /// Defaults to true whatever the box's own direction is. The hint is interface text in
    /// Persian, sitting under a right-aligned Persian caption; it stays inset from the right
    /// frame by the shared input padding even in fields that contain LTR digits. The typed value
    /// keeps the box's own direction — that is what makes digits and codes readable — only the
    /// hint alignment follows this setting.
    /// </para>
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool PlaceholderOnRight { get; set; } = true;

    /// <summary>Hint shown while the box is empty. Shadows the OS cue banner.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public new string PlaceholderText
    {
        get => _placeholder;
        set { _placeholder = value ?? ""; InvalidateDecorations(); }
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color PlaceholderColor
    {
        get => _placeholderColor;
        set { _placeholderColor = value; InvalidateDecorations(); }
    }

    /// <summary>Frame colour. Defaults to the theme's black input border.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = ThemeManager.InputBorder;

    /// <summary>
    /// Converts typed and programmatic Latin/Arabic-Indic digits to Persian glyphs while keeping
    /// the rest of the value untouched. Turn this off only for technical values such as a path,
    /// connection string, username, or password.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UsePersianDigits { get; set; } = true;

    public ModernInput()
    {
        // A single-line TextBox is AutoSize by default, so the moment its handle exists the
        // control shrinks itself to the font's line box (26px for the theme font) and every
        // row built around a 36px box ends up with mismatched heights.
        AutoSize = false;
        BorderStyle = BorderStyle.None;
        BackColor = ThemeManager.BackInput;
        // All values start at the Persian reading edge. RightToLeft still controls bidi shaping;
        // TextAlign keeps LTR codes and usernames anchored to the same right inset.
        TextAlign = HorizontalAlignment.Right;
        UIFactory.SetTextMargins(this, PadX + FormKit.BorderWidth);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        BackColor = Enabled ? ThemeManager.BackInput : ThemeManager.BackSurface;
        ForeColor = Enabled ? ThemeManager.TextPrimary : ThemeManager.TextMuted;
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); InvalidateDecorations(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); InvalidateDecorations(); }

    protected override void OnTextChanged(EventArgs e)
    {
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
        // The two-pixel frame is not part of the text area. Nudge a click that lands on the
        // frame into the editable rectangle so the caret honours the same inside padding as the
        // text and placeholder.
        if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK)
        {
            long lp = m.LParam;
            int x = (short)(lp & 0xFFFF);
            if (x < FormKit.BorderWidth || x >= Width - FormKit.BorderWidth)
            {
                int contentX = Math.Clamp(x, FormKit.BorderWidth,
                    Math.Max(FormKit.BorderWidth, Width - FormKit.BorderWidth - 1));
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

    /// <summary>Paints the frame and, when the box is empty, the placeholder.</summary>
    private void PaintDecorations()
    {
        using var g = CreateGraphics();

        // Focus is communicated by the caret and selection; keeping the outline black makes
        // every input frame match the requested black-border language in both states.
        Color frame = !Enabled || ReadOnly ? ThemeManager.Border : BorderColor;
        FormKit.DrawFrame(g, frame, ClientRectangle);

        if (string.IsNullOrEmpty(_placeholder)) return;
        if (!string.IsNullOrEmpty(Text)) return;
        if (Composing) return; // an IME candidate window is open — its text is not ours to cover

        bool rtl = PlaceholderOnRight;
        int insetX = FormKit.BorderWidth + PadX;
        var area = new Rectangle(insetX, FormKit.BorderWidth,
            Math.Max(1, Width - insetX * 2), Math.Max(1, Height - FormKit.BorderWidth * 2));
        string placeholder = PersianDigits.ToPersian(_placeholder);

        if (Multiline)
        {
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis
                      | (rtl ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter
                      | TextFormatFlags.WordBreak;
            TextRenderer.DrawText(g, placeholder, Font, area, _placeholderColor, flags);
        }
        else
        {
            TextLayout.DrawCentered(g, placeholder, Font, _placeholderColor, area,
                rtl ? TextFormatFlags.Right : TextFormatFlags.Left);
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
