using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

/// <summary>
/// A separate, durable correction queue for invalid employee-import rows. The import preview is
/// deliberately read-only; all edits happen here and are persisted after every completed cell
/// edit, so closing the application cannot lose work in progress.
/// </summary>
public sealed class ImportRecoveryView : UserControl
{
    private readonly MainForm mainForm;
    private DataGridView grid = null!;
    private ModernTextLabel lblCount = null!, lblMessage = null!;
    private RoundedButton btnImportValid = null!;
    private ModernInput txtSearch = null!;
    private Panel actionsPanel = null!;
    private readonly List<Control> actionButtons = [];
    private readonly HashSet<string> checkedStageIds = new(StringComparer.Ordinal);
    private List<ImportValidationService.ImportRow> rows = [];

    public ImportRecoveryView(MainForm mainForm)
    {
        AuthorizationService.Demand(AppPermission.ImportData);
        this.mainForm = mainForm;
        DoubleBuffered = true;
        BackColor = ThemeManager.BackDark;
        BuildUI();
        LoadQueue();
    }

    private void BuildUI()
    {
        // The Fill grid is added first because WinForms resolves docking from the last control
        // backwards. It receives the room left by the explanatory/action strips.
        var gridBox = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = ThemeManager.BackMedium,
            Padding = new Padding(FormKit.BorderInset),
        };
        gridBox.Paint += (sender, args) => FormKit.DrawFrame(args.Graphics, ThemeManager.Border, gridBox.ClientRectangle);
        Controls.Add(gridBox);

        grid = UIFactory.ModernGrid();
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        // Data columns are read-only (corrections happen in the full employee form);
        // only the selection checkbox is editable, for bulk delete.
        grid.ReadOnly = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = true;
        grid.Columns.AddRange([
            new DataGridViewCheckBoxColumn { Name = "Select", HeaderText = "✓", Width = 42, ReadOnly = false },
            new DataGridViewTextBoxColumn { Name = "Sheet", HeaderText = S.Worksheet, Width = 120, ReadOnly = true },
            new DataGridViewTextBoxColumn { Name = "Row", HeaderText = S.RowNum, Width = 60, ReadOnly = true },
            new DataGridViewTextBoxColumn { Name = "Status", HeaderText = S.Status, Width = 95, ReadOnly = true },
            new DataGridViewTextBoxColumn { Name = "Errors", HeaderText = S.ErrorColumn, Width = 290, ReadOnly = true },
            new DataGridViewTextBoxColumn { Name = "FirstName", HeaderText = S.FirstName, Width = 110 },
            new DataGridViewTextBoxColumn { Name = "LastName", HeaderText = S.LastName, Width = 125 },
            new DataGridViewTextBoxColumn { Name = "FatherName", HeaderText = S.FatherName, Width = 110 },
            new DataGridViewTextBoxColumn { Name = "NationalCode", HeaderText = S.NationalCode, Width = 120 },
            new DataGridViewTextBoxColumn { Name = "Phone", HeaderText = S.Phone, Width = 130 },
            new DataGridViewTextBoxColumn { Name = "BankAccount", HeaderText = S.BankAccount, Width = 210 },
            new DataGridViewTextBoxColumn { Name = "Department", HeaderText = S.Department, Width = 140 },
            new DataGridViewTextBoxColumn { Name = "Position", HeaderText = S.Position, Width = 140 },
            new DataGridViewTextBoxColumn { Name = "CompanyCode", HeaderText = S.CompanyCode, Width = 120 },
            new DataGridViewTextBoxColumn { Name = "Passport", HeaderText = S.Passport, Width = 135 },
            new DataGridViewTextBoxColumn { Name = "BirthDate", HeaderText = S.BirthDate, Width = 120 },
            new DataGridViewTextBoxColumn { Name = "Education", HeaderText = S.Education, Width = 160 },
            new DataGridViewTextBoxColumn { Name = "Degree", HeaderText = S.AcademicDegree, Width = 140 },
            new DataGridViewTextBoxColumn { Name = "Military", HeaderText = S.MilitaryStatus, Width = 145 },
            new DataGridViewTextBoxColumn { Name = "HireDate", HeaderText = S.HireDate, Width = 120 },
            new DataGridViewTextBoxColumn { Name = "ExitDate", HeaderText = S.ExitDate, Width = 120 },
            new DataGridViewTextBoxColumn { Name = "Address", HeaderText = S.Address, Width = 260 },
        ]);
        foreach (DataGridViewColumn column in grid.Columns)
            if (column.Name != "Select") column.ReadOnly = true;
        grid.Columns["Select"]!.SortMode = DataGridViewColumnSortMode.NotSortable;
        grid.CellContentClick += (sender, args) =>
        {
            if (args.RowIndex < 0 || grid.Columns[args.ColumnIndex].Name != "Select") return;
            grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            if (grid.Rows[args.RowIndex].Tag is not ImportValidationService.ImportRow tagged) return;
            bool nowChecked = grid.Rows[args.RowIndex].Cells[args.ColumnIndex].Value is true;
            if (nowChecked) checkedStageIds.Add(RowKey(tagged));
            else checkedStageIds.Remove(RowKey(tagged));
        };
        grid.CellValueChanged += (sender, args) =>
        {
            if (args.RowIndex < 0 || args.ColumnIndex < 0) return;
            if (grid.Columns[args.ColumnIndex].Name != "Select") return;
            if (grid.Rows[args.RowIndex].Tag is not ImportValidationService.ImportRow tagged) return;
            if (grid.Rows[args.RowIndex].Cells[args.ColumnIndex].Value is true) checkedStageIds.Add(RowKey(tagged));
            else checkedStageIds.Remove(RowKey(tagged));
        };
        // Clicking the ✓ header ticks/unticks every shown row for bulk delete. It must
        // not sort, so that column is excluded from header sorting below.
        grid.ColumnHeaderMouseClick += (sender, args) =>
        {
            if (grid.Columns[args.ColumnIndex].Name != "Select") return;
            var shown = FilteredRows();
            bool allChecked = shown.Count > 0 && shown.All(r => checkedStageIds.Contains(RowKey(r)));
            foreach (var r in shown)
            {
                if (allChecked) checkedStageIds.Remove(RowKey(r));
                else checkedStageIds.Add(RowKey(r));
            }
            RenderRows();
        };
        // Header sorting stays enabled (Automatic), exactly like the Employees grid.
        grid.CellDoubleClick += (sender, args) =>
        {
            if (args.RowIndex >= 0 && grid.Rows[args.RowIndex].Tag is ImportValidationService.ImportRow row)
                OpenEditor(row);
        };
        grid.CellFormatting += Grid_CellFormatting;
        grid.CellToolTipTextNeeded += (sender, args) =>
        {
            if (args.RowIndex < 0 || args.ColumnIndex < 0) return;
            args.ToolTipText = grid.Rows[args.RowIndex].Cells[args.ColumnIndex].Value?.ToString() ?? string.Empty;
        };
        gridBox.Controls.Add(grid);

