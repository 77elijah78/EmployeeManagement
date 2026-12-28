using System.Globalization;
using EmployeeManagement.Helpers;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Xceed.Document.NET;
using Xceed.Words.NET;
using EmployeeManagement.Models;
using EmployeeManagement.Forms;

namespace EmployeeManagement.Services;

/// <summary>
/// Export service — PDF orders (single + multi employee), Excel/PDF exports, time records.
/// </summary>
public static class ExportService
{
    static ExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    // ════════════════════════════════════════════════════════════
    //  ORDER PDF — single employee
    // ════════════════════════════════════════════════════════════
    public static void GenerateOrderPdf(string filePath, Order order, Employee employee)
        => GenerateOrderPdfMulti(filePath, order, [employee]);

    // ════════════════════════════════════════════════════════════
    //  ORDER PDF — multiple employees in one document
    // ════════════════════════════════════════════════════════════
    public static void GenerateOrderPdfMulti(string filePath, Order order, List<Employee> employees)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4); page.Margin(40); page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(AppSettings.CompanyName).Bold().FontSize(18).FontColor("#3778DC");
                            c.Item().Text(AppSettings.CompanyTagline).FontSize(8).FontColor("#8C9CBE");
                        });
                        row.ConstantItem(160).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Order #{order.Id:D5}").Bold().FontSize(12);
                            c.Item().Text($"Date: {order.CreatedAt:yyyy-MM-dd}").FontSize(9).FontColor("#8C9CBE");
                        });
                    });
                    col.Item().PaddingVertical(8).LineHorizontal(1).LineColor("#1E3650");
                });

                page.Content().Column(col =>
                {
                    col.Spacing(8);
                    col.Item().PaddingTop(10).Text($"ORDER: {order.Title}").Bold().FontSize(14);
                    col.Item().Text($"Type: {order.OrderType}  |  Priority: {order.Priority}  |  Status: {order.Status}").FontSize(9).FontColor("#8C9CBE");
                    col.Item().PaddingTop(10);

                    // Employee table(s)
                    col.Item().Text($"EMPLOYEES ({employees.Count})").Bold().FontSize(10).FontColor("#3778DC");
                    foreach (var emp in employees)
                    {
                        col.Item().PaddingTop(4).Table(table =>
                        {
                            table.ColumnsDefinition(c => { c.RelativeColumn(1); c.RelativeColumn(2); c.RelativeColumn(1); c.RelativeColumn(2); });
                            void R(string l1, string v1, string l2, string v2)
                            {
                                table.Cell().Border(0.5f).BorderColor("#1E3650").Padding(3).Text(l1).Bold().FontSize(8).FontColor("#8C9CBE");
                                table.Cell().Border(0.5f).BorderColor("#1E3650").Padding(3).Text(v1).FontSize(9);
                                table.Cell().Border(0.5f).BorderColor("#1E3650").Padding(3).Text(l2).Bold().FontSize(8).FontColor("#8C9CBE");
                                table.Cell().Border(0.5f).BorderColor("#1E3650").Padding(3).Text(v2).FontSize(9);
                            }
                            R("Full Name", emp.FullName, "Emp #", emp.EmployeeNumber.ToString());
                            R("Father", emp.FatherName, "National Code", emp.NationalCode);
                            R("Department", emp.Department, "Position", emp.Position);
                            R("Phone", emp.Phone, "Company Code", emp.CompanyCode);
                        });
                    }

                    col.Item().PaddingTop(14);
                    col.Item().Text("ORDER DETAILS").Bold().FontSize(10).FontColor("#3778DC");
                    col.Item().Border(0.5f).BorderColor("#1E3650").Padding(10).Column(inner =>
                    {
                        inner.Item().Text($"Title: {order.Title}").Bold();
                        inner.Item().PaddingTop(4).Text($"Type: {order.OrderType}     Priority: {order.Priority}     Due: {order.DueDate?.ToString("yyyy-MM-dd") ?? "N/A"}");
                        inner.Item().PaddingTop(8).Text("Description:").Bold().FontSize(9);
                        inner.Item().PaddingTop(2).Text(string.IsNullOrEmpty(order.Description) ? "—" : order.Description).FontSize(9);
                    });

                    col.Item().PaddingTop(30);
                    col.Item().Text("SIGNATURES").Bold().FontSize(10).FontColor("#3778DC");
                    col.Item().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().PaddingTop(30).LineHorizontal(1).LineColor("#506A8C");
                            c.Item().PaddingTop(4).Text("Manager Signature").FontSize(8).FontColor("#8C9CBE");
                        });
                        row.ConstantItem(40);
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().PaddingTop(30).LineHorizontal(1).LineColor("#506A8C");
                            c.Item().PaddingTop(4).Text("Employee Signature").FontSize(8).FontColor("#8C9CBE");
                        });
                    });
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span($"© {AppSettings.CopyrightYear} {AppSettings.CompanyName}  |  Page ");
                    t.CurrentPageNumber(); t.Span(" of "); t.TotalPages();
                });
            });
        }).GeneratePdf(filePath);
    }

    // ════════════════════════════════════════════════════════════
    //  EMPLOYEE EXPORT — Excel with selected columns
    // ════════════════════════════════════════════════════════════
    public static void ExportEmployeesToExcel(string filePath, List<Employee> employees, List<string> columns,
        IReadOnlyDictionary<string, int>? columnPositions = null)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Employees");
        // Explicit column placement: a field assigned column 5 lands in column E and
        // columns nobody claimed stay blank.
        for (int i = 0; i < columns.Count; i++)
        {
            int col = ExportColumnLayout.ColumnOf(columns[i], i, columnPositions);
            var header = ws.Cell(1, col);
            header.SetSafeText(ReportTemplateService.FriendlyFieldName(columns[i]));
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
            header.Style.Font.FontColor = XLColor.White;
        }
        for (int r = 0; r < employees.Count; r++)
            for (int c = 0; c < columns.Count; c++)
                ws.Cell(r + 2, ExportColumnLayout.ColumnOf(columns[c], c, columnPositions)).SetSafeText(GetEmployeeField(employees[r], columns[c]));
        ws.Columns().AdjustToContents();
        ExcelOutputLayout.ApplyPersianLayout(wb);
        wb.SaveAs(filePath);
    }

    // ════════════════════════════════════════════════════════════
    //  EMPLOYEE EXPORT — PDF
    // ════════════════════════════════════════════════════════════
    public static void ExportEmployeesToPdf(string filePath, List<Employee> employees, List<string> columns)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape()); page.Margin(30); page.DefaultTextStyle(x => x.FontSize(8));
                page.Header().Column(col =>
                {
                    col.Item().Text($"{AppSettings.CompanyName} — Employee Report").Bold().FontSize(14).FontColor("#3778DC");
                    col.Item().Text($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm}  |  Total: {employees.Count}").FontSize(8).FontColor("#8C9CBE");
                    col.Item().PaddingVertical(6).LineHorizontal(1).LineColor("#1E3650");
                });
                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cd => { foreach (var _ in columns) cd.RelativeColumn(); });
                    foreach (var col in columns)
                        table.Cell().Background("#1E3650").Padding(4).Text(col).Bold().FontSize(7).FontColor("#DCE4F2");
                    bool alt = false;
                    foreach (var emp in employees)
                    {
                        var bg = alt ? "#121E34" : "#0E1428";
                        foreach (var col in columns)
                            table.Cell().Background(bg).Padding(3).Text(GetEmployeeField(emp, col)).FontSize(7);
                        alt = !alt;
                    }
                });
                page.Footer().AlignCenter().Text(t => { t.Span($"© {AppSettings.CopyrightYear} {AppSettings.CompanyName}  |  Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); });
            });
        }).GeneratePdf(filePath);
    }

    // ════════════════════════════════════════════════════════════
    //  ATTENDANCE REPORT EXPORT — Excel and Word
    // ════════════════════════════════════════════════════════════
    /// <summary>
    /// Writes a self-contained attendance report to Excel. It includes the chosen report title
    /// and period, every dated attendance row, overall day totals, and a per-employee day summary.
    /// </summary>
    public static void ExportTimeRecordExcel(string filePath, List<TimeRecord> records, string title,
        string? periodDescription = null, IReadOnlyDictionary<string, int>? columnPositions = null)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        var orderedRecords = OrderTimeRecords(records);
        var employeeSummaries = BuildTimeEmployeeSummaries(orderedRecords);
        var totals = GetTimeTotals(orderedRecords);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(S.TimeTracking);
        ws.RightToLeft = true;

        // Detail fields can be placed on explicit Excel columns; unclaimed columns
        // between them stay blank. Order/positions come from ExportColumnLayoutDialog.
        var detailFields = new (string Key, string Header, Func<TimeRecord, string> Value, Action<IXLCell, TimeRecord>? Apply)[]
        {
            ("Employee", S.Employee, r => r.EmployeeName, null),
            ("Department", S.Department, r => r.EmployeeDepartment, null),
            ("Type", S.AttendanceType, r => CategoryLabel(r.Category), null),
            ("Date", S.AttendanceDate, r => ShamsiDate.ToShamsi(r.RecordDate), null),
            ("Days", S.NumberOfDays, r => r.Days.ToString("0.##", CultureInfo.InvariantCulture), (cell, r) => { cell.Value = r.Days; cell.Style.NumberFormat.Format = "0.##"; }),
            ("Notes", S.AttendanceNotes, r => r.Notes, null),
        };
        int ColumnFor(int index) => ExportColumnLayout.ColumnOf(detailFields[index].Key, index, columnPositions);
        int columnCount = detailFields.Select((_, i) => ColumnFor(i)).DefaultIfEmpty(6).Max();

        var titleRange = ws.Range(1, 1, 1, columnCount);
        titleRange.Merge();
        ws.Cell(1, 1).SetSafeText(title);
        titleRange.Style.Font.Bold = true;
        titleRange.Style.Font.FontSize = 15;
        titleRange.Style.Font.FontColor = XLColor.White;
        titleRange.Style.Fill.BackgroundColor = XLColor.FromArgb(38, 78, 130);
        titleRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        titleRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(1).Height = 28;

        var periodRange = ws.Range(2, 1, 2, columnCount);
        periodRange.Merge();
        ws.Cell(2, 1).SetSafeText($"{S.ReportPeriod}: {periodDescription ?? S.AllTime}");
        periodRange.Style.Font.FontColor = XLColor.FromArgb(65, 85, 116);
        periodRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        var generatedRange = ws.Range(3, 1, 3, columnCount);
        generatedRange.Merge();
        ws.Cell(3, 1).SetSafeText($"{S.ReportCreatedAt}: {ShamsiDate.ToShamsiDateTime(DateTime.Now)}   |   {S.RecordCount}: {PersianDigits.ToPersian(orderedRecords.Count.ToString())}");
        generatedRange.Style.Font.FontColor = XLColor.FromArgb(95, 112, 140);
        generatedRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        const int detailsHeaderRow = 5;
        for (int column = 0; column < detailFields.Length; column++)
        {
            var cell = ws.Cell(detailsHeaderRow, ColumnFor(column));
            cell.SetSafeText(detailFields[column].Header);
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        const int detailsStartRow = detailsHeaderRow + 1;
        for (int row = 0; row < orderedRecords.Count; row++)
        {
            var record = orderedRecords[row];
            int sheetRow = detailsStartRow + row;
            for (int c = 0; c < detailFields.Length; c++)
            {
                var cell = ws.Cell(sheetRow, ColumnFor(c));
                if (detailFields[c].Apply is { } apply) apply(cell, record);
                else cell.SetSafeText(detailFields[c].Value(record));
            }
            ws.Row(sheetRow).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        int detailsEndRow = detailsStartRow + orderedRecords.Count - 1;
        if (orderedRecords.Count > 0)
        {
            var detailsRange = ws.Range(detailsHeaderRow, 1, detailsEndRow, columnCount);
            detailsRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            detailsRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            detailsRange.Style.Border.OutsideBorderColor = XLColor.FromArgb(174, 191, 215);
            detailsRange.Style.Border.InsideBorderColor = XLColor.FromArgb(215, 225, 238);
        }

        int totalsStartRow = detailsEndRow + 3;
        WriteExcelMetric(ws, totalsStartRow, S.RemoteDays, totals.RemoteDays);
        WriteExcelMetric(ws, totalsStartRow + 1, S.InCompanyDays, totals.InCompanyDays);
        WriteExcelMetric(ws, totalsStartRow + 2, S.TotalDays, totals.TotalDays, bold: true);

        int employeeSummaryTitleRow = totalsStartRow + 5;
        var summaryTitleRange = ws.Range(employeeSummaryTitleRow, 1, employeeSummaryTitleRow, 5);
        summaryTitleRange.Merge();
        ws.Cell(employeeSummaryTitleRow, 1).SetSafeText(S.EmployeeDaySummary);
        summaryTitleRange.Style.Font.Bold = true;
        summaryTitleRange.Style.Font.FontColor = XLColor.White;
        summaryTitleRange.Style.Fill.BackgroundColor = XLColor.FromArgb(50, 95, 156);
        summaryTitleRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        int employeeHeaderRow = employeeSummaryTitleRow + 1;
        string[] employeeHeaders = [S.Employee, S.Department, S.RemoteDays, S.InCompanyDays, S.TotalDays];
        for (int column = 0; column < employeeHeaders.Length; column++)
        {
            var cell = ws.Cell(employeeHeaderRow, column + 1);
            cell.SetSafeText(employeeHeaders[column]);
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromArgb(91, 132, 184);
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        int employeeDataStart = employeeHeaderRow + 1;
        for (int row = 0; row < employeeSummaries.Count; row++)
        {
            var summary = employeeSummaries[row];
            int sheetRow = employeeDataStart + row;
            ws.Cell(sheetRow, 1).SetSafeText(summary.EmployeeName);
            ws.Cell(sheetRow, 2).SetSafeText(summary.Department);
            ws.Cell(sheetRow, 3).Value = summary.RemoteDays;
            ws.Cell(sheetRow, 4).Value = summary.InCompanyDays;
            ws.Cell(sheetRow, 5).Value = summary.TotalDays;
            ws.Range(sheetRow, 3, sheetRow, 5).Style.NumberFormat.Format = "0.##";
            ws.Row(sheetRow).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        if (employeeSummaries.Count > 0)
        {
            var summaryRange = ws.Range(employeeHeaderRow, 1, employeeDataStart + employeeSummaries.Count - 1, 5);
            summaryRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            summaryRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            summaryRange.Style.Border.OutsideBorderColor = XLColor.FromArgb(174, 191, 215);
            summaryRange.Style.Border.InsideBorderColor = XLColor.FromArgb(215, 225, 238);
        }

        ws.Columns().AdjustToContents();
        foreach (var column in ws.Columns())
            if (column.Width < 14) column.Width = 14;
        ExcelOutputLayout.ApplyPersianLayout(wb);
        wb.SaveAs(filePath);
    }

    /// <summary>
    /// Writes the same attendance report to a standalone Word document. This is not dependent on
    /// a user-maintained Word template, so choosing Word from the attendance screen always works.
    /// </summary>
    public static void ExportTimeRecordWord(string filePath, List<TimeRecord> records, string title,
        string? periodDescription = null, IReadOnlyDictionary<string, int>? columnPositions = null)
    {
        AuthorizationService.Demand(AppPermission.ExportData);
        var orderedRecords = OrderTimeRecords(records);
        var employeeSummaries = BuildTimeEmployeeSummaries(orderedRecords);
        var totals = GetTimeTotals(orderedRecords);

        using var document = DocX.Create(filePath);

        var titleParagraph = document.InsertParagraph(title);
        titleParagraph.FontSize(16).Bold().Color(System.Drawing.Color.FromArgb(38, 78, 130));
        titleParagraph.Alignment = Xceed.Document.NET.Alignment.center;
        titleParagraph.Direction = Xceed.Document.NET.Direction.RightToLeft;

        var periodParagraph = document.InsertParagraph($"{S.ReportPeriod}: {periodDescription ?? S.AllTime}");
        periodParagraph.FontSize(10).Color(System.Drawing.Color.FromArgb(75, 94, 124));
        periodParagraph.Alignment = Xceed.Document.NET.Alignment.right;
        periodParagraph.Direction = Xceed.Document.NET.Direction.RightToLeft;

        var generatedParagraph = document.InsertParagraph(
            $"{S.ReportCreatedAt}: {ShamsiDate.ToShamsiDateTime(DateTime.Now)} — {S.RecordCount}: {PersianDigits.ToPersian(orderedRecords.Count.ToString())}");
        generatedParagraph.FontSize(9).Color(System.Drawing.Color.FromArgb(95, 112, 140));
        generatedParagraph.Alignment = Xceed.Document.NET.Alignment.right;
        generatedParagraph.Direction = Xceed.Document.NET.Direction.RightToLeft;

        document.InsertParagraph("").SpacingAfter(4);

        var totalsTable = document.AddTable(2, 3);
        totalsTable.Design = TableDesign.LightGridAccent1;
        WriteWordCell(totalsTable, 0, 0, S.RemoteDays, bold: true);
        WriteWordCell(totalsTable, 0, 1, S.InCompanyDays, bold: true);
        WriteWordCell(totalsTable, 0, 2, S.TotalDays, bold: true);
        WriteWordCell(totalsTable, 1, 0, FormatDayCount(totals.RemoteDays));
        WriteWordCell(totalsTable, 1, 1, FormatDayCount(totals.InCompanyDays));
        WriteWordCell(totalsTable, 1, 2, FormatDayCount(totals.TotalDays), bold: true);
        document.InsertTable(totalsTable);

        document.InsertParagraph("").SpacingAfter(4);
        var detailsHeading = document.InsertParagraph(S.AttendanceDetails);
        detailsHeading.FontSize(12).Bold().Color(System.Drawing.Color.FromArgb(50, 95, 156));
        detailsHeading.Alignment = Xceed.Document.NET.Alignment.right;
        detailsHeading.Direction = Xceed.Document.NET.Direction.RightToLeft;

        var wordFields = new (string Key, string Header, Func<TimeRecord, string> Value)[]
        {
            ("Employee", S.Employee, r => r.EmployeeName),
            ("Department", S.Department, r => r.EmployeeDepartment),
            ("Type", S.AttendanceType, r => CategoryLabel(r.Category)),
            ("Date", S.AttendanceDate, r => ShamsiDate.ToShamsi(r.RecordDate)),
            ("Days", S.NumberOfDays, r => FormatDayCount(r.Days)),
            ("Notes", S.AttendanceNotes, r => r.Notes),
        };
        var orderedWordFields = wordFields
            .OrderBy(f => ExportColumnLayout.ColumnOf(f.Key, Array.IndexOf(wordFields, f), columnPositions))
            .ToArray();
        var detailsTable = document.AddTable(orderedRecords.Count + 1, orderedWordFields.Length);
        detailsTable.Design = TableDesign.LightGridAccent1;
        for (int column = 0; column < orderedWordFields.Length; column++)
            WriteWordCell(detailsTable, 0, column, orderedWordFields[column].Header, bold: true, fontSize: 8);

        for (int row = 0; row < orderedRecords.Count; row++)
        {
            var record = orderedRecords[row];
            int tableRow = row + 1;
            for (int c = 0; c < orderedWordFields.Length; c++)
                WriteWordCell(detailsTable, tableRow, c, orderedWordFields[c].Value(record), fontSize: 8);
        }
        document.InsertTable(detailsTable);

        document.InsertParagraph("").SpacingAfter(4);
        var employeeHeading = document.InsertParagraph(S.EmployeeDaySummary);
        employeeHeading.FontSize(12).Bold().Color(System.Drawing.Color.FromArgb(50, 95, 156));
        employeeHeading.Alignment = Xceed.Document.NET.Alignment.right;
        employeeHeading.Direction = Xceed.Document.NET.Direction.RightToLeft;

        string[] summaryHeaders = [S.Employee, S.Department, S.RemoteDays, S.InCompanyDays, S.TotalDays];
        var summaryTable = document.AddTable(employeeSummaries.Count + 1, summaryHeaders.Length);
        summaryTable.Design = TableDesign.LightGridAccent1;
        for (int column = 0; column < summaryHeaders.Length; column++)
            WriteWordCell(summaryTable, 0, column, summaryHeaders[column], bold: true, fontSize: 8);

        for (int row = 0; row < employeeSummaries.Count; row++)
        {
            var summary = employeeSummaries[row];
            int tableRow = row + 1;
            WriteWordCell(summaryTable, tableRow, 0, summary.EmployeeName, fontSize: 8);
            WriteWordCell(summaryTable, tableRow, 1, summary.Department, fontSize: 8);
            WriteWordCell(summaryTable, tableRow, 2, FormatDayCount(summary.RemoteDays), fontSize: 8);
            WriteWordCell(summaryTable, tableRow, 3, FormatDayCount(summary.InCompanyDays), fontSize: 8);
            WriteWordCell(summaryTable, tableRow, 4, FormatDayCount(summary.TotalDays), bold: true, fontSize: 8);
        }
        document.InsertTable(summaryTable);
        document.Save();
    }

    private sealed record TimeEmployeeSummary(string EmployeeName, string Department,
        double RemoteDays, double InCompanyDays, double TotalDays);

    private static List<TimeRecord> OrderTimeRecords(IEnumerable<TimeRecord> records)
        => records.OrderBy(record => record.RecordDate)
                  .ThenBy(record => record.EmployeeDepartment)
                  .ThenBy(record => record.EmployeeName)
                  .ToList();

    private static List<TimeEmployeeSummary> BuildTimeEmployeeSummaries(IEnumerable<TimeRecord> records)
        => records.GroupBy(record => new { record.EmployeeId, record.EmployeeName, record.EmployeeDepartment })
                  .Select(group => new TimeEmployeeSummary(
                      group.Key.EmployeeName,
                      group.Key.EmployeeDepartment,
                      group.Where(record => TimeRecordService.IsRemoteCategory(record.Category)).Sum(record => record.Days),
                      group.Where(record => TimeRecordService.IsInCompanyCategory(record.Category)).Sum(record => record.Days),
                      group.Sum(record => record.Days)))
                  .OrderBy(summary => summary.Department)
                  .ThenBy(summary => summary.EmployeeName)
                  .ToList();

    private static (double RemoteDays, double InCompanyDays, double TotalDays) GetTimeTotals(IEnumerable<TimeRecord> records)
    {
        double remoteDays = records.Where(record => TimeRecordService.IsRemoteCategory(record.Category)).Sum(record => record.Days);
        double inCompanyDays = records.Where(record => TimeRecordService.IsInCompanyCategory(record.Category)).Sum(record => record.Days);
        return (remoteDays, inCompanyDays, remoteDays + inCompanyDays);
    }

    private static string CategoryLabel(string category) => TimeRecordService.IsRemoteCategory(category) ? S.Remote : S.InCompany;

    private static string FormatDayCount(double value)
        => PersianDigits.ToPersian(value.ToString("0.##", CultureInfo.InvariantCulture));

    private static void WriteExcelMetric(IXLWorksheet worksheet, int row, string label, double value, bool bold = false)
    {
        var labelCell = worksheet.Cell(row, 1);
        var valueCell = worksheet.Cell(row, 2);
        labelCell.SetSafeText(label);
        valueCell.Value = value;
        bool emphasis = bold || label == S.TotalDays;
        labelCell.Style.Font.Bold = emphasis;
        valueCell.Style.Font.Bold = emphasis;
        labelCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        valueCell.Style.NumberFormat.Format = "0.##";
        valueCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }

    private static void WriteWordCell(Xceed.Document.NET.Table table, int row, int column, string value, bool bold = false, int fontSize = 9)
    {
        var paragraph = table.Rows[row].Cells[column].Paragraphs[0];
        paragraph.Append(value ?? "").FontSize(fontSize);
        if (bold) paragraph.Bold();
        paragraph.Alignment = Xceed.Document.NET.Alignment.right;
        paragraph.Direction = Xceed.Document.NET.Direction.RightToLeft;
    }

    // ── Field mapper ──
    private static string GetEmployeeField(Employee emp, string col) => col switch
    {
        "EmployeeNumber" or "#" => emp.EmployeeNumber.ToString(),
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
