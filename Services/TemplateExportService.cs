using EmployeeManagement.Helpers;
using ClosedXML.Excel;
using Xceed.Document.NET;
using Xceed.Words.NET;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// Template-based export engine.
///
/// ════════════════════════════════════════════════════════════
///  HOW THE WORD TEMPLATE WORKS:
///
///  1. Open the template .docx file in Microsoft Word
///  2. Design it however you want — fonts, layout, logo, etc.
///  3. Place placeholders wherever you want employee/order data:
///
///     {FullName}          → Employee full name
///     {FirstName}         → First name
///     {LastName}          → Last name
///     {FatherName}        → Father name
///     {NationalCode}      → National code
///     {PassportNumber}    → Passport number
///     {BirthDate}         → Birth date
///     {Address}           → Address
///     {Phone}             → Phone number
///     {Email}             → Email
///     {Department}        → Department name
///     {Position}          → Job position
///     {BankAccount}       → Bank account number
///     {CompanyCode}       → Company code
///     {EmployeeNumber}    → Employee number
///     {HireDate}          → Hire date (blank when not recorded)
///     {ExitDate}          → Exit date
///     {Education}         → Training / education information
///     {AcademicDegree}    → Academic degree
///     {MilitaryStatus}    → Military service status
///     {MilitaryExemptionType} → Exemption type
///     {MilitaryServiceEndDate} → Service completion date
///     {Salary}            → Salary
///     {Status}            → Active/Inactive
///
///     {OrderId}           → Order ID
///     {OrderTitle}        → Order title
///     {OrderType}         → Order type
///     {OrderDescription}  → Order description
///     {OrderPriority}     → Priority
///     {OrderStatus}       → Status
///     {OrderCreatedAt}    → Created date
///     {OrderDueDate}      → Due date
///
///     {CompanyName}       → Company name from settings
///     {Today}             → Today's date
///     {Now}               → Current date and time
///
///  4. Save the template
///  5. In the app, select the template file and export
///  6. The app replaces all {placeholders} with real data
///
/// ════════════════════════════════════════════════════════════
///  HOW THE EXCEL TEMPLATE WORKS:
///
///  1. Open the template .xlsx in Excel
///  2. Design the header row (row 1) — fonts, colors, column widths
///  3. The column headers in row 1 must match field names:
///     FullName, FirstName, LastName, FatherName, NationalCode,
///     PassportNumber, BirthDate, Address, Phone, Email,
///     Department, Position, BankAccount, CompanyCode,
///     EmployeeNumber, HireDate, ExitDate, Salary, Status
///  4. The app reads the headers and fills data starting from row 2
///  5. Your formatting (colors, fonts, column widths) is preserved
///
/// ════════════════════════════════════════════════════════════
/// </summary>
public static class TemplateExportService
{
    // ════════════════════════════════════════════════════════════
    //  WORD TEMPLATE → fill placeholders for a single employee
    // ════════════════════════════════════════════════════════════
    public static void ExportWordFromTemplate(string templatePath, string outputPath,
        Employee employee, Order? order = null)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var template = WordTemplateSupport.OpenTemplate(templatePath);
        using var output = WordTemplateSupport.CreateOutput(outputPath);
        using (var doc = DocX.Load(template.OpenXmlPath))
        {
            // Employee placeholders
            var replacements = new Dictionary<string, string>
            {
                ["{FullName}"]        = employee.FullName,
                ["{FirstName}"]       = employee.FirstName,
                ["{LastName}"]        = employee.LastName,
                ["{FatherName}"]      = employee.FatherName,
                ["{NationalCode}"]    = employee.NationalCode,
                ["{PassportNumber}"]  = employee.PassportNumber,
                ["{BirthDate}"]       = employee.BirthDate.ToString("yyyy-MM-dd"),
                ["{Address}"]         = employee.Address,
                ["{Phone}"]           = employee.Phone,
                ["{Email}"]           = employee.Email,
                ["{Department}"]      = employee.Department,
                ["{Position}"]        = employee.Position,
                ["{BankAccount}"]     = employee.BankAccount,
                ["{CompanyCode}"]     = employee.CompanyCode,
                ["{EmployeeNumber}"]  = employee.EmployeeNumber.ToString(),
                ["{HireDate}"]        = ShamsiDate.ToShamsi(employee.HireDate, ""),
                ["{ExitDate}"]        = ShamsiDate.ToShamsi(employee.ExitDate, ""),
                ["{Education}"]       = employee.Education,
                ["{AcademicDegree}"]  = employee.AcademicDegree,
                ["{MilitaryStatus}"]  = employee.MilitaryServiceStatus,
                ["{MilitaryExemptionType}"] = employee.MilitaryExemptionType,
                ["{MilitaryServiceEndDate}"] = ShamsiDate.ToShamsi(employee.MilitaryServiceEndDate, ""),
                ["{Status}"]          = employee.StatusText,
            };

            // Order placeholders (if provided)
            if (order != null)
            {
                replacements["{OrderId}"]          = order.Id.ToString("D5");
                replacements["{OrderTitle}"]       = order.Title;
                replacements["{OrderType}"]        = order.OrderType;
                replacements["{OrderDescription}"] = order.Description;
                replacements["{OrderPriority}"]    = order.Priority;
                replacements["{OrderStatus}"]      = order.Status;
                replacements["{OrderCreatedAt}"]   = order.CreatedAt.ToString("yyyy-MM-dd");
                replacements["{OrderDueDate}"]     = order.DueDate?.ToString("yyyy-MM-dd") ?? "—";
            }

            // General placeholders
            replacements["{CompanyName}"] = AppSettings.CompanyName;
            replacements["{Today}"]       = DateTime.Now.ToString("yyyy-MM-dd");
            replacements["{Now}"]         = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            AddPersianTokenAliases(replacements);

            // Replace all occurrences of every token, including repeated Persian display tokens.
            foreach (var (placeholder, value) in replacements)
            {
                doc.ReplaceText(new StringReplaceTextOptions
                {
                    SearchValue = placeholder,
                    NewValue = value ?? "",
                });
            }

            doc.SaveAs(output.OpenXmlPath);
        }
        output.Commit();
    }

    // ════════════════════════════════════════════════════════════
    //  WORD TEMPLATE → multiple employees in ONE document
    //  For each employee, the template is duplicated as a new section.
    //  All placeholders are replaced per employee.
    // ════════════════════════════════════════════════════════════
    public static void ExportWordMultiEmployee(string templatePath, string outputPath,
        List<Employee> employees, Order? order = null)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        // For multi-employee: create one doc per employee, then merge.
        // The source wrapper safely converts a genuine legacy .doc before DocX loads it.
        using var template = WordTemplateSupport.OpenTemplate(templatePath);
        using var output = WordTemplateSupport.CreateOutput(outputPath);
        using (var doc = DocX.Load(template.OpenXmlPath))
        {
            // Replace placeholders for the FIRST employee
            ReplaceAllPlaceholders(doc, employees[0], order);

            // For each additional employee: insert page break + duplicate content
            for (int i = 1; i < employees.Count; i++)
            {
                // Load a fresh copy of the prepared Open XML template.
                using var tempDoc = DocX.Load(template.OpenXmlPath);
                ReplaceAllPlaceholders(tempDoc, employees[i], order);

                // Add page break and append
                doc.InsertParagraph().InsertPageBreakAfterSelf();
                foreach (var para in tempDoc.Paragraphs)
                    doc.InsertParagraph(para);
                foreach (var table in tempDoc.Tables)
                    doc.InsertTable(table);
            }

            doc.SaveAs(output.OpenXmlPath);
        }
        output.Commit();
    }

    // ════════════════════════════════════════════════════════════
    //  WORD TEMPLATE → ALL employees on ONE page (table-based)
    //
    //  HOW TO CREATE THE TEMPLATE:
    //  1. Create a Word document
    //  2. Add any header/title you want
    //  3. Add a TABLE with placeholders in the LAST ROW:
    //     | {#} | {FirstName} | {LastName} | {NationalCode} | ...
    //  4. The app duplicates that row for each employee
    //
    //  Put {CompanyName}, {Today}, {EmployeeCount} outside the table.
    // ════════════════════════════════════════════════════════════
    /// <summary>
    /// Export employees to a single Word doc with table pagination.
    /// When table exceeds ~30 rows, inserts page break and repeats 
    /// the full template (header + table) for the next batch.
    /// Set rowsPerPage to control how many employees per page (default 30).
    /// </summary>
    public static void ExportWordTableTemplate(string templatePath, string outputPath,
        List<Employee> employees, Order? order = null, int rowsPerPage = 30)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var template = WordTemplateSupport.OpenTemplate(templatePath);
        using var output = WordTemplateSupport.CreateOutput(outputPath);
        using (var doc = DocX.Load(template.OpenXmlPath))
        {
            // Replace general placeholders in both the newer Persian notation and old templates.
            void ReplaceGeneral(DocX d)
            {
                var replacements = new Dictionary<string, string>
                {
                    ["{CompanyName}"] = AppSettings.CompanyName,
                    ["{Today}"] = ShamsiDate.Today(),
                    ["{Now}"] = ShamsiDate.ToShamsiDateTime(DateTime.Now),
                    ["{EmployeeCount}"] = PersianDigits.ToPersian(employees.Count.ToString()),
                };
                if (order != null)
                {
                    replacements["{OrderTitle}"] = order.Title ?? "";
                    replacements["{OrderDescription}"] = order.Description ?? "";
                    replacements["{OrderPriority}"] = order.Priority ?? "";
                    replacements["{OrderDueDate}"] = order.DueDate.HasValue ? ShamsiDate.ToShamsi(order.DueDate.Value) : "";
                }
                AddPersianTokenAliases(replacements);
                foreach (var (token, value) in replacements)
                    d.ReplaceText(new StringReplaceTextOptions { SearchValue = token, NewValue = value });
            }

            ReplaceGeneral(doc);

            if (doc.Tables.Count > 0)
            {
                var table = doc.Tables[0];

                // Find placeholder row
                int placeholderRowIdx = -1;
                for (int ri = 0; ri < table.RowCount; ri++)
                {
                    foreach (var cell in table.Rows[ri].Cells)
                    {
                        if (cell.Paragraphs[0].Text.Trim() is { } txt && txt.StartsWith("{") && txt.EndsWith("}"))
                        { placeholderRowIdx = ri; break; }
                    }
                    if (placeholderRowIdx >= 0) break;
                }

                if (placeholderRowIdx >= 0)
                {
                    // Read placeholders
                    var cellPlaceholders = new List<string>();
                    for (int c = 0; c < table.Rows[placeholderRowIdx].Cells.Count; c++)
                        cellPlaceholders.Add(table.Rows[placeholderRowIdx].Cells[c].Paragraphs[0].Text.Trim());

                    // Read header rows (rows 0 to placeholderRowIdx-1) text for repeating on new pages
                    var headerTexts = new List<List<string>>();
                    for (int ri = 0; ri < placeholderRowIdx; ri++)
                    {
                        var rowTexts = new List<string>();
                        for (int c = 0; c < table.Rows[ri].Cells.Count; c++)
                            rowTexts.Add(table.Rows[ri].Cells[c].Paragraphs[0].Text);
                        headerTexts.Add(rowTexts);
                    }

                    // Remove placeholder row
                    table.RemoveRow(placeholderRowIdx);

                    // Split employees into pages
                    int totalPages = (int)Math.Ceiling(employees.Count / (double)rowsPerPage);

                    // Page 1: fill the existing table
                    int start = 0;
                    int count = Math.Min(rowsPerPage, employees.Count);
                    for (int i = 0; i < count; i++)
                    {
                        var newRow = table.InsertRow(placeholderRowIdx + i);
                        for (int c = 0; c < cellPlaceholders.Count && c < newRow.Cells.Count; c++)
                            newRow.Cells[c].Paragraphs[0].Append(ReplaceHolder(cellPlaceholders[c], employees[start + i], start + i + 1));
                    }

                    // Pages 2+: page break + new table
                    for (int page = 1; page < totalPages; page++)
                    {
                        start = page * rowsPerPage;
                        count = Math.Min(rowsPerPage, employees.Count - start);

                        // Page break
                        doc.InsertParagraph().InsertPageBreakAfterSelf();

                        // Load fresh template for header content.
                        using var tempDoc = DocX.Load(template.OpenXmlPath);
                        ReplaceGeneral(tempDoc);

                        // Copy all paragraphs before the table (title, header text)
                        foreach (var para in tempDoc.Paragraphs)
                        {
                            if (para.Text.Contains("{")) continue; // skip unreplaced placeholders
                            var p = doc.InsertParagraph(para);
                        }

                        // Create new table with headers + data
                        var newTable = doc.AddTable(headerTexts.Count + count, cellPlaceholders.Count);

                        // Fill header rows
                        for (int ri = 0; ri < headerTexts.Count; ri++)
                            for (int c = 0; c < headerTexts[ri].Count && c < newTable.Rows[ri].Cells.Count; c++)
                                newTable.Rows[ri].Cells[c].Paragraphs[0].Append(headerTexts[ri][c]).Bold();

                        // Fill data rows
                        for (int i = 0; i < count; i++)
                        {
                            int dataRowIdx = headerTexts.Count + i;
                            for (int c = 0; c < cellPlaceholders.Count && c < newTable.Rows[dataRowIdx].Cells.Count; c++)
                                newTable.Rows[dataRowIdx].Cells[c].Paragraphs[0].Append(ReplaceHolder(cellPlaceholders[c], employees[start + i], start + i + 1));
                        }

                        doc.InsertTable(newTable);
                    }
                }
            }

            doc.SaveAs(output.OpenXmlPath);
        }
        output.Commit();
    }

    /// <summary>
    /// Replaces every field occurrence in a table cell, not merely a cell that contains one
    /// token. This keeps legacy table templates aligned with the configured export engine.
    /// </summary>
    private static string ReplaceHolder(string templateText, Employee emp, int n)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Row"] = PersianDigits.ToPersian(n.ToString()),
            ["EmployeeNumber"] = PersianDigits.ToPersian(emp.EmployeeNumber.ToString()),
            ["FirstName"] = emp.FirstName,
            ["LastName"] = emp.LastName,
            ["FullName"] = emp.FullName,
            ["FatherName"] = emp.FatherName,
            ["NationalCode"] = PersianDigits.ToPersian(emp.NationalCode),
            ["PassportNumber"] = PersianDigits.ToPersian(emp.PassportNumber),
            ["BirthDate"] = ShamsiDate.ToShamsi(emp.BirthDate),
            ["Address"] = emp.Address,
            ["Phone"] = PersianDigits.ToPersian(emp.Phone),
            ["Email"] = emp.Email,
            ["Department"] = emp.Department,
            ["Position"] = emp.Position,
            ["BankAccount"] = PersianDigits.ToPersian(emp.BankAccount),
            ["CompanyCode"] = PersianDigits.ToPersian(emp.CompanyCode),
            ["HireDate"] = ShamsiDate.ToShamsi(emp.HireDate, ""),
            ["ExitDate"] = ShamsiDate.ToShamsi(emp.ExitDate, ""),
            ["Education"] = emp.Education,
            ["AcademicDegree"] = emp.AcademicDegree,
            ["MilitaryServiceStatus"] = emp.MilitaryServiceStatus,
            ["MilitaryExemptionType"] = emp.MilitaryExemptionType,
            ["MilitaryServiceEndDate"] = ShamsiDate.ToShamsi(emp.MilitaryServiceEndDate, ""),
            ["Status"] = emp.StatusText,
        };
        string result = templateText;
        foreach (var (field, value) in values)
        {
            result = result.Replace("{" + field + "}", value ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            result = result.Replace(ReportTemplateService.DisplayToken(field), value ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        // Retain the two former aliases accepted by existing templates.
        result = result.Replace("{#}", values["Row"], StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{MilitaryStatus}", values["MilitaryServiceStatus"], StringComparison.OrdinalIgnoreCase);
        return result;
    }

    /// <summary>Adds Persian display-token aliases while retaining older technical tokens.</summary>
    private static void AddPersianTokenAliases(Dictionary<string, string> replacements)
    {
        foreach (var (token, value) in replacements.ToArray())
        {
            string field = NormalizeTemplateField(token);
            if (!string.IsNullOrEmpty(field))
                replacements[ReportTemplateService.DisplayToken(field)] = value;
        }
    }

    private static void ReplaceAllPlaceholders(DocX doc, Employee emp, Order? order)
    {
        var r = new Dictionary<string, string>
        {
            ["{FullName}"] = emp.FullName, ["{FirstName}"] = emp.FirstName, ["{LastName}"] = emp.LastName,
            ["{FatherName}"] = emp.FatherName, ["{NationalCode}"] = emp.NationalCode,
            ["{PassportNumber}"] = emp.PassportNumber, ["{BirthDate}"] = emp.BirthDate.ToString("yyyy-MM-dd"),
            ["{Address}"] = emp.Address, ["{Phone}"] = emp.Phone, ["{Email}"] = emp.Email,
            ["{Department}"] = emp.Department, ["{Position}"] = emp.Position,
            ["{BankAccount}"] = emp.BankAccount, ["{CompanyCode}"] = emp.CompanyCode,
            ["{EmployeeNumber}"] = emp.EmployeeNumber.ToString(),
            ["{HireDate}"] = ShamsiDate.ToShamsi(emp.HireDate, ""),
            ["{ExitDate}"] = ShamsiDate.ToShamsi(emp.ExitDate, ""),
            ["{Education}"] = emp.Education,
            ["{AcademicDegree}"] = emp.AcademicDegree,
            ["{MilitaryStatus}"] = emp.MilitaryServiceStatus,
            ["{MilitaryExemptionType}"] = emp.MilitaryExemptionType,
            ["{MilitaryServiceEndDate}"] = ShamsiDate.ToShamsi(emp.MilitaryServiceEndDate, ""),
            ["{CompanyName}"] = AppSettings.CompanyName,
            ["{Today}"] = DateTime.Now.ToString("yyyy-MM-dd"),
            ["{Now}"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            ["{EmployeeCount}"] = "1",
        };
        if (order != null)
        {
            r["{OrderId}"] = order.Id.ToString("D5"); r["{OrderTitle}"] = order.Title;
            r["{OrderType}"] = order.OrderType; r["{OrderDescription}"] = order.Description;
            r["{OrderPriority}"] = order.Priority; r["{OrderStatus}"] = order.Status;
            r["{OrderCreatedAt}"] = order.CreatedAt.ToString("yyyy-MM-dd");
            r["{OrderDueDate}"] = order.DueDate?.ToString("yyyy-MM-dd") ?? "";
        }
        AddPersianTokenAliases(r);
        foreach (var (k, v) in r)
            doc.ReplaceText(new StringReplaceTextOptions { SearchValue = k, NewValue = v ?? "" });
    }

    // ════════════════════════════════════════════════════════════
    //  EXCEL TEMPLATE → read headers, fill employee data rows
    // ════════════════════════════════════════════════════════════
    /// <summary>
    /// Fill employee data into an Excel template.
    /// startRow = the row where data starts (default 0 = auto-detect from header + 1).
    /// headerRow = which row has the column headers (default 1).
    /// </summary>
    public static void ExportExcelFromTemplate(string templatePath, string outputPath,
        List<Employee> employees, int headerRow = 1, int startRow = 0)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var wb = new XLWorkbook(templatePath);
        var ws = wb.Worksheets.First();

        // Read column headers from the specified header row
        var columnMap = new Dictionary<int, string>();
        int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (int c = 1; c <= lastCol; c++)
        {
            var header = ws.Cell(headerRow, c).GetString().Trim();
            if (!string.IsNullOrEmpty(header))
                columnMap[c] = header;
        }

        // Fill data starting from startRow (or headerRow + 1 if not set)
        int dataStart = startRow > 0 ? startRow : headerRow + 1;
        for (int r = 0; r < employees.Count; r++)
        {
            var emp = employees[r];
            int row = dataStart + r;
            foreach (var (col, header) in columnMap)
            {
                ws.Cell(row, col).SetSafeText(GetFieldValue(emp, header));
            }
        }

        ExcelOutputLayout.ApplyPersianLayout(wb);
        wb.SaveAs(outputPath);
    }

    // ════════════════════════════════════════════════════════════
    //  EXCEL TEMPLATE → fill time log data rows
    // ════════════════════════════════════════════════════════════
    /// <summary>
    /// Fill time records into an Excel template.
    /// startRow = the row number where data starts (e.g., 5 means row 5).
    /// If startRow is 0, it auto-detects from header row + 1.
    /// </summary>
    public static void ExportTimeRecordsFromTemplate(string templatePath, string outputPath,
        List<TimeRecord> records, int startRow = 0)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var wb = new XLWorkbook(templatePath);
        var ws = wb.Worksheets.First();

        var columnMap = new Dictionary<int, string>();
        int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (int c = 1; c <= lastCol; c++)
        {
            var header = ws.Cell(1, c).GetString().Trim();
            if (!string.IsNullOrEmpty(header))
                columnMap[c] = header;
        }

        // If startRow not set, auto-detect = header row + 1
        int dataStart = startRow > 0 ? startRow : 2;

        for (int r = 0; r < records.Count; r++)
        {
            var rec = records[r];
            int row = dataStart + r;
            foreach (var (col, header) in columnMap)
            {
                string field = NormalizeTemplateField(header);
                ws.Cell(row, col).SetSafeText(field switch
                {
                    "Employee" or "EmployeeName" => rec.EmployeeName,
                    "Department" or "EmployeeDepartment" => rec.EmployeeDepartment,
                    "Category" or "Type" => rec.Category,
                    "Date" or "RecordDate" => rec.RecordDate.ToString("yyyy-MM-dd"),
                    "Days" => rec.Days.ToString("N1"),
                    "Notes" => rec.Notes,
                    _ => "",
                });
            }
        }

        // Add totals after data
        int totalRow = dataStart + records.Count + 1;
        var remoteDays = records.Where(r => TimeRecordService.IsRemoteCategory(r.Category)).Sum(r => r.Days);
        var inCompanyDays = records.Where(r => TimeRecordService.IsInCompanyCategory(r.Category)).Sum(r => r.Days);
        ws.Cell(totalRow, 1).SetSafeText("Remote Days:"); ws.Cell(totalRow, 1).Style.Font.Bold = true;
        ws.Cell(totalRow, 2).Value = remoteDays;
        totalRow++;
        ws.Cell(totalRow, 1).SetSafeText("In-Company Days:"); ws.Cell(totalRow, 1).Style.Font.Bold = true;
        ws.Cell(totalRow, 2).Value = inCompanyDays;
        totalRow++;
        ws.Cell(totalRow, 1).SetSafeText("TOTAL:"); ws.Cell(totalRow, 1).Style.Font.Bold = true;
        ws.Cell(totalRow, 2).Value = remoteDays + inCompanyDays; ws.Cell(totalRow, 2).Style.Font.Bold = true;

        ExcelOutputLayout.ApplyPersianLayout(wb);
        wb.SaveAs(outputPath);
    }

    // ════════════════════════════════════════════════════════════
    //  Generate default templates the user can customise
    // ════════════════════════════════════════════════════════════
    public static void GenerateWordTemplate(string outputPath)
    {
        using var doc = DocX.Create(outputPath);
        string Token(string field) => ReportTemplateService.DisplayToken(field);

        // Title
        var title = doc.InsertParagraph(Token("CompanyName"));
        title.FontSize(20).Bold().Color(System.Drawing.Color.FromArgb(55, 120, 220));
        title.Alignment = Alignment.center;

        doc.InsertParagraph("حکم پرسنلی").FontSize(14).Bold().SpacingAfter(10)
            .Alignment = Alignment.center;

        doc.InsertParagraph($"{S.AttendanceDate}: {Token("Today")}          {S.OrderNumber}: {Token("OrderId")}")
            .FontSize(10).SpacingAfter(20);

        // Employee info table
        doc.InsertParagraph("اطلاعات کارمند").FontSize(11).Bold()
            .Color(System.Drawing.Color.FromArgb(55, 120, 220)).SpacingAfter(6);

        var table = doc.AddTable(8, 4);
        table.Design = TableDesign.LightGridAccent1;

        void SetCell(int r, int c, string text, bool bold = false)
        {
            var p = table.Rows[r].Cells[c].Paragraphs[0].Append(text).FontSize(9);
            if (bold) p.Bold();
        }

        SetCell(0, 0, S.FullName, true);                SetCell(0, 1, Token("FullName"));
        SetCell(0, 2, S.EmpNumber, true);               SetCell(0, 3, Token("EmployeeNumber"));
        SetCell(1, 0, S.FatherName, true);              SetCell(1, 1, Token("FatherName"));
        SetCell(1, 2, S.NationalCode, true);            SetCell(1, 3, Token("NationalCode"));
        SetCell(2, 0, S.Department, true);              SetCell(2, 1, Token("Department"));
        SetCell(2, 2, S.Position, true);                SetCell(2, 3, Token("Position"));
        SetCell(3, 0, S.Phone, true);                   SetCell(3, 1, Token("Phone"));
        SetCell(3, 2, S.CompanyCode, true);             SetCell(3, 3, Token("CompanyCode"));
        SetCell(4, 0, S.Passport, true);                SetCell(4, 1, Token("PassportNumber"));
        SetCell(4, 2, S.BankAccount, true);             SetCell(4, 3, Token("BankAccount"));
        SetCell(5, 0, S.HireDate, true);                SetCell(5, 1, Token("HireDate"));
        SetCell(5, 2, S.Education, true);               SetCell(5, 3, Token("Education"));
        SetCell(6, 0, S.AcademicDegree, true);          SetCell(6, 1, Token("AcademicDegree"));
        SetCell(6, 2, S.MilitaryStatus, true);          SetCell(6, 3, Token("MilitaryServiceStatus"));
        SetCell(7, 0, S.MilitaryExemptionType, true);   SetCell(7, 1, Token("MilitaryExemptionType"));
        SetCell(7, 2, S.MilitaryServiceEndDate, true);  SetCell(7, 3, Token("MilitaryServiceEndDate"));

        doc.InsertTable(table);

        // Order details
        doc.InsertParagraph("").SpacingAfter(12);
        doc.InsertParagraph("جزئیات حکم").FontSize(11).Bold()
            .Color(System.Drawing.Color.FromArgb(55, 120, 220)).SpacingAfter(6);

        doc.InsertParagraph($"{S.OrderTitle}: {Token("OrderTitle")}").FontSize(10).Bold();
        doc.InsertParagraph($"{S.OrderType}: {Token("OrderType")}     {S.OrderPriority}: {Token("OrderPriority")}     {S.DueDate}: {Token("OrderDueDate")}").FontSize(9);
        doc.InsertParagraph("").SpacingAfter(6);
        doc.InsertParagraph($"{S.OrderDescription}:").FontSize(9).Bold();
        doc.InsertParagraph(Token("OrderDescription")).FontSize(9).SpacingAfter(20);

        // Signatures
        doc.InsertParagraph("").SpacingAfter(40);

        var sigTable = doc.AddTable(2, 2);
        SetCell2(sigTable, 0, 0, "____________________________");
        SetCell2(sigTable, 0, 1, "____________________________");
        SetCell2(sigTable, 1, 0, "امضای مدیر");
        SetCell2(sigTable, 1, 1, "امضای کارمند");
        doc.InsertTable(sigTable);

        doc.Save();

        static void SetCell2(Table t, int r, int c, string text)
        {
            t.Rows[r].Cells[c].Paragraphs[0].Append(text).FontSize(9);
            t.Rows[r].Cells[c].Paragraphs[0].Alignment = Alignment.center;
        }
    }

    public static void GenerateExcelTemplate(string outputPath, string[] headers)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Data");
        ws.RightToLeft = true; // RTL sheet

        for (int i = 0; i < headers.Length; i++)
        {
            // Map English field names to Persian labels
            var label = MapFieldToPersian(headers[i]);
            ws.Cell(1, i + 1).SetSafeText(label);
            ws.Cell(1, i + 1).Style.Font.Bold = true;
            ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
            ws.Cell(1, i + 1).Style.Font.FontColor = XLColor.White;
            ws.Cell(1, i + 1).Style.Font.FontSize = 11;
            ws.Cell(1, i + 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        ws.Row(1).Height = 30;
        ws.Columns().AdjustToContents();
        foreach (var col in ws.Columns()) if (col.Width < 15) col.Width = 15;
        ExcelOutputLayout.ApplyPersianLayout(wb);
        wb.SaveAs(outputPath);
    }

    /// <summary>Maps a stable field key to its centrally managed Persian display name.</summary>
    private static string MapFieldToPersian(string field)
    {
        string normalized = NormalizeTemplateField(field);
        return string.IsNullOrEmpty(normalized) ? field : ReportTemplateService.FriendlyFieldName(normalized);
    }

    private static string NormalizeTemplateField(string? field)
    {
        string raw = (field ?? string.Empty).Trim();
        if (raw.Length > 2 && raw.StartsWith('{') && raw.EndsWith('}')) raw = raw[1..^1].Trim();
        if (raw == "#") return "Row";
        if (string.Equals(raw, "Emp#", StringComparison.OrdinalIgnoreCase)) return "EmployeeNumber";
        if (string.Equals(raw, "MilitaryStatus", StringComparison.OrdinalIgnoreCase)) return "MilitaryServiceStatus";
        foreach (string candidate in ReportTemplateService.EmployeeFields
            .Concat(ReportTemplateService.AttendanceFields)
            .Concat(ReportTemplateService.OrderFields)
            .Concat(ReportTemplateService.GeneralFields)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.Equals(raw, candidate, StringComparison.OrdinalIgnoreCase)
                || string.Equals(raw, ReportTemplateService.FriendlyFieldName(candidate), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return string.Empty;
    }

    // ── Field mapper ────────────────────────────────────────────
    private static string GetFieldValue(Employee emp, string field)
    {
        string normalized = NormalizeTemplateField(field);
        return (string.IsNullOrEmpty(normalized) ? field : normalized) switch
        {
        "Row" or "EmployeeNumber" or "#" or "Emp#" => emp.EmployeeNumber.ToString(),
        "FirstName" => emp.FirstName, "LastName" => emp.LastName, "FullName" => emp.FullName,
        "FatherName" => emp.FatherName, "NationalCode" => emp.NationalCode,
        "PassportNumber" or "Passport" => emp.PassportNumber,
        "BirthDate" => emp.BirthDate.ToString("yyyy-MM-dd"),
        "Address" => emp.Address, "Phone" => emp.Phone, "Email" => emp.Email,
        "Department" => emp.Department, "Position" => emp.Position,
        "BankAccount" => emp.BankAccount, "CompanyCode" => emp.CompanyCode,
        "HireDate" => ShamsiDate.ToShamsi(emp.HireDate, ""),
        "ExitDate" => ShamsiDate.ToShamsi(emp.ExitDate, ""),
        "Education" => emp.Education, "AcademicDegree" => emp.AcademicDegree,
        "MilitaryStatus" or "MilitaryServiceStatus" => emp.MilitaryServiceStatus,
        "MilitaryExemptionType" => emp.MilitaryExemptionType,
        "MilitaryServiceEndDate" => ShamsiDate.ToShamsi(emp.MilitaryServiceEndDate, ""),
        "Status" => emp.StatusText,
        _ => "",
        };
    }

    // ════════════════════════════════════════════════════════════
    //  EXCEL PLACEHOLDER-BASED IMPORT
    //
    //  The generated template has Persian display tokens such as {نام},
    //  {نام خانوادگی} and {کد ملی} in specific cells. The app scans ALL cells,
    //  finds the placeholders, reads the VALUE from the same position in the
    //  data file, and builds an Employee from it. Existing English tokens remain
    //  supported for older templates.
    //
    //  HOW TO USE:
    //  1. Create or download an .xlsx template
    //  2. Put the tokens from S.ImportTemplateColumns in the cells you want to fill
    //  3. You can put labels in a nearby cell — just do not enclose them in { }
    //  4. Save as template
    //  5. Make a COPY of the template and replace its display tokens with data
    //  6. Import the filled copy — the app reads the same cell positions
    //
    //  For MULTIPLE employees: repeat the pattern on subsequent rows.
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Scans a template for {placeholder} cells, then reads actual data
    /// from a data file at the same cell positions.
    /// Returns a mapping: placeholder name → cell address.
    /// </summary>
    public static Dictionary<string, (int row, int col)> ScanTemplatePlaceholders(string templatePath)
    {
        var map = new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase);
        using var wb = new XLWorkbook(templatePath);
        var ws = wb.Worksheets.First();

        int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
        int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;

        for (int r = 1; r <= lastRow; r++)
        {
            for (int c = 1; c <= lastCol; c++)
            {
                var val = ws.Cell(r, c).GetString().Trim();
                if (val.StartsWith("{") && val.EndsWith("}") && val.Length > 2)
                {
                    // Display tokens in the Persian import template are intentionally human-readable
                    // (for example, {نام}). Convert those back to stable model field keys here,
                    // while continuing to accept existing English templates such as {FirstName}.
                    var key = NormalizeImportPlaceholderField(val);
                    map[key] = (r, c);
                }
            }
        }
        return map;
    }

    /// <summary>
    /// Import employees from a data file using a template's placeholder positions.
    /// Each row after the first placeholder row = one employee.
    /// </summary>
    public static List<Employee> ImportFromPlaceholderTemplate(string templatePath, string dataFilePath)
    {
        // 1. Scan template for placeholder positions
        var placeholders = ScanTemplatePlaceholders(templatePath);
        if (placeholders.Count == 0)
            throw new Exception($"No {{placeholders}} found in template. Place {S.ImportTemplatePlaceholderFirstName}, {S.ImportTemplatePlaceholderLastName}, etc. in cells.");

        // 2. Find the row where placeholders are (they should all be on the same row, or we use the first one)
        int templateRow = placeholders.Values.Min(v => v.row);

        // 3. Build column mapping: column number → field name
        var colToField = new Dictionary<int, string>();
        foreach (var (field, (row, col)) in placeholders)
        {
            if (row == templateRow) // only use placeholders from the first row
                colToField[col] = field;
        }

        // 4. Read data file
        using var wb = new XLWorkbook(dataFilePath);
        var ws = wb.Worksheets.First();
        int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;

        var employees = new List<Employee>();
        string[] avatarCols = ["#4A8CDC", "#8A64DC", "#38B464", "#DC8C32", "#C8508C", "#32BED2"];

        // Read from templateRow to lastRow (each row = one employee)
        for (int r = templateRow; r <= lastRow; r++)
        {
            var emp = new Employee();
            bool hasData = false;

            foreach (var (col, field) in colToField)
            {
                var cellVal = ws.Cell(r, col).GetString().Trim();
                if (string.IsNullOrEmpty(cellVal)) continue;
                // Skip if cell still contains a placeholder
                if (cellVal.StartsWith("{") && cellVal.EndsWith("}")) continue;

                hasData = true;
                SetEmployeeField(emp, field, cellVal);
            }

            if (hasData && !string.IsNullOrWhiteSpace(emp.FirstName))
            {
                emp.AvatarColor = avatarCols[employees.Count % avatarCols.Length];
                employees.Add(emp);
            }
        }

        return employees;
    }

    /// <summary>
    /// Converts a display token used in the Persian template back to the model field that stores
    /// it. English tokens from older templates remain valid as their text is returned unchanged.
    /// </summary>
    private static string NormalizeImportPlaceholderField(string placeholder)
    {
        string token = placeholder.Trim();
        if (token.StartsWith("{") && token.EndsWith("}") && token.Length > 2)
            token = token[1..^1].Trim();

        foreach (var (field, label, displayToken) in S.ImportTemplateColumns)
        {
            if (string.Equals(placeholder.Trim(), displayToken, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(token, label, StringComparison.OrdinalIgnoreCase))
                return field;
        }

        return token;
    }

    /// <summary>Set a field on Employee by canonical English model-field name.</summary>
    private static void SetEmployeeField(Employee emp, string field, string value)
    {
        switch (field)
        {
            case "FirstName": emp.FirstName = value; break;
            case "LastName": emp.LastName = value; break;
            case "FatherName": emp.FatherName = value; break;
            case "NationalCode": emp.NationalCode = value; break;
            case "PassportNumber" or "Passport": emp.PassportNumber = value; break;
            case "BirthDate": if (DateTime.TryParse(value, out var bd)) emp.BirthDate = bd; break;
            case "Address": emp.Address = value; break;
            case "Phone": emp.Phone = value; break;
            case "Email": emp.Email = value; break;
            case "Department": emp.Department = value; break;
            case "Position": emp.Position = value; break;
            case "BankAccount": emp.BankAccount = value; break;
            case "CompanyCode": emp.CompanyCode = value; break;
            case "Education": emp.Education = value; break;
            case "AcademicDegree": emp.AcademicDegree = value; break;
            case "MilitaryStatus" or "MilitaryServiceStatus": emp.MilitaryServiceStatus = value; break;
            case "MilitaryExemptionType": emp.MilitaryExemptionType = value; break;
            case "HireDate": if (TryParseEmployeeDate(value, out var hd)) emp.HireDate = hd; break;
            case "ExitDate": if (TryParseEmployeeDate(value, out var ed)) emp.ExitDate = ed; break;
            case "MilitaryServiceEndDate": if (TryParseEmployeeDate(value, out var msed)) emp.MilitaryServiceEndDate = msed; break;
            case "IsActive" or "Status": emp.IsActive = ParseActiveValue(value); break;
        }
    }

    private static bool TryParseEmployeeDate(string value, out DateTime date)
    {
        DateTime? shamsi = ShamsiDate.FromShamsi(value);
        if (shamsi.HasValue) { date = shamsi.Value; return true; }
        return DateTime.TryParse(value, out date);
    }

    private static bool ParseActiveValue(string value)
    {
        string normalized = value.Trim();
        if (string.IsNullOrEmpty(normalized)) return true;

        return normalized.Equals("1", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("true", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals(S.Active, StringComparison.Ordinal);
    }

    /// <summary>
    /// Generate an RTL Excel employee-import template using the centralized Persian labels and
    /// display placeholders in <see cref="S.ImportTemplateColumns"/>.
    /// </summary>
    public static void GenerateExcelImportTemplate(string outputPath, string? sheetName = null)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(string.IsNullOrWhiteSpace(sheetName) ? S.ImportSheetName : sheetName);
        ws.RightToLeft = true;

        for (int i = 0; i < S.ImportTemplateColumns.Length; i++)
        {
            var column = S.ImportTemplateColumns[i];
            var header = ws.Cell(1, i + 1);
            header.SetSafeText(column.Label);
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Font.FontSize = 11;
            header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

            var placeholder = ws.Cell(2, i + 1);
            placeholder.SetSafeText(column.Placeholder);
            placeholder.Style.Font.FontColor = XLColor.FromArgb(70, 130, 220);
            placeholder.Style.Font.Italic = true;
            placeholder.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        ws.Row(1).Height = 30;
        ws.Columns().AdjustToContents();
        foreach (var col in ws.Columns()) if (col.Width < 16) col.Width = 16;
        ExcelOutputLayout.ApplyPersianLayout(wb);
        wb.SaveAs(outputPath);
    }
}
