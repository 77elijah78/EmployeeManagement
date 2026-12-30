using System.ComponentModel;
using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;

namespace EmployeeManagement.Forms;

internal sealed record DashboardSlice(string Label, double Value, Color Color);
internal sealed record DashboardLinePoint(string Label, double Value);
internal sealed record DashboardListRow(
    string Title, string Detail, string Value, Color Color, double? BarValue = null, string? Meta = null);

internal enum DashboardListPresentation
{
    Default,
    Reminders,
    Birthdays,
    Service,
}

/// <summary>Shared painting for the dashboard's white, rounded information cards.</summary>
internal abstract class DashboardPaintControl : Control
{
    protected DashboardPaintControl()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected void DrawSurface(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = ThemeManager.RoundRect(FormKit.FrameBounds(ClientRectangle), FormKit.Radius + 2F);
        using (var brush = new SolidBrush(ThemeManager.BackCard)) g.FillPath(brush, path);
        using (var pen = new Pen(ThemeManager.BorderLight, 1F)) g.DrawPath(pen, path);
    }

    protected void DrawTitle(Graphics g, string text)
    {
        TextLayout.DrawCentered(g, text, ThemeManager.BodyBold, ThemeManager.TextPrimary,
            new Rectangle(16, 12, Math.Max(1, Width - 32), 25), TextFormatFlags.Right);
    }

    protected void DrawEmpty(Graphics g, string text, Rectangle bounds)
        => TextLayout.DrawCentered(g, text, ThemeManager.Small, ThemeManager.TextMuted, bounds);
}

/// <summary>A compact KPI card with a title, value, unit, icon tile, and optional footnote.</summary>
internal sealed class DashboardMetricCard : DashboardPaintControl
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Unit { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Hint { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Icon { get; set; } = "•";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Accent { get; set; } = ThemeManager.Accent;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowHint { get; set; } = true;

    public DashboardMetricCard()
    {
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        DrawSurface(g);

        bool compact = Height < 125;
        int iconSize = compact ? 32 : 36;
        var iconRect = new Rectangle(Width - 16 - iconSize, compact ? 14 : 18, iconSize, iconSize);
        using (var path = ThemeManager.RoundRect(iconRect, 9F))
        using (var brush = new SolidBrush(Color.FromArgb(24, Accent.R, Accent.G, Accent.B)))
            g.FillPath(brush, path);
        TextLayout.DrawCentered(g, Icon, ThemeManager.IconFont, Accent, iconRect);

        int titleRight = iconRect.Left - 10;
        int titleTop = compact ? 16 : 20;
        TextLayout.DrawCentered(g, Title, ThemeManager.SmallBold, ThemeManager.TextPrimary,
            new Rectangle(14, titleTop, Math.Max(1, titleRight - 14), 22), TextFormatFlags.Right);

        int valueY = compact ? 42 : 48;
        int valueWidth = Math.Max(1, iconRect.Left - 24);
        using (var valueFont = ThemeManager.CreateFont(compact ? 20F : 22F, FontStyle.Bold))
            TextLayout.DrawCentered(g, Value, valueFont, ThemeManager.TextPrimary,
                new Rectangle(14, valueY, valueWidth, 30), TextFormatFlags.Right);

        int unitY = compact ? 72 : 81;
        if (!string.IsNullOrWhiteSpace(Unit))
            TextLayout.DrawCentered(g, Unit, ThemeManager.Tiny, ThemeManager.TextMuted,
                new Rectangle(14, unitY, Math.Max(1, Width - 28), 16), TextFormatFlags.Right);

        if (ShowHint && !string.IsNullOrWhiteSpace(Hint))
            TextLayout.DrawCentered(g, Hint, ThemeManager.Tiny, Accent,
                new Rectangle(14, Height - (compact ? 17 : 20), Math.Max(1, Width - 28), 15), TextFormatFlags.Right);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            OnClick(EventArgs.Empty);
            return;
        }
        base.OnKeyDown(e);
    }
}

