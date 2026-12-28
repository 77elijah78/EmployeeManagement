using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;

namespace EmployeeManagement.Helpers;

/// <summary>
/// The spacing scale and placement rules every screen is built from.
/// <para>
/// Two habits caused most of the layout defects this replaces: each screen picked its own
/// magic offsets, and placement was authored as a left X and then flipped over at the end
/// (an RTL mirroring pass over the whole control tree). Flipping works only when a label and
/// the input it belongs to start at the same X, and because labels are narrower than inputs
/// they do — so the flipped label landed on top of its own input instead of above it, and any
/// control placed at the same X as a control of a different width ended up overlapping it.
/// </para>
/// <para>
/// So placement here is authored the way the app reads: as a distance from the RIGHT edge.
/// Nothing is mirrored afterwards, a caption and its input are added through one call and
/// therefore always share an edge, and every gap comes from this class instead of a literal.
/// Sizes are derived from <see cref="TextLayout"/> line heights, so a theme font change
/// moves the whole layout with it.
/// </para>
/// </summary>
public static class FormKit
{
    // ── Scale ────────────────────────────────────────────────────────────────
    /// <summary>Height of every single-line input and selector.</summary>
    public const int InputH = 36;

    /// <summary>
    /// Thickness of every app-drawn outline. A 1.5px stroke is the visual weight used by the
    /// outlined fields: present enough to define the edge without making the box feel heavy.
    /// </summary>
    public const float BorderWidth = 1.5F;

    /// <summary>
    /// Whole-pixel space reserved inside an outlined control for the 1.5px stroke. Layout APIs
    /// such as <see cref="Padding"/> accept integers, so this is deliberately the rounded-up
    /// counterpart of <see cref="BorderWidth"/> rather than a second visual border thickness.
    /// </summary>
    public const int BorderInset = 2;

    /// <summary>Horizontal inset used only inside text inputs and selectors.</summary>
    public const int InputPadX = 10;

    /// <summary>Gap between a caption and the input under it.</summary>
    public const int LabelGap = 6;

    /// <summary>Gap between one field's input and the next field's caption.</summary>
    public const int RowGap = 18;

    /// <summary>Gap between two columns of fields.</summary>
    public const int ColGap = 20;

    /// <summary>Height of an action button.</summary>
    public const int ControlH = 40;

    /// <summary>Gap between controls inside one row.</summary>
    public const int ItemGap = 10;

    /// <summary>Inset from a card's edge to its content.</summary>
    public const int CardPad = 24;

    /// <summary>Inset from the window edge to page content.</summary>
    public const int PagePad = 24;

    /// <summary>Inset from a toolbar's edge to its controls. Tighter than a page: a toolbar
    /// is chrome, and 24px of it reads as a second content column.</summary>
    public const int ToolbarPadX = 16;

    /// <summary>Gap between one toolbar row and the next.</summary>
    public const int RowGapSm = 12;

    /// <summary>Gap between two stacked cards.</summary>
    public const int CardGap = 20;

    /// <summary>Gap between two major sections of a page.</summary>
    public const int SectionGap = 32;

    // ── Table metrics ────────────────────────────────────────────────────────
    /// <summary>
    /// Height of a grid header row. Persian glyphs must have a complete line box rather than
    /// being squeezed into the same shallow band as Latin-only headers.
    /// </summary>
    public const int HeadH = 48;

    /// <summary>
    /// Height of a grid body row. A Yekan body line can be around 30px tall after font fallback;
    /// keeping a 52px physical row and a modest vertical inset leaves real descent clearance for
    /// م، خ، ح، ج and چ in every DataGridView, not merely a visually tall cell shell.
    /// </summary>
    public const int RowH = 52;

    /// <summary>Shared left/right inset for grid cells and data-list rows.</summary>
    public const int CellPadX = 16;

    /// <summary>
    /// Top/bottom inset of a grid cell's text. This intentionally stays small: DataGridView
    /// subtracts padding from the drawable text rectangle, so a large padding can clip Persian
    /// descenders even while the row itself appears tall.
    /// </summary>
    public const int CellPadY = 4;

    /// <summary>Width of the row-number gutter.</summary>
    public const int RowHeadW = 40;

    /// <summary>Height of a plain list box (template pickers, folder contents).</summary>
    public const int ListH = 120;

    // ── Shape ────────────────────────────────────────────────────────────────
    /// <summary>Corner radius of buttons.</summary>
    public const int Radius = 6;