        var actions = new Panel { Dock = DockStyle.Bottom, Height = FormKit.ControlH + FormKit.RowGapSm * 2, BackColor = ThemeManager.BackDark };
        actionsPanel = actions;
        Controls.Add(actions);
        var row = new FormKit.Row(actions, FormKit.PagePad, FormKit.RowGapSm, FormKit.ControlH);

        var btnRefresh = UIFactory.GhostButton(S.Refresh, 0, 0, 100, FormKit.ControlH);
        btnRefresh.Click += (sender, args) => LoadQueue();
        var btnSave = UIFactory.GhostButton(S.SaveCorrections, 0, 0, 150, FormKit.ControlH);
        btnSave.Click += (sender, args) => PersistQueue(S.CorrectionsSaved);
        btnImportValid = UIFactory.SuccessButton(S.ImportCorrectedRows, 0, 0, 205, FormKit.ControlH);
        btnImportValid.Click += BtnImportValid_Click;
        var btnDelete = UIFactory.DangerButton(S.DeleteSavedRow, 0, 0, 175, FormKit.ControlH);
        btnDelete.Click += BtnDelete_Click;
        var btnEdit = UIFactory.GhostButton(S.EditSavedRow, 0, 0, 185, FormKit.ControlH);
        btnEdit.Click += (sender, args) =>
        {
            if (grid.SelectedRows.Count > 0 && grid.SelectedRows[0].Tag is ImportValidationService.ImportRow selected)
                OpenEditor(selected);
        };
        var btnExport = UIFactory.GhostButton(S.ExportSavedRows, 0, 0, 185, FormKit.ControlH);
        btnExport.Click += BtnExport_Click;
        var btnBulk = UIFactory.GhostButton(S.BulkCorrectionImport, 0, 0, 165, FormKit.ControlH);
        btnBulk.Click += BtnBulkCorrection_Click;
        var btnBulkDelete = UIFactory.DangerButton(S.BulkDeleteSavedRows, 0, 0, 185, FormKit.ControlH);
        btnBulkDelete.Click += BtnBulkDelete_Click;
        actionButtons.AddRange([btnRefresh, btnSave, btnImportValid, btnEdit, btnExport, btnBulk, btnBulkDelete, btnDelete]);
        row.Add(btnRefresh);
        row.Add(btnSave);
        row.Add(btnImportValid);
        row.Add(btnEdit);
        row.Add(btnExport);
        row.Add(btnBulk);
        row.Add(btnBulkDelete);
        row.Add(btnDelete);