/// <summary>A donut chart with a centered total and a compact RTL legend.</summary>
internal sealed class DashboardDonutCard : DashboardPaintControl
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string CenterTitle { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string CenterValue { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Unit { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<DashboardSlice> Slices { get; set; } = [];

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        DrawSurface(g);
        DrawTitle(g, Title);

        var slices = Slices.Where(s => s.Value > 0).ToList();
        double total = slices.Sum(s => s.Value);
        bool wide = Width >= 280;
        int chartSize = wide
            ? Math.Min(142, Math.Max(96, Height - 96))
            : Math.Min(104, Math.Max(80, Height - 130));
        var chart = wide
            ? new Rectangle(18, 48, chartSize, chartSize)
            : new Rectangle((Width - chartSize) / 2, 44, chartSize, chartSize);

        DrawDonut(g, chart, slices, total);
        var legend = wide
            ? new Rectangle(chart.Right + 20, 54, Math.Max(1, Width - chart.Right - 38), Height - 70)
            : new Rectangle(16, chart.Bottom + 7, Math.Max(1, Width - 32), Math.Max(1, Height - chart.Bottom - 14));
        DrawLegend(g, slices, total, legend);
    }

    private void DrawDonut(Graphics g, Rectangle chart, List<DashboardSlice> slices, double total)
    {
        if (total <= 0)
        {
            using var ring = new Pen(ThemeManager.BorderLight, Math.Max(12F, chart.Width / 7F));
            g.DrawEllipse(ring, chart);
        }
        else
        {
            var outer = new RectangleF(chart.X, chart.Y, chart.Width, chart.Height);
            float start = -90F;
            foreach (var slice in slices)
            {
                float sweep = (float)(slice.Value / total * 360D);
                using (var brush = new SolidBrush(slice.Color)) g.FillPie(brush, outer, start, sweep);
                start += sweep;
            }

            int inset = Math.Max(12, chart.Width / 5);
            using (var inner = new SolidBrush(ThemeManager.BackCard))
                g.FillEllipse(inner, chart.X + inset, chart.Y + inset,
                    Math.Max(1, chart.Width - inset * 2), Math.Max(1, chart.Height - inset * 2));
        }

        var center = new Rectangle(chart.X, chart.Y + chart.Height / 2 - 30, chart.Width, 60);
        using (var valueFont = ThemeManager.CreateFont(19F, FontStyle.Bold))
            TextLayout.DrawCentered(g, total > 0 ? CenterValue : "—", valueFont,
                ThemeManager.TextPrimary, new Rectangle(center.X, center.Y, center.Width, 30));
        TextLayout.DrawCentered(g, CenterTitle, ThemeManager.Tiny, ThemeManager.TextMuted,
            new Rectangle(center.X, center.Y + 30, center.Width, 20));
    }

    private void DrawLegend(Graphics g, List<DashboardSlice> slices, double total, Rectangle bounds)
    {
        if (slices.Count == 0) return;
        int rowHeight = 28;
        int count = Math.Min(slices.Count, Math.Max(1, bounds.Height / rowHeight));
        for (int i = 0; i < count; i++)
        {
            var slice = slices[i];
            int y = bounds.Y + i * rowHeight;
            using (var dot = new SolidBrush(slice.Color)) g.FillEllipse(dot, bounds.Right - 7, y + 8, 7, 7);
            string value = PersianDigits.ToPersian(slice.Value.ToString("0.##"));
            if (!string.IsNullOrWhiteSpace(Unit)) value += " " + Unit;
            TextLayout.DrawCentered(g, value, ThemeManager.Tiny, ThemeManager.TextSecondary,
                new Rectangle(bounds.X, y, 76, 23), TextFormatFlags.Left);
            TextLayout.DrawCentered(g, slice.Label, ThemeManager.Tiny, ThemeManager.TextPrimary,
                new Rectangle(bounds.X + 82, y, Math.Max(1, bounds.Width - 94), 23), TextFormatFlags.Right);
        }
    }
}

/// <summary>A lightweight six-month line chart; no external chart dependency is required.</summary>
internal sealed class DashboardLineCard : DashboardPaintControl
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string RangeText { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<DashboardLinePoint> Points { get; set; } = [];

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        DrawSurface(g);
        DrawTitle(g, Title);

        if (!string.IsNullOrWhiteSpace(RangeText))
        {
            var range = new Rectangle(12, 12, Math.Min(112, Math.Max(1, Width - 24)), 25);
            using (var path = ThemeManager.RoundRect(range, 8F))
            using (var brush = new SolidBrush(ThemeManager.AccentSoft)) g.FillPath(brush, path);
            TextLayout.DrawCentered(g, RangeText, ThemeManager.Tiny, ThemeManager.AccentDeep, range);
        }

        if (Points.Count == 0)
        {
            DrawEmpty(g, S.NoDataFound, new Rectangle(20, 70, Math.Max(1, Width - 40), Math.Max(1, Height - 90)));
            return;
        }

        var chart = new Rectangle(42, 58, Math.Max(1, Width - 64), Math.Max(1, Height - 102));
        double min = Points.Min(p => p.Value);
        double max = Points.Max(p => p.Value);
        if (max <= min) max = min + 1D;
        double rangeValue = max - min;

        var screenPoints = new List<PointF>();
        for (int i = 0; i < Points.Count; i++)
        {
            float x = chart.Left + (Points.Count == 1 ? chart.Width / 2F : (float)i / (Points.Count - 1) * chart.Width);
            float y = chart.Bottom - (float)((Points[i].Value - min) / rangeValue) * chart.Height;
            screenPoints.Add(new PointF(x, y));
        }

        using (var gridPen = new Pen(ThemeManager.BorderLight, 1F))
        {
            for (int i = 0; i <= 4; i++)
            {
                float y = chart.Bottom - (float)i / 4F * chart.Height;
                g.DrawLine(gridPen, chart.Left, y, chart.Right, y);
                double labelValue = min + rangeValue * i / 4D;
                TextLayout.DrawCentered(g, labelValue.ToString("0"), ThemeManager.Tiny, ThemeManager.TextMuted,
                    new Rectangle(0, (int)y - 8, 36, 16), TextFormatFlags.Left);
            }
        }

        if (screenPoints.Count > 1)
        {
            using var area = new GraphicsPath();
            area.AddLine(screenPoints[0].X, chart.Bottom, screenPoints[0].X, screenPoints[0].Y);
            for (int i = 1; i < screenPoints.Count; i++) area.AddLine(screenPoints[i - 1], screenPoints[i]);
            area.AddLine(screenPoints[^1].X, screenPoints[^1].Y, screenPoints[^1].X, chart.Bottom);
            area.CloseFigure();
            using (var areaBrush = new SolidBrush(Color.FromArgb(22, ThemeManager.Accent))) g.FillPath(areaBrush, area);
        }

        using (var linePen = new Pen(ThemeManager.Accent, 2.5F) { LineJoin = LineJoin.Round })
            for (int i = 1; i < screenPoints.Count; i++) g.DrawLine(linePen, screenPoints[i - 1], screenPoints[i]);

        foreach (var point in screenPoints)
        {
            using (var fill = new SolidBrush(Color.White)) g.FillEllipse(fill, point.X - 4, point.Y - 4, 8, 8);
            using (var outline = new Pen(ThemeManager.Accent, 2F)) g.DrawEllipse(outline, point.X - 4, point.Y - 4, 8, 8);
        }

        for (int i = 0; i < Points.Count; i++)
        {
            int labelWidth = Math.Min(58, Math.Max(36, chart.Width / Math.Max(1, Points.Count)));
            int x = (int)screenPoints[i].X - labelWidth / 2;
            x = Math.Clamp(x, 0, Math.Max(0, Width - labelWidth));
            TextLayout.DrawCentered(g, Points[i].Label, ThemeManager.Tiny, ThemeManager.TextMuted,
                new Rectangle(x, chart.Bottom + 8, labelWidth, 18));
        }
    }
}

