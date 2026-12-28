using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using ClosedXML.Excel;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// Saved settings for the attendance grid Excel workflow. The header row contains employee
/// identity headings and day numbers; the data-start row is the first employee row in the sheet.
/// </summary>
public sealed class MonthlyAttendanceExcelLayout
{
    public string TemplatePath { get; set; } = string.Empty;
    public string SheetName { get; set; } = string.Empty;
    public int HeaderRow { get; set; } = 1;
    public int DataStartRow { get; set; } = 2;
    /// <summary>
    /// Optional final employee row. A positive value keeps rows below it (such as a footer)
    /// fixed; zero permits the exporter to insert as many employee rows as it needs.
    /// </summary>
    public int DataEndRow { get; set; }

    public MonthlyAttendanceExcelLayout Clone() => new()
    {
        TemplatePath = TemplatePath,
        SheetName = SheetName,
        HeaderRow = HeaderRow,
        DataStartRow = DataStartRow,
        DataEndRow = DataEndRow,
    };
}

/// <summary>One non-fatal issue found while importing a monthly attendance workbook.</summary>
public sealed record MonthlyAttendanceImportIssue(int RowNumber, int? Day, string Message, string? WorksheetName = null)
{
    public override string ToString()
    {
        string sheet = string.IsNullOrWhiteSpace(WorksheetName) ? string.Empty : $"{S.Worksheet} {WorksheetName} — ";
        string row = PersianDigits.ToPersian(RowNumber.ToString());
        string day = Day.HasValue ? $" — {S.Day} {PersianDigits.ToPersian(Day.Value.ToString())}" : string.Empty;
        return $"{sheet}{S.RowNum} {row}{day}: {Message}";
    }
}

/// <summary>Outcome of a monthly attendance import. Valid employees continue even when others fail.</summary>
public sealed class MonthlyAttendanceImportResult
{
    public int EmployeeRowsRead { get; internal set; }
    public int ImportedMarks { get; internal set; }
    public List<MonthlyAttendanceImportIssue> Issues { get; } = [];
    public int ErrorCount => Issues.Count;

    public string Summary =>
        $"{PersianDigits.ToPersian(ImportedMarks.ToString())} {S.MonthlyAttendanceMarksImported}"
        + (Issues.Count == 0
            ? string.Empty
            : $" — {PersianDigits.ToPersian(Issues.Count.ToString())} {S.MonthlyAttendanceImportErrors}");
}

/// <summary>Outcome of rendering a month into the supplied Excel template.</summary>
public sealed class MonthlyAttendanceExportResult
{
    public int EmployeeRowsWritten { get; internal set; }
    public int AttendanceMarksWritten { get; internal set; }
    public int TemplateRowsNotMatched { get; internal set; }
}

/// <summary>Persists the last monthly-attendance Excel layout next to the other user templates.</summary>
public static class MonthlyAttendanceExcelLayoutStore
{
    private const string SettingsFileName = ".monthly-attendance-layout.json";
    private static readonly object Sync = new();

