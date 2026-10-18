using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;
using EmployeeManagement.Services;
using EmployeeManagement.Models;

namespace EmployeeManagement.Forms;

public class DashboardView : UserControl
{
    // Cards are tracked by reference rather than by their index in Controls: this screen used
    // to address them as Controls[2]..Controls[8], which shifts by one the moment anything is
    // added to the tree and silently misplaces the whole grid instead of failing.
    private readonly List<Control> _kpiCards = [];
    private readonly List<Control> _deptCards = [];
    private Panel _welcome = null!;
    private Panel _secKpi = null!, _secDept = null!;
    private int _kpiTop, _deptTop;
    private int _builtFor = -1;

    /// <summary>Loaded once and reused: a width change re-lays out the cards, it does not
    /// re-query the dashboard.</summary>
    private DashboardStats _stats = new();
    private List<Department> _depts = [];

    // Built once the control has a real size: this view is constructed before it is added to
    // the content area, so its width is still the 150px placeholder at construction time.
    public DashboardView()
    {
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        AutoScroll = true;
        Resize += (s, e) => EnsureBuilt();
        DepartmentService.DepartmentsChanged += () =>
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(RefreshDashboardData));
            else RefreshDashboardData();
        };
    }

    /// <summary>Reloads stats/departments and rebuilds, e.g. after an import created departments.</summary>
    public void RefreshDashboardData()
    {
        try { _stats = OrderService.GetDashboardStats(); _depts = EmployeeService.GetDepartments(); }
        catch { }
        _builtFor = -1;
        EnsureBuilt();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        EnsureBuilt();
    }

    private void EnsureBuilt()
    {
        int w = FormKit.FullContentWidth(this);
        if (w == _builtFor) return;
        _builtFor = w;
        Controls.Clear();
        _kpiCards.Clear();
        _deptCards.Clear();
        BuildUI();
    }

    private void BuildUI()
    {
        if (_stats.TotalEmployees == 0)
        {
            try { _stats = OrderService.GetDashboardStats(); _depts = EmployeeService.GetDepartments(); }
            catch { _stats = new(); _depts = []; }
        }

        int cw = _builtFor;

        _welcome = new DoubleBufferedPanel { Size = new Size(cw, 70), BackColor = Color.Transparent };
        _welcome.Paint += (s, e) =>
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var greet = DateTime.Now.Hour < 12 ? S.GoodMorning : DateTime.Now.Hour < 17 ? S.GoodAfternoon : S.GoodEvening;
            int W = _welcome.Width;
            PaintHelper.DrawRight(g, $"{greet}، {AuthService.CurrentUser?.FullName ?? S.User}", ThemeManager.HeadingMedium, ThemeManager.TextPrimary, W, FormKit.PagePad, 14);
            PaintHelper.DrawRight(g, ShamsiDate.ToShamsiLong(DateTime.Now), ThemeManager.Small, ThemeManager.TextMuted, W, FormKit.PagePad, 42);
        };
        Controls.Add(_welcome);

        // Banner → section header → cards, every gap from the scale.
        _kpiTop = FormKit.PagePad + _welcome.Height + FormKit.CardGap;
        _secKpi = UIFactory.SectionHeader(S.KeyMetrics, 0, _kpiTop, cw);
        Controls.Add(_secKpi);
        int y = _kpiTop + _secKpi.Height + FormKit.RowGapSm;

        var kpis = new (string t, string v, Color c)[] {
            (S.TotalEmployees, _stats.TotalEmployees.ToString(), ThemeManager.CatBlue),
            (S.ActiveOrders, _stats.ActiveOrders.ToString(), ThemeManager.CatOrange),
            (S.CompletedOrders, _stats.CompletedOrders.ToString(), ThemeManager.CatGreen),
            (S.RemoteDays, _stats.RemoteDaysThisMonth.ToString("N1"), ThemeManager.CatPurple),
            (S.InCompanyDays, _stats.InCompanyDaysThisMonth.ToString("N1"), ThemeManager.CatCyan),
            (S.Departments, _stats.DepartmentCount.ToString(), ThemeManager.CatPink),
        };
        for (int i = 0; i < kpis.Length; i++)
        {
            var (t, v, c) = kpis[i];
            var card = new DoubleBufferedPanel { Size = new Size(166, 90), BackColor = Color.Transparent };
            var lt = t; var lv = v; var lc = c;
            card.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                int W = card.Width;
                using var ab = new SolidBrush(lc); g.FillRectangle(ab, W - 38, 8, 24, 3);
                PaintHelper.DrawRight(g, lt, ThemeManager.Small, ThemeManager.TextMuted, W, 14, 18);
                using var bigFont = ThemeManager.CreateFont(20, FontStyle.Bold);
                PaintHelper.DrawRight(g, lv, bigFont, ThemeManager.TextPrimary, W, 14, 38);
            };
            _kpiCards.Add(card);
            Controls.Add(card);
        }

        // Departments section starts below the tallest the KPI row can get, so the two
        // sections never overlap no matter how many cards wrap onto a second line.
        int maxKpiLines = Lines(_kpiCards, 166, cw);
        _deptTop = y + maxKpiLines * 90 + (maxKpiLines - 1) * FormKit.ItemGap + FormKit.CardGap;

        _secDept = UIFactory.SectionHeader(S.Departments, 0, _deptTop, cw);
        Controls.Add(_secDept);

        Color[] dc = [ThemeManager.CatBlue, ThemeManager.CatPurple, ThemeManager.CatGreen, ThemeManager.CatOrange, ThemeManager.CatPink, ThemeManager.CatCyan];
        for (int i = 0; i < _depts.Count; i++)
        {
            var d = _depts[i]; var color = dc[i % dc.Length];
            var card = new DoubleBufferedPanel { Size = new Size(200, 60), BackColor = Color.Transparent };
            var ld = d; var lc = color;
            card.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                int W = card.Width;
                using var dot = new SolidBrush(lc); g.FillEllipse(dot, W - 24, 14, 8, 8);
                PaintHelper.DrawRight(g, ld.Name, ThemeManager.BodyBold, ThemeManager.TextPrimary, W, 36, 10);
                PaintHelper.DrawRight(g, $"{ld.EmployeeCount} {S.EmployeeCount}", ThemeManager.Small, ThemeManager.TextMuted, W, 36, 32);
            };
            _deptCards.Add(card);
            Controls.Add(card);
        }

        Resize += (s, e) => LayoutCards();
        Load += (s, e) => LayoutCards();
    }

    /// <summary>How many lines <paramref name="cards"/> need at the current content width.</summary>
    private int Lines(List<Control> cards, int cardW, int contentW)
    {
        if (cards.Count == 0) return 0;
        int perLine = Math.Max(1, (contentW + FormKit.ItemGap) / (cardW + FormKit.ItemGap));
        return (cards.Count + perLine - 1) / perLine;
    }

    /// <summary>
    /// Flows a set of cards right to left inside the content column, wrapping onto a new line
    /// when the next card would cross the left inset. Both card rows share this, so they wrap
    /// under the same rule and share the same gap.
    /// </summary>
    private void Flow(List<Control> cards, int top, int contentW, int right)
    {
        int x = right;
        int lineY = top;
        foreach (var card in cards)
        {
            if (x - card.Width < FormKit.PagePad)
            {
                lineY += card.Height + FormKit.ItemGap;
                x = right;
            }
            x -= card.Width;
            card.Location = new Point(x, lineY);
            card.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            x -= FormKit.ItemGap;
        }
    }

    private void LayoutCards()
    {
        int w = ClientSize.Width;
        if (w <= 0) return;

        int right = w - FormKit.PagePad;
        int cw = Math.Min(_builtFor, w - FormKit.PagePad * 2);
        foreach (var block in new Control[] { _welcome, _secKpi, _secDept })
        {
            block.Width = cw;
            block.Location = new Point(right - cw, block.Top);
            // Top|Right, not the default Top|Left: a left-anchored block keeps its distance
            // from the left edge as the window grows and slides away from the cards below it.
            block.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        }

        Flow(_kpiCards, _kpiTop + _secKpi.Height + FormKit.RowGapSm, cw, right);
        Flow(_deptCards, _deptTop + _secDept.Height + FormKit.RowGapSm, cw, right);
    }
}