/// <summary>
/// A compact list used for reminders, birthdays, service years, and dashboard shortcuts.
/// The presentation switch keeps each panel's information hierarchy instead of forcing a
/// table, a notification list, and a bar chart through one set of row coordinates.
/// </summary>
internal sealed class DashboardListCard : DashboardPaintControl
{
    private const int DefaultRowTop = 50;
    private const int DefaultRowHeight = 32;
    private const int MaxRows = 5;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Footer { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<DashboardListRow> Rows { get; set; } = [];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DashboardListPresentation Presentation { get; set; } = DashboardListPresentation.Default;
    public event Action<int>? RowActivated;

    public DashboardListCard() => Cursor = Cursors.Hand;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        DrawSurface(g);
        if (Presentation == DashboardListPresentation.Reminders)
        {
            TextLayout.DrawCentered(g, Title, ThemeManager.BodyBold, ThemeManager.TextPrimary,
                new Rectangle(16, 12, Math.Max(1, Width - 64), 25), TextFormatFlags.Right);
            DrawReminderIcon(g);
        }
        else DrawTitle(g, Title);
        if (Rows.Count == 0)
        {
            DrawEmpty(g, S.NoDataFound, new Rectangle(20, 62, Math.Max(1, Width - 40), Math.Max(1, Height - 82)));
            DrawFooter(g);
            return;
        }

        switch (Presentation)
        {
            case DashboardListPresentation.Reminders:
                DrawReminders(g);
                break;
            case DashboardListPresentation.Birthdays:
                DrawBirthdays(g);
                break;
            case DashboardListPresentation.Service:
                DrawService(g);
                break;
            default:
                DrawDefaultRows(g);
                break;
        }
        DrawFooter(g);
    }