    /// <summary>
    /// Smaller radius used by outlined text fields. It matches the restrained, Material-like
    /// corners in the reference while keeping the input recognisably separate from buttons.
    /// </summary>
    public const int InputRadius = 4;

    /// <summary>Corner radius of cards. A step larger than a control, so a card reads as the
    /// surface a control sits on rather than as another control.</summary>
    public const int RadiusLg = 10;

    /// <summary>Width of a square icon-only button.</summary>
    public const int IconBtnW = 44;

    /// <summary>
    /// Bounds that keep a <see cref="BorderWidth"/>-pixel pen entirely inside a control. GDI
    /// centres a pen on its geometry, so a 1.5px pen belongs on a half-width inset rather than
    /// on an integer edge where it would be clipped or look heavier on one side.
    /// </summary>
    public static RectangleF FrameBounds(Rectangle bounds)
    {
        float inset = BorderWidth / 2F;
        return new RectangleF(
            bounds.X + inset,
            bounds.Y + inset,
            Math.Max(0.1F, bounds.Width - BorderWidth),
            Math.Max(0.1F, bounds.Height - BorderWidth));
    }

    /// <summary>Draws the standard 1.5px frame entirely inside <paramref name="bounds"/>.</summary>
    public static void DrawFrame(Graphics graphics, Color color, Rectangle bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        using var pen = new Pen(color, BorderWidth);
        graphics.DrawRectangle(pen, FrameBounds(bounds));
    }

    /// <summary>
    /// Draws the small-radius outline shared by fields the user can type into. Kept separate
    /// from <see cref="DrawFrame"/> so cards, dividers and other structural surfaces do not
    /// accidentally inherit an input's rounded shape.
    /// </summary>
    public static void DrawInputFrame(Graphics graphics, Color color, Rectangle bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        var oldSmoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        try
        {
            using var path = ThemeManager.RoundRect(FrameBounds(bounds), InputRadius);
            using var pen = new Pen(color, BorderWidth);
            graphics.DrawPath(pen, path);
        }
        finally
        {
            graphics.SmoothingMode = oldSmoothing;
        }
    }

    // ── Derived heights ──────────────────────────────────────────────────────
    /// <summary>Height of one caption line.</summary>
    public static int CaptionH => TextLayout.LineHeight(ThemeManager.Tiny);

    /// <summary>Height of a caption + gap + input — one field.</summary>
    public static int FieldH => CaptionH + LabelGap + InputH;

    // ── Placement ───────────────────────────────────────────────────────────

    /// <summary>
    /// Right edge offsets recorded per host, so a resize re-applies exactly the margins the
    /// screen was authored with instead of re-deriving them from wherever the child ended up.
    /// </summary>
    private static readonly ConditionalWeakTable<Control, List<(Control Child, int Margin)>> Placements = new();

    /// <summary>
    /// Adds <paramref name="child"/> with its RIGHT edge <paramref name="margin"/> px from
    /// the right edge of <paramref name="host"/>, top-aligned at <paramref name="top"/>.
    /// <para>
    /// The offset is remembered and re-applied on every resize, which is what keeps a row of
    /// controls from collapsing onto itself when the window grows: a single "anchor whatever
    /// is flush right" pass cannot tell a lone control from the second control in a row.
    /// </para>
    /// <para>
    /// Re-applying is also what makes this safe to call from a constructor. A form or a view is
    /// built before it has its final size, so the first placement lands against whatever width
    /// the control happens to report — often less than the control is wide, which would clamp
    /// it to x=0 and stack the whole column on the left edge. Watching the host means the
    /// moment it is sized correctly every recorded offset is applied again, from the margins
    /// the screen was authored with rather than from wherever the child ended up.
    /// </para>
    /// </summary>
    public static T Right<T>(Control host, T child, int margin, int top, int width = 0) where T : Control
    {
        Control layoutHost = ResponsiveDialog.GetLayoutHost(host);
        if (!ReferenceEquals(layoutHost, host)) return Right(layoutHost, child, margin, top, width);

        if (width > 0) child.Width = width;
        child.Location = new Point(Math.Max(0, host.ClientSize.Width - margin - child.Width), top);
        if (child.Dock == DockStyle.None) child.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        host.Controls.Add(child);

        var list = Placements.GetOrCreateValue(host);
        list.RemoveAll(p => p.Child == child);
        list.Add((child, margin));
        Watch(host);
        return child;
    }

