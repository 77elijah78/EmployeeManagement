using System.Drawing.Drawing2D;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

public class CreateOrderView : UserControl
{
    private CheckedListBox chkEmployees = null!;
    private ComboBox cmbPriority = null!;
    private ModernInput txtTitle = null!, txtDescription = null!, txtSearch = null!, dtpDue = null!;
    private CheckBox chkHasDue = null!;
    private Label lblError = null!, lblSuccess = null!, lblSelected = null!;
    private Panel? orderCard;
    private readonly List<Control> sidebarCtrls = [];
    private List<Employee> employees = [];
    private readonly int? preselectedEmployeeId;

    public CreateOrderView(int? preselectedEmpId = null)
    { preselectedEmployeeId = preselectedEmpId; DoubleBuffered = true; BackColor = ThemeManager.BackDark; AutoScroll = true; BuildUI(); FormKit.WatchRight(this, FormKit.PagePad); }

    private void BuildUI()
    {
        try { employees = EmployeeService.GetAll(); } catch { employees = []; }

        var s = new Stack(this, FormKit.PagePad, FormKit.PagePad);

        // ── Form card ──
        // A form gets a narrower measure than a table — 720px keeps a line of text readable —
        // but never wider than the window can show, or the left column is simply cut off.
        int cardW = FormKit.ContentWidth(this, FormKit.PagePad, 720);
        var card = new Panel { Size = new Size(cardW, 10), BackColor = Color.Transparent };
        FormKit.Right(this, card, FormKit.PagePad, s.Y, cardW);
        orderCard = card;

        var f = new Stack(card, FormKit.CardPad, 20);
        int cw = cardW - FormKit.CardPad * 2;

        f.Title(S.NewOrder);
        f.Section(S.SectionAssignment, cw);

        // Caption + live count share one line; the count is left of the caption so neither
        // moves when the number grows.
        var lblEmp = FormKit.Caption($"{S.Employees} *", font: ThemeManager.Small);
        FormKit.Right(card, lblEmp, FormKit.CardPad, f.Y);
        lblSelected = new ModernTextLabel { Text = "0", Font = ThemeManager.Small, ForeColor = ThemeManager.Accent, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight };
        FormKit.Right(card, lblSelected, FormKit.CardPad + lblEmp.Width + FormKit.ItemGap, f.Y, 80);
        f.Gap(Math.Max(lblEmp.Height, lblSelected.Height) + FormKit.LabelGap);

        // Search + department selector + bulk actions on one line
        txtSearch = UIFactory.ModernTextBox(0, 0, 220);
        txtSearch.PlaceholderText = S.PlaceholderSearch;
        txtSearch.TextChanged += (s2, e) => FilterEmployeeList();

        var cmbDept = UIFactory.ModernCombo(0, 0, 160);
        cmbDept.Items.Add(S.All);
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDept.Items.Add(d.Name); } catch { }
        cmbDept.SelectedIndex = 0;

        var btnDept = MakeBtn(S.Department);
        btnDept.Click += (s2, e) =>
        {
            // Select all employees in chosen department
            for (int i = 0; i < chkEmployees.Items.Count; i++) chkEmployees.SetItemChecked(i, false);
            if (cmbDept.SelectedIndex > 0)
            {
                var dept = cmbDept.Text;
                for (int i = 0; i < chkEmployees.Items.Count; i++)
                    if (PersianDigits.Contains(chkEmployees.Items[i]?.ToString(), $"({dept})")) chkEmployees.SetItemChecked(i, true);
            }
            else
            {
                for (int i = 0; i < chkEmployees.Items.Count; i++) chkEmployees.SetItemChecked(i, true);
            }
            UpdateSelectedCount();
        };

        var btnNone = MakeBtn(S.SelectNone);
        btnNone.Click += (s2, e) => { for (int i = 0; i < chkEmployees.Items.Count; i++) chkEmployees.SetItemChecked(i, false); UpdateSelectedCount(); };