    public static MonthlyAttendanceExcelLayout Load()
    {
        lock (Sync)
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new MonthlyAttendanceExcelLayout();
                return JsonSerializer.Deserialize<MonthlyAttendanceExcelLayout>(File.ReadAllText(SettingsPath))?.Clone()
                    ?? new MonthlyAttendanceExcelLayout();
            }
            catch
            {
                return new MonthlyAttendanceExcelLayout();
            }
        }
    }

    public static void Save(MonthlyAttendanceExcelLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        lock (Sync)
        {
            AppSettings.EnsureTemplateFolderExists();
            File.WriteAllText(SettingsPath,
                JsonSerializer.Serialize(layout, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private static string SettingsPath => Path.Combine(AppSettings.TemplateFolderPath, SettingsFileName);
}

/// <summary>
/// Reads and writes the monthly attendance matrix used by the attendance page. A workbook needs
/// identity headings for employee data and day headings from 1 to 31 (Persian or Latin digits are
/// accepted). Only those recognised identity/day columns are changed; unrelated template columns
/// keep their existing values and formatting.
/// </summary>
public static class MonthlyAttendanceExcelService
{
    private sealed class GridHeaders
    {
        public int? FirstNameColumn { get; set; }
        public int? LastNameColumn { get; set; }
        public int? FullNameColumn { get; set; }
        public int? NationalCodeColumn { get; set; }
        public Dictionary<int, int> DayColumns { get; } = [];

        public bool HasIdentityColumns => NationalCodeColumn.HasValue
            || FullNameColumn.HasValue
            || (FirstNameColumn.HasValue && LastNameColumn.HasValue);
    }

    private enum IdentityField { None, FirstName, LastName, FullName, NationalCode }

    /// <summary>Lists sheet names without changing an attendance workbook.</summary>
    public static IReadOnlyList<string> GetSheetNames(string path)
        => ReportTemplateService.GetExcelSheetNames(path);

    /// <summary>
    /// Fills a copy of <paramref name="layout"/>'s template with one attendance symbol per day:
    /// ح for in-company, د for remote, and blank where no record exists in the selected month.
    /// </summary>
    public static MonthlyAttendanceExportResult ExportMonthlyAttendance(MonthlyAttendanceExcelLayout layout,
        ShamsiMonth month, IReadOnlyList<Employee> employees, IReadOnlyList<TimeRecord> records, string outputPath)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        ValidateLayout(layout, requireExistingFile: false);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        bool hasTemplate = !string.IsNullOrWhiteSpace(layout.TemplatePath);
        using var workbook = hasTemplate
            ? new XLWorkbook(layout.TemplatePath)
            : CreateDefaultWorkbook(layout);
        IXLWorksheet source = hasTemplate
            ? SelectWorksheet(workbook, layout.SheetName)
            : workbook.Worksheets.First();
        // Validate the selected source even when there are no employees to write; otherwise an
        // invalid template would be silently copied to the output merely because the roster was
        // empty.
        EnsureExportHeaders(ReadHeaders(source, layout.HeaderRow));

        var orderedEmployees = employees
            .Where(employee => !employee.IsDeleted)
            .OrderBy(employee => employee.Department)
            .ThenBy(employee => employee.LastName)
            .ThenBy(employee => employee.FirstName)
            .ToList();
        var result = new MonthlyAttendanceExportResult();
        if (orderedEmployees.Count == 0)
        {
            ExcelOutputLayout.ApplyPersianLayout(workbook);
            workbook.SaveAs(outputPath);
            return result;
        }

        // A fixed data region is a page, not a hard cap. Split a longer roster into copies of
        // the selected template sheet before anything is written, so all sheets retain the same
        // formatting, headers, footer and adjacent static cells.
        int capacity = layout.DataEndRow > 0
            ? layout.DataEndRow - layout.DataStartRow + 1
            : int.MaxValue;
        var batches = layout.DataEndRow > 0
            ? orderedEmployees.Chunk(Math.Max(1, capacity)).Select(batch => batch.ToList()).ToList()
            : new List<List<Employee>> { orderedEmployees };

        var outputSheets = new List<IXLWorksheet> { source };
        for (int index = 1; index < batches.Count; index++)
            outputSheets.Add(source.CopyTo(UniqueSheetName(workbook, source.Name, index + 1)));

        bool pagedFixedRegion = layout.DataEndRow > 0 && batches.Count > 1;
        for (int index = 0; index < outputSheets.Count; index++)
        {
            MonthlyAttendanceExportResult sheetResult = RenderMonthlyAttendanceSheet(
                outputSheets[index], layout, month, batches[index], records, forceSequentialRows: pagedFixedRegion);
            result.EmployeeRowsWritten += sheetResult.EmployeeRowsWritten;
            result.AttendanceMarksWritten += sheetResult.AttendanceMarksWritten;
            result.TemplateRowsNotMatched += sheetResult.TemplateRowsNotMatched;
        }

        ExcelOutputLayout.ApplyPersianLayout(workbook);
        workbook.SaveAs(outputPath);
        return result;
    }

    /// <summary>Renders one roster page into one already-copied worksheet.</summary>
    private static MonthlyAttendanceExportResult RenderMonthlyAttendanceSheet(IXLWorksheet sheet,
        MonthlyAttendanceExcelLayout layout, ShamsiMonth month, IReadOnlyList<Employee> orderedEmployees,
        IReadOnlyList<TimeRecord> records, bool forceSequentialRows)
    {
        GridHeaders headers = ReadHeaders(sheet, layout.HeaderRow);
        EnsureExportHeaders(headers);
        var result = new MonthlyAttendanceExportResult();

        var employeesByNationalCode = orderedEmployees
            .Where(employee => !string.IsNullOrWhiteSpace(ImportValidationService.NormalizeNationalCode(employee.NationalCode)))
            .GroupBy(employee => ImportValidationService.NormalizeNationalCode(employee.NationalCode), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var employeesByName = orderedEmployees
            .GroupBy(employee => NormalizeName(employee.FullName), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        Dictionary<int, int> existingRows = [];
        int unmatchedTemplateRows = 0;
        if (!forceSequentialRows)
            existingRows = FindExistingEmployeeRows(sheet, layout, headers,
                employeesByNationalCode, employeesByName, out unmatchedTemplateRows);
        else
            ClearPagedDataRegion(sheet, layout, headers);

        result.TemplateRowsNotMatched = unmatchedTemplateRows;

        List<(Employee Employee, int Row)> targets;
        if (!forceSequentialRows && existingRows.Count > 0)
        {
            // A template with identities already in its rows is an explicit roster. Preserve
            // those row positions in the normal single-page workflow.
            targets = orderedEmployees
                .Where(employee => existingRows.ContainsKey(employee.Id))
                .Select(employee => (employee, existingRows[employee.Id]))
                .ToList();
        }
        else
        {
            targets = BuildSequentialTargets(sheet, layout, headers, orderedEmployees);
        }

        var symbols = BuildMonthSymbols(records, month);
        foreach (var (employee, row) in targets)
        {
            WriteIdentityCells(sheet, row, headers, employee);
            foreach (var (day, column) in headers.DayColumns)
            {
                // Clearing recognised day columns is deliberate: a person with no record for a
                // day must remain blank even if the reusable workbook contained old marks.
                string value = day <= month.DaysInMonth && symbols.TryGetValue((employee.Id, day), out string? mark)
                    ? mark
                    : string.Empty;
                sheet.Cell(row, column).SetSafeText(value);
                if (!string.IsNullOrEmpty(value)) result.AttendanceMarksWritten++;
            }
            result.EmployeeRowsWritten++;
        }
        return result;
    }

    /// <summary>
    /// A partial final page must not retain identity/day values copied from the source page. Only
    /// recognised dynamic cells are cleared; every neighbouring template value and style remains.
    /// </summary>
    private static void ClearPagedDataRegion(IXLWorksheet sheet, MonthlyAttendanceExcelLayout layout, GridHeaders headers)
    {
        if (layout.DataEndRow <= 0) return;
        for (int row = layout.DataStartRow; row <= layout.DataEndRow; row++)
        {
            if (headers.FirstNameColumn.HasValue) sheet.Cell(row, headers.FirstNameColumn.Value).Clear(XLClearOptions.Contents);
            if (headers.LastNameColumn.HasValue) sheet.Cell(row, headers.LastNameColumn.Value).Clear(XLClearOptions.Contents);
            if (headers.FullNameColumn.HasValue) sheet.Cell(row, headers.FullNameColumn.Value).Clear(XLClearOptions.Contents);
            if (headers.NationalCodeColumn.HasValue) sheet.Cell(row, headers.NationalCodeColumn.Value).Clear(XLClearOptions.Contents);
            foreach (int column in headers.DayColumns.Values)
                sheet.Cell(row, column).Clear(XLClearOptions.Contents);
        }
    }

    private static string UniqueSheetName(XLWorkbook workbook, string sourceName, int pageNumber)
    {
        string suffix = " " + PersianDigits.ToPersian(pageNumber.ToString());
        int maxPrefix = Math.Max(1, 31 - suffix.Length);
        string prefix = sourceName.Length <= maxPrefix ? sourceName : sourceName[..maxPrefix];
        string candidate = prefix + suffix;
        int attempt = 2;
        while (workbook.Worksheets.TryGetWorksheet(candidate, out _))
        {
            string extra = " (" + attempt + ")";
            int available = Math.Max(1, 31 - suffix.Length - extra.Length);
            candidate = (sourceName.Length <= available ? sourceName : sourceName[..available]) + suffix + extra;
            attempt++;
        }
        return candidate;
    }

    /// <summary>
    /// Imports ح and د day cells for the selected Persian month. Employee national code is the
    /// required match key: an unknown code becomes a row-level issue while all valid rows remain
    /// eligible for import.
    /// </summary>
    public static MonthlyAttendanceImportResult ImportMonthlyAttendance(MonthlyAttendanceExcelLayout layout,
        ShamsiMonth month)
    {
        AuthorizationService.Demand(AppPermission.ImportData);
        ValidateLayout(layout, requireExistingFile: true);

        using var workbook = new XLWorkbook(layout.TemplatePath);
        IXLWorksheet selectedSheet = SelectWorksheet(workbook, layout.SheetName);
        GridHeaders selectedHeaders = ReadHeaders(selectedSheet, layout.HeaderRow);
        if (!selectedHeaders.NationalCodeColumn.HasValue)
            throw new InvalidOperationException(S.MonthlyAttendanceNationalCodeRequired);
        if (selectedHeaders.DayColumns.Count == 0)
            throw new InvalidOperationException(S.MonthlyAttendanceDayHeadersRequired);

        List<Employee> employees = EmployeeService.GetAll();
        var employeeByNationalCode = employees
            .Where(employee => !string.IsNullOrWhiteSpace(ImportValidationService.NormalizeNationalCode(employee.NationalCode)))
            .GroupBy(employee => ImportValidationService.NormalizeNationalCode(employee.NationalCode), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var result = new MonthlyAttendanceImportResult();
        var updates = new Dictionary<(int EmployeeId, DateTime Date), DailyAttendanceUpdate>();

        // Export overflow pages are copies of the selected sheet. Read every worksheet that has
        // the required attendance headers, so a file exported to pages can be imported intact;
        // unrelated cover/notes worksheets are ignored rather than reported as broken.
        foreach (IXLWorksheet sheet in workbook.Worksheets)
        {
            GridHeaders headers = ReadHeaders(sheet, layout.HeaderRow);
            if (!headers.NationalCodeColumn.HasValue || headers.DayColumns.Count == 0) continue;

            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? layout.DataStartRow - 1;
            if (layout.DataEndRow > 0) lastRow = Math.Min(lastRow, layout.DataEndRow);

            for (int row = layout.DataStartRow; row <= lastRow; row++)
            {
                string nationalCode = ImportValidationService.NormalizeNationalCode(
                    sheet.Cell(row, headers.NationalCodeColumn.Value).GetString());
                string firstName = headers.FirstNameColumn.HasValue ? sheet.Cell(row, headers.FirstNameColumn.Value).GetString().Trim() : string.Empty;
                string lastName = headers.LastNameColumn.HasValue ? sheet.Cell(row, headers.LastNameColumn.Value).GetString().Trim() : string.Empty;
                string fullName = headers.FullNameColumn.HasValue ? sheet.Cell(row, headers.FullNameColumn.Value).GetString().Trim() : string.Empty;
                bool hasMarks = headers.DayColumns.Values.Any(column => !string.IsNullOrWhiteSpace(sheet.Cell(row, column).GetString()));
                bool hasIdentity = !string.IsNullOrWhiteSpace(nationalCode)
                    || !string.IsNullOrWhiteSpace(firstName)
                    || !string.IsNullOrWhiteSpace(lastName)
                    || !string.IsNullOrWhiteSpace(fullName);
                if (!hasIdentity && !hasMarks) continue;

                if (string.IsNullOrWhiteSpace(nationalCode))
                {
                    result.Issues.Add(new MonthlyAttendanceImportIssue(row, null,
                        S.MonthlyAttendanceNationalCodeMissing, sheet.Name));
                    continue;
                }
                if (!TryGetEmployeeByNationalCode(employeeByNationalCode, nationalCode, out Employee? employee))
                {
                    string displayName = JoinName(firstName, lastName, fullName);
                    string message = string.IsNullOrWhiteSpace(displayName)
                        ? S.LabelValue(S.NationalCode, PersianDigits.ToPersian(nationalCode)) + " — " + S.MonthlyAttendanceEmployeeNotFound
                        : $"{displayName} — {S.MonthlyAttendanceEmployeeNotFound}";
                    result.Issues.Add(new MonthlyAttendanceImportIssue(row, null, message, sheet.Name));
                    continue;
                }

                result.EmployeeRowsRead++;
                foreach (var (day, column) in headers.DayColumns)
                {
                    string source = sheet.Cell(row, column).GetString();
                    // Blank is the normal "no attendance" display state. It deliberately leaves an
                    // existing database row alone so a partial correction workbook cannot erase a
                    // month by accident; only explicit ح and د marks are upserted.
                    if (string.IsNullOrWhiteSpace(source)) continue;
                    if (day > month.DaysInMonth)
                    {
                        result.Issues.Add(new MonthlyAttendanceImportIssue(row, day,
                            S.MonthlyAttendanceInvalidMonthDay, sheet.Name));
                        continue;
                    }
                    if (!TryParseAttendanceMark(source, out string category))
                    {
                        result.Issues.Add(new MonthlyAttendanceImportIssue(row, day,
                            S.MonthlyAttendanceInvalidMark, sheet.Name));
                        continue;
                    }

                    DateTime date = ShamsiDate.ToGregorianDate(month.Year, month.Month, day);
                    updates[(employee.Id, date)] = new DailyAttendanceUpdate(employee.Id, date, category);
                }
            }
        }

        result.ImportedMarks = TimeRecordService.ReplaceDailyAttendance(updates.Values);
        return result;
    }

    private static List<(Employee Employee, int Row)> BuildSequentialTargets(IXLWorksheet sheet,
        MonthlyAttendanceExcelLayout layout, GridHeaders headers, IReadOnlyList<Employee> employees)
    {
        if (layout.DataEndRow > 0)
        {
            int capacity = layout.DataEndRow - layout.DataStartRow + 1;
            if (employees.Count > capacity)
                throw new InvalidOperationException(S.MonthlyAttendanceTemplateCapacity);
            // A fixed region already owns its non-attendance cells. In particular, do not copy
            // the first row's literal sequence number over an authored A-column 1, 2, 3, … list.
            return employees.Select((employee, index) => (employee, layout.DataStartRow + index)).ToList();
        }

        // The first configured data row is the visual prototype. Insert and copy it only when
        // rows need to grow, so a footer beneath the row moves down with the template intact.
        if (employees.Count > 1)
        {
            var serialColumns = FindMonthlySerialColumns(sheet, layout, headers);
            sheet.Row(layout.DataStartRow).InsertRowsBelow(employees.Count - 1);
            for (int row = layout.DataStartRow + 1; row < layout.DataStartRow + employees.Count; row++)
            {
                sheet.Row(layout.DataStartRow).CopyTo(sheet.Row(row));
                ApplyMonthlySerialValues(sheet, layout.DataStartRow, row, serialColumns);
            }
        }
        return employees.Select((employee, index) => (employee, layout.DataStartRow + index)).ToList();
    }

    private static List<MonthlySerialColumn> FindMonthlySerialColumns(IXLWorksheet sheet,
        MonthlyAttendanceExcelLayout layout, GridHeaders headers)
    {
        var mappedColumns = headers.DayColumns.Values.ToHashSet();
        if (headers.FirstNameColumn.HasValue) mappedColumns.Add(headers.FirstNameColumn.Value);
        if (headers.LastNameColumn.HasValue) mappedColumns.Add(headers.LastNameColumn.Value);
        if (headers.FullNameColumn.HasValue) mappedColumns.Add(headers.FullNameColumn.Value);
        if (headers.NationalCodeColumn.HasValue) mappedColumns.Add(headers.NationalCodeColumn.Value);

        int lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        int lastRow = sheet.LastRowUsed()?.RowNumber() ?? layout.DataStartRow;
        var serials = new List<MonthlySerialColumn>();
        for (int column = 1; column <= lastColumn; column++)
        {
            if (mappedColumns.Contains(column)) continue;
            IXLCell source = sheet.Cell(layout.DataStartRow, column);
            if (source.HasFormula || !TryReadNumericCell(source.GetString(), out double firstValue)) continue;

            string header = sheet.Cell(layout.HeaderRow, column).GetString();
            bool headingIndicatesSequence = IsSerialHeading(header);
            bool prefilledSequence = false;
            if (!headingIndicatesSequence && layout.DataStartRow < lastRow)
            {
                IXLCell next = sheet.Cell(layout.DataStartRow + 1, column);
                prefilledSequence = !next.HasFormula
                    && TryReadNumericCell(next.GetString(), out double nextValue)
                    && Math.Abs(nextValue - (firstValue + 1)) < 0.00001;
            }
            if (headingIndicatesSequence || prefilledSequence)
                serials.Add(new MonthlySerialColumn(column, firstValue));
        }
        return serials;
    }

    private static void ApplyMonthlySerialValues(IXLWorksheet sheet, int sourceRow, int targetRow,
        IEnumerable<MonthlySerialColumn> serialColumns)
    {
        foreach (MonthlySerialColumn serial in serialColumns)
            sheet.Cell(targetRow, serial.Column).Value = serial.FirstValue + (targetRow - sourceRow);
    }

    private static bool IsSerialHeading(string? raw)
    {
        string heading = NormalizeHeader(raw);
        return heading is "#" or "ردیف" or "شمارهردیف" or "شماره" or "row" or "no" or "number";
    }

    private static bool TryReadNumericCell(string? text, out double value)
        => double.TryParse(PersianDigits.ToLatin(text).Trim(), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out value);

    private sealed record MonthlySerialColumn(int Column, double FirstValue);

    private static Dictionary<int, int> FindExistingEmployeeRows(IXLWorksheet sheet,
        MonthlyAttendanceExcelLayout layout, GridHeaders headers, IReadOnlyDictionary<string, Employee> employeesByNationalCode,
        IReadOnlyDictionary<string, Employee> employeesByName, out int unmatchedTemplateRows)
    {
        var rows = new Dictionary<int, int>();
        unmatchedTemplateRows = 0;
        int lastRow = layout.DataEndRow > 0
            ? layout.DataEndRow
            : sheet.LastRowUsed()?.RowNumber() ?? layout.DataStartRow - 1;

        for (int row = layout.DataStartRow; row <= lastRow; row++)
        {
            Employee? employee = TryResolveEmployeeFromRow(sheet, row, headers, employeesByNationalCode, employeesByName,
                out bool hadIdentityValue);
            if (employee is null)
            {
                if (hadIdentityValue) unmatchedTemplateRows++;
                continue;
            }
            // Keep the first explicit row for a person; duplicate rows are left untouched rather
            // than writing the same attendance marks in two unintended locations.
            rows.TryAdd(employee.Id, row);
        }
        return rows;
    }

    private static Employee? TryResolveEmployeeFromRow(IXLWorksheet sheet, int row, GridHeaders headers,
        IReadOnlyDictionary<string, Employee> employeesByNationalCode, IReadOnlyDictionary<string, Employee> employeesByName,
        out bool hadIdentityValue)
    {
        hadIdentityValue = false;
        if (headers.NationalCodeColumn.HasValue)
        {
            string nationalCode = ImportValidationService.NormalizeNationalCode(
                sheet.Cell(row, headers.NationalCodeColumn.Value).GetString());
            if (!string.IsNullOrWhiteSpace(nationalCode))
            {
                hadIdentityValue = true;
                if (TryGetEmployeeByNationalCode(employeesByNationalCode, nationalCode, out Employee? employee)) return employee;
            }
        }

        string fullName = headers.FullNameColumn.HasValue
            ? sheet.Cell(row, headers.FullNameColumn.Value).GetString().Trim()
            : string.Empty;
        string firstName = headers.FirstNameColumn.HasValue
            ? sheet.Cell(row, headers.FirstNameColumn.Value).GetString().Trim()
            : string.Empty;
        string lastName = headers.LastNameColumn.HasValue
            ? sheet.Cell(row, headers.LastNameColumn.Value).GetString().Trim()
            : string.Empty;
        string name = JoinName(firstName, lastName, fullName);
        if (string.IsNullOrWhiteSpace(name)) return null;

        hadIdentityValue = true;
        return employeesByName.TryGetValue(NormalizeName(name), out Employee? matched) ? matched : null;
    }

    private static bool TryGetEmployeeByNationalCode(IReadOnlyDictionary<string, Employee> employees,
        string normalizedNationalCode, [NotNullWhen(true)] out Employee? employee)
    {
        if (employees.TryGetValue(normalizedNationalCode, out Employee? found))
        {
            employee = found;
            return true;
        }

        // Excel turns a text-looking numeric cell into a number unless its column is explicitly
        // formatted as text. Preserve a valid Iranian ten-digit code that lost leading zeroes in
        // that common situation without weakening the exact-code lookup first.
        string zeroPadded = normalizedNationalCode.Length < 10
            ? normalizedNationalCode.PadLeft(10, '0')
            : normalizedNationalCode;
        if (zeroPadded != normalizedNationalCode && employees.TryGetValue(zeroPadded, out found))
        {
            employee = found;
            return true;
        }

        employee = null;
        return false;
    }

    private static void WriteIdentityCells(IXLWorksheet sheet, int row, GridHeaders headers, Employee employee)
    {
        if (headers.FirstNameColumn.HasValue) sheet.Cell(row, headers.FirstNameColumn.Value).SetSafeText(employee.FirstName);
        if (headers.LastNameColumn.HasValue) sheet.Cell(row, headers.LastNameColumn.Value).SetSafeText(employee.LastName);
        if (headers.FullNameColumn.HasValue) sheet.Cell(row, headers.FullNameColumn.Value).SetSafeText(employee.FullName);
        if (headers.NationalCodeColumn.HasValue)
            sheet.Cell(row, headers.NationalCodeColumn.Value).SetSafeText(PersianDigits.ToPersian(employee.NationalCode));
    }

    private static Dictionary<(int EmployeeId, int Day), string> BuildMonthSymbols(IEnumerable<TimeRecord> records,
        ShamsiMonth month)
    {
        return records
            .Where(record =>
            {
                var (year, valueMonth, _) = ShamsiDate.GetParts(record.RecordDate);
                return year == month.Year && valueMonth == month.Month
                    && (IsInCompany(record.Category) || IsRemote(record.Category));
            })
            .GroupBy(record =>
            {
                var (_, _, day) = ShamsiDate.GetParts(record.RecordDate);
                return (record.EmployeeId, day);
            })
            .ToDictionary(
                group => group.Key,
                group => group.Where(record => IsInCompany(record.Category)).Sum(record => record.Days)
                    >= group.Where(record => IsRemote(record.Category)).Sum(record => record.Days)
                    && group.Any(record => IsInCompany(record.Category))
                        ? S.AttendanceInCompanyMark
                        : S.AttendanceRemoteMark);
    }

    private static GridHeaders ReadHeaders(IXLWorksheet sheet, int headerRow)
    {
        var headers = new GridHeaders();
        int lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (int column = 1; column <= lastColumn; column++)
        {
            string text = sheet.Cell(headerRow, column).GetString();
            IdentityField identity = IdentifyHeader(text);
            switch (identity)
            {
                case IdentityField.FirstName when !headers.FirstNameColumn.HasValue:
                    headers.FirstNameColumn = column;
                    continue;
                case IdentityField.LastName when !headers.LastNameColumn.HasValue:
                    headers.LastNameColumn = column;
                    continue;
                case IdentityField.FullName when !headers.FullNameColumn.HasValue:
                    headers.FullNameColumn = column;
                    continue;
                case IdentityField.NationalCode when !headers.NationalCodeColumn.HasValue:
                    headers.NationalCodeColumn = column;
                    continue;
            }

            if (TryGetDayHeader(text, out int day) && !headers.DayColumns.ContainsKey(day))
                headers.DayColumns[day] = column;
        }
        return headers;
    }

    private static IdentityField IdentifyHeader(string? raw)
    {
        string text = NormalizeHeader(raw);
        return text switch
        {
            "نام" or "firstname" => IdentityField.FirstName,
            "نامخانوادگی" or "lastname" => IdentityField.LastName,
            "نامونامخانوادگی" or "نامکارمند" or "کارمند" or "fullname" or "employeename" => IdentityField.FullName,
            "کدملی" or "nationalcode" or "employeenationalcode" => IdentityField.NationalCode,
            _ => IdentityField.None,
        };
    }

    private static bool TryGetDayHeader(string? raw, out int day)
    {
        day = 0;
        string text = PersianDigits.ToLatin(raw).Trim();
        if (text.Length == 0) return false;

        string[] dateParts = text.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (dateParts.Length == 3
            && int.TryParse(dateParts[0], out int year)
            && int.TryParse(dateParts[1], out int month)
            && int.TryParse(dateParts[2], out int dateDay)
            && year >= 1200 && month is >= 1 and <= 12 && dateDay is >= 1 and <= 31)
        {
            day = dateDay;
            return true;
        }

        string compact = text.Replace(S.Day, string.Empty, StringComparison.Ordinal)
            .Replace("day", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(" ", string.Empty)
            .Replace("_", string.Empty)
            .Replace("-", string.Empty);
        return int.TryParse(compact, out day) && day is >= 1 and <= 31;
    }

    private static bool TryParseAttendanceMark(string? raw, out string category)
    {
        string text = (raw ?? string.Empty).Trim()
            .Replace(" ", string.Empty)
            .Replace("‌", string.Empty)
            .ToLowerInvariant();
        string inCompanyMark = NormalizeAttendanceMark(S.AttendanceInCompanyMark);
        string remoteMark = NormalizeAttendanceMark(S.AttendanceRemoteMark);
        if (text == inCompanyMark || text is "ح" or "حضور" or "حضوری" or "incompany" or "present" or "h")
        {
            category = "InCompany";
            return true;
        }
        if (text == remoteMark || text is "د" or "دورکاری" or "دورکار" or "remote" or "r" or "d")
        {
            category = "Remote";
            return true;
        }
        category = string.Empty;
        return false;
    }

    private static string NormalizeAttendanceMark(string? value)
        => (value ?? string.Empty).Trim()
            .Replace(" ", string.Empty)
            .Replace("‌", string.Empty)
            .ToLowerInvariant();

    private static bool IsInCompany(string? category)
        => string.Equals(category, "InCompany", StringComparison.OrdinalIgnoreCase)
           || string.Equals(category, S.InCompany, StringComparison.Ordinal);

    private static bool IsRemote(string? category)
        => string.Equals(category, "Remote", StringComparison.OrdinalIgnoreCase)
           || string.Equals(category, S.Remote, StringComparison.Ordinal);

    private static string NormalizeHeader(string? raw)
    {
        string text = (raw ?? string.Empty).Trim();
        if (text.Length > 2 && text.StartsWith('{') && text.EndsWith('}')) text = text[1..^1].Trim();
        return text.Replace(" ", string.Empty)
            .Replace("‌", string.Empty)
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .ToLowerInvariant();
    }

    private static string NormalizeName(string? name)
        => (name ?? string.Empty).Trim()
            .Replace("‌", " ")
            .Replace("ي", "ی")
            .Replace("ك", "ک")
            .Replace(" ", string.Empty)
            .ToLowerInvariant();

    private static string JoinName(string firstName, string lastName, string fullName)
    {
        if (!string.IsNullOrWhiteSpace(fullName)) return fullName;
        return string.Join(" ", new[] { firstName, lastName }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    /// <summary>
    /// Creates the ready-to-use attendance file when an export does not need a branded,
    /// user-authored workbook. It deliberately still has all 31 day columns so a manager can
    /// retain one matrix design across both 29/30-day and 31-day Persian months.
    /// </summary>
    private static XLWorkbook CreateDefaultWorkbook(MonthlyAttendanceExcelLayout layout)
    {
        var workbook = new XLWorkbook();
        string sheetName = string.IsNullOrWhiteSpace(layout.SheetName)
            ? S.MonthlyAttendanceDefaultSheet
            : layout.SheetName;
        IXLWorksheet sheet = workbook.Worksheets.Add(sheetName);
        sheet.Cell(layout.HeaderRow, 1).SetSafeText(S.FirstName);
        sheet.Cell(layout.HeaderRow, 2).SetSafeText(S.LastName);
        sheet.Cell(layout.HeaderRow, 3).SetSafeText(S.NationalCode);
        for (int day = 1; day <= 31; day++)
            sheet.Cell(layout.HeaderRow, day + 3).SetSafeText(PersianDigits.ToPersian(day.ToString()));
        sheet.Row(layout.HeaderRow).Style.Font.Bold = true;
        return workbook;
    }

    private static IXLWorksheet SelectWorksheet(XLWorkbook workbook, string? requestedName)
    {
        if (!string.IsNullOrWhiteSpace(requestedName) && workbook.Worksheets.TryGetWorksheet(requestedName, out var selected))
            return selected;
        return workbook.Worksheets.First();
    }

    private static void EnsureExportHeaders(GridHeaders headers)
    {
        if (!headers.HasIdentityColumns)
            throw new InvalidOperationException(S.MonthlyAttendanceIdentityHeadersRequired);
        if (headers.DayColumns.Count == 0)
            throw new InvalidOperationException(S.MonthlyAttendanceDayHeadersRequired);
    }

    private static void ValidateLayout(MonthlyAttendanceExcelLayout layout, bool requireExistingFile)
    {
        ArgumentNullException.ThrowIfNull(layout);
        bool hasTemplate = !string.IsNullOrWhiteSpace(layout.TemplatePath);
        if (requireExistingFile && !hasTemplate)
            throw new InvalidOperationException(S.MonthlyAttendanceTemplateRequired);
        if (hasTemplate && (!string.Equals(Path.GetExtension(layout.TemplatePath), ".xlsx", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(layout.TemplatePath)))
            throw new InvalidOperationException(S.MonthlyAttendanceTemplateRequired);
        if (layout.HeaderRow < 1 || layout.DataStartRow < 1 || layout.DataStartRow <= layout.HeaderRow)
            throw new InvalidOperationException(S.MonthlyAttendanceInvalidRows);
        if (layout.DataEndRow > 0 && layout.DataEndRow < layout.DataStartRow)
            throw new InvalidOperationException(S.MonthlyAttendanceInvalidEndRow);
    }
}
