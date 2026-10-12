using System.Drawing;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using Xceed.Document.NET;
using Xceed.Words.NET;

namespace EmployeeManagement.Services;

/// <summary>
/// Persisted layout choices for a report template. Excel uses the row/column and sheet values;
/// Word keeps the selected template and ignores the sheet-only values while repeating the document for each
/// record.
/// </summary>
public sealed class ReportTemplateLayout
{
    public string TemplatePath { get; set; } = string.Empty;
    public string SheetName { get; set; } = string.Empty;
    public int DataStartRow { get; set; } = 2;
    /// <summary>First column that belongs to the repeating data region (one-based).</summary>
    public int DataStartColumn { get; set; } = 1;
    public int MinimumRowsPerSheet { get; set; } = 1;
    public int MaximumRowsPerSheet { get; set; } = 50;
    /// <summary>
    /// Explicit cell-to-field links created from the Excel visual editor. They supplement tokens
    /// already present in the source file, so the original template is never rewritten.
    /// </summary>
    public List<ReportTemplateFieldPlacement> FieldPlacements { get; set; } = [];

    public ReportTemplateLayout Clone() => new()
    {
        TemplatePath = TemplatePath,
        SheetName = SheetName,
        DataStartRow = DataStartRow,
        DataStartColumn = DataStartColumn,
        MinimumRowsPerSheet = MinimumRowsPerSheet,
        MaximumRowsPerSheet = MaximumRowsPerSheet,
        FieldPlacements = FieldPlacements?.Select(placement => placement.Clone()).ToList() ?? [],
    };
}

/// <summary>A graphical Excel mapping from one template cell to one report field.</summary>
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

/// <summary>One cell in the bounded Excel preview, including the most useful visual style cues.</summary>
public sealed class ExcelTemplatePreviewCell
{
    public string Text { get; init; } = string.Empty;
    public Color? BackgroundColor { get; init; }
    public Color? ForegroundColor { get; init; }
    public bool Bold { get; init; }
}

/// <summary>A bounded Excel preview with cell values, widths, row heights, and basic style information.</summary>
public sealed class ExcelTemplatePreview
{
    public List<List<ExcelTemplatePreviewCell>> Rows { get; } = [];
    public List<int> ColumnWidths { get; } = [];
    public List<int> RowHeights { get; } = [];
}

/// <summary>
/// Visual-preview and export engine for user supplied Excel/Word report templates. A data row in
/// Excel can use braces such as <c>{FullName}</c>; alternatively the row immediately above the
/// configured data start can contain field names as headers. Excel preserves the template sheet,
/// repeats its formatted data row, and copies the sheet whenever the configured maximum is met.
/// </summary>
public static class ReportTemplateService
{
    public const string EmployeesReportKey = "employees";
    public const string AttendanceReportKey = "attendance";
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

    /// <summary>Returns a Persian brace token suitable for display and insertion in a template.</summary>
    public static string DisplayToken(string field) => "{" + FriendlyFieldName(field) + "}";

    public static IReadOnlyList<string> GetExcelSheetNames(string templatePath)
    {
        using var workbook = new XLWorkbook(templatePath);
        return workbook.Worksheets.Select(sheet => sheet.Name).ToList();
    }

    /// <summary>
    /// Returns a bounded graphical Excel preview. Cell text, fills, foreground colours, boldness,
    /// widths, and heights are captured so the dialog looks recognisably like the supplied sheet
    /// rather than merely showing a detached data table.
    /// </summary>
    public static ExcelTemplatePreview ReadExcelPreview(string templatePath, string? sheetName, int maxRows = 80, int maxColumns = 48)
    {
        using var workbook = new XLWorkbook(templatePath);
        var sheet = SelectWorksheet(workbook, sheetName);
        int lastRow = Math.Min(maxRows, sheet.LastRowUsed()?.RowNumber() ?? 1);
        int lastColumn = Math.Min(maxColumns, sheet.LastColumnUsed()?.ColumnNumber() ?? 1);
        var preview = new ExcelTemplatePreview();
        for (int column = 1; column <= lastColumn; column++)
        {
            double width = sheet.Column(column).Width;
            preview.ColumnWidths.Add(Math.Clamp((int)Math.Round(width * 7D + 12D), 76, 300));
        }

        for (int row = 1; row <= lastRow; row++)
        {
            double height = sheet.Row(row).Height;
            preview.RowHeights.Add(Math.Clamp((int)Math.Round(height * 96D / 72D), FormKit.InputH - 4, 96));
            var cells = new List<ExcelTemplatePreviewCell>();
            for (int column = 1; column <= lastColumn; column++)
            {
                var cell = sheet.Cell(row, column);
                cells.Add(new ExcelTemplatePreviewCell
                {
                    Text = cell.GetFormattedString(),
                    BackgroundColor = ToDrawingColor(cell.Style.Fill.BackgroundColor),
                    ForegroundColor = ToDrawingColor(cell.Style.Font.FontColor),
                    Bold = cell.Style.Font.Bold,
                });
            }
            preview.Rows.Add(cells);
        }
        return preview;
    }