        var pickRow = new FormKit.Row(card, FormKit.CardPad, f.Y, FormKit.InputH);
        pickRow.Add(txtSearch, 220);
        pickRow.Add(cmbDept, 160);
        pickRow.Add(btnDept);
        pickRow.Add(btnNone);
        f.Gap(FormKit.InputH + FormKit.RowGap);

        chkEmployees = new CheckedListBox
        {
            Size = new Size(500, 100),
            RightToLeft = RightToLeft.Yes,
            BackColor = ThemeManager.BackInput, ForeColor = ThemeManager.TextPrimary,
            Font = ThemeManager.Body, BorderStyle = BorderStyle.None,
            CheckOnClick = true,
        };
        UIFactory.StyleInputList(chkEmployees);
        PopulateEmployeeList();
        if (preselectedEmployeeId.HasValue)
            for (int i = 0; i < employees.Count; i++)
                if (employees[i].Id == preselectedEmployeeId.Value) chkEmployees.SetItemChecked(i, true);
        chkEmployees.ItemCheck += (s2, e) => BeginInvoke((Action)UpdateSelectedCount);
        f.Add(chkEmployees, width: 500);

        // ── Order details ──
        f.Section(S.SectionOrderDetails, cw);

        txtTitle = f.Field(S.OrderTitle, UIFactory.ModernTextBox(0, 0, 410), 410, FormKit.CardPad, required: true);
        // Live validation: a missing title is flagged while typing.
        LiveValidation.Attach(txtTitle, () =>
            string.IsNullOrWhiteSpace(txtTitle.Text) ? S.EnterTitle : null);

        cmbPriority = UIFactory.ModernCombo(0, 0, 130);
        cmbPriority.Items.AddRange([S.PriorityLow, S.PriorityNormal, S.PriorityHigh, S.PriorityUrgent]);
        cmbPriority.SelectedIndex = 1;
        var priRow = new FormKit.Row(card, FormKit.CardPad + 410 + FormKit.ColGap, f.Y, FormKit.InputH);
        priRow.Inline(S.OrderPriority, cmbPriority, 130);
        f.Gap(FormKit.InputH + FormKit.RowGap);

        txtDescription = f.Field(S.OrderDescription, NewDescription(), cw, FormKit.CardPad, inputHeight: 76);

        chkHasDue = new CheckBox
        {
            Text = S.DueDate, Checked = true, AutoSize = true,
            ForeColor = ThemeManager.TextSecondary, Font = ThemeManager.Body, BackColor = Color.Transparent,
            RightToLeft = RightToLeft.Yes,
        };
        dtpDue = UIFactory.ShamsiDateBox(0, 0, 150, DateTime.Now.AddDays(7));
        chkHasDue.CheckedChanged += (s2, e) => dtpDue.Enabled = chkHasDue.Checked;

        var dueRow = new FormKit.Row(card, FormKit.CardPad, f.Y, FormKit.InputH);
        dueRow.Add(chkHasDue);
        dueRow.Space(FormKit.ItemGap);
        dueRow.Add(dtpDue, 150);
        f.Gap(FormKit.InputH + FormKit.RowGap);

        // ── Messages: one status line, error to the left of success ──
        lblSuccess = Status(card, ThemeManager.Success, FormKit.CardPad, f.Y);
        lblError = Status(card, ThemeManager.Danger, FormKit.CardPad + 300, f.Y);
        f.Gap(FormKit.SectionGap);