    private void DrawReminderIcon(Graphics g)
    {
        var icon = new Rectangle(Width - 38, 12, 22, 22);
        TextLayout.DrawCentered(g, "⚑", ThemeManager.IconFont, ThemeManager.Accent, icon);
    }

    private void DrawReminders(Graphics g)
    {
        int rowHeight = 42;
        int count = Math.Min(Rows.Count, 3);
        for (int i = 0; i < count; i++)
        {
            var row = Rows[i];
            int y = 48 + i * rowHeight;
            var rowBounds = new Rectangle(12, y, Math.Max(1, Width - 24), 36);
            using (var path = ThemeManager.RoundRect(rowBounds, 8F))
            using (var brush = new SolidBrush(Color.FromArgb(18, row.Color.R, row.Color.G, row.Color.B)))
                g.FillPath(brush, path);

            var icon = new Rectangle(Width - 46, y + 3, 30, 30);
            using (var path = ThemeManager.RoundRect(icon, 8F))
            using (var brush = new SolidBrush(Color.FromArgb(32, row.Color.R, row.Color.G, row.Color.B)))
                g.FillPath(brush, path);
            TextLayout.DrawCentered(g, "•", ThemeManager.IconFont, row.Color, icon);

            int valueWidth = string.IsNullOrWhiteSpace(row.Value) ? 0 : 48;
            if (valueWidth > 0)
                TextLayout.DrawCentered(g, row.Value, ThemeManager.SmallBold, row.Color,
                    new Rectangle(14, y + 7, valueWidth, 22), TextFormatFlags.Left);
            int textLeft = 14 + valueWidth + (valueWidth > 0 ? 8 : 0);
            int textRight = icon.Left - 10;
            int textWidth = Math.Max(1, textRight - textLeft);
            TextLayout.DrawCentered(g, row.Title, ThemeManager.SmallBold, ThemeManager.TextPrimary,
                new Rectangle(textLeft, y + 3, textWidth, 18), TextFormatFlags.Right);
            if (!string.IsNullOrWhiteSpace(row.Detail))
                TextLayout.DrawCentered(g, row.Detail, ThemeManager.Tiny, ThemeManager.TextMuted,
                    new Rectangle(textLeft, y + 20, textWidth, 14), TextFormatFlags.Right);
        }
    }

