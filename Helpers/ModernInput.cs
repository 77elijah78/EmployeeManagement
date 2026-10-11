using System.Runtime.InteropServices;
using System.Text;

namespace EmployeeManagement.Helpers;

/// <summary>
/// The app's text input: a flat 1px frame, a focus ring, and a placeholder that sits exactly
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
/// <see cref="PadX"/> plus the 1px frame, applied through the same EM_SETMARGINS call the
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

    /// <summary>Padding between the frame and the text, in pixels.</summary>
    public const int PadX = FormKit.CellPadX;

    private string _placeholder = "";
    private Color _placeholderColor = ThemeManager.TextMuted;

    /// <summary>
    /// Whether the placeholder hugs the right edge of the box.
    /// <para>
    /// Defaults to true whatever the box's own direction is. The hint is interface text in
    /// Persian, sitting under a right-aligned Persian caption; in a box that holds LTR digits
    /// (a national code, a phone number) it used to follow the digits to the left edge, which
    /// left the hint visually detached from the caption above it. The typed value keeps the
    /// box's own direction — that is what makes digits and codes readable — only the hint moves.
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

    /// <summary>Frame colour. Defaults to the theme's input border; the focus ring replaces it.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = ThemeManager.InputBorder;

    public ModernInput()
    {
        // A single-line TextBox is AutoSize by default, so the moment its handle exists the
        // control shrinks itself to the font's line box (26px for the theme font) and every
        // row built around a 36px box ends up with mismatched heights.
        AutoSize = false;
        BorderStyle = BorderStyle.None;
        BackColor = ThemeManager.BackInput;
        UIFactory.SetTextMargins(this, PadX + 1);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        BackColor = Enabled ? ThemeManager.BackInput : ThemeManager.BackSurface;
        ForeColor = Enabled ? ThemeManager.TextPrimary : ThemeManager.TextMuted;
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); InvalidateDecorations(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); InvalidateDecorations(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); InvalidateDecorations(); }

    protected override void WndProc(ref Message m)
    {
        // The 1px frame is not part of the text area, so a click on it must not place the
        // caret one pixel outside the padding the text is drawn with.
        if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK)
        {
            long lp = m.LParam;
            int x = (int)(short)((lp >> 16) & 0xFFFF);
            int cx = RightToLeft == RightToLeft.Yes ? x + 1 : x - 1;
            if (cx < 0) cx = 0;
            m.LParam = (nint)((lp & 0xFFFF) | (long)(ushort)(short)cx << 16);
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

        Color frame = !Enabled ? ThemeManager.Border
                   : ReadOnly ? ThemeManager.Border
                   : Focused ? ThemeManager.Accent
                   : BorderColor;
        using (var pen = new Pen(frame)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

        if (string.IsNullOrEmpty(_placeholder)) return;
        if (!string.IsNullOrEmpty(Text)) return;
        if (Composing) return; // an IME candidate window is open — its text is not ours to cover

        bool rtl = PlaceholderOnRight || RightToLeft == RightToLeft.Yes;
        var area = new Rectangle(1 + PadX, 1, Math.Max(1, Width - (PadX + 1) * 2), Math.Max(1, Height - 2));

        if (Multiline)
        {
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis
                      | (rtl ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter
                      | TextFormatFlags.WordBreak;
            TextRenderer.DrawText(g, _placeholder, Font, area, _placeholderColor, flags);
        }
        else
        {
            TextLayout.DrawCentered(g, _placeholder, Font, _placeholderColor, area,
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
