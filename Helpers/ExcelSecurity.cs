using ClosedXML.Excel;

namespace EmployeeManagement.Helpers;

/// <summary>Defences for spreadsheet output containing user-controlled text.</summary>
public static class ExcelSecurity
{
    /// <summary>
    /// Returns text that Excel will treat as text rather than a formula. A leading apostrophe
    /// is the spreadsheet text marker; it is not needed for ordinary values.
    /// </summary>
    public static string SafeText(string? value)
    {
        string text = value ?? string.Empty;
        if (text.Length == 0) return text;

        int first = 0;
        bool hasLeadingControl = false;
        while (first < text.Length && (char.IsWhiteSpace(text[first]) || char.IsControl(text[first])))
        {
            hasLeadingControl |= char.IsControl(text[first]);
            first++;
        }

        // Excel can interpret formula-like text after leading whitespace as well. Prefix the
        // value with ClosedXML's quote marker; ClosedXML strips that marker and sets the
        // quote-prefix style, leaving the original text visible without executing it.
        if (hasLeadingControl || text[0] == '\''
            || (first < text.Length && text[first] is '=' or '+' or '-' or '@'))
            return "'" + text;
        return text;
    }

    /// <summary>Writes a value explicitly as text and neutralises formula prefixes.</summary>
    public static void SetSafeText(this IXLCell cell, string? value)
    {
        ArgumentNullException.ThrowIfNull(cell);
        // Assigning a string creates an XLCellValue of type Text and clears any existing
        // formula. ClosedXML 0.104.2 handles the apostrophe as IncludeQuotePrefix; do not
        // try to assign DataType, which is read-only in that version.
        cell.Value = SafeText(value);
    }
}