    /// <summary>Moves recorded placements when a dialog is wrapped in a responsive canvas.</summary>
    internal static void MoveLayoutState(Control source, Control target)
    {
        if (Placements.TryGetValue(source, out var placements))
        {
            Placements.Remove(source);
            var targetPlacements = Placements.GetOrCreateValue(target);
            foreach (var placement in placements)
            {
                targetPlacements.RemoveAll(p => ReferenceEquals(p.Child, placement.Child));
                targetPlacements.Add(placement);
            }
        }
        if (Centers.TryGetValue(source, out var centers))
        {
            Centers.Remove(source);
            var targetCenters = Centers.GetOrCreateValue(target);
            foreach (Control child in centers)
                if (!targetCenters.Contains(child)) targetCenters.Add(child);
        }
        Watch(target);
    }

    /// <summary>Hosts already subscribed, so the resize hook is attached exactly once each.</summary>
    private static readonly ConditionalWeakTable<Control, object> Watched = new();

    /// <summary>Re-applies a host's recorded offsets whenever it is resized.</summary>
    private static void Watch(Control host)
    {
        if (!Watched.TryGetValue(host, out _))
        {
            Watched.Add(host, host);
            host.Resize += (s, e) => AnchorRight(host);
            // A control built at its final size (a dialog that sets ClientSize before building
            // its content, say) never resizes, so apply once the handle exists too.
            host.HandleCreated += (s, e) => AnchorRight(host);
        }
    }

    /// <summary>
    /// Right offsets for <paramref name="count"/> equal columns, right to left, so index 0 is
    /// the column the reader meets first. A caption and its input take the same offset and
    /// are therefore flush on the right by construction.
    /// </summary>
    public static int[] Columns(int count, int width, int startMargin = 0, int gap = ColGap)
    {
        var margins = new int[count];
        for (int i = 0; i < count; i++) margins[i] = startMargin + i * (width + gap);
        return margins;
    }

    /// <summary>Width that <paramref name="count"/> columns of the given width fit in.</summary>
    public static int ColumnsWidth(int count, int width, int gap = ColGap)
        => count <= 0 ? 0 : count * width + (count - 1) * gap;

    /// <summary>Re-applies every recorded right offset of <paramref name="host"/>.</summary>
    public static void AnchorRight(Control host, int margin = PagePad)
    {
        host = ResponsiveDialog.GetLayoutHost(host);
        int w = host.ClientSize.Width;
        if (w <= 0) return;

        if (Placements.TryGetValue(host, out var list))
            foreach (var (child, m) in list)
                if (child.Parent == host && child.Dock == DockStyle.None)
                {
                    // A label measured wider than the host (built before the host had
                    // its real size) would be clamped to Left=0 with its right edge —
                    // the reading edge in RTL — outside the page. Re-wrap it to the
                    // width that actually fits instead.
                    if (child is ModernTextLabel label && label.MaximumSize.Width > 0)
                    {
                        int avail = w - m - PagePad;
                        if (avail >= 120 && label.Width > w - m)
                        {
                            label.MaximumSize = new Size(avail, label.MaximumSize.Height);
                            label.FitToText();
                        }
                    }
                    child.Location = new Point(Math.Max(0, w - m - child.Width), child.Location.Y);
                }

        // Anything placed without the kit (docked chrome, grids, legacy screens).
        foreach (Control c in host.Controls)
            if (c.Dock == DockStyle.None && c.Anchor == AnchorStyles.None && c.Bounds.X > 0 && c.Right > w)
                c.Location = new Point(Math.Max(0, w - margin - c.Width), c.Location.Y);
    }

    /// <summary>Anchors right now and again on every resize.</summary>
    public static void WatchRight(Control host, int margin = PagePad)
    {
        host = ResponsiveDialog.GetLayoutHost(host);
        AnchorRight(host, margin);
        host.Resize += (s, e) => AnchorRight(host, margin);
    }

    // ── Content factories ────────────────────────────────────────────────────

    /// <summary>
    /// A field caption: small, muted, hugging its text and pinned to one line height.
    /// <c>required</c> appends the asterisk the app marks mandatory fields with.
    /// </summary>
    public static ModernTextLabel Caption(string text, bool required = false, Color? color = null, Font? font = null)
    {
        var lbl = new ModernTextLabel
        {
            Text = required ? text + " *" : text,
            Font = font ?? ThemeManager.Tiny,
            ForeColor = color ?? ThemeManager.TextMuted,
            BackColor = Color.Transparent,
            FixedHeight = TextLayout.LineHeight(font ?? ThemeManager.Tiny),
        };
        return lbl;
    }