    private static Color? ToDrawingColor(XLColor color)
    {
        if (!color.HasValue) return null;
        try
        {
            Color drawingColor = color.Color;
            return drawingColor.A == 0 ? null : drawingColor;
        }
        catch (InvalidOperationException)
        {
            // Theme colours need an Office theme to resolve. The normal preview palette is a
            // safer fallback than failing to open a user-selected template.
            return null;
        }
    }

    /// <summary>
    /// Returns a readable, bounded structural preview of a Word template. Legacy .doc sources are
    /// converted through <see cref="WordTemplateSupport"/> before DocX opens them.
    /// </summary>
    public static string ReadWordPreview(string templatePath, int maxCharacters = 9000)
    {
        using var source = WordTemplateSupport.OpenTemplate(templatePath);
        using var document = DocX.Load(source.OpenXmlPath);
        var preview = new StringBuilder();
        foreach (var paragraph in document.Paragraphs)
        {
            string text = paragraph.Text?.Trim() ?? string.Empty;
            if (text.Length == 0) continue;
            preview.AppendLine(text);
            if (preview.Length >= maxCharacters) return preview.ToString()[..maxCharacters];
        }

        foreach (var table in document.Tables)
        {
            preview.AppendLine();
            preview.AppendLine("──────── جدول ────────");
            foreach (var row in table.Rows)
            {
                preview.AppendLine(string.Join("  |  ", row.Cells.Select(cell => string.Join(" ", cell.Paragraphs.Select(paragraph => paragraph.Text?.Trim() ?? string.Empty)))));
                if (preview.Length >= maxCharacters) return preview.ToString()[..maxCharacters];
            }
        }
        return preview.ToString();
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
        int maxRows = layout.MaximumRowsPerSheet;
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

        workbook.SaveAs(outputPath);
    }

    private static void FillExcelSheet(IXLWorksheet sheet, ReportTemplateLayout layout,
        IReadOnlyList<Dictionary<string, string>> records, int totalRecords)
    {
        int startRow = layout.DataStartRow;
        int startColumn = layout.DataStartColumn;
        int placementLastColumn = (layout.FieldPlacements ?? [])
            .Where(placement => placement.Row == startRow && PlacementAppliesToSheet(placement, sheet.Name, layout.SheetName))
            .Select(placement => placement.Column)
            .DefaultIfEmpty(0)
            .Max();
        int lastColumn = Math.Max(Math.Max(1, sheet.LastColumnUsed()?.ColumnNumber() ?? 1), placementLastColumn);
        var bindings = FindDataBindings(sheet, layout, startRow, startColumn, lastColumn);
        if (bindings.Count == 0)
        {
            throw new InvalidOperationException(
                "فیلد داده در قالب پیدا نشد. در ردیف شروع از توکن‌های فارسی مانند {نام و نام خانوادگی} استفاده کنید، نام فارسی فیلد را در ردیف بالا بنویسید، یا در پیش‌نمایش روی یک خانه کلیک و فیلد را قرار دهید.");
        }

        int rowsToRender = Math.Min(layout.MaximumRowsPerSheet,
            Math.Max(layout.MinimumRowsPerSheet, records.Count));
        if (rowsToRender > 1)
        {
            sheet.Row(startRow).InsertRowsBelow(rowsToRender - 1);
            for (int row = startRow + 1; row < startRow + rowsToRender; row++)
                sheet.Row(startRow).CopyTo(sheet.Row(row));
        }

        for (int index = 0; index < rowsToRender; index++)
        {
            var values = index < records.Count ? records[index] : EmptyValues();
            foreach (var binding in bindings)
                sheet.Cell(startRow + index, binding.Column).Value = binding.Render(values);
        }

        ReplaceGeneralTokens(sheet, totalRecords);
        sheet.RightToLeft = true;
    }

