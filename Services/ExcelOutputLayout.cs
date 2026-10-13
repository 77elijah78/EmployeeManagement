using ClosedXML.Excel;

namespace EmployeeManagement.Services;

/// <summary>
/// Applies the application's Persian spreadsheet convention to every generated workbook.
/// A worksheet's right-to-left view alone does not change the horizontal alignment of existing
/// cells, especially cells copied from a user template, so both settings are applied together at
/// the final export boundary.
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
        worksheet.RightToLeft = true;
        IXLRange? usedRange = worksheet.RangeUsed();
        if (usedRange is not null)
            usedRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }
}
