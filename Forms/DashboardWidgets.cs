using System.ComponentModel;
using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;

namespace EmployeeManagement.Forms;

internal sealed record DashboardSlice(string Label, double Value, Color Color);
internal sealed record DashboardLinePoint(string Label, double Value);
internal sealed record DashboardListRow(
    string Title, string Detail, string Value, Color Color, double? BarValue = null);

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
        using var path = ThemeManager.RoundRect(FormKit.FrameBounds(ClientRectangle), FormKit.RadiusLg);
        using (var brush = new SolidBrush(ThemeManager.BackCard)) g.FillPath(brush, path);
        using (var pen = new Pen(ThemeManager.BorderLight, 1F)) g.DrawPath(pen, path);
    }

    protected void DrawTitle(Graphics g, string text)
    {
        TextLayout.DrawCentered(g, text, ThemeManager.BodyBold, ThemeManager.TextPrimary,
            new Rectangle(16, 13, Math.Max(1, Width - 32), 26), TextFormatFlags.Right);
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

        int iconSize = Width < 180 ? 28 : 34;
        var iconRect = new Rectangle(Width - 16 - iconSize, 13, iconSize, iconSize);
        using (var path = ThemeManager.RoundRect(iconRect, 9F))
        using (var brush = new SolidBrush(Color.FromArgb(24, Accent.R, Accent.G, Accent.B)))
            g.FillPath(brush, path);
        TextLayout.DrawCentered(g, Icon, ThemeManager.IconFont, Accent, iconRect);

        int titleRight = iconRect.Left - 10;
        TextLayout.DrawCentered(g, Title, ThemeManager.SmallBold, ThemeManager.TextSecondary,
            new Rectangle(14, 17, Math.Max(1, titleRight - 14), 22), TextFormatFlags.Right);

        int valueY = Height >= 100 ? 42 : 34;
        using (var valueFont = ThemeManager.CreateFont(22F, FontStyle.Bold))
            TextLayout.DrawCentered(g, Value, valueFont, ThemeManager.TextPrimary,
                new Rectangle(14, valueY, Math.Max(1, Width - 28), 30), TextFormatFlags.Right);

        int unitY = ShowHint ? valueY + 32 : Height - 25;
        if (!string.IsNullOrWhiteSpace(Unit))
            TextLayout.DrawCentered(g, Unit, ThemeManager.Tiny, ThemeManager.TextMuted,
                new Rectangle(14, unitY, Math.Max(1, Width - 28), 16), TextFormatFlags.Right);

        if (ShowHint && !string.IsNullOrWhiteSpace(Hint))
            TextLayout.DrawCentered(g, Hint, ThemeManager.Tiny, Accent,
                new Rectangle(14, Height - 17, Math.Max(1, Width - 28), 14), TextFormatFlags.Right);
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
            ? Math.Min(142, Math.Max(96, Height - 92))
            : Math.Min(104, Math.Max(80, Height - 130));
        var chart = wide
            ? new Rectangle(18, (Height - chartSize) / 2 + 12, chartSize, chartSize)
            : new Rectangle((Width - chartSize) / 2, 44, chartSize, chartSize);

        DrawDonut(g, chart, slices, total);
        var legend = wide
            ? new Rectangle(chart.Right + 20, 58, Math.Max(1, Width - chart.Right - 38), Height - 72)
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
        int rowHeight = 24;
        int count = Math.Min(slices.Count, Math.Max(1, bounds.Height / rowHeight));
        for (int i = 0; i < count; i++)
        {
            var slice = slices[i];
            int y = bounds.Y + i * rowHeight;
            using (var dot = new SolidBrush(slice.Color)) g.FillEllipse(dot, bounds.Right - 7, y + 7, 7, 7);
            string value = PersianDigits.ToPersian(slice.Value.ToString("0.##"));
            if (!string.IsNullOrWhiteSpace(Unit)) value += " " + Unit;
            TextLayout.DrawCentered(g, value, ThemeManager.Tiny, ThemeManager.TextSecondary,
                new Rectangle(bounds.X, y, 72, 20), TextFormatFlags.Left);
            TextLayout.DrawCentered(g, slice.Label, ThemeManager.Tiny, ThemeManager.TextPrimary,
                new Rectangle(bounds.X + 78, y, Math.Max(1, bounds.Width - 90), 20), TextFormatFlags.Right);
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
            var range = new Rectangle(12, 12, Math.Min(112, Width - 24), 25);
            using (var path = ThemeManager.RoundRect(range, 8F))
            using (var brush = new SolidBrush(ThemeManager.AccentSoft)) g.FillPath(brush, path);
            TextLayout.DrawCentered(g, RangeText, ThemeManager.Tiny, ThemeManager.AccentDeep, range);
        }

        if (Points.Count == 0)
        {
            DrawEmpty(g, S.NoDataFound, new Rectangle(20, 70, Math.Max(1, Width - 40), Height - 90));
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

/// <summary>A compact list used for service years, birthdays, and dashboard shortcuts.</summary>
internal sealed class DashboardListCard : DashboardPaintControl
{
    private const int RowTop = 50;
    private const int RowHeight = 30;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Footer { get; set; } = string.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<DashboardListRow> Rows { get; set; } = [];
    public event Action<int>? RowActivated;

    public DashboardListCard() => Cursor = Cursors.Hand;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        DrawSurface(g);
        DrawTitle(g, Title);
        if (Rows.Count == 0)
        {
            DrawEmpty(g, S.NoDataFound, new Rectangle(20, 62, Math.Max(1, Width - 40), Height - 82));
            return;
        }

        double maxBar = Rows.Max(r => r.BarValue ?? 0D);
        if (maxBar <= 0) maxBar = 1D;
        int count = Math.Min(Rows.Count, 4);
        for (int i = 0; i < count; i++)
        {
            var row = Rows[i];
            int y = RowTop + i * RowHeight;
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

        if (!string.IsNullOrWhiteSpace(Footer))
            TextLayout.DrawCentered(g, Footer, ThemeManager.Tiny, ThemeManager.Accent,
                new Rectangle(16, Height - 19, Math.Max(1, Width - 32), 16), TextFormatFlags.Left);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || Rows.Count == 0 || e.Location.Y < RowTop) return;
        int index = (e.Location.Y - RowTop) / RowHeight;
        if (index >= 0 && index < Math.Min(Rows.Count, 4)) RowActivated?.Invoke(index);
    }
}
