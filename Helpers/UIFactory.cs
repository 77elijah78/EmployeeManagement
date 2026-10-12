using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace EmployeeManagement.Helpers;

public static class UIFactory
{
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, ref Rect lParam);

    private const uint EM_SETMARGINS = 0x00D3;
    private const uint EM_SETRECT = 0x00B0;

    // The native EDIT caret sits a little above the mathematical top of the formatting
    // rectangle with B Yekan's metrics. This small device-pixel correction centres the actual
    // blinking indicator rather than only centring an abstract font line box.
    private const int NativeCaretDownNudge = 2;

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    /// <summary>Inline padding for a TextBox, measured from the inside edge of its own outline.</summary>
    private const int InputPadX = ModernInput.PadX + FormKit.BorderInset;

    private sealed class TextMarginsConfig
    {
        public int Left;
        public int Right;
        public bool Hooked;
    }

    private static readonly ConditionalWeakTable<TextBox, TextMarginsConfig> TextMarginConfigs = new();

    /// <summary>
    /// Sets a text box's editable rectangle to its own outlined interior.
    /// <para>
    /// <c>EM_SETMARGINS</c> gives the native edit symmetric horizontal room. A normal WinForms
    /// single-line edit has no controllable vertical format rectangle and centres the font's
    /// line box rather than its actual ink. <see cref="ModernInput"/> deliberately uses the
    /// multiline edit surface so <c>EM_SETRECT</c> can place its native line — including the
    /// caret — exactly at the field's geometric centre.
    /// </para>
    /// The settings are remembered and reapplied after the native handle, font or size changes.
    /// </summary>
    public static void SetTextMargins(TextBox tb, int left = InputPadX, int right = InputPadX)
    {
        var config = TextMarginConfigs.GetOrCreateValue(tb);
        config.Left = Math.Max(0, left);
        config.Right = Math.Max(0, right);

        if (!config.Hooked)
        {
            config.Hooked = true;
            tb.HandleCreated += (s, e) => RefreshTextMargins(tb);
            tb.Resize += (s, e) => RefreshTextMargins(tb);
            tb.FontChanged += (s, e) => RefreshTextMargins(tb);
        }

        RefreshTextMargins(tb);
    }

    /// <summary>
    /// Top of a one-line ModernInput's native formatting rectangle. It is shared with the custom
    /// placeholder painter so an empty hint and the caret that replaces it stay on one centre
    /// line, including the small B Yekan caret correction.
    /// </summary>
    internal static int CenteredInputTextTop(TextBox tb)
    {
        int height = Math.Max(1, tb.ClientSize.Height);
        int border = FormKit.BorderInset;
        int lineHeight = Math.Max(1, TextLayout.LineHeight(tb.Font));
        int idealTop = (height - lineHeight) / 2 + NativeCaretDownNudge;
        int maxTop = Math.Max(border, height - border - 1);
        return Math.Clamp(idealTop, border, maxTop);
    }

    /// <summary>Re-applies a text box's remembered editable rectangle after its mode changes.</summary>
    public static void RefreshTextMargins(TextBox tb)
    {
        if (!tb.IsHandleCreated || !TextMarginConfigs.TryGetValue(tb, out var config)) return;

        int left = config.Left;
        int right = config.Right;
        nint lp = (nint)(((uint)left & 0xFFFF) | ((uint)right << 16));
        SendMessage(tb.Handle, EM_SETMARGINS, (nint)0x3, lp);

        // EM_SETRECT is defined for multiline edit controls only. ModernInput is deliberately
        // multiline under the hood, even for its one-line visual mode.
        if (!tb.Multiline) return;

        int width = Math.Max(1, tb.ClientSize.Width);
        int height = Math.Max(1, tb.ClientSize.Height);
        int border = FormKit.BorderInset;
        int top;

        if (tb is ModernInput { UseSingleLineLayout: true })
        {
            // The native caret follows its full line box, not just a glyph's ink. Use the same
            // measured top as the placeholder and nudge it down by the small amount B Yekan's
            // real insertion indicator otherwise sits above the visual middle.
            top = CenteredInputTextTop(tb);
        }
        else
        {
            // A genuine multi-line editor uses a modest top inset, not centre alignment.
            top = Math.Min(Math.Max(border + 6, border), Math.Max(border, height - border - 1));
        }

        var rect = new Rect
        {
            Left = Math.Min(left, Math.Max(0, width - 1)),
            Top = top,
            Right = Math.Max(left + 1, width - right),
            Bottom = Math.Max(top + 1, height - border),
        };
        SendMessage(tb.Handle, EM_SETRECT, (nint)0, ref rect);
    }

    public static Panel Card(int x, int y, int w, int h)
    {
        var p = new DoubleBufferedPanel { Location = new Point(x, y), Size = new Size(w, h), BackColor = ThemeManager.BackCard };
        p.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ThemeManager.Border, FormKit.BorderWidth);
            using var path = ThemeManager.RoundRect(FormKit.FrameBounds(p.ClientRectangle), FormKit.RadiusLg);
            e.Graphics.DrawPath(pen, path);
        };
        return p;
    }

    private static RoundedButton MakeBtn(string text, int x, int y, int w, int h, Color bg, Color hover, Color fg, Color? border = null)
        => new() { Text = text, Location = new Point(x, y), Size = new Size(w, h), BackgroundColor = bg, HoverColor = hover, TextColor = fg, BorderColor = border, Radius = FormKit.Radius };

    // Height defaults come from the kit so a button created without an explicit height still
    // matches the buttons beside it. The 44 these used to default to made every such button
    // 4px taller than its row, which is exactly the misalignment this replaces.
    public static RoundedButton AccentButton(string text, int x, int y, int w = 160, int h = FormKit.ControlH) => MakeBtn(text, x, y, w, h, ThemeManager.Accent, ThemeManager.AccentHover, Color.White);
    public static RoundedButton GhostButton(string text, int x, int y, int w = 160, int h = FormKit.ControlH) => MakeBtn(text, x, y, w, h, Color.Transparent, ThemeManager.BackCardHover, ThemeManager.TextSecondary, ThemeManager.InputBorder);
    public static RoundedButton SuccessButton(string text, int x, int y, int w = 160, int h = FormKit.ControlH) => MakeBtn(text, x, y, w, h, ThemeManager.Success, Color.FromArgb(45, 155, 85), Color.White);
    public static RoundedButton DangerButton(string text, int x, int y, int w = 160, int h = FormKit.ControlH) => MakeBtn(text, x, y, w, h, ThemeManager.Danger, Color.FromArgb(170, 50, 50), Color.White);

    /// <summary>
    /// Creates the standard outlined text input. Its value and empty-state hint are centred on
    /// both axes inside the input's own rounded frame; <paramref name="rtl"/> controls only
    /// bidirectional shaping. Set <paramref name="usePersianDigits"/> to false for technical
    /// values that must remain machine-readable while being edited.
    /// </summary>
    public static ModernInput ModernTextBox(int x, int y, int w = 300, bool isPassword = false,
        bool rtl = true, bool usePersianDigits = true)
    {
        var tb = new ModernInput
        {
            Location = new Point(x, y), Size = new Size(w, FormKit.InputH),
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No,
            TextAlign = HorizontalAlignment.Center,
            UsePersianDigits = usePersianDigits && !isPassword,
        };
        if (isPassword)
        {
            // ES_PASSWORD is valid only for a single-line Windows edit. ModernInput hosts that
            // compact secure edit inside its normal outlined surface, preserving true password
            // masking while placing the caret precisely in the visual centre of the field.
            tb.EnablePasswordMasking();
        }
        return tb;
    }

    public static ModernTextLabel ModernLabel(string text, int x, int y, Font? font = null, Color? color = null)
        => new()
        {
            Text = text, Location = new Point(x, y), Font = font ?? ThemeManager.Body,
            ForeColor = color ?? ThemeManager.TextPrimary, BackColor = Color.Transparent,
        };

    public static Panel SectionHeader(string text, int x, int y, int width = 900)
    {
        var p = new Panel { Location = new Point(x, y), Size = new Size(width, 26), BackColor = Color.Transparent };
        p.Paint += (s, e) =>
        {
            var g = e.Graphics;
            // Right-aligned: text on right, rule on left, both on the text's optical centre line
            TextLayout.DrawCentered(g, text, ThemeManager.SmallBold, ThemeManager.TextMuted, new Rectangle(0, 0, width, p.Height), TextFormatFlags.Right);
            float textX = width - TextLayout.MeasureOneLine(text, ThemeManager.SmallBold).Width;
            if (textX > 24)
            {
                int lineY = p.Height / 2 - TextLayout.OpticalOffset(text, ThemeManager.SmallBold);
                using var pen = new Pen(ThemeManager.Border, FormKit.BorderWidth);
                g.DrawLine(pen, 0, lineY, textX - 14, lineY);
            }
        };
        return p;
    }

    /// <summary>Thin divider line for section separation.</summary>
    public static Panel Divider(int x, int y, int width)
        => new() { Location = new Point(x, y), Size = new Size(width, FormKit.BorderInset), BackColor = ThemeManager.Border };

    public static ModernComboBox ModernCombo(int x, int y, int w = 300)
        => new() { Location = new Point(x, y), Width = w };

    /// <summary>
    /// Gives a native list or checklist the same black 1.5px outline as an input. The native
    /// control is left responsible for its selection and checkbox behaviour; only its sunken
    /// system border is removed and replaced with the app-owned frame.
    /// </summary>
    public static void StyleInputList(ListBox list)
    {
        list.BorderStyle = BorderStyle.None;
        list.Paint += (s, e) => FormKit.DrawFrame(e.Graphics, ThemeManager.InputBorder, list.ClientRectangle);
    }

