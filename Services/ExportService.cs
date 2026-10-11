using EmployeeManagement.Helpers;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using EmployeeManagement.Models;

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
        Document.Create(container =>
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
    public static void ExportEmployeesToExcel(string filePath, List<Employee> employees, List<string> columns)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Employees");
        for (int i = 0; i < columns.Count; i++)
        {
            ws.Cell(1, i + 1).Value = columns[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
            ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
            ws.Cell(1, i + 1).Style.Font.FontColor = XLColor.White;
        }
        for (int r = 0; r < employees.Count; r++)
            for (int c = 0; c < columns.Count; c++)
                ws.Cell(r + 2, c + 1).Value = GetEmployeeField(employees[r], columns[c]);
        ws.Columns().AdjustToContents();
        wb.SaveAs(filePath);
    }

    // ════════════════════════════════════════════════════════════
    //  EMPLOYEE EXPORT — PDF
    // ════════════════════════════════════════════════════════════
    public static void ExportEmployeesToPdf(string filePath, List<Employee> employees, List<string> columns)
    {
        Document.Create(container =>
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
    //  TIME RECORD EXPORT — Excel with Remote + InCompany + Totals
    // ════════════════════════════════════════════════════════════
    public static void ExportTimeRecordExcel(string filePath, List<TimeRecord> records, string title)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(S.TimeTracking);
        ws.RightToLeft = true;

        string[] headers = [S.Employee, S.Department, S.Status, S.HireDate, S.TotalDays, S.OrderDescription];
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
            ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
            ws.Cell(1, i + 1).Style.Font.FontColor = XLColor.White;
            ws.Cell(1, i + 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        for (int r = 0; r < records.Count; r++)
        {
            var rec = records[r];
            ws.Cell(r + 2, 1).Value = rec.EmployeeName;
            ws.Cell(r + 2, 2).Value = rec.EmployeeDepartment;
            ws.Cell(r + 2, 3).Value = rec.Category == "Remote" ? S.Remote : S.InCompany;
            ws.Cell(r + 2, 4).Value = ShamsiDate.ToShamsi(rec.RecordDate);
            ws.Cell(r + 2, 5).Value = rec.Days;
            ws.Cell(r + 2, 6).Value = rec.Notes;
        }

        int tr = records.Count + 3;
        var remoteDays = records.Where(r => r.Category == "Remote").Sum(r => r.Days);
        var inCompanyDays = records.Where(r => r.Category == "InCompany").Sum(r => r.Days);

        ws.Cell(tr, 1).Value = S.RemoteDays; ws.Cell(tr, 1).Style.Font.Bold = true;
        ws.Cell(tr, 2).Value = remoteDays; ws.Cell(tr, 2).Style.Font.Bold = true; tr++;
        ws.Cell(tr, 1).Value = S.InCompanyDays; ws.Cell(tr, 1).Style.Font.Bold = true;
        ws.Cell(tr, 2).Value = inCompanyDays; ws.Cell(tr, 2).Style.Font.Bold = true; tr++;
        ws.Cell(tr, 1).Value = S.TotalDays; ws.Cell(tr, 1).Style.Font.Bold = true;
        ws.Cell(tr, 2).Value = remoteDays + inCompanyDays; ws.Cell(tr, 2).Style.Font.Bold = true;

        ws.Columns().AdjustToContents();
        wb.SaveAs(filePath);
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
        "HireDate" => emp.HireDate.ToString("yyyy-MM-dd"),
        "ExitDate" => emp.ExitDate?.ToString("yyyy-MM-dd") ?? "—",
        "Status" => emp.StatusText,
        _ => "",
    };
}