    private void DrawBirthdays(Graphics g)
    {
        const int headerY = 42;
        const int rowTop = 68;
        const int rowHeight = 26;
        int innerWidth = Math.Max(1, Width - 28);
        int nameWidth = Math.Max(80, innerWidth * 42 / 100);
        int dateWidth = Math.Max(54, innerWidth * 22 / 100);
        int ageWidth = Math.Max(28, innerWidth * 12 / 100);
        int departmentWidth = Math.Max(1, innerWidth - nameWidth - dateWidth - ageWidth);
        int right = Width - 14;
        var nameColumn = new Rectangle(right - nameWidth, headerY, nameWidth, 24);
        var dateColumn = new Rectangle(nameColumn.Left - dateWidth, headerY, dateWidth, 24);
        var ageColumn = new Rectangle(dateColumn.Left - ageWidth, headerY, ageWidth, 24);
        var departmentColumn = new Rectangle(ageColumn.Left - departmentWidth, headerY, departmentWidth, 24);

        using (var headerBrush = new SolidBrush(ThemeManager.AccentSoft))
            g.FillRectangle(headerBrush, 14, headerY, innerWidth, 24);
        DrawTableHeader(g, S.FullName, nameColumn);
        DrawTableHeader(g, S.BirthDate, dateColumn);
        DrawTableHeader(g, S.Age, ageColumn);
        DrawTableHeader(g, S.Department, departmentColumn);

        int count = Math.Min(Rows.Count, MaxRows);
        for (int i = 0; i < count; i++)
        {
            var row = Rows[i];
            int y = rowTop + i * rowHeight;
            if (i % 2 == 1)
                using (var stripe = new SolidBrush(Color.FromArgb(180, ThemeManager.BackSurface)))
                    g.FillRectangle(stripe, 14, y, innerWidth, rowHeight);

            var nameBounds = new Rectangle(nameColumn.X, y, nameColumn.Width, rowHeight);
            var dateBounds = new Rectangle(dateColumn.X, y, dateColumn.Width, rowHeight);
            var ageBounds = new Rectangle(ageColumn.X, y, ageColumn.Width, rowHeight);
            var departmentBounds = new Rectangle(departmentColumn.X, y, departmentColumn.Width, rowHeight);
            var avatar = new Rectangle(nameBounds.Right - 28, y + 3, 20, 20);
            using (var avatarBrush = new SolidBrush(Color.FromArgb(28, row.Color.R, row.Color.G, row.Color.B)))
                g.FillEllipse(avatarBrush, avatar);
            string initial = string.IsNullOrWhiteSpace(row.Title) ? "•" : row.Title.Trim()[..1];
            TextLayout.DrawCentered(g, initial, ThemeManager.Tiny, row.Color, avatar);
            TextLayout.DrawCentered(g, row.Title, ThemeManager.Tiny, ThemeManager.TextPrimary,
                new Rectangle(nameBounds.X, y, Math.Max(1, nameBounds.Width - 32), rowHeight), TextFormatFlags.Right);
            TextLayout.DrawCentered(g, row.Value, ThemeManager.Tiny, ThemeManager.TextSecondary, dateBounds, TextFormatFlags.Right);
            TextLayout.DrawCentered(g, row.Meta ?? "—", ThemeManager.Tiny, ThemeManager.TextSecondary, ageBounds);
            TextLayout.DrawCentered(g, row.Detail, ThemeManager.Tiny, ThemeManager.TextSecondary, departmentBounds, TextFormatFlags.Right);
        }
    }

    private static void DrawTableHeader(Graphics g, string text, Rectangle bounds)
        => TextLayout.DrawCentered(g, text, ThemeManager.Tiny, ThemeManager.TextSecondary, bounds, TextFormatFlags.Right);

    private void DrawService(Graphics g)
    {
        int count = Math.Min(Rows.Count, MaxRows);
        double maxBar = Rows.Max(r => r.BarValue ?? 0D);
        if (maxBar <= 0) maxBar = 1D;
        for (int i = 0; i < count; i++)
        {
            var row = Rows[i];
            int y = DefaultRowTop + i * DefaultRowHeight;
            int valueWidth = 62;
            int nameWidth = Math.Min(116, Math.Max(76, Width / 3));
            int barLeft = 14 + valueWidth + 10;
            int barRight = Width - 14 - nameWidth - 10;
            int barWidth = Math.Max(1, barRight - barLeft);
            int barY = y + 17;

            TextLayout.DrawCentered(g, row.Value, ThemeManager.Tiny, ThemeManager.TextSecondary,
                new Rectangle(14, y, valueWidth, 20), TextFormatFlags.Left);
            TextLayout.DrawCentered(g, row.Title, ThemeManager.SmallBold, ThemeManager.TextPrimary,
                new Rectangle(barRight + 10, y, nameWidth, 20), TextFormatFlags.Right);
            using (var track = new SolidBrush(ThemeManager.BorderLight))
                g.FillRectangle(track, barLeft, barY, barWidth, 4);
            int fillWidth = (int)(barWidth * Math.Clamp((row.BarValue ?? 0D) / maxBar, 0D, 1D));
            using (var bar = new SolidBrush(ThemeManager.Accent)) g.FillRectangle(bar, barLeft, barY, fillWidth, 4);
        }
    }

