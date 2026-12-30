using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ClosedXML.Excel;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using Xceed.Document.NET;
using Xceed.Words.NET;

namespace EmployeeManagement.Services;

/// <summary>
/// Persisted layout choices for a report template. Excel uses the sheet, data start, optional
/// header/placeholder mapping row, and optional data-end boundary; Word keeps the selected
/// template and ignores Excel-only values while repeating the document for each record.
/// </summary>
public sealed class ReportTemplateLayout
{
    public string TemplatePath { get; set; } = string.Empty;
    public string SheetName { get; set; } = string.Empty;
    public int DataStartRow { get; set; } = 2;
    /// <summary>First column that belongs to the repeating data region (one-based).</summary>
    public int DataStartColumn { get; set; } = 1;
    /// <summary>
    /// Optional Excel row that contains the field headers or placeholders used to identify the
    /// dynamic columns. Per-record data is always written from <see cref="DataStartRow"/>, never
    /// into this selected mapping row. Zero preserves the automatic legacy behaviour.
    /// </summary>
    public int FieldDefinitionRow { get; set; }
    /// <summary>
    /// Last row reserved for the repeating Excel data region (one-based). Zero keeps the
    /// historical expandable-row behaviour; a positive value keeps the footer beginning at the
    /// following row fixed in the user's original workbook.
    /// </summary>
    public int DataEndRow { get; set; }
    public int MinimumRowsPerSheet { get; set; } = 1;
    public int MaximumRowsPerSheet { get; set; } = 50;
    /// <summary>
    /// Legacy explicit cell-to-field links from the former Excel visual editor. They supplement
    /// tokens already present in the source file, so the original template is never rewritten.
    /// </summary>
    public List<ReportTemplateFieldPlacement> FieldPlacements { get; set; } = [];

    public ReportTemplateLayout Clone() => new()
    {
        TemplatePath = TemplatePath,
        SheetName = SheetName,
        DataStartRow = DataStartRow,
        DataStartColumn = DataStartColumn,
        FieldDefinitionRow = FieldDefinitionRow,
        DataEndRow = DataEndRow,
        MinimumRowsPerSheet = MinimumRowsPerSheet,
        MaximumRowsPerSheet = MaximumRowsPerSheet,
        FieldPlacements = FieldPlacements?.Select(placement => placement.Clone()).ToList() ?? [],
    };
}

/// <summary>A legacy Excel cell-to-field mapping retained for existing saved layouts.</summary>
public sealed class ReportTemplateFieldPlacement
{
    public string SheetName { get; set; } = string.Empty;
    public int Row { get; set; }
    public int Column { get; set; }
    /// <summary>Stable internal field key. The dialog always shows its Persian display name.</summary>
    public string Field { get; set; } = string.Empty;

    public ReportTemplateFieldPlacement Clone() => new()
    {
        SheetName = SheetName,
        Row = Row,
        Column = Column,
        Field = Field,
    };
}

/// <summary>Stores one selected template/layout per report area in the configured template folder.</summary>
public static class ReportTemplateLayoutStore
{
    private const string SettingsFileName = ".report-template-layouts.json";
    private static readonly object Sync = new();

    public static ReportTemplateLayout Load(string reportKey)
    {
        lock (Sync)
        {
            var all = ReadAll();
            return all.TryGetValue(reportKey, out var layout) ? layout.Clone() : new ReportTemplateLayout();
        }
    }

    public static void Save(string reportKey, ReportTemplateLayout layout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportKey);
        lock (Sync)
        {
            var all = ReadAll();
            all[reportKey] = layout.Clone();
            AppSettings.EnsureTemplateFolderExists();
            string json = JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json, Encoding.UTF8);
        }
    }

    private static string SettingsPath => Path.Combine(AppSettings.TemplateFolderPath, SettingsFileName);

    private static Dictionary<string, ReportTemplateLayout> ReadAll()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return new(StringComparer.OrdinalIgnoreCase);
            return JsonSerializer.Deserialize<Dictionary<string, ReportTemplateLayout>>(File.ReadAllText(SettingsPath))
                   ?? new(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            // A malformed user-edited preferences file must not make reporting unusable.
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }
}

/// <summary>
/// Export engine for user supplied Excel/Word report templates. Excel maps dynamic columns from
/// exact Persian names such as <c>نام و نام خانوادگی</c> in its data row or an optional earlier
/// header/placeholder row; older brace tokens remain readable for existing templates. Excel
/// preserves the template sheet, repeats its formatted data row, and copies the sheet when the
/// configured maximum is met.
/// </summary>
public static class ReportTemplateService
{
    public const string EmployeesReportKey = "employees";
    public const string AttendanceReportKey = "attendance";
    public const string EmployeeMonthlyAttendanceReportKey = "employee-attendance-monthly";
    public const string EmployeeAnnualAttendanceReportKey = "employee-attendance-annual";
    public const string OrdersReportKey = "orders";

