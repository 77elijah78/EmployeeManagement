using System.Globalization;

namespace EmployeeManagement.Helpers;

/// <summary>
/// Shamsi (Jalali/Persian) date converter.
/// Converts between Gregorian DateTime and Persian calendar string.
/// </summary>
public static class ShamsiDate
{
    private static readonly PersianCalendar PC = new();

    /// <summary>Convert DateTime to Shamsi string: "1405/04/28"</summary>
    public static string ToShamsi(DateTime date)
    {
        try
        {
            if (date.Year < 622) return ""; // Before Persian calendar range
            int y = PC.GetYear(date);
            int m = PC.GetMonth(date);
            int d = PC.GetDayOfMonth(date);
            return $"{y:D4}/{m:D2}/{d:D2}";
        }
        catch { return ""; }
    }

    /// <summary>Convert DateTime to Shamsi with time: "1405/04/28 14:30"</summary>
    public static string ToShamsiDateTime(DateTime date)
    {
        var s = ToShamsi(date);
        return string.IsNullOrEmpty(s) ? "" : $"{s} {date:HH:mm}";
    }

    /// <summary>Convert nullable DateTime to Shamsi or fallback.</summary>
    public static string ToShamsi(DateTime? date, string fallback = "—")
        => date.HasValue ? ToShamsi(date.Value) : fallback;

    /// <summary>Parse Shamsi string "1405/04/28" to DateTime.</summary>
    public static DateTime? FromShamsi(string shamsi)
    {
        try
        {
            var parts = shamsi.Split('/');
            if (parts.Length != 3) return null;
            int y = int.Parse(parts[0]);
            int m = int.Parse(parts[1]);
            int d = int.Parse(parts[2]);
            return PC.ToDateTime(y, m, d, 0, 0, 0, 0);
        }
        catch { return null; }
    }

    /// <summary>Get current Shamsi date string.</summary>
    public static string Today() => ToShamsi(DateTime.Now);

    /// <summary>Get Shamsi day name (شنبه، یکشنبه، ...)</summary>
    public static string GetDayName(DateTime date)
    {
        return date.DayOfWeek switch
        {
            DayOfWeek.Saturday => "شنبه",
            DayOfWeek.Sunday => "یکشنبه",
            DayOfWeek.Monday => "دوشنبه",
            DayOfWeek.Tuesday => "سه‌شنبه",
            DayOfWeek.Wednesday => "چهارشنبه",
            DayOfWeek.Thursday => "پنجشنبه",
            DayOfWeek.Friday => "جمعه",
            _ => "",
        };
    }

    /// <summary>Get Shamsi month name</summary>
    public static string GetMonthName(int month) => month switch
    {
        1 => "فروردین", 2 => "اردیبهشت", 3 => "خرداد",
        4 => "تیر", 5 => "مرداد", 6 => "شهریور",
        7 => "مهر", 8 => "آبان", 9 => "آذر",
        10 => "دی", 11 => "بهمن", 12 => "اسفند",
        _ => "",
    };

    /// <summary>Full Shamsi date with day and month name: "شنبه، 28 تیر 1405"</summary>
    public static string ToShamsiLong(DateTime date)
    {
        try
        {
            if (date.Year < 622) return "";
            int y = PC.GetYear(date);
            int m = PC.GetMonth(date);
            int d = PC.GetDayOfMonth(date);
            return $"{GetDayName(date)}، {d} {GetMonthName(m)} {y}";
        }
        catch { return ""; }
    }
}