/// <summary>
/// Drop-down selector painted by hand.
/// <para>
/// A stock <see cref="ComboBox"/> with <see cref="FlatStyle.Flat"/> draws no outline of
/// its own — on a white card the control is just a hole where the arrow used to be, so
/// it does not read as something you can click. Owner-drawing the items lets the closed
/// box paint its own background, text and black 1.5px border, and keeps the text on the
/// same optical centre line as the text boxes and buttons next to it.
/// </para>
/// </summary>
public class ModernComboBox : ComboBox
{
    // Measured from the outer edge: rounded outline reserve + inner input padding, matching ModernInput.
    private const int PadX = ModernInput.PadX + FormKit.BorderInset;

    /// <summary>Rows shown in the drop-down before it starts scrolling.</summary>
    private const int MaxVisibleRows = 8;

    /// <summary>Border and padding a DropDownList adds on top of its item height.</summary>
    private const int ComboBorder = 6;

    /// <summary>
    /// A ComboBox refuses any height other than the one its font implies: the closed box is
    /// <c>ItemHeight</c> plus the system border, and SetBounds is clamped back to that. So the
    /// row height and the box height are the same knob, and this is where it is set — derived
    /// from the kit's input height instead of a literal, which is what keeps a combo the same
    /// height as the text box beside it.
    /// <para>
    /// It never drops below a full line of text, because a row shorter than its own text is
    /// what makes drop-down items draw on top of one another with only the first one legible.
    /// </para>
    /// </summary>
    private static int RowHeight => Math.Max(TextLayout.LineHeight(ThemeManager.Body) + 4, FormKit.InputH - ComboBorder);

