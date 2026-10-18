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
    private bool _built, _building;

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
        // Resize only re-lays out the existing cards. It used to rebuild the whole
        // screen, and a rebuild re-entered itself when the scrollbar appeared or
        // disappeared mid-build — the outer build then added a second copy of every
        // card on top of the inner one, which is why departments showed up twice
        // after the window grew.
        Resize += (s, e) => { if (!_built) EnsureBuilt(); else LayoutCards(); };
        DepartmentService.DepartmentsChanged += OnDepartmentsChanged;
    }

    private void OnDepartmentsChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(new Action(RefreshDashboardData));
        else RefreshDashboardData();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) DepartmentService.DepartmentsChanged -= OnDepartmentsChanged;
        base.Dispose(disposing);
    }

    /// <summary>Reloads stats/departments and rebuilds, e.g. after an import created departments.</summary>
    public void RefreshDashboardData()
    {
        try { _stats = OrderService.GetDashboardStats(); _depts = EmployeeService.GetDepartments(); }
        catch { }
        if (_built)
        {
            while (Controls.Count > 0) { var c = Controls[0]; Controls.RemoveAt(0); c.Dispose(); }
            _kpiCards.Clear();
            _deptCards.Clear();
            _built = false;
        }
        EnsureBuilt();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        EnsureBuilt();
    }

    private void EnsureBuilt()
    {
        if (_built || _building) return;
        if (ClientSize.Width < FormKit.MinContentW) return; // still at placeholder size
        _building = true;
        try
        {
            _builtFor = FormKit.FullContentWidth(this);
            BuildUI();
            _built = true;
            LayoutCards();
        }
        finally { _building = false; }
    }

    private void BuildUI()
    {
        if (_stats.TotalEmployees == 0)
        {
            try { _stats = OrderService.GetDashboardStats(); _depts = EmployeeService.GetDepartments(); }
            catch { _stats = new(); _depts = []; }
        }

        int cw = _builtFor;

        _welcome = new DoubleBufferedPanel { Size = new Size(cw, 76), BackColor = Color.Transparent };
        // Real labels (measured and fitted by ModernTextLabel) instead of hand-painted
        // strings: painted text had no fitting, so greetings and dates clipped or sat
        // on the wrong baseline depending on the font the machine actually loaded.
        var greet = DateTime.Now.Hour < 12 ? S.GoodMorning : DateTime.Now.Hour < 17 ? S.GoodAfternoon : S.GoodEvening;
        var lblGreet = new ModernTextLabel
        {
            Text = $"{greet}، {AuthService.CurrentUser?.FullName ?? S.User}",
            Font = ThemeManager.HeadingMedium, ForeColor = ThemeManager.TextPrimary, BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        lblGreet.Location = new Point(Math.Max(0, cw - FormKit.PagePad - lblGreet.Width), 10);
        _welcome.Controls.Add(lblGreet);
        var lblDate = new ModernTextLabel
        {
            Text = ShamsiDate.ToShamsiLong(DateTime.Now),
            Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted, BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        lblDate.Location = new Point(Math.Max(0, cw - FormKit.PagePad - lblDate.Width), 44);
        _welcome.Controls.Add(lblDate);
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
        const int KpiW = 196, KpiH = 108;
        for (int i = 0; i < kpis.Length; i++)
        {
            var (t, v, c) = kpis[i];
            var lc = c;
            var card = new DoubleBufferedPanel { Size = new Size(KpiW, KpiH), BackColor = Color.Transparent };
            card.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = ThemeManager.RoundRect(new RectangleF(0, 0, card.Width, card.Height), FormKit.RadiusLg);
                using (var fill = new SolidBrush(ThemeManager.BackCard)) g.FillPath(fill, path);
                using (var pen = new Pen(ThemeManager.BorderLight, FormKit.BorderWidth)) g.DrawPath(pen, path);
                using var ab = new SolidBrush(lc); g.FillRectangle(ab, card.Width - 46, 12, 30, 4);
            };
            var lblTitle = new ModernTextLabel
            {
                Text = t, Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            lblTitle.Location = new Point(Math.Max(0, KpiW - 16 - lblTitle.Width), 24);
            card.Controls.Add(lblTitle);
            var lblValue = new ModernTextLabel
            {
                Text = PersianDigits.ToPersian(v), Font = ThemeManager.CreateFont(22, FontStyle.Bold),
                ForeColor = ThemeManager.TextPrimary, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            lblValue.Location = new Point(Math.Max(0, KpiW - 16 - lblValue.Width), 52);
            card.Controls.Add(lblValue);
            _kpiCards.Add(card);
            Controls.Add(card);
        }

        // Departments section starts below the tallest the KPI row can get, so the two
        // sections never overlap no matter how many cards wrap onto a second line.
        int maxKpiLines = Lines(_kpiCards, KpiW, cw);
        _deptTop = y + maxKpiLines * KpiH + (maxKpiLines - 1) * FormKit.ItemGap + FormKit.CardGap;

        _secDept = UIFactory.SectionHeader(S.Departments, 0, _deptTop, cw);
        Controls.Add(_secDept);

        Color[] dc = [ThemeManager.CatBlue, ThemeManager.CatPurple, ThemeManager.CatGreen, ThemeManager.CatOrange, ThemeManager.CatPink, ThemeManager.CatCyan];
        for (int i = 0; i < _depts.Count; i++)
        {
            var d = _depts[i]; var color = dc[i % dc.Length];
            var lc = color;
            var card = new DoubleBufferedPanel { Size = new Size(232, 76), BackColor = Color.Transparent };
            card.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = ThemeManager.RoundRect(new RectangleF(0, 0, card.Width, card.Height), FormKit.RadiusLg);
                using (var fill = new SolidBrush(ThemeManager.BackCard)) g.FillPath(fill, path);
                using (var pen = new Pen(ThemeManager.BorderLight, FormKit.BorderWidth)) g.DrawPath(pen, path);
                using var dot = new SolidBrush(lc); g.FillEllipse(dot, card.Width - 26, 16, 10, 10);
            };
            var lblName = new ModernTextLabel
            {
                Text = d.Name, Font = ThemeManager.BodyBold, ForeColor = ThemeManager.TextPrimary, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right, MaximumSize = new Size(180, FormKit.CaptionH * 2 + 4),
            };
            lblName.Location = new Point(Math.Max(0, 232 - 44 - lblName.Width), 12);
            card.Controls.Add(lblName);
            var lblCount = new ModernTextLabel
            {
                Text = $"{PersianDigits.ToPersian(d.EmployeeCount.ToString())} {S.EmployeeCount}",
                Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            lblCount.Location = new Point(Math.Max(0, 232 - 44 - lblCount.Width), 44);
            card.Controls.Add(lblCount);
            _deptCards.Add(card);
            Controls.Add(card);
        }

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
