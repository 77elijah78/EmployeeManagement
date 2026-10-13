using System.Globalization;

namespace EmployeeManagement.Helpers;

/// <summary>
/// Converts the two Arabic digit sets used by keyboards and imported spreadsheets into one
/// display form. The UI always renders Persian digits (۰–۹); values that are parsed, searched
/// or persisted can be normalised back to Latin digits without changing any surrounding text.
/// </summary>
public static class PersianDigits
{
    private const char LatinZero = '0';
    private const char PersianZero = '۰';
    private const char ArabicZero = '٠';

    /// <summary>
    /// Replaces Latin and Arabic-Indic digits in <paramref name="text"/> with Persian digits.
    /// Non-numeric characters are left exactly as they are.
    /// </summary>
    public static string ToPersian(string? text)
        => Convert(text, PersianZero);

    /// <summary>
    /// Replaces Persian and Arabic-Indic digits in <paramref name="text"/> with Latin digits.
    /// Use this before parsing a value, querying a code, or writing a machine-readable value.
    /// </summary>
    public static string ToLatin(string? text)
        => Convert(text, LatinZero);

    /// <summary>True when <paramref name="value"/> is one of the numeric types the UI formats.</summary>
    public static bool IsNumber(object? value)
        => value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    /// <summary>
    /// Parses a number entered with Persian, Arabic-Indic, or Latin digits. Persian and Arabic
    /// decimal separators are normalised as well, so values such as <c>۰٫۵</c> work anywhere
    /// the app accepts a day amount.
    /// </summary>
    public static bool TryParseDouble(string? text, out double value)
    {
        string normalized = ToLatin(text).Trim()
            .Replace('٫', '.') // Arabic decimal separator: ٫
            .Replace("٬", string.Empty); // Arabic thousands separator: ٬
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// Compares two pieces of text after normalising digit shape. This keeps a Persian-digit
    /// search such as «۱۲۳» able to find a code imported as <c>123</c>.
    /// </summary>
    public static bool Contains(string? text, string? value, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
        => ToLatin(text).Contains(ToLatin(value), comparison);

    private static string Convert(string? text, char targetZero)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;

        char[]? converted = null;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            int digit = c switch
            {
                >= '0' and <= '9' => c - LatinZero,
                >= '۰' and <= '۹' => c - PersianZero,
                >= '٠' and <= '٩' => c - ArabicZero,
                _ => -1,
            };

            if (digit < 0) continue;

            char replacement = (char)(targetZero + digit);
            if (replacement == c) continue;

            converted ??= text.ToCharArray();
            converted[i] = replacement;
        }

        return converted is null ? text : new string(converted);
    }
}
