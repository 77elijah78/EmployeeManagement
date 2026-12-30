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
    private FlowLayoutPanel _quickActions = null!;
    private Panel _secKpi = null!, _secDept = null!;
    private int _quickTop, _kpiTop, _deptTop;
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

        // A soft gradient hero gives the dashboard a clear visual hierarchy without
        // hiding the greeting, Shamsi date, or the signed-in user's name.
        _welcome = new DoubleBufferedPanel { Size = new Size(cw, 124), BackColor = Color.Transparent };
        _welcome.Paint += (s, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new RectangleF(0, 0, _welcome.Width, _welcome.Height);
            using var path = ThemeManager.RoundRect(bounds, FormKit.RadiusLg + 4);
            using (var brush = new LinearGradientBrush(bounds, ThemeManager.AccentDeep, ThemeManager.Accent,
                       LinearGradientMode.Horizontal))
                g.FillPath(brush, path);
            using (var glow = new SolidBrush(Color.FromArgb(28, 255, 255, 255)))
                g.FillEllipse(glow, _welcome.Width - 150, -70, 220, 220);
        };

        var greet = DateTime.Now.Hour < 12 ? S.GoodMorning : DateTime.Now.Hour < 17 ? S.GoodAfternoon : S.GoodEvening;
        var lblGreet = new ModernTextLabel
        {
            Text = $"{greet}، {AuthService.CurrentUser?.FullName ?? S.User}",
            Font = ThemeManager.HeadingLarge, ForeColor = Color.White, BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        lblGreet.Location = new Point(Math.Max(24, cw - FormKit.PagePad - lblGreet.Width), 16);
        _welcome.Controls.Add(lblGreet);

        var lblDate = new ModernTextLabel
        {
            Text = ShamsiDate.ToShamsiLong(DateTime.Now),
            Font = ThemeManager.Small, ForeColor = Color.FromArgb(219, 234, 254), BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        lblDate.Location = new Point(Math.Max(24, cw - FormKit.PagePad - lblDate.Width), 60);
        _welcome.Controls.Add(lblDate);

        var lblHint = new ModernTextLabel
        {
            Text = S.DashboardOverviewHint,
            Font = ThemeManager.Small, ForeColor = Color.FromArgb(191, 219, 254), BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        lblHint.Location = new Point(Math.Max(24, cw - FormKit.PagePad - lblHint.Width), 88);
        _welcome.Controls.Add(lblHint);
        _welcome.Location = new Point(0, FormKit.PagePad);
        Controls.Add(_welcome);

        // Quick actions are deliberately limited to the tasks people use most. The
        // create-order shortcut appears only when there is enough horizontal room;
        // it remains available in the navigation rail on smaller screens.
        _quickTop = FormKit.PagePad * 2 + _welcome.Height + FormKit.CardGap;
        _quickActions = new FlowLayoutPanel
        {
            Size = new Size(cw, 52), Location = new Point(0, _quickTop),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false, BackColor = ThemeManager.BackDark, Margin = new Padding(0),
        };
        if (cw >= 520)
        {
            var quickLabel = UIFactory.ModernLabel(S.QuickActions, 0, 0, ThemeManager.SmallBold, ThemeManager.TextSecondary);
            quickLabel.Margin = new Padding(0, 10, 12, 0);
            _quickActions.Controls.Add(quickLabel);
        }

        void AddQuickAction(string text, Action action, bool primary = false)
        {
            var button = primary
                ? UIFactory.AccentButton(text, 0, 0, 140, FormKit.ControlH)
                : UIFactory.GhostButton(text, 0, 0, 140, FormKit.ControlH);
            button.Width = Math.Max(132, TextRenderer.MeasureText(text, ThemeManager.BodyBold).Width + 34);
            button.Margin = new Padding(0, 4, 10, 4);
            button.Click += (s, e) => action();
            _quickActions.Controls.Add(button);
        }

        if (AuthorizationService.Can(AppPermission.ManageEmployees))
            AddQuickAction(S.AddEmployee, () =>
            {
                using var dialog = new EmployeeDialog(null);
                if (dialog.ShowDialog() == DialogResult.OK) BeginInvoke(new Action(RefreshDashboardData));
            }, primary: true);
        if (AuthorizationService.Can(AppPermission.ViewEmployees))
            AddQuickAction(S.NavEmployees, () => (FindForm() as MainForm)?.NavigateTo(1));
        if (cw >= 700 && AuthorizationService.Can(AppPermission.CreateOrders))
            AddQuickAction(S.NavCreateOrder, () => (FindForm() as MainForm)?.NavigateTo(3));
        Controls.Add(_quickActions);

        _kpiTop = _quickTop + _quickActions.Height + FormKit.CardGap;
        _secKpi = UIFactory.SectionHeader(S.KeyMetrics, 0, _kpiTop, cw);
        Controls.Add(_secKpi);
        int y = _kpiTop + _secKpi.Height + FormKit.RowGapSm;

        var kpis = new (string t, string v, Color c, string hint)[] {
            (S.TotalEmployees, _stats.TotalEmployees.ToString(), ThemeManager.CatBlue, S.Employees),
            (S.ActiveOrders, _stats.ActiveOrders.ToString(), ThemeManager.CatOrange, S.PendingInProgress),
            (S.CompletedOrders, _stats.CompletedOrders.ToString(), ThemeManager.CatGreen, S.Fulfilled),
            (S.RemoteDays, _stats.RemoteDaysThisMonth.ToString("N1"), ThemeManager.CatPurple, S.ThisMonth),
            (S.InCompanyDays, _stats.InCompanyDaysThisMonth.ToString("N1"), ThemeManager.CatCyan, S.ThisMonth),
            (S.Departments, _stats.DepartmentCount.ToString(), ThemeManager.CatPink, S.OrgUnits),
        };
        const int KpiW = 210, KpiH = 124;
        for (int i = 0; i < kpis.Length; i++)
        {
            var (t, v, c, hint) = kpis[i];
            var lc = c;
            var card = new DoubleBufferedPanel { Size = new Size(KpiW, KpiH), BackColor = Color.Transparent };
            card.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = ThemeManager.RoundRect(new RectangleF(0, 0, card.Width, card.Height), FormKit.RadiusLg);
                using (var fill = new SolidBrush(ThemeManager.BackCard)) g.FillPath(fill, path);
                using (var pen = new Pen(ThemeManager.BorderLight, FormKit.BorderWidth)) g.DrawPath(pen, path);
                using (var accentBrush = new SolidBrush(lc))
                    g.FillRectangle(accentBrush, card.Width - 5, 18, 3, card.Height - 36);
                using (var iconPath = ThemeManager.RoundRect(new RectangleF(card.Width - 54, 18, 30, 30), 10F))
                using (var iconBrush = new SolidBrush(Color.FromArgb(35, lc.R, lc.G, lc.B)))
                    g.FillPath(iconBrush, iconPath);
            };
            var lblTitle = new ModernTextLabel
            {
                Text = t, Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                MaximumSize = new Size(KpiW - 64, FormKit.CaptionH * 2 + 4),
            };
            lblTitle.Location = new Point(Math.Max(8, KpiW - 16 - lblTitle.Width), 20);
            card.Controls.Add(lblTitle);
            var lblValue = new ModernTextLabel
            {
                Text = PersianDigits.ToPersian(v), Font = ThemeManager.CreateFont(24, FontStyle.Bold),
                ForeColor = ThemeManager.TextPrimary, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            lblValue.Location = new Point(Math.Max(8, KpiW - 16 - lblValue.Width), 54);
            card.Controls.Add(lblValue);
            var lblKpiHint = new ModernTextLabel
            {
                Text = hint, Font = ThemeManager.Tiny, ForeColor = ThemeManager.TextMuted, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            lblKpiHint.Location = new Point(Math.Max(8, KpiW - 16 - lblKpiHint.Width), 98);
            card.Controls.Add(lblKpiHint);
            _kpiCards.Add(card);
            Controls.Add(card);
        }

        // Departments section starts below the tallest KPI row so wrapped cards never overlap.
        int maxKpiLines = Lines(_kpiCards, KpiW, cw);
        _deptTop = y + maxKpiLines * KpiH + (maxKpiLines - 1) * FormKit.ItemGap + FormKit.CardGap;

        _secDept = UIFactory.SectionHeader(S.Departments, 0, _deptTop, cw);
        Controls.Add(_secDept);

        Color[] dc = [ThemeManager.CatBlue, ThemeManager.CatPurple, ThemeManager.CatGreen, ThemeManager.CatOrange, ThemeManager.CatPink, ThemeManager.CatCyan];
        for (int i = 0; i < _depts.Count; i++)
        {
            var d = _depts[i];
            var lc = dc[i % dc.Length];
            var card = new DoubleBufferedPanel { Size = new Size(250, 88), BackColor = Color.Transparent };
            card.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = ThemeManager.RoundRect(new RectangleF(0, 0, card.Width, card.Height), FormKit.RadiusLg);
                using (var fill = new SolidBrush(ThemeManager.BackCard)) g.FillPath(fill, path);
                using (var pen = new Pen(ThemeManager.BorderLight, FormKit.BorderWidth)) g.DrawPath(pen, path);
                using (var iconPath = ThemeManager.RoundRect(new RectangleF(card.Width - 44, 16, 26, 26), 8F))
                using (var iconBrush = new SolidBrush(Color.FromArgb(35, lc.R, lc.G, lc.B)))
                    g.FillPath(iconBrush, iconPath);
                using var dot = new SolidBrush(lc);
                g.FillEllipse(dot, card.Width - 35, 25, 8, 8);
            };
            var lblName = new ModernTextLabel
            {
                Text = d.Name, Font = ThemeManager.BodyBold, ForeColor = ThemeManager.TextPrimary, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right, MaximumSize = new Size(180, FormKit.CaptionH * 2 + 4),
            };
            lblName.Location = new Point(Math.Max(8, card.Width - 54 - lblName.Width), 14);
            card.Controls.Add(lblName);
            var lblCount = new ModernTextLabel
            {
                Text = $"{PersianDigits.ToPersian(d.EmployeeCount.ToString())} {S.EmployeeCount}",
                Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            lblCount.Location = new Point(Math.Max(8, card.Width - 54 - lblCount.Width), 52);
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
        foreach (var block in new Control[] { _welcome, _quickActions, _secKpi, _secDept })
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