    public static readonly string[] EmployeeFields =
    [
        "Row", "EmployeeNumber", "FirstName", "LastName", "FullName", "FatherName", "NationalCode",
        "PassportNumber", "BirthDate", "Address", "Phone", "Email", "Department", "Position", "BankAccount",
        "CompanyCode", "HireDate", "ExitDate", "Education", "AcademicDegree", "MilitaryServiceStatus",
        "MilitaryExemptionType", "MilitaryServiceEndDate", "Status",
    ];

    public static readonly string[] AttendanceFields =
    ["Row", "Employee", "EmployeeName", "Department", "EmployeeDepartment", "Type", "Category", "Date", "RecordDate", "Days", "Notes"];

    public static readonly string[] OrderFields =
    [
        .. EmployeeFields,
        "OrderId", "OrderTitle", "OrderType", "OrderDescription", "OrderPriority", "OrderStatus",
        "OrderCreatedAt", "OrderDueDate",
    ];

    /// <summary>Static fields that can be used anywhere in a template, rather than per data row.</summary>
    public static readonly string[] GeneralFields =
    ["CompanyName", "Today", "Now", "RecordCount", "EmployeeCount"];

    private static readonly string[] AllDataFields =
        EmployeeFields.Concat(AttendanceFields).Concat(OrderFields)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static bool IsSupportedTemplatePath(string? templatePath)
    {
        string extension = Path.GetExtension(templatePath ?? string.Empty);
        return string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase)
            || WordTemplateSupport.IsWordTemplate(templatePath);
    }

    public static bool IsExcelTemplate(string? templatePath)
        => string.Equals(Path.GetExtension(templatePath ?? string.Empty), ".xlsx", StringComparison.OrdinalIgnoreCase);

    public static string GetOutputExtension(string templatePath)
    {
        string extension = Path.GetExtension(templatePath).ToLowerInvariant();
        return extension is ".xlsx" or ".doc" or ".docx" ? extension : ".xlsx";
    }

    public static string GetOutputFilter(string templatePath)
        => GetOutputExtension(templatePath) switch
        {
            ".doc" => "Word 97-2003 (*.doc)|*.doc|Word (*.docx)|*.docx",
            ".docx" => "Word (*.docx)|*.docx",
            _ => "Excel (*.xlsx)|*.xlsx",
        };

    /// <summary>
    /// Returns the legacy Persian brace token accepted by older templates. New configuration UI
    /// copies <see cref="FriendlyFieldName"/> directly so a field name can also be used as an
    /// Excel column header without extra characters.
    /// </summary>
    public static string DisplayToken(string field) => "{" + FriendlyFieldName(field) + "}";

    /// <summary>
    /// Reads only the workbook manifest from an .xlsx package. Configuration must stay quick even
    /// for a workbook with a large used range, formulas, images, or many styled cells, so this
    /// intentionally avoids constructing a <see cref="XLWorkbook"/> until an export is requested.
    /// </summary>
    public static IReadOnlyList<string> GetExcelSheetNames(string templatePath)
    {
        if (!IsExcelTemplate(templatePath))
            throw new InvalidOperationException("فایل قالب اکسل باید پسوند .xlsx داشته باشد.");

        using var source = new FileStream(templatePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: false);
        ZipArchiveEntry? workbookEntry = archive.GetEntry("xl/workbook.xml");
        if (workbookEntry is null)
            throw new InvalidOperationException("فایل انتخاب‌شده یک قالب اکسل معتبر نیست.");

        using Stream manifest = workbookEntry.Open();
        var document = XDocument.Load(manifest, System.Xml.Linq.LoadOptions.None);
        XNamespace spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var names = document.Root?
            .Element(spreadsheet + "sheets")?
            .Elements(spreadsheet + "sheet")
            .Select(sheet => ((string?)sheet.Attribute("name"))?.Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .ToList() ?? [];

        if (names.Count == 0)
            throw new InvalidOperationException("هیچ شیتی در فایل قالب اکسل پیدا نشد.");
        return names;
    }

    public static void ExportEmployees(ReportTemplateLayout layout, string outputPath, IReadOnlyList<Employee> employees)
        => Export(layout, outputPath, employees.Select((employee, index) => EmployeeValues(employee, index + 1)).ToList());

    public static void ExportAttendance(ReportTemplateLayout layout, string outputPath, IReadOnlyList<TimeRecord> records)
        => Export(layout, outputPath, records.Select((record, index) => AttendanceValues(record, index + 1)).ToList());

    public static void ExportOrders(ReportTemplateLayout layout, string outputPath,
        IReadOnlyList<Employee> employees, Order order)
        => Export(layout, outputPath, employees.Select((employee, index) => OrderValues(employee, order, index + 1)).ToList());

    /// <summary>General report export used by all report surfaces that provide a configured template.</summary>
    public static void Export(ReportTemplateLayout layout, string outputPath, IReadOnlyList<Dictionary<string, string>> rows)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        ValidateLayout(layout);
        string extension = Path.GetExtension(layout.TemplatePath).ToLowerInvariant();
        switch (extension)
        {
            case ".xlsx":
                ExportExcel(layout, outputPath, rows);
                break;
            case ".doc":
            case ".docx":
                ExportWord(layout, outputPath, rows);
                break;
            default:
                throw new InvalidOperationException("فقط قالب‌های .xlsx، .doc و .docx پشتیبانی می‌شوند.");
        }
    }

    /// <summary>
    /// The only display names used by template configuration. Keep each selectable field distinct
    /// in Persian so a user never has to infer an English property name or choose between two
    /// identically labelled values.
    /// </summary>
    public static string FriendlyFieldName(string field) => field switch
    {
        "Row" or "#" => S.RowNum,
        "EmployeeNumber" => S.EmpNumber,
        "FirstName" => S.FirstName,
        "LastName" => S.LastName,
        "FullName" => S.FullName,
        "FatherName" => S.FatherName,
        "NationalCode" => S.NationalCode,
        "PassportNumber" or "Passport" => S.Passport,
        "BirthDate" => S.BirthDate,
        "Address" => S.Address,
        "Phone" => S.Phone,
        "Email" => S.Email,
        "Department" => S.Department,
        "EmployeeDepartment" => S.EmployeeDepartment,
        "Position" => S.Position,
        "BankAccount" => S.BankAccount,
        "CompanyCode" => S.CompanyCode,
        "HireDate" => S.HireDate,
        "ExitDate" => S.ExitDate,
        "Education" => S.Education,
        "AcademicDegree" => S.AcademicDegree,
        "MilitaryStatus" or "MilitaryServiceStatus" => S.MilitaryStatus,
        "MilitaryExemptionType" => S.MilitaryExemptionType,
        "MilitaryServiceEndDate" => S.MilitaryServiceEndDate,
        "Status" => S.Status,
        "Employee" => S.Employee,
        "EmployeeName" => S.EmployeeName,
        "Type" => S.AttendanceType,
        "Category" => S.AttendanceCategory,
        "Date" => S.AttendanceDate,
        "RecordDate" => S.RecordDate,
        "Days" => S.NumberOfDays,
        "Notes" => S.AttendanceNotes,
        "OrderId" => S.OrderNumber,
        "OrderTitle" => S.OrderTitle,
        "OrderType" => S.OrderType,
        "OrderDescription" => S.OrderDescription,
        "OrderPriority" => S.OrderPriority,
        "OrderStatus" => S.OrderStatus,
        "OrderCreatedAt" => S.OrderCreatedAt,
        "OrderDueDate" => S.DueDate,
        "CompanyName" => S.CompanyNameField,
        "Today" => S.Today,
        "Now" => S.CurrentTime,
        "RecordCount" => S.RecordCount,
        "EmployeeCount" => S.EmployeeCountField,
        _ => field,
    };

    private static void ExportExcel(ReportTemplateLayout layout, string outputPath, IReadOnlyList<Dictionary<string, string>> rows)
    {
        using var workbook = new XLWorkbook(layout.TemplatePath);
        var source = SelectWorksheet(workbook, layout.SheetName);
        int maxRows = EffectiveMaximumRows(layout);
        List<List<Dictionary<string, string>>> batches;
        if (rows.Count == 0)
        {
            // A nested collection expression has no target type inside this collection
            // initializer, so construct the empty batch explicitly.
            batches = new List<List<Dictionary<string, string>>>
            {
                new List<Dictionary<string, string>>(),
            };
        }
        else
        {
            batches = rows.Chunk(maxRows).Select(chunk => chunk.ToList()).ToList();
        }

        // Copy all sheets before modifying the source sheet. This keeps the supplied design,
        // including the data-row tokens and formatting, pristine for every following sheet.
        var outputSheets = new List<IXLWorksheet> { source };
        for (int index = 1; index < batches.Count; index++)
            outputSheets.Add(source.CopyTo(UniqueSheetName(workbook, source.Name, index + 1)));

        for (int index = 0; index < outputSheets.Count; index++)
            FillExcelSheet(outputSheets[index], layout, batches[index], rows.Count);

        // Keep the workbook's authored alignment, fonts, sizes, and number formats intact. The
        // final layout pass changes only the worksheet view direction to right-to-left.
        ExcelOutputLayout.ApplyPersianLayout(workbook);
        workbook.SaveAs(outputPath);
    }

    /// <summary>Applies an optional fixed data-region boundary to the normal per-sheet limit.</summary>
    private static int EffectiveMaximumRows(ReportTemplateLayout layout)
    {
        if (layout.DataEndRow <= 0) return layout.MaximumRowsPerSheet;
        int reservedRows = layout.DataEndRow - layout.DataStartRow + 1;
        return Math.Min(layout.MaximumRowsPerSheet, reservedRows);
    }

    private static void FillExcelSheet(IXLWorksheet sheet, ReportTemplateLayout layout,
        IReadOnlyList<Dictionary<string, string>> records, int totalRecords)
    {
        int startRow = layout.DataStartRow;
        int startColumn = layout.DataStartColumn;
        // A chosen field-definition row is only a mapping source. It can be a header row or a
        // row of placeholders above the data region, so per-record writes begin later and do not
        // overwrite those labels.
        int fieldDefinitionRow = layout.FieldDefinitionRow > 0 ? layout.FieldDefinitionRow : startRow;
        int placementLastColumn = (layout.FieldPlacements ?? [])
            .Where(placement => placement.Row == startRow && PlacementAppliesToSheet(placement, sheet.Name, layout.SheetName))
            .Select(placement => placement.Column)
            .DefaultIfEmpty(0)
            .Max();
        int lastColumn = Math.Max(Math.Max(1, sheet.LastColumnUsed()?.ColumnNumber() ?? 1), placementLastColumn);
        var bindings = FindDataBindings(sheet, layout, startRow, fieldDefinitionRow, startColumn, lastColumn);
        if (bindings.Count == 0)
        {
            throw new InvalidOperationException(
                "فیلدی در ردیف سرستون یا جای‌نگهدار قالب پیدا نشد. نام فارسی یک فیلد مانند «نام و نام خانوادگی» را در آن ردیف بنویسید.");
        }

        int rowsToRender = Math.Min(EffectiveMaximumRows(layout),
            Math.Max(layout.MinimumRowsPerSheet, records.Count));
        if (rowsToRender > 1 && layout.DataEndRow <= 0)
        {
            // An expandable design has no later rows to preserve. Clone the prototype so static
            // labels/formulas and styles continue to appear, then repair genuine numbering columns
            // rather than duplicating the prototype's literal 1. A fixed region is left entirely
            // untouched: later binding writes change values only, preserving every target cell's
            // own font, size, alignment, number format, and sequence number.
            var serialColumns = FindSerialColumns(sheet, startRow, fieldDefinitionRow, lastColumn, bindings);
            sheet.Row(startRow).InsertRowsBelow(rowsToRender - 1);
            for (int row = startRow + 1; row < startRow + rowsToRender; row++)
            {
                sheet.Row(startRow).CopyTo(sheet.Row(row));
                ApplySerialValues(sheet, startRow, row, serialColumns);
            }
        }

        for (int index = 0; index < rowsToRender; index++)
        {
            var values = index < records.Count ? records[index] : EmptyValues();
            foreach (var binding in bindings)
                sheet.Cell(startRow + index, binding.Column).SetSafeText(binding.Render(values));
        }

        ReplaceGeneralTokens(sheet, totalRecords);
        sheet.RightToLeft = true;
    }

    /// <summary>
    /// Builds a cell-level map instead of a single field per column. The optional
    /// <paramref name="fieldDefinitionRow"/> may be a header/placeholder row separate from the
    /// first output row, which lets that row remain visible in the finished workbook. Only mapped
    /// columns are written; every other cell in the data row stays as authored in the template.
    /// </summary>
    private static List<ExcelDataBinding> FindDataBindings(IXLWorksheet sheet, ReportTemplateLayout layout,
        int startRow, int fieldDefinitionRow, int startColumn, int lastColumn)
    {
        var bindings = new List<ExcelDataBinding>();
        var placements = (layout.FieldPlacements ?? [])
            .Where(placement => placement.Row == startRow
                && placement.Column >= startColumn
                && placement.Column <= lastColumn
                && PlacementAppliesToSheet(placement, sheet.Name, layout.SheetName)
                && !string.IsNullOrWhiteSpace(NormalizeKnownField(placement.Field)))
            .GroupBy(placement => placement.Column)
            .ToDictionary(group => group.Key, group => NormalizeKnownField(group.Last().Field));

        for (int column = startColumn; column <= lastColumn; column++)
        {
            // Read markers from the explicitly selected definition row, but always write values
            // to the data row. Thus a header or a placeholder row above the data region is never
            // overwritten merely because it identifies a dynamic column.
            string definitionText = sheet.Cell(fieldDefinitionRow, column).GetString();
            if (ContainsDataToken(definitionText))
            {
                bindings.Add(new ExcelDataBinding(column, null, definitionText));
                continue;
            }

            string exactField = NormalizeField(definitionText);
            if (!string.IsNullOrEmpty(exactField))
            {
                bindings.Add(new ExcelDataBinding(column, exactField, sheet.Cell(startRow, column).GetString()));
                continue;
            }

            if (placements.TryGetValue(column, out string? configuredField)
                && !string.IsNullOrWhiteSpace(configuredField))
            {
                // A general field is left as a Persian brace token here and is resolved in the
                // final static-token pass. This retains old saved mappings without making them
                // override a token the user has deliberately placed in the original workbook.
                bool generalField = GeneralFields.Contains(configuredField, StringComparer.OrdinalIgnoreCase);
                bindings.Add(new ExcelDataBinding(column,
                    generalField ? null : configuredField,
                    generalField ? DisplayToken(configuredField) : sheet.Cell(startRow, column).GetString()));
            }
        }
        if (bindings.Count > 0 || fieldDefinitionRow != startRow) return bindings;

        // Backward-compatible automatic header mapping: old layouts without a selected source
        // row still recognize Persian or English headers immediately above the data row.
        int headerRow = Math.Max(1, startRow - 1);
        for (int column = startColumn; column <= lastColumn; column++)
        {
            string field = NormalizeField(sheet.Cell(headerRow, column).GetString());
            if (!string.IsNullOrEmpty(field))
                bindings.Add(new ExcelDataBinding(column, field, sheet.Cell(startRow, column).GetString()));
        }
        return bindings;
    }

    /// <summary>
    /// Finds literal, non-formula sequence cells outside the mapped data fields. A common layout
    /// starts record data in B while column A is headed «ردیف» and begins with 1; full-row copying
    /// used to turn every generated row into 1. Formula-based counters are left alone because
    /// ClosedXML already adjusts them when it copies the prototype row.
    /// </summary>
    private static List<SerialColumn> FindSerialColumns(IXLWorksheet sheet, int startRow, int fieldDefinitionRow,
        int lastColumn, IEnumerable<ExcelDataBinding> bindings)
    {
        var mappedColumns = bindings.Select(binding => binding.Column).ToHashSet();
        int lastUsedRow = sheet.LastRowUsed()?.RowNumber() ?? startRow;
        var result = new List<SerialColumn>();
        for (int column = 1; column <= lastColumn; column++)
        {
            if (mappedColumns.Contains(column)) continue;
            IXLCell source = sheet.Cell(startRow, column);
            if (source.HasFormula || !TryReadNumber(source.GetString(), out double firstValue)) continue;

            // Legacy layouts discover field headers from the row immediately above the data row;
            // use that same row for a prefix sequence heading when no explicit definition row
            // was selected.
            int serialHeaderRow = fieldDefinitionRow == startRow ? Math.Max(1, startRow - 1) : fieldDefinitionRow;
            string header = sheet.Cell(serialHeaderRow, column).GetString();
            bool headedAsRow = IsSerialHeading(header);
            bool prefilledSequence = false;
            if (!headedAsRow && startRow < lastUsedRow)
            {
                IXLCell next = sheet.Cell(startRow + 1, column);
                prefilledSequence = !next.HasFormula
                    && TryReadNumber(next.GetString(), out double nextValue)
                    && Math.Abs(nextValue - (firstValue + 1)) < 0.00001;
            }

            if (headedAsRow || prefilledSequence)
                result.Add(new SerialColumn(column, firstValue));
        }
        return result;
    }

    private static void ApplySerialValues(IXLWorksheet sheet, int sourceRow, int targetRow,
        IEnumerable<SerialColumn> serialColumns)
    {
        foreach (SerialColumn serial in serialColumns)
            sheet.Cell(targetRow, serial.Column).Value = serial.FirstValue + (targetRow - sourceRow);
    }

    private static bool IsSerialHeading(string? raw)
    {
        string heading = (raw ?? string.Empty).Trim()
            .Replace(" ", string.Empty)
            .Replace("‌", string.Empty)
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .ToLowerInvariant();
        return heading is "#" or "ردیف" or "شمارهردیف" or "شماره" or "row" or "no" or "number";
    }

    private static bool TryReadNumber(string? text, out double value)
        => double.TryParse(PersianDigits.ToLatin(text).Trim(), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out value);

    private sealed record SerialColumn(int Column, double FirstValue);

    private static bool PlacementAppliesToSheet(ReportTemplateFieldPlacement placement, string outputSheetName,
        string configuredSheetName)
        => string.IsNullOrWhiteSpace(placement.SheetName)
            || string.Equals(placement.SheetName, outputSheetName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(placement.SheetName, configuredSheetName, StringComparison.OrdinalIgnoreCase);

    private static bool ContainsDataToken(string? text)
    {
        string source = text ?? string.Empty;
        return AllDataFields.Any(field => source.Contains("{" + field + "}", StringComparison.OrdinalIgnoreCase)
            || source.Contains(DisplayToken(field), StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeField(string? value)
    {
        string raw = (value ?? string.Empty).Trim();
        if (raw.Length > 2 && raw.StartsWith('{') && raw.EndsWith('}')) raw = raw[1..^1].Trim();
        if (raw.Length == 0) return string.Empty;

        foreach (string candidate in AllDataFields)
        {
            if (string.Equals(raw, candidate, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, FriendlyFieldName(candidate), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return string.Empty;
    }

    private static string NormalizeKnownField(string? value)
    {
        string dataField = NormalizeField(value);
        if (!string.IsNullOrEmpty(dataField)) return dataField;

        string raw = (value ?? string.Empty).Trim();
        if (raw.Length > 2 && raw.StartsWith('{') && raw.EndsWith('}')) raw = raw[1..^1].Trim();
        foreach (string candidate in GeneralFields)
        {
            if (string.Equals(raw, candidate, StringComparison.OrdinalIgnoreCase)
                || string.Equals(raw, FriendlyFieldName(candidate), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return string.Empty;
    }

    private sealed class ExcelDataBinding
    {
        public ExcelDataBinding(int column, string? explicitField, string templateText)
        {
            Column = column;
            ExplicitField = explicitField;
            TemplateText = templateText;
        }

        public int Column { get; }
        public string? ExplicitField { get; }
        public string TemplateText { get; }

        public string Render(Dictionary<string, string> values)
            => string.IsNullOrWhiteSpace(ExplicitField)
                ? ReplaceDataTokens(TemplateText, values)
                : Lookup(values, ExplicitField);
    }

    private static string ReplaceDataTokens(string templateText, Dictionary<string, string> values)
    {
        string text = templateText;
        foreach (string field in AllDataFields)
        {
            string replacement = Lookup(values, field);
            text = text.Replace("{" + field + "}", replacement, StringComparison.OrdinalIgnoreCase);
            text = text.Replace(DisplayToken(field), replacement, StringComparison.OrdinalIgnoreCase);
        }
        return text;
    }

    private static Dictionary<string, string> GeneralFieldValues(int recordCount)
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["CompanyName"] = AppSettings.CompanyName,
            ["Today"] = ShamsiDate.Today(),
            ["Now"] = ShamsiDate.ToShamsiDateTime(DateTime.Now),
            ["RecordCount"] = PersianDigits.ToPersian(recordCount.ToString()),
            ["EmployeeCount"] = PersianDigits.ToPersian(recordCount.ToString()),
        };

    private static Dictionary<string, string> GeneralTokenReplacements(int recordCount)
    {
        var replacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (field, value) in GeneralFieldValues(recordCount))
        {
            replacements["{" + field + "}"] = value;
            replacements[DisplayToken(field)] = value;
        }
        return replacements;
    }

    private static void ReplaceGeneralTokens(IXLWorksheet sheet, int recordCount)
    {
        int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        int lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        if (lastRow == 0 || lastColumn == 0) return;

        var values = GeneralTokenReplacements(recordCount);
        for (int row = 1; row <= lastRow; row++)
        {
            for (int column = 1; column <= lastColumn; column++)
            {
                var cell = sheet.Cell(row, column);
                // A formula can have a text cached result. Never replace an authored formula
                // while replacing general tokens; only literal text cells are token targets.
                if (cell.HasFormula || cell.DataType != XLDataType.Text) continue;
                string text = cell.GetString();
                foreach (var (token, replacement) in values)
                    text = text.Replace(token, replacement, StringComparison.OrdinalIgnoreCase);
                cell.SetSafeText(text);
            }
        }
    }

    private static void ExportWord(ReportTemplateLayout layout, string outputPath, IReadOnlyList<Dictionary<string, string>> rows)
    {
        // A Word template is a complete graphical document, not a sheet. Repeat the designed
        // document for every record, separated by a page break, while keeping its logos, fonts,
        // tables and general placeholders. This works for one-record letters as well as forms.
        var pages = rows.Count == 0 ? new[] { EmptyValues() } : rows;
        using var template = WordTemplateSupport.OpenTemplate(layout.TemplatePath);
        using var output = WordTemplateSupport.CreateOutput(outputPath);
        // Close DocX before invoking Word for a requested .doc result; Word must be able to open
        // the temporary Open XML output without a lingering package/file handle.
        using (var document = DocX.Load(template.OpenXmlPath))
        {
            ReplaceWordTokens(document, pages[0], rows.Count);

            for (int index = 1; index < pages.Count; index++)
            {
                using var source = DocX.Load(template.OpenXmlPath);
                ReplaceWordTokens(source, pages[index], rows.Count);
                // Merge the complete document rather than appending paragraphs and tables separately:
                // that preserves their original interleaving, floating content, styles, images, and
                // header/footer structure. The section break starts each record on its own page.
                document.InsertDocument(source, append: true, useSectionBreak: true, mergingMode: MergingMode.Both);
            }
            document.SaveAs(output.OpenXmlPath);
        }
        output.Commit();
    }

    private static void ReplaceWordTokens(DocX document, Dictionary<string, string> values, int recordCount)
    {
        // Keep brace tokens for existing templates, while new templates copy the plain Persian
        // field name. A plain label is intentionally replaced only when it is the whole paragraph
        // or table-cell paragraph, so ordinary Persian prose is never changed by accident.
        var fieldValues = GeneralFieldValues(recordCount);
        foreach (var (field, value) in values) fieldValues[field] = value;

        foreach (var (field, value) in fieldValues)
        {
            ReplaceWordText(document, "{" + field + "}", value);
            ReplaceWordText(document, DisplayToken(field), value);
            ReplaceExactPlainWordField(document, FriendlyFieldName(field), value);
        }
    }

    private static void ReplaceWordText(DocX document, string searchValue, string? newValue)
    {
        document.ReplaceText(new StringReplaceTextOptions
        {
            SearchValue = searchValue,
            NewValue = newValue ?? string.Empty,
        });
    }

    private static void ReplaceExactPlainWordField(DocX document, string fieldName, string? newValue)
    {
        if (string.IsNullOrWhiteSpace(fieldName)) return;
        document.ReplaceText(new StringReplaceTextOptions
        {
            // DocX applies this expression to each paragraph in every container. Anchoring makes
            // a plain field name safe to use without braces while preserving normal document text.
            SearchValue = "^\\s*" + Regex.Escape(fieldName) + "\\s*$",
            EscapeRegEx = false,
            RegExOptions = RegexOptions.CultureInvariant,
            NewValue = newValue ?? string.Empty,
            RemoveEmptyParagraph = false,
        });
    }

    private static Dictionary<string, string> EmployeeValues(Employee employee, int row)
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["Row"] = PersianDigits.ToPersian(row.ToString()),
            ["EmployeeNumber"] = PersianDigits.ToPersian(employee.EmployeeNumber.ToString()),
            ["FirstName"] = employee.FirstName,
            ["LastName"] = employee.LastName,
            ["FullName"] = employee.FullName,
            ["FatherName"] = employee.FatherName,
            ["NationalCode"] = PersianDigits.ToPersian(employee.NationalCode),
            ["PassportNumber"] = PersianDigits.ToPersian(employee.PassportNumber),
            ["BirthDate"] = ShamsiDate.ToShamsi(employee.BirthDate),
            ["Address"] = employee.Address,
            ["Phone"] = PersianDigits.ToPersian(employee.Phone),
            ["Email"] = employee.Email,
            ["Department"] = employee.Department,
            ["Position"] = employee.Position,
            ["BankAccount"] = PersianDigits.ToPersian(employee.BankAccount),
            ["CompanyCode"] = PersianDigits.ToPersian(employee.CompanyCode),
            ["HireDate"] = ShamsiDate.ToShamsi(employee.HireDate, ""),
            ["ExitDate"] = ShamsiDate.ToShamsi(employee.ExitDate, ""),
            ["Education"] = employee.Education,
            ["AcademicDegree"] = employee.AcademicDegree,
            ["MilitaryServiceStatus"] = employee.MilitaryServiceStatus,
            ["MilitaryExemptionType"] = employee.MilitaryExemptionType,
            ["MilitaryServiceEndDate"] = ShamsiDate.ToShamsi(employee.MilitaryServiceEndDate, ""),
            ["Status"] = employee.IsActive ? S.Active : S.Inactive,
        };

    private static Dictionary<string, string> OrderValues(Employee employee, Order order, int row)
    {
        var values = EmployeeValues(employee, row);
        values["OrderId"] = order.Id == 0 ? string.Empty : PersianDigits.ToPersian(order.Id.ToString());
        values["OrderTitle"] = order.Title;
        values["OrderType"] = order.OrderType;
        values["OrderDescription"] = order.Description;
        values["OrderPriority"] = order.Priority;
        values["OrderStatus"] = order.Status;
        values["OrderCreatedAt"] = ShamsiDate.ToShamsi(order.CreatedAt == default ? DateTime.Now : order.CreatedAt);
        values["OrderDueDate"] = ShamsiDate.ToShamsi(order.DueDate, "");
        return values;
    }

    private static Dictionary<string, string> AttendanceValues(TimeRecord record, int row)
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["Row"] = PersianDigits.ToPersian(row.ToString()),
            ["Employee"] = record.EmployeeName,
            ["EmployeeName"] = record.EmployeeName,
            ["Department"] = record.EmployeeDepartment,
            ["EmployeeDepartment"] = record.EmployeeDepartment,
            ["Type"] = TimeRecordService.IsRemoteCategory(record.Category) ? S.Remote : S.InCompany,
            ["Category"] = TimeRecordService.IsRemoteCategory(record.Category) ? S.Remote : S.InCompany,
            ["Date"] = ShamsiDate.ToShamsi(record.RecordDate),
            ["RecordDate"] = ShamsiDate.ToShamsi(record.RecordDate),
            ["Days"] = PersianDigits.ToPersian(record.Days.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)),
            ["Notes"] = record.Notes,
        };

    private static Dictionary<string, string> EmptyValues()
        => new(StringComparer.OrdinalIgnoreCase);

    private static string Lookup(Dictionary<string, string> values, string field)
        => values.TryGetValue(field, out string? value) ? value : string.Empty;

    private static IXLWorksheet SelectWorksheet(XLWorkbook workbook, string? requestedName)
    {
        if (!string.IsNullOrWhiteSpace(requestedName) && workbook.Worksheets.TryGetWorksheet(requestedName, out var selected))
            return selected;
        return workbook.Worksheets.First();
    }

    private static string UniqueSheetName(XLWorkbook workbook, string baseName, int number)
    {
        string suffix = " " + PersianDigits.ToPersian(number.ToString());
        string candidate = baseName.Length + suffix.Length <= 31
            ? baseName + suffix
            : baseName[..Math.Max(1, 31 - suffix.Length)] + suffix;
        int duplicate = 2;
        while (workbook.Worksheets.Any(sheet => string.Equals(sheet.Name, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            string duplicateSuffix = " " + PersianDigits.ToPersian(number.ToString()) + "-" + duplicate;
            candidate = baseName[..Math.Max(1, Math.Min(baseName.Length, 31 - duplicateSuffix.Length))] + duplicateSuffix;
            duplicate++;
        }
        return candidate;
    }

    private static void ValidateLayout(ReportTemplateLayout layout)
    {
        if (string.IsNullOrWhiteSpace(layout.TemplatePath) || !File.Exists(layout.TemplatePath))
            throw new FileNotFoundException("فایل قالب انتخاب نشده یا در دسترس نیست.", layout.TemplatePath);
        if (layout.DataStartRow < 1)
            throw new InvalidOperationException("ردیف شروع داده باید بزرگ‌تر از صفر باشد.");
        if (layout.DataStartColumn < 1)
            throw new InvalidOperationException("ستون شروع داده باید بزرگ‌تر از صفر باشد.");
        if (layout.FieldDefinitionRow < 0)
            throw new InvalidOperationException(S.InvalidTemplateFieldRow);
        if (layout.FieldDefinitionRow > 0 && layout.FieldDefinitionRow >= layout.DataStartRow)
            throw new InvalidOperationException(S.TemplateFieldRowBeforeData);
        if (layout.DataEndRow < 0 || (layout.DataEndRow > 0 && layout.DataEndRow < layout.DataStartRow))
            throw new InvalidOperationException(S.InvalidTemplateDataEnd);
        if (layout.MinimumRowsPerSheet < 1)
            throw new InvalidOperationException("حداقل تعداد ردیف باید حداقل یک باشد.");
        if (layout.MaximumRowsPerSheet < layout.MinimumRowsPerSheet)
            throw new InvalidOperationException("حداکثر تعداد ردیف باید از حداقل کمتر نباشد.");
        if (layout.DataEndRow > 0 && layout.MinimumRowsPerSheet > EffectiveMaximumRows(layout))
            throw new InvalidOperationException(S.DataRegionTooSmall);
    }
}
