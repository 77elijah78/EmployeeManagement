using System.ComponentModel;

namespace EmployeeManagement.Helpers;

/// <summary>
/// Label with predictable bounds and optically centred text.
/// <para>
/// A stock WinForms <see cref="Label"/> with <c>AutoSize</c> sizes itself from the
/// font line box but paints the glyphs against the top of that box, and with
/// <c>AutoSize = false</c> the position is left to the caller's <c>TextAlign</c>
/// maths. Either way the text drifts off the vertical centre, which is what makes
/// stacked labels look wrongly margined next to inputs and buttons.
/// </para>
/// <para>
/// This control measures with the same GDI routine it paints with
/// (<see cref="TextRenderer"/>) and hands the drawing to <see cref="TextLayout"/>, so
/// the glyphs land in the middle of the box for both Latin and Persian text, and the
/// size is known before the handle exists — callers can lay out against
/// <see cref="Control.Width"/> straight after the factory call.
/// </para>
/// <para>
/// Sizing rules: the box hugs the text; setting <see cref="Control.Size"/> hands
/// sizing over to the caller; setting <see cref="Control.MaximumSize"/> caps the box
/// and turns on word wrap (set it before the control is shown). <see cref="CenterWith(Control)"/>
/// lines the text up with a taller sibling control.
/// </para>
/// <para>
/// The app is Persian, so a label defaults to <see cref="RightToLeft.Yes"/> and
/// <see cref="ContentAlignment.MiddleRight"/>. The RTL flag is the one that matters:
/// without it GDI resolves a label that mixes Persian and Latin (a name, a code, a
/// count) in reading order rather than display order, which pushes trailing
/// punctuation to the wrong end of the string. Callers that genuinely need
/// left-aligned text set <see cref="Control.TextAlign"/> and the RTL flag themselves.
/// </para>
/// </summary>
[DesignerCategory("Code")]
public class ModernTextLabel : Label
{
    private const TextFormatFlags Plain = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
    private const int MaxMeasure = 10000;

    private bool _ready;
    private bool _fitToText = true;
    private bool _sizingInternally;
    private bool _fitted;
    private int _centerTop = -1;
    private int _centerHeight;
    private int? _fixedHeight;

    /// <summary>
    /// Height the box keeps while its width still hugs the text.
    /// <para>
    /// Captions above inputs need every box in the column to be the same height or the
    /// gap between a caption and its input varies with the length of the caption. Setting
    /// <see cref="Control.Height"/> would switch sizing over to the caller, so this keeps
    /// the width automatic and only pins the height.
    /// </para>
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int? FixedHeight
    {
        get => _fixedHeight;
        set { if (_fixedHeight == value) return; _fixedHeight = value; if (_ready && _fitToText) FitToText(); }
    }

    public ModernTextLabel()
    {
        AutoSize = false;
        RightToLeft = RightToLeft.Yes;
        TextAlign = ContentAlignment.MiddleRight;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        _ready = true;
        FitToText();
    }

    /// <summary>True when the text is laid out over more than one line.</summary>
    public bool Wraps => MaximumSize.Width > 0 || Text.IndexOfAny(['\r', '\n']) >= 0;

    /// <summary>Resizes the box to its text. No-op once the caller set an explicit size.</summary>
    public void FitToText()
    {
        if (!_fitToText) return;

        int maxW = MaximumSize.Width > 0 ? Math.Min(MaximumSize.Width, MaxMeasure) : MaxMeasure;
        int maxH = MaximumSize.Height > 0 ? MaximumSize.Height : int.MaxValue;

        Size ink = Wraps
            ? TextLayout.MeasureWrapped(Text, Font, maxW)
            : TextLayout.MeasureOneLine(Text, Font);

        int w = Math.Min(ink.Width, maxW) + Padding.Horizontal;
        int h = Math.Min(Math.Max(ink.Height, TextLayout.LineHeight(Font)), maxH) + Padding.Vertical;
        if (_fixedHeight.HasValue) h = Math.Clamp(_fixedHeight.Value, 1, Math.Max(1, maxH));

        // An empty label that has not been given text yet still occupies one line box, so a
        // status line that fills in later does not resize — and a one-pixel box never ends up
        // sharing a spot with a neighbouring label.
        int minW = TextLayout.LineHeight(Font);
        if (w < minW) w = minW;

        _sizingInternally = true;
        _fitted = true;
        try { Size = new Size(Math.Max(w, 1), Math.Max(h, 1)); }
        finally { _sizingInternally = false; }

        ApplyCenter();
    }

    /// <summary>Centres the label on a sibling control (horizontal position is left alone).</summary>
    public void CenterWith(Control sibling) => CenterWith(sibling.Top, sibling.Height);

    /// <summary>Centres the label inside a box of the given top and height.</summary>
    public void CenterWith(int siblingTop, int siblingHeight)
    {
        _centerTop = siblingTop;
        _centerHeight = Math.Max(siblingHeight, 0);
        if (_fitToText) FitToText();
        else ApplyCenter();
    }

    private void ApplyCenter()
    {
        if (_centerHeight <= 0) return;
        Top = _centerTop + (_centerHeight - Height) / 2;
    }

    private TextFormatFlags HorizontalFlags() => TextAlign switch
    {
        ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
        ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => TextFormatFlags.HorizontalCenter,
        _ => RightToLeft == RightToLeft.Yes ? TextFormatFlags.Right : TextFormatFlags.Left,
    };

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (_ready) FitToText(); }

    // Callers routinely assign MaximumSize AFTER the text (every factory does), and
    // nothing re-measured the label afterwards: it kept its one-line size, wrapped
    // into a box that was never grown, and the overflow was clipped on paint. That
    // is why hints and warnings kept losing their last line / right edge.
    public override Size MaximumSize
    {
        get => base.MaximumSize;
        set { base.MaximumSize = value; if (_ready && _fitToText) FitToText(); }
    }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); if (_ready) FitToText(); }
    protected override void OnPaddingChanged(EventArgs e) { base.OnPaddingChanged(e); if (_ready) FitToText(); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (_ready) FitToText(); }

    // A size change that did not come from FitToText is the caller taking over
    // (Control.Size / MaximumSize / a layout pass). Location changes — anchoring, RTL
    // mirroring, Load-time re-centring — must keep fitting enabled.
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (_fitted && !_sizingInternally) _fitToText = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (BackColor.A > 0)
        {
            using var b = new SolidBrush(BackColor);
            g.FillRectangle(b, ClientRectangle);
        }

        var rect = new Rectangle(
            Padding.Left, Padding.Top,
            Math.Max(1, ClientSize.Width - Padding.Horizontal),
            Math.Max(1, ClientSize.Height - Padding.Vertical));
        string displayText = PersianDigits.ToPersian(Text);

        if (Wraps)
        {
            int offset = TextLayout.OpticalOffset(displayText, Font);
            int blockH = TextLayout.MeasureWrapped(displayText, Font, rect.Width).Height;
            if (blockH < rect.Height) rect = new Rectangle(rect.X, rect.Y + (rect.Height - blockH) / 2, rect.Width, blockH);
            rect.Offset(0, -offset);
            var wrapFlags = Plain | HorizontalFlags() | TextLayout.RtlFlags(displayText) | TextFormatFlags.WordBreak;
            if (AutoEllipsis) wrapFlags |= TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, displayText, Font, rect, Enabled ? ForeColor : SystemColors.GrayText, wrapFlags);
        }
        else
        {
            TextLayout.DrawCentered(g, displayText, Font, Enabled ? ForeColor : SystemColors.GrayText, rect, HorizontalFlags(), AutoEllipsis);
        }
    }
}
