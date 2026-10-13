using ClosedXML.Excel;

namespace EmployeeManagement.Services;

/// <summary>
/// Applies the application's Persian spreadsheet convention to every generated workbook.
/// The worksheet direction is intentionally the only global change. A supplied workbook may use
/// carefully designed fonts, widths, row heights, alignment, number formats, or mixed-direction
/// cells; output must preserve each of those authored cell and row settings exactly.
/// </summary>
internal static class ExcelOutputLayout
{
    public static void ApplyPersianLayout(XLWorkbook workbook)
    {
        foreach (IXLWorksheet worksheet in workbook.Worksheets)
            ApplyPersianLayout(worksheet);
    }

    public static void ApplyPersianLayout(IXLWorksheet worksheet)
    {
        // Do not assign a range style here. ClosedXML style assignments cascade into every cell
        // and would erase a template's individual left/centre/right alignment, font, size, and
        // number-format choices. RightToLeft changes only the sheet-view direction.
        worksheet.RightToLeft = true;
    }
}
