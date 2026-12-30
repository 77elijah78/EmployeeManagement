using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Globalization;

namespace EmployeeManagement.Helpers;

public static class UIFactory
{
    public static Panel Card(int x, int y, int w, int h)
    {
        var p = new DoubleBufferedPanel { Location = new Point(x, y), Size = new Size(w, h), BackColor = ThemeManager.BackCard };
        p.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = ThemeManager.RoundRect(FormKit.FrameBounds(p.ClientRectangle), FormKit.RadiusLg);
            using (var fill = new SolidBrush(ThemeManager.BackCard)) e.Graphics.FillPath(fill, path);
            using var pen = new Pen(ThemeManager.BorderLight, FormKit.BorderWidth);
            e.Graphics.DrawPath(pen, path);
        };
        return p;
    }

    private static RoundedButton MakeBtn(string text, int x, int y, int w, int h, Color bg, Color hover,
        Color fg, Color? border = null, Color? pressed = null)
        => new()
        {
            Text = text, Location = new Point(x, y), Size = new Size(w, h),
            BackgroundColor = bg, HoverColor = hover, PressedColor = pressed,
            TextColor = fg, BorderColor = border, Radius = FormKit.Radius,
            // Outlined controls need a deliberate hover/pressed edge; a pale surface with the
            // unchanged resting border was the source of the uneven-looking button corners.
            HoverBorderColor = bg.A == 0 ? ThemeManager.ButtonSecondaryHoverBorder : null,
            PressedBorderColor = bg.A == 0 ? ThemeManager.ButtonSecondaryPressedBorder : null,
            FocusBorderColor = ThemeManager.InputFocusBorder,
        };

    // Height defaults come from the kit so a button created without an explicit height still
    // matches the buttons beside it. The 44 these used to default to made every such button
    // 4px taller than its row, which is exactly the misalignment this replaces.
    public static RoundedButton AccentButton(string text, int x, int y, int w = 160, int h = FormKit.ControlH)
        => MakeBtn(text, x, y, w, h, ThemeManager.Accent, ThemeManager.AccentHover, Color.White, pressed: ThemeManager.AccentDeep);
    public static RoundedButton GhostButton(string text, int x, int y, int w = 160, int h = FormKit.ControlH)
        => MakeBtn(text, x, y, w, h, Color.Transparent, ThemeManager.ButtonSecondaryHover,
            ThemeManager.TextSecondary, ThemeManager.InputBorder, ThemeManager.ButtonSecondaryPressed);
    public static RoundedButton SuccessButton(string text, int x, int y, int w = 160, int h = FormKit.ControlH)
        => MakeBtn(text, x, y, w, h, ThemeManager.Success, Color.FromArgb(21, 128, 61), Color.White,
            pressed: Color.FromArgb(21, 101, 52));
    public static RoundedButton DangerButton(string text, int x, int y, int w = 160, int h = FormKit.ControlH)
        => MakeBtn(text, x, y, w, h, ThemeManager.Danger, Color.FromArgb(185, 28, 28), Color.White,
            pressed: Color.FromArgb(153, 27, 27));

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
            // Accent tick on the reading edge, then the title, then the rule.
            using (var accent = new SolidBrush(ThemeManager.Accent))
                g.FillRectangle(accent, width - 3, p.Height / 2 - 7, 3, 14);
            TextLayout.DrawCentered(g, text, ThemeManager.SmallBold, ThemeManager.TextSecondary, new Rectangle(0, 0, width - 10, p.Height), TextFormatFlags.Right);
            float textX = width - 10 - TextLayout.MeasureOneLine(text, ThemeManager.SmallBold).Width;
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
    /// Gives a native list or checklist the same slate-blue 1.5px outline as an input. The native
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
/// box paint its own background, text and slate-blue 1.5px border, and keeps the text on the
/// same optical centre line as the text boxes and buttons next to it.
/// </para>
/// </summary>
public class ModernComboBox : ComboBox
{
    // Measured from the outer edge: rounded outline reserve + inner input padding, matching ModernInput.
    private const int PadX = ModernInput.PadX + FormKit.BorderInset;
    // Owner-drawn Persian glyphs can carry a right overhang. The native popup clips at its
    // physical edge, so use a deliberately generous symmetric paint gutter instead of trusting
    // the measured advance width of a glyph such as ح or م.
    private const int PopupPadX = PadX + 12;
    private const int PopupBorderReserve = 10;
    private const int ArrowReserve = 24;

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
        // Size metrics are calculated before the native list window is opened in OnDropDown.
        // Updating only from the DropDown event is too late on some Windows builds: its popup
        // has already fixed a narrow client rectangle and clips the right-most Persian letters.
        UpdateDropDownMetrics();
    }

    protected override void OnDropDown(EventArgs e)
    {
        UpdateDropDownMetrics();
        base.OnDropDown(e);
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
    private void UpdateDropDownMetrics()
    {
        int rows = Math.Min(Math.Max(Items.Count, 1), MaxVisibleRows);
        int wanted = rows * ItemHeight + ComboBorder;
        if (DropDownHeight != wanted) DropDownHeight = wanted;

        // The DropDownWidth is the native list-window width, not only the owner-drawn item
        // bounds. Account for its frame, an optional scroll bar and an extra glyph overhang in
        // addition to TextRenderer's advance measurement. This is intentionally calculated
        // before opening the popup (OnDropDown) rather than after its client area was created.
        int longestText = Items.Cast<object?>()
            .Select(item => TextLayout.MeasureOneLine(item?.ToString() ?? string.Empty, Font).Width)
            .DefaultIfEmpty(0)
            .Max();
        int scrollBarWidth = Items.Count > MaxVisibleRows ? SystemInformation.VerticalScrollBarWidth : 0;
        int wantedWidth = Math.Max(Width + PopupBorderReserve,
            longestText + PopupPadX * 2 + scrollBarWidth + PopupBorderReserve * 2);
        if (DropDownWidth != wantedWidth) DropDownWidth = wantedWidth;
    }

    private void OnDrawItem(object? sender, DrawItemEventArgs e)
    {
        var g = e.Graphics;

        // The closed surface is reported with the selected index and ComboBoxEdit. The state flag
        // is the reliable way to distinguish it from a list row.
        if ((e.State & DrawItemState.ComboBoxEdit) != 0)
        {
            DrawClosedBox(g);
            return;
        }
        if (e.Index < 0 || e.Index >= Items.Count) return;

        bool rtl = RightToLeft == RightToLeft.Yes;
        bool selected = (e.State & DrawItemState.Selected) != 0;

        // Use the bounds WinForms supplies for this paint. They include the drop-down's current
        // scroll offset; deriving Y from the absolute item index made every item beyond the first
        // visible page paint below the popup after a user scrolled it.
        Rectangle rect = e.Bounds;
        int popupPaintWidth = Math.Max(Width, DropDownWidth);
        if (rect.Width <= 0 || rect.Height <= 0)
            rect = new Rectangle(0, e.Index * ItemHeight, popupPaintWidth, ItemHeight);
        // Some RTL owner-draw notifications report the closed-box width even though the native
        // popup has already been widened. Paint against the popup width in that case; otherwise
        // its right-most glyphs are clipped exactly at the closed selector's old edge.
        if (rect.Width < popupPaintWidth) rect.Width = popupPaintWidth;

        GraphicsState state = g.Save();
        g.SetClip(rect);
        try
        {
            using (var brush = new SolidBrush(selected ? ThemeManager.Accent : ThemeManager.BackInput))
                g.FillRectangle(brush, rect);

            string text = Items[e.Index]?.ToString() ?? string.Empty;
            Color foreground = !Enabled ? ThemeManager.TextMuted
                : selected ? Color.White
                : ThemeManager.TextPrimary;
            // Leave another few physical pixels inside the measured popup gutter. GDI's Arabic
            // shaping can paint a joining stroke just beyond the nominal advance width; without
            // this the first (right-most RTL) glyph looks cut even though the string fits.
            var textRect = new Rectangle(rect.X + PopupPadX + 3, rect.Y,
                Math.Max(1, rect.Width - (PopupPadX + 3) * 2), rect.Height);
            TextLayout.DrawCentered(g, text, Font, foreground, textRect,
                rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left, ellipsis: true);
        }
        finally
        {
            g.Restore(state);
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

        // In RTL the native arrow occupies the left edge. Reserve it explicitly instead of
        // allowing owner-drawn text to paint underneath it; the popup list itself has no arrow.
        int leftInset = PadX + (rtl ? ArrowReserve : 0) + (!rtl ? PopupBorderReserve / 2 : 0);
        int rightInset = PadX + (!rtl ? ArrowReserve : 0) + (rtl ? PopupBorderReserve : 0);
        var textRect = new Rectangle(leftInset, rect.Y,
            Math.Max(1, rect.Width - leftInset - rightInset), rect.Height);
        TextLayout.DrawCentered(g, text, Font,
            Enabled ? ThemeManager.TextPrimary : ThemeManager.TextMuted, textRect,
            rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left, ellipsis: true);

        // Use the same restrained rounded outline as a text field. A selector is not editable,
        // so it deliberately retains the passive slate-blue outline while focused instead of borrowing the text field's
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
        tb.Leave += (s, e) =>
        {
            DateTime? parsed = ShamsiDate.FromShamsi(tb.Text);
            if (parsed.HasValue)
            {
                tb.Text = ShamsiDate.ToShamsi(parsed.Value);
                tb.Tag = parsed.Value;
            }
            else tb.Tag = null; // never fall back to a stale date on Save
        };
        LiveValidation.Attach(tb, () => ShamsiDate.FromShamsi(tb.Text).HasValue ? null : S.EnterDate,
            showMessage: false);
        return tb;
    }

    public static bool TryGetShamsiDate(ModernInput tb, out DateTime value)
    {
        DateTime? parsed = ShamsiDate.FromShamsi(tb.Text);
        if (!parsed.HasValue)
        {
            value = default;
            tb.Tag = null;
            return false;
        }
        value = parsed.Value;
        tb.Tag = value;
        return true;
    }

    public static DateTime GetShamsiDate(ModernInput tb)
        => TryGetShamsiDate(tb, out DateTime value) ? value : throw new FormatException(S.EnterDate);

    /// <summary>
    /// Creates a deliberately blank Shamsi date input. Optional dates (notably the hire date)
    /// must not silently become today's date merely because the user did not enter a value.
    /// </summary>
    public static ModernInput OptionalShamsiDateBox(int x, int y, int w = 140)
    {
        var tb = new ModernInput
        {
            Location = new Point(x, y), Size = new Size(w, FormKit.InputH),
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body, RightToLeft = RightToLeft.Yes,
            PlaceholderText = "۱۴۰۳/۰۱/۰۱",
        };
        tb.Leave += (sender, args) =>
        {
            if (string.IsNullOrWhiteSpace(tb.Text))
            {
                tb.Text = string.Empty;
                tb.Tag = null;
                return;
            }

            DateTime? parsed = ShamsiDate.FromShamsi(tb.Text);
            if (parsed.HasValue)
            {
                tb.Text = ShamsiDate.ToShamsi(parsed.Value);
                tb.Tag = parsed.Value;
            }
            else
            {
                // Keep malformed text visible so the in-field validator can explain the
                // problem; clearing it here would make a bad value look like a blank optional date.
                tb.Tag = null;
            }
        };
        LiveValidation.Attach(tb, () =>
            string.IsNullOrWhiteSpace(tb.Text) || ShamsiDate.FromShamsi(tb.Text).HasValue
                ? null : S.EnterDate, showMessage: false);
        return tb;
    }

    /// <summary>Attempts to read an optional date. False means nonblank malformed text.</summary>
    public static bool TryGetOptionalShamsiDate(ModernInput tb, out DateTime? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(tb.Text))
        {
            tb.Tag = null;
            return true;
        }

        DateTime? parsed = ShamsiDate.FromShamsi(tb.Text);
        if (!parsed.HasValue)
        {
            tb.Tag = null;
            return false;
        }
        value = parsed.Value;
        tb.Tag = value;
        return true;
    }

    /// <summary>Returns null for a blank optional date; malformed input is rejected explicitly.</summary>
    public static DateTime? GetOptionalShamsiDate(ModernInput tb)
        => TryGetOptionalShamsiDate(tb, out DateTime? value)
            ? value : throw new FormatException(S.EnterDate);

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
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
            RightToLeft = RightToLeft.Yes, // Grid RTL for columns right-to-left
        };
        g.DefaultCellStyle.BackColor = ThemeManager.BackMedium; g.DefaultCellStyle.ForeColor = ThemeManager.TextPrimary;
        g.DefaultCellStyle.SelectionBackColor = ThemeManager.Accent; g.DefaultCellStyle.SelectionForeColor = Color.White;
        // Padding is subtracted from the text paint rectangle. Keep it explicitly on both the
        // inherited style and the concrete rows style so an individual grid cannot inherit a
        // shallow text rectangle when it creates rows before a column style is applied.
        var textPadding = new Padding(FormKit.CellPadX, FormKit.CellPadY, FormKit.CellPadX, FormKit.CellPadY);
        g.DefaultCellStyle.Padding = textPadding;
        g.RowsDefaultCellStyle.Padding = textPadding;
        g.AlternatingRowsDefaultCellStyle.Padding = textPadding;
        g.RowTemplate.Height = FormKit.RowH;
        g.RowTemplate.MinimumHeight = FormKit.RowH;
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
    /// A themed list box: the same slate-blue 1.5px outline and text inset as <see cref="ModernInput"/>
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
    private Color _backgroundColor = ThemeManager.Accent;
    private Color _hoverColor = ThemeManager.AccentHover;
    private Color? _pressedColor;
    private Color _textColor = Color.White;
    private Color? _borderColor;
    private Color? _hoverBorderColor;
    private Color? _pressedBorderColor;
    private Color? _focusBorderColor;
    private int _radius = FormKit.Radius;
    private bool _hovered;
    private bool _pressed;
    private bool _keyboardPressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BackgroundColor { get => _backgroundColor; set => SetVisual(ref _backgroundColor, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverColor { get => _hoverColor; set => SetVisual(ref _hoverColor, value); }

    /// <summary>Fill used while the pointer or keyboard is actively pressing the button.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? PressedColor { get => _pressedColor; set => SetVisual(ref _pressedColor, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TextColor { get => _textColor; set => SetVisual(ref _textColor, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? BorderColor { get => _borderColor; set => SetVisual(ref _borderColor, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? HoverBorderColor { get => _hoverBorderColor; set => SetVisual(ref _hoverBorderColor, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? PressedBorderColor { get => _pressedBorderColor; set => SetVisual(ref _pressedBorderColor, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? FocusBorderColor { get => _focusBorderColor; set => SetVisual(ref _focusBorderColor, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius
    {
        get => _radius;
        set => SetVisual(ref _radius, Math.Max(0, value));
    }

    public RoundedButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = ThemeManager.BodyBold;
        Size = new Size(160, FormKit.ControlH);
        AccessibleRole = AccessibleRole.PushButton;
        TabStop = true;
    }

    private void SetVisual<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Invalidate();
    }

    private static Color Darken(Color color, float amount)
    {
        amount = Math.Clamp(amount, 0F, 1F);
        return Color.FromArgb(color.A,
            (int)Math.Round(color.R * (1F - amount)),
            (int)Math.Round(color.G * (1F - amount)),
            (int)Math.Round(color.B * (1F - amount)));
    }

    private static Color Lighten(Color color, float amount)
    {
        amount = Math.Clamp(amount, 0F, 1F);
        return Color.FromArgb(color.A,
            (int)Math.Round(color.R + (255 - color.R) * amount),
            (int)Math.Round(color.G + (255 - color.G) * amount),
            (int)Math.Round(color.B + (255 - color.B) * amount));
    }

    private Color SurfaceColor()
    {
        // Transparent tab bars and overlay panels do not have a usable colour of their own.
        // Resolve the first real ancestor surface so anti-aliased rounded corners never retain
        // stale pixels or show a dark/white square behind a selected button.
        for (Control? surface = Parent; surface is not null; surface = surface.Parent)
            if (surface.BackColor.A != 0) return surface.BackColor;

        return BackColor.A != 0 ? BackColor : ThemeManager.BackDark;
    }

    private bool PressedVisual => _keyboardPressed || (_pressed && _hovered);

    private Color ResolveFill()
    {
        if (!Enabled) return ThemeManager.ButtonDisabled;
        if (PressedVisual)
        {
            if (PressedColor is { } pressed) return pressed;
            Color basis = _hovered && HoverColor.A != 0
                ? HoverColor
                : BackgroundColor.A != 0 ? BackgroundColor : ThemeManager.ButtonSecondaryHover;
            return Darken(basis, .12F);
        }

        return _hovered ? HoverColor : BackgroundColor;
    }

    private Color ResolveBorder(Color fill)
    {
        if (!Enabled) return ThemeManager.Border;

        bool isOutlined = BackgroundColor.A == 0;
        if (PressedVisual)
            return PressedBorderColor ?? (isOutlined
                ? ThemeManager.ButtonSecondaryPressedBorder
                : Darken(fill, .18F));

        if (_hovered)
            return HoverBorderColor ?? (isOutlined
                ? ThemeManager.ButtonSecondaryHoverBorder
                : Darken(fill, .16F));

        if (Focused) return FocusBorderColor ?? ThemeManager.InputFocusBorder;
        return BorderColor ?? (isOutlined ? ThemeManager.InputBorder : Darken(BackgroundColor, .18F));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // OnPaint clears with SurfaceColor so a transparent parent cannot leave old pixels in
        // the anti-aliased corners of an outlined button.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var oldSmoothing = g.SmoothingMode;
        var oldPixelOffset = g.PixelOffsetMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        try
        {
            using (var surface = new SolidBrush(SurfaceColor()))
                g.FillRectangle(surface, ClientRectangle);

            float width = Math.Max(1F, ClientSize.Width);
            float height = Math.Max(1F, ClientSize.Height);
            float outerRadius = Math.Min(Radius, Math.Min(width, height) / 2F);
            var outerBounds = new RectangleF(0, 0, width, height);
            Color fill = ResolveFill();
            using (var fillPath = ThemeManager.RoundRect(outerBounds, outerRadius))
            {
                if (fill.A != 0)
                {
                    if (fill.A == 255 && width > 1F && height > 1F)
                    {
                        // A restrained vertical sheen gives primary actions depth without the
                        // heavy shadows and bright glow that made the old buttons look dated.
                        using var brush = new LinearGradientBrush(outerBounds,
                            Lighten(fill, .10F), Darken(fill, .055F), LinearGradientMode.Vertical);
                        g.FillPath(brush, fillPath);
                    }
                    else
                    {
                        using var brush = new SolidBrush(fill);
                        g.FillPath(brush, fillPath);
                    }
                }
            }

            // The fill and outline deliberately share a symmetric rounded geometry. The old
            // Width - 1 fill box and fractional outline were offset from one another, which
            // made selected corners look clipped or uneven on some DPIs.
            var frameBounds = FormKit.FrameBounds(ClientRectangle);
            float frameRadius = Math.Max(0F, outerRadius - FormKit.BorderWidth / 2F);
            using var outlinePath = ThemeManager.RoundRect(frameBounds, frameRadius);
            using var outline = new Pen(ResolveBorder(fill), FormKit.BorderWidth);
            g.DrawPath(outline, outlinePath);

            TextLayout.DrawCentered(g, Text, Font,
                Enabled ? TextColor : ThemeManager.TextMuted, ClientRectangle);
        }
        finally
        {
            g.SmoothingMode = oldSmoothing;
            g.PixelOffsetMode = oldPixelOffset;
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressed)
        {
            bool overButton = ClientRectangle.Contains(e.Location);
            if (_hovered != overButton)
            {
                _hovered = overButton;
                Invalidate();
            }
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (Enabled && e.Button == MouseButtons.Left)
        {
            _pressed = true;
            _hovered = true;
            Capture = true;
            Focus();
            Invalidate();
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool releaseCapture = e.Button == MouseButtons.Left && _pressed;
        if (releaseCapture)
        {
            _pressed = false;
            _hovered = ClientRectangle.Contains(e.Location);
        }

        // Let Control finish its normal click processing before releasing capture. Releasing it
        // first can suppress the Click event on some WinForms hosts.
        base.OnMouseUp(e);
        if (releaseCapture) Capture = false;
        Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture && _pressed)
        {
            _pressed = false;
            Invalidate();
        }
        base.OnMouseCaptureChanged(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        _keyboardPressed = false;
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled)
        {
            _hovered = false;
            _pressed = false;
            _keyboardPressed = false;
        }
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        return key is Keys.Space or Keys.Enter || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Enabled && e.KeyCode is Keys.Space or Keys.Enter)
        {
            _keyboardPressed = true;
            e.Handled = true;
            e.SuppressKeyPress = true;
            Invalidate();
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        bool activate = Enabled && _keyboardPressed && e.KeyCode is Keys.Space or Keys.Enter;
        _keyboardPressed = false;
        base.OnKeyUp(e);
        if (activate)
        {
            e.Handled = true;
            OnClick(EventArgs.Empty);
        }
        Invalidate();
    }
}

public static class PaintHelper
{
    private static readonly StringFormat RightAlign = new()
    {
        Alignment = StringAlignment.Far,
        LineAlignment = StringAlignment.Near,
        FormatFlags = StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap,
        Trimming = StringTrimming.EllipsisCharacter,
    };
    public static void DrawRight(Graphics g, string text, Font font, Color color, int panelWidth, int margin, int y)
    {
        using var brush = new SolidBrush(color);
        // Draw inside a bounded rectangle (right inset to left inset) instead of from a
        // floating point: unbounded GDI+ text spilled past the left edge of its card and
        // was clipped by whatever sat next to it, which made words look broken.
        var rect = new RectangleF(margin, y, Math.Max(1, panelWidth - margin * 2), Math.Max(1, font.Height));
        g.DrawString(PersianDigits.ToPersian(text), font, brush, rect, RightAlign);
    }
}

public class DoubleBufferedPanel : Panel { public DoubleBufferedPanel() { DoubleBuffered = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); } }