        var btnClear = MakeBtn(S.Clear, Color.Transparent, ThemeManager.ButtonSecondaryHover, ThemeManager.TextSecondary, ThemeManager.InputBorder);
        btnClear.Click += (s2, e) => ClearForm();
        var btnMulti = MakeBtn("Multi Export", ThemeManager.CatPurple, Color.FromArgb(91, 43, 130), Color.White);
        btnMulti.Click += BtnMultiExport_Click;
        var btnTemplate = MakeBtn(S.ExportWithTemplate, ThemeManager.BackCard, ThemeManager.ButtonSecondaryHover, ThemeManager.TextPrimary, ThemeManager.InputBorder);
        btnTemplate.Click += BtnConfiguredTemplateExport_Click;
        var btnExport = MakeBtn(S.CreateAndExport, ThemeManager.Success, Color.FromArgb(62, 120, 46), Color.White);
        btnExport.Click += BtnCreateExport_Click;
        var btnCreate = MakeBtn(S.CreateOrder, ThemeManager.Accent, ThemeManager.AccentHover, Color.White);
        btnCreate.Click += BtnCreate_Click;

        bool canExport = AuthorizationService.Can(AppPermission.ExportData);
        var btnRow = new FormKit.Row(card, FormKit.CardPad, f.Y, FormKit.ControlH);
        btnRow.Add(btnCreate);
        if (canExport)
        {
            btnRow.Add(btnExport);
            btnRow.Add(btnMulti);
            btnRow.Add(btnTemplate);
        }
        btnRow.Add(btnClear);
        f.Gap(FormKit.ControlH);

        card.Height = f.Y + FormKit.CardPad;

        // ── Sidebar: word templates ──
        var sb = new Stack(this, FormKit.PagePad, FormKit.PagePad);
        sb.Title(S.OrderTemplates);

        var tpls = canExport ? AppSettings.GetWordTemplates() : [];
        if (!canExport)
            sb.Note("خروجی حکم برای این حساب مجاز نیست.", lines: 2);
        else if (tpls.Length == 0)
            sb.Note($"{S.NoTemplates}\n→ {S.NavSettings}", lines: 2);
        else
        {
            foreach (var tpl in tpls)
            {
                var name = Path.GetFileNameWithoutExtension(tpl);
                var lt = tpl; var ln = name;
                var tplCard = new DoubleBufferedPanel { Size = new Size(210, 36), BackColor = Color.Transparent, Cursor = Cursors.Hand };
                tplCard.Paint += (s2, e2) =>
                {
                    e2.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using var p = ThemeManager.RoundRect(FormKit.FrameBounds(tplCard.ClientRectangle), 6);
                    using var pen = new Pen(ThemeManager.Border, FormKit.BorderWidth);
                    e2.Graphics.DrawPath(pen, p);
                    using var brush = new SolidBrush(ThemeManager.TextSecondary);
                    TextLayout.DrawCentered(e2.Graphics, ln, ThemeManager.Small, ThemeManager.TextSecondary,
                        new Rectangle(8, 0, tplCard.Width - 16, tplCard.Height), TextFormatFlags.Right);
                    _ = brush;
                };
                tplCard.Click += (s2, e2) => QuickExportSingle(lt, ln);
                sb.Add(tplCard, width: 210, gap: 8);
            }
        }