    /// <summary>Small inline breathing room either side of an outlined field caption.</summary>
    private const int FloatingCaptionPadX = 4;

    /// <summary>Whether a control owns an outlined field frame that can carry a floating caption.</summary>
    internal static bool IsOutlinedField(Control control)
        => control is ModernInput or UIFactory.ModernComboBox;

    /// <summary>
    /// Gives a regular caption the lightweight outlined-field treatment. It stays transparent
    /// rather than painting a white rectangle over the surrounding form, and moves just above
    /// the outline so the caption remains clean and readable without a background patch.
    /// </summary>
    internal static void MakeFloatingCaption(ModernTextLabel label, Control input)
    {
        if (!IsOutlinedField(input)) return;

        Color normalColor = label.ForeColor;
        void Refresh()
        {
            label.BackColor = Color.Transparent;
            bool focused = input is ModernInput modern ? modern.IsEditorFocused : input.Focused;
            label.ForeColor = input.Enabled && focused ? ThemeManager.InputFocusBorder : normalColor;
        }

        label.Padding = new Padding(FloatingCaptionPadX, 0, FloatingCaptionPadX, 0);
        label.Cursor = Cursors.IBeam;
        label.Click += (s, e) => input.Focus();
        input.GotFocus += (s, e) => Refresh();
        input.LostFocus += (s, e) => Refresh();
        input.EnabledChanged += (s, e) => Refresh();

        // The right-anchoring helpers move a field when its host resizes. Keep the caption tied
        // to the field's own content inset rather than leaving it at the host's outer edge.
        input.LocationChanged += (s, e) => PositionFloatingCaption(label, input);
        input.SizeChanged += (s, e) => PositionFloatingCaption(label, input);
        input.RightToLeftChanged += (s, e) => PositionFloatingCaption(label, input);
        label.SizeChanged += (s, e) => PositionFloatingCaption(label, input);
        Refresh();
    }

    /// <summary>Places a transparent caption just above its field, aligned to that field's own inset.</summary>
    internal static void PositionFloatingCaption(ModernTextLabel label, Control input)
    {
        if (!IsOutlinedField(input)) return;

        int contentInset = BorderInset + ModernInput.PadX;
        int x = label.RightToLeft == RightToLeft.Yes
            ? input.Right - contentInset + FloatingCaptionPadX - label.Width
            : input.Left + contentInset - FloatingCaptionPadX;
        label.Location = new Point(x, input.Top - label.Height - 2);
        label.BringToFront();
    }

    /// <summary>
    /// A caption for a standalone input. Outlined app controls receive a transparent caption
    /// immediately above their frame; other controls keep the conventional caption above their
    /// full width.
    /// </summary>
    public static ModernTextLabel CaptionFor(Control input, string caption, bool required = false, Color? color = null, Font? font = null)
    {
        var lbl = Caption(caption, required, color, font);
        if (IsOutlinedField(input))
        {
            MakeFloatingCaption(lbl, input);
            PositionFloatingCaption(lbl, input);
        }
        else
        {
            // Setting Size hands sizing over to the caller, so the width survives.
            lbl.Size = new Size(input.Width, lbl.Height);
            lbl.Location = new Point(input.Left, input.Top - lbl.Height - LabelGap);
        }
        return lbl;
    }

    /// <summary>A muted hint line — the in-app replacement for a bare hand-placed label.</summary>
    public static ModernTextLabel Note(string text, Font? font = null, Color? color = null, int wrapWidth = 0)
    {
        var lbl = new ModernTextLabel
        {
            Text = text,
            Font = font ?? ThemeManager.Tiny,
            ForeColor = color ?? ThemeManager.TextMuted,
            BackColor = Color.Transparent,
        };
        if (wrapWidth > 0) lbl.MaximumSize = new Size(wrapWidth, 0);
        return lbl;
    }

    /// <summary>Screen title inside a card or form.</summary>
    public static ModernTextLabel Title(string text)
        => new() { Text = text, Font = ThemeManager.HeadingMedium, ForeColor = ThemeManager.TextPrimary, BackColor = Color.Transparent };