    public ModernComboBox()
    {
        Font = ThemeManager.Body;
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = RowHeight;
        IntegralHeight = false;
        BackColor = ThemeManager.BackInput;
        ForeColor = ThemeManager.TextPrimary;
        RightToLeft = RightToLeft.Yes;
        DrawItem += OnDrawItem;
        DropDown += (s, e) => UpdateDropDownHeight();
        UpdateDropDownHeight();
    }

    /// <summary>
    /// Makes the drop-down tall enough for the items it holds, up to
    /// <see cref="MaxVisibleRows"/>. Left to itself the list keeps a fixed system height, so a
    /// selector with a dozen options opened onto three rows and looked broken.
    /// <para>
    /// Hooked to <see cref="ComboBox.DropDown"/> rather than to an item-change notification,
    /// because callers add their options after the control is built: by the time the list is
    /// about to open, the items are known and the height can be right.
    /// </para>
    /// </summary>
    private void UpdateDropDownHeight()
    {
        int rows = Math.Min(Math.Max(Items.Count, 1), MaxVisibleRows);
        int wanted = rows * ItemHeight + ComboBorder;
        if (DropDownHeight != wanted) DropDownHeight = wanted;
    }

private void OnDrawItem(object? sender, DrawItemEventArgs e)
    {
        var g = e.Graphics;

        // Which surface is being painted is decided by the state flag, not by the index.
        // <para>
        // WinForms reports the closed box with the *selected* index and
        // <see cref="DrawItemState.ComboBoxEdit"/> set, so testing the index against -1 reads
        // the closed box as a drop-down row. That row is placed at index times the item height,
        // which is off the control for every selection except the first, so changing the
        // selection painted the box's content outside it and the box went on showing the first
        // item. The flag is the only thing that tells the two surfaces apart.
        // </para>
        if ((e.State & DrawItemState.ComboBoxEdit) != 0) { DrawClosedBox(g); return; }

        bool rtl = RightToLeft == RightToLeft.Yes;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        int index = e.Index;

        // The row rectangle is computed from the item index, not taken from e.Bounds.
        // <para>
        // For a DropDownList the bounds WinForms reports and the surface it hands over do not
        // reliably agree — the graphics belongs to one window and the rect to another — so rows
        // drawn from e.Bounds landed on top of each other, which showed up as a list where only
        // the first entry was legible and the rest were hidden behind it. Index times the row
        // height is the one thing both agree on, and clipping to it means a row cannot paint
        // outside itself even if the reported rect is off.
        // </para>
        var rect = new Rectangle(0, index * ItemHeight, Math.Max(Width, DropDownWidth), ItemHeight);

        var saved = g.Clip;
        g.SetClip(rect);
        try
        {
            using (var b = new SolidBrush(selected ? ThemeManager.Accent : ThemeManager.BackInput))
                g.FillRectangle(b, rect);

            string text = index >= 0 && index < Items.Count ? Items[index]?.ToString() ?? "" : "";

            Color fg = !Enabled ? ThemeManager.TextMuted
                     : selected ? Color.White
                     : ThemeManager.TextPrimary;

            // Text inset from the row's own edges, so an item's text lines up with the closed
            // box's text and with every other input on the page.
            var textRect = new Rectangle(PadX, rect.Y, Math.Max(1, rect.Width - PadX * 2), rect.Height);
            TextLayout.DrawCentered(g, text, Font, fg, textRect,
                rtl ? TextFormatFlags.Right : TextFormatFlags.Left, ellipsis: true);
        }
        finally
        {
            g.Clip = saved;
        }
    }