        lblMessage = new ModernTextLabel
        {
            Font = ThemeManager.Small,
            ForeColor = ThemeManager.TextSecondary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true,
        };
        actions.Controls.Add(lblMessage);
        // Buttons flow from the right and wrap to a second row on narrow windows, so no
        // action is ever pushed off the left edge; the status line gets its own row.
        void LayoutActions()
        {
            if (actions.ClientSize.Width <= 0) return;
            int x = FormKit.PagePad; // distance of the cursor from the right edge
            int y = FormKit.RowGapSm;
            int rightLimit = Math.Max(FormKit.PagePad + 80, actions.ClientSize.Width - FormKit.PagePad);
            foreach (Control button in actionButtons)
            {
                if (x + button.Width > rightLimit && x > FormKit.PagePad)
                {
                    x = FormKit.PagePad;
                    y += FormKit.ControlH + FormKit.RowGapSm;
                }
                button.Location = new Point(Math.Max(0, actions.ClientSize.Width - x - button.Width), y);
                x += button.Width + FormKit.ItemGap;
            }
            y += FormKit.ControlH + FormKit.RowGapSm;
            int msgH = TextLayout.LineHeight(ThemeManager.Small) * 2 + 16;
            lblMessage.Size = new Size(Math.Max(140, actions.ClientSize.Width - FormKit.PagePad * 2), msgH);
            lblMessage.Location = new Point(FormKit.PagePad, y);
            int needed = y + msgH + FormKit.RowGapSm;
            if (actions.Height != needed) actions.Height = needed;
        }
        actions.Resize += (sender, args) => LayoutActions();
        actions.HandleCreated += (sender, args) => LayoutActions();
        LayoutActions();