    /// <summary>
    /// Builds a cell-level map instead of a single field per column. This is what permits a field
    /// to be used more than once, including multiple occurrences inside the same cell text.
    /// Explicit mappings made in the graphical preview take precedence over source-file tokens.
    /// </summary>
    private static List<ExcelDataBinding> FindDataBindings(IXLWorksheet sheet, ReportTemplateLayout layout,
        int startRow, int startColumn, int lastColumn)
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
            string templateText = sheet.Cell(startRow, column).GetString();
            if (placements.TryGetValue(column, out string configuredField))
            {
                // A general field is left as a Persian brace token here and is resolved in the
                // final static-token pass. This also makes it safe to graphically place it in a
                // copied data row without pretending it belongs to a particular employee.
                bool generalField = GeneralFields.Contains(configuredField, StringComparer.OrdinalIgnoreCase);
                bindings.Add(new ExcelDataBinding(column,
                    generalField ? null : configuredField,
                    generalField ? DisplayToken(configuredField) : templateText));
                continue;
            }

            if (ContainsDataToken(templateText))
            {
                bindings.Add(new ExcelDataBinding(column, null, templateText));
                continue;
            }

            string exactField = NormalizeField(templateText);
            if (!string.IsNullOrEmpty(exactField))
                bindings.Add(new ExcelDataBinding(column, exactField, templateText));
        }
        if (bindings.Count > 0) return bindings;

        // Backward-compatible header mapping: read Persian or older English field names from the
        // header immediately above the data row, but only inside the configured start column.
        int headerRow = Math.Max(1, startRow - 1);
        for (int column = startColumn; column <= lastColumn; column++)
        {
            string field = NormalizeField(sheet.Cell(headerRow, column).GetString());
            if (!string.IsNullOrEmpty(field))
                bindings.Add(new ExcelDataBinding(column, field, sheet.Cell(startRow, column).GetString()));
        }
        return bindings;
    }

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

    private static Dictionary<string, string> GeneralTokenReplacements(int recordCount)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["CompanyName"] = AppSettings.CompanyName,
            ["Today"] = ShamsiDate.Today(),
            ["Now"] = ShamsiDate.ToShamsiDateTime(DateTime.Now),
            ["RecordCount"] = PersianDigits.ToPersian(recordCount.ToString()),
            ["EmployeeCount"] = PersianDigits.ToPersian(recordCount.ToString()),
        };
        var replacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (field, value) in values)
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
                if (cell.DataType != XLDataType.Text) continue;
                string text = cell.GetString();
                foreach (var (token, replacement) in values)
                    text = text.Replace(token, replacement, StringComparison.OrdinalIgnoreCase);
                cell.Value = text;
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
        var replacements = GeneralTokenReplacements(recordCount);
        foreach (var (field, value) in values)
        {
            replacements["{" + field + "}"] = value;
            replacements[DisplayToken(field)] = value;
        }
        foreach (var (token, value) in replacements)
        {
            // DocX replaces every occurrence of a token. Running the operation once per token
            // intentionally allows a field to occur in several paragraphs, table cells, or pages.
            document.ReplaceText(new StringReplaceTextOptions
            {
                SearchValue = token,
                NewValue = value ?? string.Empty,
            });
        }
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
            ["Type"] = record.Category == "Remote" ? S.Remote : S.InCompany,
            ["Category"] = record.Category == "Remote" ? S.Remote : S.InCompany,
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
        if (layout.MinimumRowsPerSheet < 1)
            throw new InvalidOperationException("حداقل تعداد ردیف باید حداقل یک باشد.");
        if (layout.MaximumRowsPerSheet < layout.MinimumRowsPerSheet)
            throw new InvalidOperationException("حداکثر تعداد ردیف باید از حداقل کمتر نباشد.");
    }
}