    /// <summary>
    /// Paints the closed box: the current selection, in the input's own colours and insets.
    /// </summary>
    private void DrawClosedBox(Graphics g)
    {
        bool rtl = RightToLeft == RightToLeft.Yes;
        var rect = new Rectangle(0, 0, Width, Height);

        using (var b = new SolidBrush(Enabled ? ThemeManager.BackInput : ThemeManager.BackSurface))
            g.FillRectangle(b, rect);

        // Read the selection at paint time rather than trusting the index this notification
        // carries, so the box can never show an item other than the selected one.
        string text = SelectedItem?.ToString() ?? Text;

        var textRect = new Rectangle(PadX, rect.Y, Math.Max(1, rect.Width - PadX * 2), rect.Height);
        TextLayout.DrawCentered(g, text, Font,
            Enabled ? ThemeManager.TextPrimary : ThemeManager.TextMuted, textRect,
            rtl ? TextFormatFlags.Right : TextFormatFlags.Left, ellipsis: true);

        // Use the same restrained rounded outline as a text field. A selector is not editable,
        // so it deliberately remains black while focused instead of borrowing the text field's
        // accent focus state.
        FormKit.DrawInputFrame(g, Enabled ? ThemeManager.InputBorder : ThemeManager.Border, ClientRectangle);
    }
}

    public static ModernInput ShamsiDateBox(int x, int y, int w = 140, DateTime? initial = null)
    {
        var date = initial ?? DateTime.Now;
        var tb = new ModernInput
        {
            Location = new Point(x, y), Size = new Size(w, FormKit.InputH),
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            RightToLeft = RightToLeft.Yes,
            Text = ShamsiDate.ToShamsi(date), Tag = date,
        };
        tb.Leave += (s, e) => { var parsed = ShamsiDate.FromShamsi(tb.Text); if (parsed.HasValue) tb.Tag = parsed.Value; else tb.Text = ShamsiDate.ToShamsi((DateTime)(tb.Tag ?? DateTime.Now)); };
        return tb;
    }

    public static DateTime GetShamsiDate(TextBox tb) => ShamsiDate.FromShamsi(tb.Text) ?? (DateTime)(tb.Tag ?? DateTime.Now);

    /// <summary>Spinner sized like every other input on the scale.</summary>
    public static NumericUpDown ModernNumeric(int x, int y, int w = 120)
        => new()
        {
            Location = new Point(x, y), Size = new Size(w, FormKit.InputH),
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body, BorderStyle = BorderStyle.FixedSingle,
            RightToLeft = RightToLeft.Yes, TextAlign = HorizontalAlignment.Center,
        };

    public static DataGridView ModernGrid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill, BackgroundColor = ThemeManager.BackMedium, BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.Single, GridColor = ThemeManager.Border,
            // A gutter is only worth painting when there is a gutter to paint in: with the row
            // headers off, the number below lands in the horizontal middle of the row and is
            // drawn over the cells. Every screen here carries its own row-number column instead.
            RowHeadersVisible = false, RowHeadersWidth = FormKit.RowHeadW,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, AllowUserToResizeColumns = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = true,
            ReadOnly = true, Font = ThemeManager.Body,
            EnableHeadersVisualStyles = false, ColumnHeadersHeight = FormKit.HeadH,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            RightToLeft = RightToLeft.Yes, // Grid RTL for columns right-to-left
        };
        g.DefaultCellStyle.BackColor = ThemeManager.BackMedium; g.DefaultCellStyle.ForeColor = ThemeManager.TextPrimary;
        g.DefaultCellStyle.SelectionBackColor = ThemeManager.Accent; g.DefaultCellStyle.SelectionForeColor = Color.White;
        g.DefaultCellStyle.Padding = new Padding(FormKit.CellPadX, FormKit.CellPadY, FormKit.CellPadX, FormKit.CellPadY);
        g.RowTemplate.Height = FormKit.RowH;
        g.ColumnHeadersDefaultCellStyle.BackColor = ThemeManager.GridHeader; g.ColumnHeadersDefaultCellStyle.ForeColor = ThemeManager.TextSecondary;
        g.ColumnHeadersDefaultCellStyle.Font = ThemeManager.SmallBold;
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(FormKit.CellPadX, 0, FormKit.CellPadX, 0);
        g.RowHeadersDefaultCellStyle.BackColor = ThemeManager.GridHeader; g.RowHeadersDefaultCellStyle.ForeColor = ThemeManager.TextMuted;
        g.AlternatingRowsDefaultCellStyle.BackColor = ThemeManager.BackRowAlt;
        // Keep the underlying values intact for selection, sorting and commands, but format every
        // display value through Persian digits. A grid receives both numeric CLR values and
        // preformatted strings such as dates and national codes, so both cases are handled.
        g.CellFormatting += (s, e) =>
        {
            if (e.Value is string text)
            {
                string display = PersianDigits.ToPersian(text);
                if (!string.Equals(display, text, StringComparison.Ordinal))
                {
                    e.Value = display;
                    e.FormattingApplied = true;
                }
            }
            else if (PersianDigits.IsNumber(e.Value) && e.Value is IFormattable number)
            {
                string? format = e.CellStyle?.Format;
                string display = PersianDigits.ToPersian(number.ToString(string.IsNullOrEmpty(format) ? null : format, CultureInfo.InvariantCulture));
                e.Value = display;
                e.FormattingApplied = true;
            }
        };
        g.RowPostPaint += (s, e) =>
        {
            var dg = (DataGridView)s!;
            if (!dg.RowHeadersVisible) return;

            // Only the header cell, never the row: painted across e.RowBounds the number sat in
            // the middle of the row and on top of its cells. Drawn with the same text layout as
            // every other label, so it shares a baseline with the cell text beside it.
            var gutter = dg.GetCellDisplayRectangle(-1, e.RowIndex, false);
            if (gutter.Width <= 0) return;
            TextLayout.DrawCentered(e.Graphics, (e.RowIndex + 1).ToString(), ThemeManager.Small,
                ThemeManager.TextMuted, gutter);
        };
        return g;
    }

    /// <summary>
    /// A themed list box: the same black 1.5px outline and text inset as <see cref="ModernInput"/>
    /// and <see cref="ModernComboBox"/>, so a list sitting next to a text box does not read as a
    /// different control. The frame is painted rather than taken from
    /// <see cref="ListBox.BorderStyle"/> because the stock border is a sunken 3D edge in a
    /// system colour the theme does not control.
    /// </summary>
    public static ListBox ModernList(int w, int h)
    {
        var list = new ThemedListBox
        {
            Size = new Size(w, h),
            RightToLeft = RightToLeft.Yes,
            BackColor = ThemeManager.BackInput,
            ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body,
            BorderStyle = BorderStyle.None,
            IntegralHeight = false,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = TextLayout.LineHeight(ThemeManager.Body) + 6,
        };
        return list;
    }
}