    /// <summary>
    /// A row of controls flowing right to left, each vertically centred on the row's middle
    /// line. Replaces the per-screen arithmetic that guessed where a label belonged next to
    /// a combo box.
    /// </summary>
    public sealed class Row
    {
        private readonly Control _host;
        private readonly int _margin;
        private readonly int _middle;
        private int _x;   // right edge of the cursor, as a distance from the host's right edge

        public Row(Control host, int margin, int top, int height)
        {
            _host = host; _margin = margin; _x = margin;
            _middle = top + height / 2;
        }

        /// <summary>Gap inserted before the next control.</summary>
        public Row Space(int px) { _x += px; return this; }

        /// <summary>
        /// Places the next control with its right edge <see cref="ItemGap"/> left of the
        /// previous one's, and both centred on the row's middle line.
        /// </summary>
        public T Add<T>(T control, int width = 0) where T : Control
        {
            if (width > 0) control.Width = width;
            Right(_host, control, _x, _middle - control.Height / 2);
            _x += control.Width + ItemGap;
            return control;
        }

        /// <summary>Adds a control whose right edge sits <paramref name="px"/> px left of the cursor.</summary>
        public T At<T>(T control, int px) where T : Control
        {
            Right(_host, control, _x + px, _middle - control.Height / 2);
            return control;
        }

        /// <summary>
        /// A caption and its control on one line: the caption on the right, the control to its
        /// left, both centred on the row. Used by filter bars, where a caption sitting over its
        /// selector would waste a whole row per filter.
        /// </summary>
        public T Inline<T>(string caption, T input, int width = 0) where T : Control
        {
            Add(FormKit.Caption(caption));
            Space(ItemGap);
            Add(input, width);
            return input;
        }

        /// <summary>Width consumed so far.</summary>
        public int Used => _x - _margin;
    }

    /// <summary>Left edge that a right-anchored block of the given width starts at.</summary>
    public static int LeftOf(Control host, int margin, int width)
        => Math.Max(0, ResponsiveDialog.GetLayoutHost(host).ClientSize.Width - margin - width);

    /// <summary>
    /// Adds <paramref name="child"/> horizontally centred in <paramref name="host"/>.
    /// <para>
    /// The same constructor-timing trap as <see cref="Right"/> applies in reverse: a centred
    /// control measured against a not-yet-sized host lands at a negative X and stays there,
    /// because a plain left coordinate has nothing to re-derive it from. Recording the
    /// centring lets <see cref="WatchCenter"/> put it back on resize.
    /// </para>
    /// </summary>
    public static T Centered<T>(Control host, T child, int? top = null) where T : Control
    {
        Control layoutHost = ResponsiveDialog.GetLayoutHost(host);
        if (!ReferenceEquals(layoutHost, host)) return Centered(layoutHost, child, top);

        if (top.HasValue) child.Top = top.Value;
        child.Location = new Point((host.ClientSize.Width - child.Width) / 2, child.Top);
        host.Controls.Add(child);
        Centers.GetOrCreateValue(host).Add(child);
        return child;
    }

    /// <summary>Controls centred in each host, so they can be re-centred when it is resized.</summary>
    private static readonly ConditionalWeakTable<Control, List<Control>> Centers = new();

    /// <summary>Re-centres <paramref name="child"/> now and on every resize of its host.</summary>
    public static void WatchCenter(Control host, Control child)
    {
        host = ResponsiveDialog.GetLayoutHost(host);
        if (!Watched.TryGetValue(host, out _)) { Watch(host); }
        host.Resize += (s, e) =>
        {
            Control layoutHost = ResponsiveDialog.GetLayoutHost(host);
            if (ReferenceEquals(child.Parent, layoutHost))
                child.Left = (layoutHost.ClientSize.Width - child.Width) / 2;
        };
    }

    /// <summary>
    /// Narrowest content column worth laying out for. Below this a screen is being measured
    /// before it has a real size, not shown in a window this small.
    /// </summary>
    public const int MinContentW = 320;