    private void DrawDefaultRows(Graphics g)
    {
        double maxBar = Rows.Max(r => r.BarValue ?? 0D);
        if (maxBar <= 0) maxBar = 1D;
        int count = Math.Min(Rows.Count, MaxRows);
        for (int i = 0; i < count; i++)
        {
            var row = Rows[i];
            int y = DefaultRowTop + i * DefaultRowHeight;
            var avatar = new Rectangle(Width - 38, y + 3, 22, 22);
            using (var avatarBrush = new SolidBrush(Color.FromArgb(28, row.Color.R, row.Color.G, row.Color.B)))
                g.FillEllipse(avatarBrush, avatar);
            string initial = string.IsNullOrWhiteSpace(row.Title) ? "•" : row.Title.Trim()[..1];
            TextLayout.DrawCentered(g, initial, ThemeManager.Tiny, row.Color, avatar);

            int valueWidth = string.IsNullOrWhiteSpace(row.Value) ? 0 : 92;
            if (valueWidth > 0)
                TextLayout.DrawCentered(g, row.Value, ThemeManager.Tiny, ThemeManager.TextSecondary,
                    new Rectangle(14, y, valueWidth, 20), TextFormatFlags.Left);

            int textLeft = 14 + valueWidth + (valueWidth > 0 ? 10 : 0);
            int textRight = avatar.Left - 10;
            int textWidth = Math.Max(1, textRight - textLeft);
            TextLayout.DrawCentered(g, row.Title, ThemeManager.SmallBold, ThemeManager.TextPrimary,
                new Rectangle(textLeft, y, textWidth, 18), TextFormatFlags.Right);
            if (!string.IsNullOrWhiteSpace(row.Detail))
                TextLayout.DrawCentered(g, row.Detail, ThemeManager.Tiny, ThemeManager.TextMuted,
                    new Rectangle(textLeft, y + 15, textWidth, 14), TextFormatFlags.Right);

            if (row.BarValue.HasValue)
            {
                int barY = y + 27;
                using (var track = new SolidBrush(ThemeManager.BorderLight))
                    g.FillRectangle(track, textLeft, barY, textWidth, 3);
                int fillWidth = (int)(textWidth * Math.Clamp((row.BarValue ?? 0D) / maxBar, 0D, 1D));
                using (var bar = new SolidBrush(row.Color)) g.FillRectangle(bar, textLeft, barY, fillWidth, 3);
            }
        }
    }

    private void DrawFooter(Graphics g)
    {
        if (!string.IsNullOrWhiteSpace(Footer))
            TextLayout.DrawCentered(g, Footer, ThemeManager.Tiny, ThemeManager.Accent,
                new Rectangle(16, Height - 19, Math.Max(1, Width - 32), 16), TextFormatFlags.Left);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || Rows.Count == 0) return;
        (int rowTop, int rowHeight) = Presentation switch
        {
            DashboardListPresentation.Reminders => (48, 42),
            DashboardListPresentation.Birthdays => (68, 26),
            _ => (DefaultRowTop, DefaultRowHeight),
        };
        if (e.Location.Y < rowTop) return;
        int index = (e.Location.Y - rowTop) / rowHeight;
        if (index >= 0 && index < Math.Min(Rows.Count, Presentation == DashboardListPresentation.Reminders ? 3 : MaxRows))
            RowActivated?.Invoke(index);
    }
}