/// <summary>List box that paints its own flat frame and pads its items like the app's inputs.</summary>
public class ThemedListBox : ListBox
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color FrameColor { get; set; } = ThemeManager.InputBorder;

    public ThemedListBox()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;

        if ((e.State & DrawItemState.Selected) != 0)
            using (var b = new SolidBrush(ThemeManager.BackCardHover)) e.Graphics.FillRectangle(b, e.Bounds);

        var text = Items[e.Index]?.ToString() ?? "";
        int padX = ModernInput.PadX + FormKit.BorderInset;
        var inset = new Rectangle(e.Bounds.X + padX, e.Bounds.Y,
                                  Math.Max(1, e.Bounds.Width - padX * 2), e.Bounds.Height);
        TextLayout.DrawCentered(e.Graphics, text, Font,
            (e.State & DrawItemState.Selected) != 0 ? ThemeManager.TextPrimary : ForeColor,
            inset, TextFormatFlags.Right, ellipsis: true);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x000F && IsHandleCreated) PaintFrame();
    }

    private void PaintFrame()
    {
        using var g = CreateGraphics();
        FormKit.DrawFrame(g, FrameColor, ClientRectangle);
    }
}


public class RoundedButton : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color BackgroundColor { get; set; } = ThemeManager.Accent;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color HoverColor { get; set; } = ThemeManager.AccentHover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color TextColor { get; set; } = Color.White;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color? BorderColor { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Radius { get; set; } = 6;
    private bool _h, _p;
    public RoundedButton() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; Cursor = Cursors.Hand; Font = ThemeManager.BodyBold; Radius = FormKit.Radius; Size = new Size(160, FormKit.ControlH); }
    protected override void OnMouseEnter(EventArgs e) { _h = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _h = false; _p = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _p = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _p = false; Invalidate(); base.OnMouseUp(e); }

    private Color GetAutomaticBorderColor() => ThemeManager.Border;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Parent != null) { using var cb = new SolidBrush(Parent.BackColor); g.FillRectangle(cb, 0, 0, Width, Height); }

        var outer = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using var fillPath = ThemeManager.RoundRect(outer, Radius);
        var fill = _p ? BackgroundColor : (_h ? HoverColor : BackgroundColor);
        if (fill != Color.Transparent) { using var b = new SolidBrush(fill); g.FillPath(b, fillPath); }

        Color outline = BorderColor ?? GetAutomaticBorderColor();
        using var outlinePath = ThemeManager.RoundRect(FormKit.FrameBounds(ClientRectangle), Radius);
        using (var p = new Pen(outline, FormKit.BorderWidth)) g.DrawPath(p, outlinePath);
        TextLayout.DrawCentered(g, Text, Font, Enabled ? TextColor : ThemeManager.TextMuted, ClientRectangle);
    }
}

public static class PaintHelper
{
    private static readonly StringFormat RightAlign = new() { Alignment = StringAlignment.Far };
    public static void DrawRight(Graphics g, string text, Font font, Color color, int panelWidth, int margin, int y)
    {
        using var brush = new SolidBrush(color);
        g.DrawString(PersianDigits.ToPersian(text), font, brush, panelWidth - margin, y, RightAlign);
    }
}

public class DoubleBufferedPanel : Panel { public DoubleBufferedPanel() { DoubleBuffered = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); } }