    /// <summary>
    /// Width a page's content column should take: everything the host has left after
    /// <paramref name="margin"/>, capped at <paramref name="max"/>.
    /// <para>
    /// Hard-coded content widths look right on the developer's monitor and clip on a smaller
    /// one, because a WinForms control placed beyond the client area is not reflowed — it is
    /// simply cut off. Deriving the width from the host is what keeps a card readable when the
    /// window shrinks, while the cap stops the text from running the full width of a 4K display.
    /// </para>
    /// <para>
    /// A control that has not been added to a form yet still reports the 150px designer width,
    /// and a view built at construction time measures that. Such a host is treated as unsized
    /// and gets <paramref name="max"/>, so the screen is laid out at its design width and only
    /// narrows once it is actually on screen.
    /// </para>
    /// </summary>
    public static int ContentWidth(Control host, int margin = PagePad, int max = 1020)
    {
        int avail = ResponsiveDialog.GetLayoutHost(host).ClientSize.Width - margin * 2;
        if (avail < MinContentW) return max;
        return Math.Max(MinContentW, Math.Min(max, avail));
    }

    /// <summary>
    /// The full usable width of a page, retaining a practical fallback while a control is still
    /// at WinForms' temporary designer-size during construction. Use this for data previews and
    /// page surfaces that should behave like the Employees grid rather than stopping at a narrow
    /// design cap.
    /// </summary>
    public static int FullContentWidth(Control host, int margin = PagePad, int fallback = 1040)
    {
        int available = ResponsiveDialog.GetLayoutHost(host).ClientSize.Width - margin * 2;
        return available < MinContentW ? fallback : Math.Max(MinContentW, available);
    }

    /// <summary>
    /// Keeps a page-level child flush with the standard right/left page insets as its host grows.
    /// <see cref="Right"/> remembers only an edge offset; this companion also updates the
    /// child's width, which is what lets a table or preview use newly available screen width.
    /// </summary>
    public static void FitFullWidth(Control host, Control child, int margin = PagePad, int fallback = 1040)
    {
        host = ResponsiveDialog.GetLayoutHost(host);
        void Apply()
        {
            if (child.IsDisposed || child.Parent != host) return;
            int width = FullContentWidth(host, margin, fallback);
            child.Width = width;
            child.Left = Math.Max(0, host.ClientSize.Width - margin - width);
        }

        host.Resize += (sender, args) => Apply();
        host.HandleCreated += (sender, args) => Apply();
        Apply();
    }

    /// <summary>
    /// Re-measures every registered content block of <paramref name="host"/> against a new
    /// client width. Screens that own cards call this from their resize handler instead of
    /// assuming a fixed content width.
    /// </summary>
    public static void FitContent(Control host, Action<int> apply, int margin = PagePad, int max = 1020)
        => apply(ContentWidth(host, margin, max));
}

/// <summary>
/// Top-down flow inside one card, form or panel. Every helper places itself against the
/// RIGHT edge and advances the cursor, so a card's height is the sum of its rows and a
/// column's captions can never drift onto their inputs.
/// </summary>
public sealed class Stack
{
    private readonly Control _host;

    /// <summary>Distance of the flow's right edge from the host's right edge.</summary>
    public int Margin { get; }

    /// <summary>Top of the next row.</summary>
    public int Y { get; private set; }

    public Stack(Control host, int margin = FormKit.CardPad, int top = FormKit.CardPad)
    {
        _host = host; Margin = margin; Y = top;
    }

    private Control Host => ResponsiveDialog.GetLayoutHost(_host);

    /// <summary>Width available to the right of <see cref="Margin"/>.</summary>
    public int Width => Math.Max(0, Host.ClientSize.Width - Margin);

    /// <summary>Moves the cursor down without drawing anything.</summary>
    public Stack Gap(int px) { Y += px; return this; }

    /// <summary>
    /// Advances past a card, leaving <see cref="FormKit.CardGap"/> between it and whatever
    /// comes next. Card heights already include their own insets, so the caller must not add a
    /// padding of its own — that is how a card ends up 18px from its neighbour on one screen
    /// and 24px on another.
    /// </summary>
    public Stack Below(Control card) { Y += card.Height + FormKit.CardGap; return this; }

    /// <summary>Moves the cursor to an absolute top.</summary>
    public Stack At(int top) { Y = top; return this; }

    /// <summary>Screen or card title.</summary>
    public ModernTextLabel Title(string text)
    {
        var lbl = FormKit.Title(text);
        FormKit.Right(_host, lbl, Margin, Y);
        Y += lbl.Height + 10;
        return lbl;
    }

    /// <summary>Section rule with its caption.</summary>
    public Panel Section(string text, int width)
    {
        var head = UIFactory.SectionHeader(text, 0, Y, width);
        FormKit.Right(_host, head, Margin, Y, width);
        Y += head.Height + 12;
        return head;
    }

