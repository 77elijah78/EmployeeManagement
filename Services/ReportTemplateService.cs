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
/// Persisted layout choices for a report template. Excel uses all row-related values; Word keeps
/// the selected template and ignores the sheet-only values while repeating the document for each
/// record.
/// </summary>
public sealed class ReportTemplateLayout
{
    public string TemplatePath { get; set; } = string.Empty;
    public string SheetName { get; set; } = string.Empty;
    public int DataStartRow { get; set; } = 2;
    public int MinimumRowsPerSheet { get; set; } = 1;
    public int MaximumRowsPerSheet { get; set; } = 50;

    public ReportTemplateLayout Clone() => new()
    {
        TemplatePath = TemplatePath,
        SheetName = SheetName,
        DataStartRow = DataStartRow,
        MinimumRowsPerSheet = MinimumRowsPerSheet,
        MaximumRowsPerSheet = MaximumRowsPerSheet,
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
        "PassportNumber", "BirthDate", "Phone", "Email", "Department", "Position", "BankAccount",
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
    public static ExcelTemplatePreview ReadExcelPreview(string templatePath, string? sheetName, int maxRows = 45, int maxColumns = 24)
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

    /// <summary>Returns a readable, bounded structural preview of a Word template.</summary>
    public static string ReadWordPreview(string templatePath, int maxCharacters = 9000)
    {
        using var document = DocX.Load(templatePath);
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
            case ".docx":
                ExportWord(layout, outputPath, rows);
                break;
            default:
                throw new InvalidOperationException("Only .xlsx and .docx templates are supported.");
        }
    }

    public static string FriendlyFieldName(string field) => field switch
    {
        "Row" or "#" => S.RowNum,
        "EmployeeNumber" => S.EmpNumber,
        "FirstName" => S.FirstName,
        "LastName" => S.LastName,
        "FullName" => S.Employee,
        "FatherName" => S.FatherName,
        "NationalCode" => S.NationalCode,
        "PassportNumber" or "Passport" => S.Passport,
        "BirthDate" => S.BirthDate,
        "Phone" => S.Phone,
        "Email" => "ایمیل",
        "Department" or "EmployeeDepartment" => S.Department,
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
        "Employee" or "EmployeeName" => S.Employee,
        "Type" or "Category" => S.AttendanceType,
        "Date" or "RecordDate" => S.AttendanceDate,
        "Days" => S.NumberOfDays,
        "Notes" => S.AttendanceNotes,
        "OrderId" => "شماره حکم",
        "OrderTitle" => S.OrderTitle,
        "OrderType" => "نوع حکم",
        "OrderDescription" => S.OrderDescription,
        "OrderPriority" => S.OrderPriority,
        "OrderStatus" => S.Status,
        "OrderCreatedAt" => "تاریخ ایجاد حکم",
        "OrderDueDate" => S.DueDate,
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
        int lastColumn = Math.Max(1, sheet.LastColumnUsed()?.ColumnNumber() ?? 1);
        var mappedColumns = FindMappedColumns(sheet, startRow, lastColumn);
        if (mappedColumns.Count == 0)
        {
            throw new InvalidOperationException(
                "ستون داده در قالب پیدا نشد. در ردیف شروع، توکن‌هایی مانند {FullName} بگذارید یا نام فیلدها را در ردیف بالای آن وارد کنید.");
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
            foreach (var (column, field) in mappedColumns)
                sheet.Cell(startRow + index, column).Value = Lookup(values, field);
        }

        ReplaceGeneralTokens(sheet, totalRecords);
        sheet.RightToLeft = true;
    }

    /// <summary>
    /// Supports either brace tokens in the configured data row or simple column labels in the row
    /// immediately above it. Brace tokens take precedence so a design can have Persian captions
    /// and stable field mappings at the same time.
    /// </summary>
    private static Dictionary<int, string> FindMappedColumns(IXLWorksheet sheet, int startRow, int lastColumn)
    {
        var mapping = new Dictionary<int, string>();
        for (int column = 1; column <= lastColumn; column++)
        {
            string token = NormalizeField(sheet.Cell(startRow, column).GetString());
            if (!string.IsNullOrEmpty(token)) mapping[column] = token;
        }
        if (mapping.Count > 0) return mapping;

        int headerRow = Math.Max(1, startRow - 1);
        for (int column = 1; column <= lastColumn; column++)
        {
            string field = NormalizeField(sheet.Cell(headerRow, column).GetString());
            if (!string.IsNullOrEmpty(field)) mapping[column] = field;
        }
        return mapping;
    }

    private static string NormalizeField(string? value)
    {
        string raw = (value ?? string.Empty).Trim();
        if (raw.Length > 2 && raw.StartsWith('{') && raw.EndsWith('}')) raw = raw[1..^1].Trim();
        if (raw.Length == 0) return string.Empty;

        foreach (string candidate in EmployeeFields.Concat(AttendanceFields).Concat(OrderFields).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.Equals(raw, candidate, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, FriendlyFieldName(candidate), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return string.Empty;
    }

    private static void ReplaceGeneralTokens(IXLWorksheet sheet, int recordCount)
    {
        int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        int lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        if (lastRow == 0 || lastColumn == 0) return;

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["{CompanyName}"] = AppSettings.CompanyName,
            ["{Today}"] = ShamsiDate.Today(),
            ["{Now}"] = ShamsiDate.ToShamsiDateTime(DateTime.Now),
            ["{RecordCount}"] = PersianDigits.ToPersian(recordCount.ToString()),
            ["{EmployeeCount}"] = PersianDigits.ToPersian(recordCount.ToString()),
        };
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
        using var document = DocX.Load(layout.TemplatePath);
        ReplaceWordTokens(document, pages[0], rows.Count);

        for (int index = 1; index < pages.Count; index++)
        {
            using var source = DocX.Load(layout.TemplatePath);
            ReplaceWordTokens(source, pages[index], rows.Count);
            // Merge the complete document rather than appending paragraphs and tables separately:
            // that preserves their original interleaving, floating content, styles, images, and
            // header/footer structure. The section break starts each record on its own page.
            document.InsertDocument(source, append: true, useSectionBreak: true, mergingMode: MergingMode.Both);
        }
        document.SaveAs(outputPath);
    }

    private static void ReplaceWordTokens(DocX document, Dictionary<string, string> values, int recordCount)
    {
        var replacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["{CompanyName}"] = AppSettings.CompanyName,
            ["{Today}"] = ShamsiDate.Today(),
            ["{Now}"] = ShamsiDate.ToShamsiDateTime(DateTime.Now),
            ["{RecordCount}"] = PersianDigits.ToPersian(recordCount.ToString()),
            ["{EmployeeCount}"] = PersianDigits.ToPersian(recordCount.ToString()),
        };
        foreach (var (field, value) in values)
        {
            replacements["{" + field + "}"] = value;
            replacements["{" + FriendlyFieldName(field) + "}"] = value;
        }
        foreach (var (token, value) in replacements)
        {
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
        if (layout.MinimumRowsPerSheet < 1)
            throw new InvalidOperationException("حداقل تعداد ردیف باید حداقل یک باشد.");
        if (layout.MaximumRowsPerSheet < layout.MinimumRowsPerSheet)
            throw new InvalidOperationException("حداکثر تعداد ردیف باید از حداقل کمتر نباشد.");
    }
}