        var top = new Panel { Dock = DockStyle.Top, Height = 158, BackColor = ThemeManager.BackDark };
        Controls.Add(top);
        var stack = new Stack(top, FormKit.PagePad, FormKit.PagePad);
        stack.Title(S.CorrectionsPageTitle);
        var hint = stack.Note(S.CorrectionsPageHint, ThemeManager.Small, ThemeManager.TextSecondary, lines: 4);
        // No height cap for this hint: its height is whatever the wrapped text needs
        // at the current width (the resize handler below re-wraps and re-lays out).
        hint.MaximumSize = new Size(hint.MaximumSize.Width, 0);
        hint.FitToText();
        txtSearch = UIFactory.ModernTextBox(0, 0, 420);
        txtSearch.PlaceholderText = S.SearchCorrections;
        txtSearch.TextChanged += (sender, args) => RenderRows();
        FormKit.Right(top, txtSearch, FormKit.PagePad, stack.Y, 420);
        top.Resize += (sender, args) =>
        {
            int w = Math.Max(240, Math.Min(420, top.ClientSize.Width - FormKit.PagePad * 2));
            txtSearch.Width = w;
            txtSearch.Left = Math.Max(0, top.ClientSize.Width - FormKit.PagePad - w);
            // The hint was measured against the band's width at build time, before the
            // band was docked to the window's real width, so it kept a narrow wrap
            // width and its last lines were clipped. Re-wrap it at the real width and
            // let everything below it (search, count, band height) follow.
            int hintW = Math.Max(200, top.ClientSize.Width - FormKit.PagePad * 2);
            if (hint.MaximumSize.Width != hintW)
            {
                hint.MaximumSize = new Size(hintW, hint.MaximumSize.Height);
                hint.FitToText();
            }
            hint.Left = Math.Max(0, top.ClientSize.Width - FormKit.PagePad - hint.Width);
            txtSearch.Top = hint.Bottom + 10;
            if (lblCount is not null)
            {
                lblCount.Top = txtSearch.Bottom + FormKit.RowGapSm;
                int needed = lblCount.Bottom + FormKit.PagePad;
                if (top.Height != needed) top.Height = needed;
            }
        };
        stack.Gap(FormKit.InputH + FormKit.RowGapSm);
        lblCount = FormKit.Note(string.Empty, ThemeManager.SmallBold, ThemeManager.TextMuted);
        FormKit.Right(top, lblCount, FormKit.PagePad, stack.Y);
        // The band's height follows its content: the fixed 158px guess clipped the
        // hint's last line whenever the text wrapped taller than expected.
        top.Height = lblCount.Bottom + FormKit.PagePad;
    }

    /// <summary>Reloads the durable queue when this cached page is opened again.</summary>
    public void RefreshQueue() => LoadQueue();

    private Dictionary<string, bool> ValiditySnapshot()
        => rows.GroupBy(RowKey).ToDictionary(g => g.Key, g => g.First().IsValid, StringComparer.Ordinal);

    /// <summary>
    /// Rows that were invalid before an operation and are valid now without being edited
    /// themselves (e.g. their only problem was duplicating a row that has since been
    /// deleted or corrected). They count as corrected and are ready to import.
    /// </summary>
    private int CountAutoResolved(Dictionary<string, bool> before, string? excludeKey = null)
        => rows.Count(row => RowKey(row) != excludeKey
            && row.IsValid
            && before.TryGetValue(RowKey(row), out bool wasValid) && !wasValid);

    private void ReportAutoResolved(Dictionary<string, bool> before, string? excludeKey = null)
    {
        int auto = CountAutoResolved(before, excludeKey);
        if (auto > 0)
            ShowMessage($"{PersianDigits.ToPersian(auto.ToString())} {S.AutoResolvedReady}", ThemeManager.Success);
    }

    private void LoadQueue()
    {
        try
        {
            rows = ImportValidationService.ValidateForImport(EmployeeImportStagingService.Load());
            RenderRows();
            lblMessage.ForeColor = rows.Count == 0 ? ThemeManager.TextMuted : ThemeManager.TextSecondary;
            lblMessage.Text = rows.Count == 0 ? S.SavedRowsEmpty : S.CorrectionsPageHintShort;
        }
        catch (Exception exception)
        {
            rows = [];
            RenderRows();
            ShowMessage(exception.Message, ThemeManager.Danger);
        }
    }

    private List<ImportValidationService.ImportRow> FilteredRows()
    {
        string query = txtSearch?.Text.Trim() ?? string.Empty;
        if (query.Length == 0) return rows;
        return rows.Where(row => row.Employee is not null &&
            (PersianDigits.Contains(row.Employee.FirstName, query) ||
             PersianDigits.Contains(row.Employee.LastName, query) ||
             PersianDigits.Contains(row.Employee.FullName, query) ||
             PersianDigits.Contains(row.Employee.NationalCode, query))).ToList();
    }

    private static string RowKey(ImportValidationService.ImportRow row)
        => !string.IsNullOrWhiteSpace(row.StageId)
            ? row.StageId
            : $"{row.WorksheetName}\u001F{row.RowNumber}";

    private void RenderRows()
    {
        int valid = rows.Count(row => row.IsValid);
        int invalid = rows.Count - valid;
        var shown = FilteredRows();
        lblCount.Text = rows.Count == 0
            ? S.SavedRowsEmpty
            : $"{S.ValidRows}: {PersianDigits.ToPersian(valid.ToString())}   ·   {S.InvalidRows}: {PersianDigits.ToPersian(invalid.ToString())}" +
              (shown.Count != rows.Count ? $"   ·   {PersianDigits.ToPersian(shown.Count.ToString())} / {PersianDigits.ToPersian(rows.Count.ToString())}" : "");
        btnImportValid.Enabled = valid > 0;
        btnImportValid.Text = $"{S.ImportCorrectedRows} ({PersianDigits.ToPersian(valid.ToString())})";

        // Preserve the operator's place: editing one row revalidates and re-renders the
        // whole queue, and without this the view jumped back to the first row every time.
        string? selectedKey = grid.SelectedRows.Count > 0 && grid.SelectedRows[0].Tag is ImportValidationService.ImportRow selected
            ? RowKey(selected) : null;
        string? sortColumn = grid.SortedColumn?.Name;
        SortOrder sortOrder = grid.SortOrder;
        int firstDisplayed = -1;
        int horizontalOffset = 0;
        try { firstDisplayed = grid.FirstDisplayedScrollingRowIndex; } catch { }
        try { horizontalOffset = grid.HorizontalScrollingOffset; } catch { }

        grid.SuspendLayout();
        grid.Rows.Clear();
        foreach (ImportValidationService.ImportRow row in shown)
        {
            Employee employee = row.Employee ?? new Employee();
            int index = grid.Rows.Add(
                checkedStageIds.Contains(RowKey(row)),
                row.WorksheetName ?? string.Empty,
                row.RowNumber,
                row.IsValid ? S.RowValid : row.IsDuplicate ? S.RowDuplicate : S.RowInvalid,
                BuildErrorText(row),
                employee.FirstName ?? string.Empty,
                employee.LastName ?? string.Empty,
                employee.FatherName ?? string.Empty,
                ImportValidationService.NormalizeNationalCode(employee.NationalCode),
                employee.Phone ?? string.Empty,
                employee.BankAccount ?? string.Empty,
                employee.Department ?? string.Empty,
                employee.Position ?? string.Empty,
                employee.CompanyCode ?? string.Empty,
                employee.PassportNumber ?? string.Empty,
                ShamsiDate.ToShamsi(employee.BirthDate),
                employee.Education ?? string.Empty,
                employee.AcademicDegree ?? string.Empty,
                employee.MilitaryServiceStatus ?? string.Empty,
                ShamsiDate.ToShamsi(employee.HireDate, string.Empty),
                ShamsiDate.ToShamsi(employee.ExitDate, string.Empty),
                employee.Address ?? string.Empty);
            grid.Rows[index].Tag = row;
        }

        if (sortColumn is not null && sortOrder != SortOrder.None)
        {
            var column = grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.Name == sortColumn);
            if (column is not null)
            {
                try { grid.Sort(column, sortOrder == SortOrder.Ascending ? System.ComponentModel.ListSortDirection.Ascending : System.ComponentModel.ListSortDirection.Descending); } catch { }
            }
        }

        grid.ResumeLayout();

        int restoreIndex = -1;
        if (selectedKey is not null)
            for (int i = 0; i < grid.Rows.Count; i++)
                if (grid.Rows[i].Tag is ImportValidationService.ImportRow candidate && RowKey(candidate) == selectedKey)
                { restoreIndex = i; break; }

        grid.ClearSelection();
        if (restoreIndex >= 0)
        {
            grid.Rows[restoreIndex].Selected = true;
            int cellColumn = grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.Visible)?.Index ?? 0;
            try { grid.CurrentCell = grid.Rows[restoreIndex].Cells[cellColumn]; } catch { }
        }
        try
        {
            if (grid.Rows.Count > 0)
                grid.FirstDisplayedScrollingRowIndex = Math.Clamp(firstDisplayed < 0 ? (restoreIndex < 0 ? 0 : restoreIndex) : firstDisplayed, 0, grid.Rows.Count - 1);
        }
        catch { }
        try { grid.HorizontalScrollingOffset = horizontalOffset; } catch { }
    }

    private static string BuildErrorText(ImportValidationService.ImportRow row)
        => row.IsDuplicate
            ? ImportValidationService.DescribeDuplicate(row)
            : row.ErrorSummary ?? string.Empty;

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
        if (grid.Rows[e.RowIndex].Tag is not ImportValidationService.ImportRow row) return;
        e.CellStyle!.BackColor = row.IsValid ? ThemeManager.BackMedium
            : row.IsDuplicate ? ThemeManager.BackWarn
            : ThemeManager.BackError;
        e.CellStyle.SelectionBackColor = row.IsValid ? ThemeManager.Accent : ThemeManager.Warning;
        if (grid.Columns[e.ColumnIndex].Name == "Status")
        {
            e.CellStyle.ForeColor = row.IsValid ? ThemeManager.Success
                : row.IsDuplicate ? ThemeManager.Warning
                : ThemeManager.Danger;
            e.CellStyle.Font = ThemeManager.SmallBold;
        }
    }

    /// <summary>
    /// Converts a blank cell to an empty string rather than dereferencing a null grid value. A
    /// blank is intentionally retained and simply becomes a visible validation error until the
    /// user fills it again; it is never an application error.
    /// </summary>
    private void Grid_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.ColumnIndex < 0) return;
        string column = grid.Columns[e.ColumnIndex].Name;
        if (column is "Sheet" or "Row" or "Status" or "Errors") return;

        try
        {
            Employee employee = rows[e.RowIndex].Employee ??= new Employee();
            string value = grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString()?.Trim() ?? string.Empty;
            switch (column)
            {
                case "FirstName": employee.FirstName = value; break;
                case "LastName": employee.LastName = value; break;
                case "FatherName": employee.FatherName = value; break;
                case "NationalCode": employee.NationalCode = value; break;
                case "Phone": employee.Phone = value; break;
                case "BankAccount": employee.BankAccount = value; break;
                case "Department": employee.Department = value; break;
                case "Position": employee.Position = value; break;
                case "Passport": employee.PassportNumber = value; break;
                case "BirthDate":
                    if (!TryParseDate(value, out DateTime? birthDate)) { RejectInvalidDate(); return; }
                    // Same fallback as the Excel import: a blank birth date must not become
                    // DateTime.MinValue, which older SQL datetime parameters cannot even send.
                    employee.BirthDate = birthDate ?? new DateTime(1990, 1, 1);
                    break;
                case "Education": employee.Education = value; break;
                case "Degree": employee.AcademicDegree = value; break;
                case "Military": employee.MilitaryServiceStatus = value; break;
                case "HireDate":
                    if (!TryParseDate(value, out DateTime? hireDate)) { RejectInvalidDate(); return; }
                    employee.HireDate = hireDate;
                    break;
                case "ExitDate":
                    if (!TryParseDate(value, out DateTime? exitDate)) { RejectInvalidDate(); return; }
                    employee.ExitDate = exitDate;
                    break;
                case "Address": employee.Address = value; break;
                default: return;
            }

            PersistQueue(S.CorrectionsSaved);
        }
        catch (Exception exception)
        {
            // Editing should never take down the page. The existing disk queue remains intact if
            // persistence itself fails, and the user sees the actual error in the status strip.
            ShowMessage(exception.Message, ThemeManager.Danger);
        }
    }

    private void RejectInvalidDate()
    {
        // Do not keep an unparsable string in a DateTime-backed model. Restore the last saved
        // value, explain the problem, and leave the durable queue untouched.
        RenderRows();
        ShowMessage(S.EnterDate, ThemeManager.Danger);
    }

    private static bool TryParseDate(string raw, out DateTime? date)
    {
        raw = PersianDigits.ToLatin(raw).Trim();
        if (raw.Length == 0)
        {
            date = null;
            return true;
        }

        string[] parts = raw.Split('/', '-');
        if (parts.Length == 3 && int.TryParse(parts[0], out int year) && year is >= 1300 and <= 1500)
        {
            date = ShamsiDate.FromShamsi($"{parts[0]}/{parts[1]}/{parts[2]}");
            return date.HasValue;
        }

        if (DateTime.TryParse(raw, out DateTime parsed))
        {
            date = parsed;
            return true;
        }

        date = null;
        return false;
    }

    private void PersistQueue(string successMessage)
    {
        try
        {
            EmployeeImportStagingService.Save(rows.Select(row => row.ToCandidate()));
            rows = ImportValidationService.ValidateForImport(rows.Select(row => row.ToCandidate()));
            RenderRows();
            ShowMessage(successMessage, ThemeManager.Success);
        }
        catch (Exception exception)
        {
            ShowMessage(exception.Message, ThemeManager.Danger);
        }
    }

    private void BtnImportValid_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ImportData);
        int imported = 0;
        var failedKeys = new HashSet<string>(StringComparer.Ordinal);

        // Import in passes: after each pass the remaining queue is revalidated, so a row
        // whose only problem disappeared because of what just happened (its blocker was
        // imported/removed, or a department now exists) is imported in the same run
        // instead of being left behind as if it were still broken.
        while (true)
        {
            rows = ImportValidationService.ValidateForImport(EmployeeImportStagingService.Load());
            var ready = rows.Where(row => row.IsValid && !failedKeys.Contains(RowKey(row))).ToList();
            if (ready.Count == 0) break;

            foreach (string department in ready
                         .Select(row => row.Employee.Department.Trim())
                         .Where(name => name.Length > 0)
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                DepartmentService.EnsureExistsForImport(department);
            }

            var succeeded = new List<string>();
            foreach (ImportValidationService.ImportRow row in ready)
            {
                try
                {
                    EmployeeService.Create(row.Employee);
                    if (!string.IsNullOrWhiteSpace(row.StageId)) succeeded.Add(row.StageId);
                    imported++;
                }
                catch
                {
                    // Keep a late database error in the durable queue and do not retry it
                    // in this run; it may become valid after the underlying issue is fixed.
                    failedKeys.Add(RowKey(row));
                }
            }

            if (succeeded.Count == 0) break;
            EmployeeImportStagingService.Remove(succeeded);
        }

        mainForm.RefreshEmployees();
        LoadQueue();
        int failed = failedKeys.Count;
        ShowMessage(S.LabelValue(S.ImportComplete,
            failed == 0 ? PersianDigits.ToPersian(imported.ToString())
                : $"{PersianDigits.ToPersian(imported.ToString())} — {PersianDigits.ToPersian(failed.ToString())} {S.InvalidRows}"),
            failed == 0 ? ThemeManager.Success : ThemeManager.Warning);
    }

    private void BtnDelete_Click(object? sender, EventArgs e)
    {
        var selected = grid.SelectedRows.Cast<DataGridViewRow>()
            .Select(r => r.Tag as ImportValidationService.ImportRow)
            .Where(r => r is not null).Cast<ImportValidationService.ImportRow>().ToList();
        if (selected.Count == 0) return;
        if (MessageBox.Show(S.DeleteSavedRowConfirm, S.Confirm, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        DeleteStagedRows(selected);
    }

    /// <summary>Bulk delete: removes every ticked row from the durable queue at once.</summary>
    private void BtnBulkDelete_Click(object? sender, EventArgs e)
    {
        // Both selection styles count: ticked checkboxes and highlighted rows. Requiring
        // only the ticks made the button look dead for users who selected rows instead.
        var targets = rows.Where(row => checkedStageIds.Contains(RowKey(row)))
            .Concat(grid.SelectedRows.Cast<DataGridViewRow>()
                .Select(r => r.Tag as ImportValidationService.ImportRow)
                .Where(r => r is not null).Cast<ImportValidationService.ImportRow>())
            .DistinctBy(row => RowKey(row))
            .ToList();
        if (targets.Count == 0) { ShowMessage(S.NoCheckedRows, ThemeManager.Warning); return; }
        if (MessageBox.Show($"{S.ConfirmBulkDeleteRows} ({PersianDigits.ToPersian(targets.Count.ToString())})",
                S.Confirm, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        DeleteStagedRows(targets);
    }

    private void DeleteStagedRows(IReadOnlyList<ImportValidationService.ImportRow> targets)
    {
        var before = ValiditySnapshot();
        var ids = targets.Select(RowKey).ToList();
        EmployeeImportStagingService.Remove(targets.Select(r => r.StageId).Where(id => !string.IsNullOrWhiteSpace(id)));
        foreach (string id in ids) checkedStageIds.Remove(id);
        LoadQueue();
        int auto = CountAutoResolved(before);
        ShowMessage(auto > 0
                ? $"{PersianDigits.ToPersian(targets.Count.ToString())} {S.DeletedSavedRows} — {PersianDigits.ToPersian(auto.ToString())} {S.AutoResolvedReady}"
                : $"{PersianDigits.ToPersian(targets.Count.ToString())} {S.DeletedSavedRows}",
            ThemeManager.Success);
    }

    /// <summary>Opens the full employee form for one staged row and stores the result back.</summary>
    private void OpenEditor(ImportValidationService.ImportRow row)
    {
        using var dialog = new EmployeeDialog(row.Employee, importCorrection: true);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.CorrectionResult is null) return;
        var before = ValiditySnapshot();
        string editedKey = RowKey(row);
        row.Employee = dialog.CorrectionResult;
        PersistQueue(S.CorrectionsSaved);
        // Correcting this row may have been the only problem of other rows (e.g. a shared
        // national code): surface those as automatically corrected, ready to import.
        int auto = CountAutoResolved(before, editedKey);
        if (auto > 0)
            ShowMessage($"{S.CorrectionsSaved} — {PersianDigits.ToPersian(auto.ToString())} {S.AutoResolvedReady}", ThemeManager.Success);
    }

    private void BtnExport_Click(object? sender, EventArgs e)
    {
        if (rows.Count == 0) { ShowMessage(S.SavedRowsEmpty, ThemeManager.Warning); return; }
        using var dialog = new RecoveryExportDialog(rows);
        dialog.ShowDialog(FindForm());
    }

    /// <summary>
    /// Bulk correction: reads a corrected copy of the exported workbook and applies it to
    /// the durable queue (matched by sheet + source row), then revalidates everything.
    /// </summary>
    private void BtnBulkCorrection_Click(object? sender, EventArgs e)
    {
        AuthorizationService.Demand(AppPermission.ImportData);
        using var ofd = new OpenFileDialog
        {
            Title = S.SelectCorrectionFile,
            Filter = S.ExcelFileFilter,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };
        if (ofd.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            var candidates = EmployeeImportStagingService.Load();
            var result = ImportCorrectionWorkbookService.ApplyCorrections(candidates, ofd.FileName);
            var before = ValiditySnapshot();
            EmployeeImportStagingService.Save(result.Rows);
            LoadQueue();
            int changed = result.Updated + result.Added;
            int auto = CountAutoResolved(before);
            ShowMessage(changed == 0
                    ? S.BulkCorrectionNone
                    : $"{S.BulkCorrectionDone}: {PersianDigits.ToPersian(changed.ToString())}" +
                      (auto > 0 ? $" — {PersianDigits.ToPersian(auto.ToString())} {S.AutoResolvedReady}" : ""),
                changed == 0 ? ThemeManager.Warning : ThemeManager.Success);
        }
        catch (Exception exception)
        {
            ShowMessage(exception.Message, ThemeManager.Danger);
        }
    }

    private void ShowMessage(string text, Color color)
    {
        lblMessage.ForeColor = color;
        lblMessage.Text = text;
    }

    /// <summary>
    /// Column picker for the correction export — the same checklist style as the employee
    /// export, but the file is written one worksheet per source sheet with each row's
    /// status and problem text included.
    /// </summary>
    private sealed class RecoveryExportDialog : Form
    {
        private readonly IReadOnlyList<ImportValidationService.ImportRow> sourceRows;
        private Dictionary<string, int> columnPositions = new(StringComparer.OrdinalIgnoreCase);
        private readonly CheckedListBox list = null!;
        private readonly ModernTextLabel lblInfo = null!;

        private static readonly string[] Fields =
        [
            "EmployeeNumber", "FirstName", "LastName", "FatherName", "NationalCode",
            "PassportNumber", "BirthDate", "Address", "Phone", "Email",
            "Department", "Position", "BankAccount", "CompanyCode",
            "HireDate", "ExitDate", "Education", "AcademicDegree", "MilitaryServiceStatus",
            "MilitaryExemptionType", "MilitaryServiceEndDate", "Status",
        ];

        public RecoveryExportDialog(IReadOnlyList<ImportValidationService.ImportRow> rows)
        {
            sourceRows = rows;
            Text = S.ExportSavedRowsTitle;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            BackColor = ThemeManager.BackDark; ForeColor = ThemeManager.TextPrimary;
            RightToLeft = RightToLeft.Yes;
            ClientSize = new Size(488, 560);

            var stack = new Stack(this, FormKit.CardPad, FormKit.CardPad);
            stack.Title(S.ExportSavedRowsTitle);
            stack.Note(S.CorrectionSheetRowHint, ThemeManager.Small, ThemeManager.TextSecondary, lines: 2);

            list = new CheckedListBox
            {
                Size = new Size(440, 300), BackColor = ThemeManager.BackInput,
                ForeColor = ThemeManager.TextPrimary, Font = ThemeManager.Body,
                RightToLeft = RightToLeft.Yes, BorderStyle = BorderStyle.None,
                CheckOnClick = true, IntegralHeight = false,
                ItemHeight = TextLayout.LineHeight(ThemeManager.Body) + 6,
            };
            UIFactory.StyleInputList(list);
            foreach (string field in Fields)
                list.Items.Add(new FieldOption(field), true);
            stack.Add(list, width: 440);

            lblInfo = new ModernTextLabel
            {
                Font = ThemeManager.Small, ForeColor = ThemeManager.TextMuted,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight,
            };
            stack.Add(lblInfo, width: 440);

            var btnLayout = UIFactory.GhostButton(S.ColumnLayout, 0, 0, 170, FormKit.ControlH);
            btnLayout.Click += (s, e) =>
            {
                var checkedFields = list.CheckedItems.Cast<FieldOption>().Select(o => o.Field).ToList();
                if (checkedFields.Count == 0)
                {
                    lblInfo.ForeColor = ThemeManager.Danger;
                    lblInfo.Text = S.SelectFieldsFirst;
                    return;
                }
                using var layoutDialog = new ExportColumnLayoutDialog(
                    checkedFields.Select(field => (field, ReportTemplateService.FriendlyFieldName(field))).ToList(),
                    columnPositions);
                if (layoutDialog.ShowDialog(this) != DialogResult.OK) return;
                columnPositions = layoutDialog.Positions;
            };
            stack.Add(btnLayout, width: 170);

            var btnExcel = UIFactory.AccentButton(S.ExportToExcel, 0, 0, 170, FormKit.ControlH);
            btnExcel.Click += (s, e) => DoExport();
            var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 110, FormKit.ControlH);
            btnCancel.Click += (s, e) => Close();
            var row = new FormKit.Row(this, FormKit.CardPad, stack.Y, FormKit.ControlH);
            row.Add(btnExcel);
            row.Add(btnCancel);
            ResponsiveDialog.Fit(this, 488, Math.Max(560, stack.Y + FormKit.ControlH + FormKit.CardPad));
        }

        private void DoExport()
        {
            var selected = list.CheckedItems.Cast<FieldOption>().Select(o => o.Field).ToList();
            if (selected.Count == 0)
            {
                lblInfo.ForeColor = ThemeManager.Danger;
                lblInfo.Text = S.SelectOneColumn;
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Title = S.ExportSavedRowsTitle,
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = $"ImportCorrections_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx",
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                ImportCorrectionWorkbookService.ExportBySheet(sfd.FileName, sourceRows, selected, columnPositions);
                lblInfo.ForeColor = ThemeManager.Success;
                lblInfo.Text = $"{S.Exported} {Path.GetFileName(sfd.FileName)}";
            }
            catch (Exception exception)
            {
                lblInfo.ForeColor = ThemeManager.Danger;
                lblInfo.Text = S.LabelValue(S.Error, exception.Message);
            }
        }

        private sealed class FieldOption(string field)
        {
            public string Field { get; } = field;
            public override string ToString() => ReportTemplateService.FriendlyFieldName(Field);
        }
    }
}