    /// <summary>
    /// A muted hint line, wrapped to the host's width. <paramref name="lines"/> caps how many
    /// lines it may grow to; without the wrap a long version string simply runs off the left
    /// edge of a narrow window instead of breaking.
    /// </summary>
    public ModernTextLabel Note(string text, Font? font = null, Color? color = null, int lines = 1)
    {
        var lbl = FormKit.Note(text, font, color);
        // The cap must use the line height of the font the note is actually drawn in.
        // It used to use CaptionH (the Tiny font) for every note, so a note set in the
        // larger Small font was capped below the height its own lines needed and the
        // last line was clipped away.
        int lineH = TextLayout.LineHeight(font ?? ThemeManager.Tiny);
        lbl.MaximumSize = new Size(Width, lines <= 1 ? lineH * 2 + 4 : lines * lineH + 4);
        FormKit.Right(_host, lbl, Margin, Y);
        Y += lbl.Height + 10;
        return lbl;
    }

    /// <summary>A right-aligned line of body text (buttons, badges, counts).</summary>
    public ModernTextLabel Line(string text, Font? font = null, Color? color = null)
    {
        var lbl = FormKit.Note(text, font ?? ThemeManager.Body, color);
        lbl.MaximumSize = new Size(Width, FormKit.CaptionH * 3 + 4);
        FormKit.Right(_host, lbl, Margin, Y);
        Y += lbl.Height + 6;
        return lbl;
    }

    /// <summary>
    /// A captioned field: outlined inputs carry their caption across their own top edge, while
    /// other controls keep it directly above the input. Both end at <paramref name="margin"/>,
    /// so a label can never drift away from the control it describes.
    /// <para>
    /// Use it for a field that is alone on its row. To put several fields side by side, use
    /// <see cref="BeginFieldRow"/> — <see cref="Field"/> always drops to the next row, so
    /// passing it different column offsets produces a staircase, not a row.
    /// </para>
    /// </summary>
    public T Field<T>(string caption, T input, int width, int? margin = null, bool required = false, int inputHeight = FormKit.InputH) where T : Control
    {
        int m = margin ?? Margin;
        width = Clamp(width, m);
        var lbl = FormKit.Caption(caption, required);
        bool floating = FormKit.IsOutlinedField(input);
        if (floating) FormKit.MakeFloatingCaption(lbl, input);
        FormKit.Right(_host, lbl, m, Y);
        int top = Y + lbl.Height + FormKit.LabelGap;
        input.Height = inputHeight;
        FormKit.Right(_host, input, m, top, width);
        if (floating) FormKit.PositionFloatingCaption(lbl, input);
        Y = top + inputHeight + FormKit.RowGap;
        return input;
    }

    private int _fieldRowTop;

    /// <summary>
    /// Starts a row of captioned fields that sit side by side. Add each field with
    /// <see cref="RowField"/>, then close the row with <see cref="EndFieldRow"/>.
    /// <para>
    /// This is what a two- or three-column form needs. Because <see cref="Field"/> advances the
    /// cursor on every call, a form written as a sequence of fields with different column
    /// offsets comes out as a staircase — the first field on row 1, the second on row 2 one
    /// column to its left — which is the classic "the inputs are not in one line" defect.
    /// </para>
    /// </summary>
    public Stack BeginFieldRow() { _fieldRowTop = Y; return this; }

    /// <summary>
    /// Adds a captioned field to the row opened by <see cref="BeginFieldRow"/>, at
    /// <paramref name="columnMargin"/> from the host's right edge. Does not advance the cursor.
    /// </summary>
    public T RowField<T>(string caption, T input, int width, int columnMargin, bool required = false, int inputHeight = FormKit.InputH) where T : Control
    {
        width = Clamp(width, columnMargin);
        var lbl = FormKit.Caption(caption, required);
        bool floating = FormKit.IsOutlinedField(input);
        if (floating) FormKit.MakeFloatingCaption(lbl, input);
        FormKit.Right(_host, lbl, columnMargin, _fieldRowTop);
        int top = _fieldRowTop + lbl.Height + FormKit.LabelGap;
        input.Height = inputHeight;
        FormKit.Right(_host, input, columnMargin, top, width);
        if (floating) FormKit.PositionFloatingCaption(lbl, input);
        return input;
    }