        // The card owns the right side; the template list sits to its left.
        Resize += (s2, e2) =>
        {
            int right = Math.Min(ClientSize.Width, card.Width + FormKit.PagePad * 2) - FormKit.PagePad - FormKit.ItemGap * 2;
            if (right < 210) return;
            foreach (Control c in Controls)
                if (c != card && c.Dock == DockStyle.None && c.Anchor == AnchorStyles.None)
                    c.Location = new Point(right - c.Width, c.Location.Y);
        };
    }

    /// <summary>A genuine multi-line description box: it keeps the shared outline and inset but starts text at the top.</summary>
    private static ModernInput NewDescription()
    {
        var tb = UIFactory.ModernTextBox(0, 0, 100);
        tb.UseSingleLineLayout = false;
        tb.Multiline = true;
        tb.WordWrap = true;
        tb.ScrollBars = ScrollBars.Vertical;
        tb.TextAlign = HorizontalAlignment.Right;
        return tb;
    }

    private static ModernTextLabel Status(Control host, Color color, int margin, int top)
    {
        var lbl = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = color, BackColor = Color.Transparent,
            MaximumSize = new Size(290, FormKit.CaptionH * 2 + 4),
        };
        FormKit.Right(host, lbl, margin, top);
        return lbl;
    }

    private static RoundedButton MakeBtn(string text, Color? bg = null, Color? hover = null, Color? fg = null, Color? border = null)
    {
        bool isOutlined = !bg.HasValue || bg.Value.A == 0;
        var btn = new RoundedButton
        {
            Text = text, BackgroundColor = bg ?? Color.Transparent,
            HoverColor = hover ?? ThemeManager.ButtonSecondaryHover,
            PressedColor = isOutlined ? ThemeManager.ButtonSecondaryPressed : null,
            TextColor = fg ?? ThemeManager.TextSecondary,
            BorderColor = border ?? (isOutlined ? ThemeManager.InputBorder : null),
            HoverBorderColor = isOutlined ? ThemeManager.ButtonSecondaryHoverBorder : null,
            PressedBorderColor = isOutlined ? ThemeManager.ButtonSecondaryPressedBorder : null,
            FocusBorderColor = ThemeManager.InputFocusBorder,
            Radius = FormKit.Radius, Margin = new Padding(0, 0, 10, 0),
        };
        var sz = TextRenderer.MeasureText(text, ThemeManager.BodyBold);
        btn.Size = new Size(Math.Max(68, sz.Width + 36), FormKit.ControlH);
        return btn;
    }

    private void PopulateEmployeeList()
    {
        chkEmployees.Items.Clear();
        foreach (var emp in employees)
            chkEmployees.Items.Add(PersianDigits.ToPersian($"{emp.EmployeeNumber} - {emp.FullName}  ({emp.Department})"));
    }

    private void FilterEmployeeList()
    {
        // Search codes with either keyboard digit set while keeping names case-insensitive.
        var q = PersianDigits.ToLatin(txtSearch.Text.Trim()).ToLowerInvariant();
        chkEmployees.Items.Clear();
        var list = string.IsNullOrEmpty(q) ? employees : employees.Where(e => e.FullName.ToLowerInvariant().Contains(q) || PersianDigits.Contains(e.NationalCode, q) || e.Department.ToLowerInvariant().Contains(q)).ToList();
        foreach (var emp in list)
            chkEmployees.Items.Add(PersianDigits.ToPersian($"{emp.EmployeeNumber} - {emp.FullName}  ({emp.Department})"));
    }

    private void UpdateSelectedCount() { lblSelected.Text = $"{chkEmployees.CheckedItems.Count} {S.Employees}"; }

    private List<Employee> GetSelectedEmployees()
    {
        var selected = new List<Employee>();
        for (int i = 0; i < chkEmployees.Items.Count; i++)
            if (chkEmployees.GetItemChecked(i))
            {
                var text = chkEmployees.Items[i].ToString() ?? "";
                var emp = employees.FirstOrDefault(e => PersianDigits.Contains(text, e.NationalCode) || text.Contains(e.FullName));
                if (emp != null && !selected.Contains(emp)) selected.Add(emp);
            }
        return selected;
    }

    private Order MakeOrder() => new()
    {
        Title = txtTitle.Text.Trim(), Description = txtDescription.Text.Trim(),
        Priority = cmbPriority.Text, DueDate = chkHasDue.Checked ? UIFactory.GetShamsiDate(dtpDue) : null, CreatedAt = DateTime.Now,
    };

    private bool ValidateOrderInput()
    {
        if (string.IsNullOrWhiteSpace(txtTitle.Text))
        {
            lblError.Text = S.EnterTitle;
            LiveValidation.SetError(txtTitle, S.EnterTitle);
            txtTitle.Focus();
            return false;
        }
        if (chkHasDue.Checked && !UIFactory.TryGetShamsiDate(dtpDue, out _))
        {
            lblError.Text = S.EnterDate;
            LiveValidation.SetError(dtpDue, S.EnterDate);
            dtpDue.Focus();
            return false;
        }
        return true;
    }

    private void QuickExportSingle(string tplPath, string tplName)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        var selected = GetSelectedEmployees();
        if (selected.Count == 0) { lblError.Text = S.SelectEmployee; return; }
        if (!ValidateOrderInput()) return;
        var order = MakeOrder();
        string extension = ReportTemplateService.GetOutputExtension(tplPath);
        if (selected.Count == 1)
        {
            using var sfd = new SaveFileDialog
            {
                Filter = ReportTemplateService.GetOutputFilter(tplPath),
                FileName = $"{tplName}_{selected[0].LastName}{extension}",
                AddExtension = true,
                DefaultExt = extension.TrimStart('.'),
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;
            try { TemplateExportService.ExportWordFromTemplate(tplPath, sfd.FileName, selected[0], order); lblSuccess.Text = S.Exported; } catch (Exception ex) { lblError.Text = ex.Message; }
        }
        else
        {
            using var sfd = new SaveFileDialog
            {
                Filter = ReportTemplateService.GetOutputFilter(tplPath),
                FileName = $"{tplName}_multi_{selected.Count}{extension}",
                AddExtension = true,
                DefaultExt = extension.TrimStart('.'),
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;
            try { TemplateExportService.ExportWordMultiEmployee(tplPath, sfd.FileName, selected, order); lblSuccess.Text = $"{S.Exported} ({selected.Count})"; } catch (Exception ex) { lblError.Text = ex.Message; }
        }
    }

    private void BtnCreate_Click(object? sender, EventArgs e)
    {
        lblError.Text = ""; lblSuccess.Text = "";
        var selected = GetSelectedEmployees();
        if (selected.Count == 0) { lblError.Text = S.SelectEmployee; return; }
        if (!ValidateOrderInput()) return;
        int created = 0;
        string? firstError = null;
        foreach (var emp in selected)
        {
            var order = MakeOrder(); order.EmployeeId = emp.Id; order.Status = "Pending";
            // Never report full success when SQL Server rejected some orders: surface the
            // first real error so a production-only failure is visible instead of silent.
            try { OrderService.Create(order); created++; } catch (Exception ex) { firstError ??= ex.Message; }
        }
        if (created > 0) { lblSuccess.Text = $"{S.OrderCreated} ({created} {S.EmployeeCount})"; ClearForm(); }
        if (firstError != null) lblError.Text = S.LabelValue(S.Error, firstError);
    }

    private void BtnCreateExport_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        lblError.Text = ""; lblSuccess.Text = "";
        var selected = GetSelectedEmployees();
        if (selected.Count == 0) { lblError.Text = S.SelectEmployee; return; }
        if (!ValidateOrderInput()) return;
        string? firstOrderError = null;
        foreach (var emp in selected) { var o = MakeOrder(); o.EmployeeId = emp.Id; o.Status = "Pending"; try { OrderService.Create(o); } catch (Exception ex) { firstOrderError ??= ex.Message; } }
        if (firstOrderError != null) { lblError.Text = S.LabelValue(S.Error, firstOrderError); return; }
        var tpls = AppSettings.GetWordTemplates();
        if (tpls.Length == 0) { lblSuccess.Text = $"{S.OrderCreated}. {S.NoTemplates}"; return; }
        using var picker = new TemplatePicker(S.SelectTemplate, tpls);
        if (picker.ShowDialog() != DialogResult.OK || picker.SelectedTemplate == null) { lblSuccess.Text = S.OrderCreated; return; }
        string extension = ReportTemplateService.GetOutputExtension(picker.SelectedTemplate);
        if (selected.Count == 1)
        {
            using var sfd = new SaveFileDialog
            {
                Filter = ReportTemplateService.GetOutputFilter(picker.SelectedTemplate),
                FileName = $"Order_{selected[0].LastName}{extension}",
                AddExtension = true,
                DefaultExt = extension.TrimStart('.'),
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;
            try { TemplateExportService.ExportWordFromTemplate(picker.SelectedTemplate, sfd.FileName, selected[0], MakeOrder()); lblSuccess.Text = S.Exported; ClearForm(); } catch (Exception ex) { lblError.Text = ex.Message; }
        }
        else
        {
            using var sfd = new SaveFileDialog
            {
                Filter = ReportTemplateService.GetOutputFilter(picker.SelectedTemplate),
                FileName = $"Order_multi_{selected.Count}{extension}",
                AddExtension = true,
                DefaultExt = extension.TrimStart('.'),
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;
            try { TemplateExportService.ExportWordMultiEmployee(picker.SelectedTemplate, sfd.FileName, selected, MakeOrder()); lblSuccess.Text = $"{S.Exported} ({selected.Count})"; ClearForm(); } catch (Exception ex) { lblError.Text = ex.Message; }
        }
    }

    private void BtnConfiguredTemplateExport_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        lblError.Text = "";
        lblSuccess.Text = "";
        var selected = GetSelectedEmployees();
        if (selected.Count == 0) { lblError.Text = S.SelectEmployee; return; }
        if (!ValidateOrderInput()) return;

        var order = MakeOrder();
        order.Status = "Pending";
        using var designer = new ReportTemplateDialog(
            ReportTemplateService.OrdersReportKey,
            S.OrderTemplates,
            ReportTemplateService.OrderFields);
        if (designer.ShowDialog(FindForm()) != DialogResult.OK) return;

        string extension = ReportTemplateService.GetOutputExtension(designer.SelectedLayout.TemplatePath);
        using var save = new SaveFileDialog
        {
            Title = S.ExportWithTemplate,
            Filter = ReportTemplateService.GetOutputFilter(designer.SelectedLayout.TemplatePath),
            FileName = $"حکم-{DateTime.Now:yyyyMMdd}{extension}",
            AddExtension = true,
            DefaultExt = extension.TrimStart('.'),
        };
        if (save.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            ReportTemplateService.ExportOrders(designer.SelectedLayout, save.FileName, selected, order);
            lblSuccess.Text = $"{S.Exported} ({selected.Count} {S.EmployeeCount})";
        }
        catch (Exception exception)
        {
            lblError.Text = exception.Message;
        }
    }

    private void BtnMultiExport_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        lblError.Text = ""; lblSuccess.Text = "";
        var selected = GetSelectedEmployees();
        if (selected.Count == 0) { lblError.Text = S.SelectEmployee; return; }
        if (!ValidateOrderInput()) return;
        var tpls = AppSettings.GetWordTemplates();
        if (tpls.Length == 0) { lblError.Text = S.NoTemplates; return; }
        using var picker = new TemplatePicker(S.SelectTemplate, tpls);
        if (picker.ShowDialog() != DialogResult.OK || picker.SelectedTemplate == null) return;
        string extension = ReportTemplateService.GetOutputExtension(picker.SelectedTemplate);
        using var sfd = new SaveFileDialog
        {
            Filter = ReportTemplateService.GetOutputFilter(picker.SelectedTemplate),
            FileName = $"Order_multi_{selected.Count}{extension}",
            AddExtension = true,
            DefaultExt = extension.TrimStart('.'),
        };
        if (sfd.ShowDialog() != DialogResult.OK) return;
        try { TemplateExportService.ExportWordTableTemplate(picker.SelectedTemplate, sfd.FileName, selected, MakeOrder()); lblSuccess.Text = $"{S.Exported} ({selected.Count} {S.EmployeeCount})"; } catch (Exception ex) { lblError.Text = ex.Message; }
    }

    private void ClearForm() { txtTitle.Clear(); txtDescription.Clear(); cmbPriority.SelectedIndex = 1; dtpDue.Text = ShamsiDate.ToShamsi(DateTime.Now.AddDays(7)); dtpDue.Tag = DateTime.Now.AddDays(7); chkHasDue.Checked = true; }
}