    /// <summary>Closes a row of fields, dropping the cursor past the tallest of them.</summary>
    public Stack EndFieldRow() { Y = _fieldRowTop + FormKit.FieldH + FormKit.RowGap; return this; }

    /// <summary>A field with no caption (search boxes and similar), at the row's height.</summary>
    public T Bare<T>(T input, int width, int? margin = null) where T : Control
    {
        int m = margin ?? Margin;
        input.Height = FormKit.InputH;
        FormKit.Right(_host, input, m, Y, Clamp(width, m));
        Y += input.Height + FormKit.RowGap;
        return input;
    }

    /// <summary>A caption to the right of its control on the same line, both middle-aligned.</summary>
    public T Inline<T>(string caption, T input, int width, int? margin = null) where T : Control
    {
        int m = margin ?? Margin;
        var lbl = FormKit.Caption(caption);
        var row = new FormKit.Row(_host, m, Y, FormKit.InputH);
        row.Add(input, width);
        row.Space(FormKit.ItemGap);
        row.Add(lbl);
        Y += FormKit.InputH + FormKit.RowGap;
        return input;
    }

    /// <summary>Places an already-sized control and advances the cursor past it.</summary>
    public T Add<T>(T control, int? margin = null, int width = 0, int? gap = null) where T : Control
    {
        FormKit.Right(_host, control, margin ?? Margin, Y, width);
        Y += control.Height + (gap ?? FormKit.RowGap);
        return control;
    }

    /// <summary>Places a control at an explicit top, leaving the cursor alone.</summary>
    public T Put<T>(T control, int margin, int top, int width = 0) where T : Control
    {
        FormKit.Right(_host, control, margin, top, width);
        return control;
    }

    /// <summary>Adds a control to a column of the flow at the given column offset.</summary>
    public T Column<T>(T control, int columnMargin, int top, int width = 0) where T : Control
    {
        FormKit.Right(_host, control, columnMargin, top, width);
        return control;
    }

    /// <summary>
    /// Caps a requested width to the room actually left in the host at that right offset.
    /// <para>
    /// Screens declare the width a field looks right at, and this keeps that declaration
    /// honest on a smaller window: a control placed wider than the space to its left is not
    /// reflowed by WinForms, it is simply clipped, so the field would disappear off the left
    /// edge instead of narrowing.
    /// </para>
    /// </summary>
    private int Clamp(int width, int margin)
        => Math.Max(FormKit.MinContentW / 2, Math.Min(width, Math.Max(FormKit.MinContentW, Host.ClientSize.Width - margin - FormKit.CardPad)));
}

/// <summary>
/// A right-to-left row of controls that wraps instead of overflowing.
/// <para>
/// Used for action groups with more than two or three buttons. A hand-placed row of four
/// 230px buttons needs about 900px; on anything narrower the last button silently runs off
/// the left edge. Here the group reflows onto a second line and stays reachable.
/// </para>
/// </summary>
public sealed class WrapGroup
{
    private readonly FlowLayoutPanel _panel;
    private int _margin;

    public WrapGroup(Control host, int margin, int top, int height = FormKit.ControlH, int maxWidth = 0)
    {
        _margin = margin;
        int w = maxWidth > 0
            ? FormKit.ContentWidth(host, margin, maxWidth)
            : Math.Max(FormKit.MinContentW, host.ClientSize.Width - margin * 2);
        _panel = new FlowLayoutPanel
        {
            Location = new Point(Math.Max(0, host.ClientSize.Width - margin - w), top),
            Size = new Size(w, height),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };
        host.Controls.Add(_panel);
    }

    /// <summary>Adds a control to the group, with the scale's gap between items.</summary>
    public T Add<T>(T control) where T : Control
    {
        control.Margin = new Padding(FormKit.ItemGap / 2, 0, FormKit.ItemGap / 2, 0);
        _panel.Controls.Add(control);
        return control;
    }

    /// <summary>Height the group needs once its items have wrapped — read after adding them.</summary>
    public int Height => Math.Max(_panel.Height, _panel.GetPreferredSize(new Size(_panel.Width, 0)).Height);

    /// <summary>Re-applies the group's width after the host has been resized.</summary>
    public void Fit(Control host)
    {
        int w = Math.Max(FormKit.MinContentW, host.ClientSize.Width - _margin * 2);
        _panel.Width = w;
        _panel.Location = new Point(Math.Max(0, host.ClientSize.Width - _margin - w), _panel.Top);
    }
}
