using System.Globalization;

namespace EmployeeManagement.Helpers;

/// <summary>
/// Shamsi (Jalali/Persian) date converter.
/// Converts between Gregorian DateTime and Persian calendar string.
/// </summary>
public static class ShamsiDate
{
    private static readonly PersianCalendar PC = new();

    /// <summary>Convert DateTime to a Persian-digit Shamsi string: "۱۴۰۵/۰۴/۲۸"</summary>
    public static string ToShamsi(DateTime date)
    {
        try
        {
            if (date.Year < 622) return ""; // Before Persian calendar range
            int y = PC.GetYear(date);
            int m = PC.GetMonth(date);
            int d = PC.GetDayOfMonth(date);
            return PersianDigits.ToPersian($"{y:D4}/{m:D2}/{d:D2}");
        }
        catch { return ""; }
    }

    /// <summary>Convert DateTime to Shamsi with Persian digits and time: "۱۴۰۵/۰۴/۲۸ ۱۴:۳۰"</summary>
    public static string ToShamsiDateTime(DateTime date)
    {
        var s = ToShamsi(date);
        return string.IsNullOrEmpty(s) ? "" : PersianDigits.ToPersian($"{s} {date:HH:mm}");
    }

    /// <summary>Convert nullable DateTime to Shamsi or fallback.</summary>
    public static string ToShamsi(DateTime? date, string fallback = "—")
        => date.HasValue ? ToShamsi(date.Value) : fallback;

    /// <summary>Parse a Shamsi string with Persian, Arabic or Latin digits to DateTime.</summary>
    public static DateTime? FromShamsi(string shamsi)
    {
        try
        {
            var parts = PersianDigits.ToLatin(shamsi).Split('/');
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

    /// <summary>
    /// Gets the current Persian month from its first day through the supplied date (today by
    /// default). Reports never include future calendar dates, even when they are used as a
    /// convenient month preset.
    /// </summary>
    public static (DateTime From, DateTime To) CurrentMonthToDate(DateTime? date = null)
    {
        DateTime reference = (date ?? DateTime.Today).Date;
        int year = PC.GetYear(reference);
        int month = PC.GetMonth(reference);
        return (FirstDayOfMonth(year, month), reference);
    }

    /// <summary>Gets the current Persian year from Farvardin 1 through the supplied date.</summary>
    public static (DateTime From, DateTime To) CurrentYearToDate(DateTime? date = null)
    {
        DateTime reference = (date ?? DateTime.Today).Date;
        int year = PC.GetYear(reference);
        return (FirstDayOfMonth(year, 1), reference);
    }

    /// <summary>Gets the current three-month Persian quarter through the supplied date.</summary>
    public static (DateTime From, DateTime To) CurrentQuarterToDate(DateTime? date = null)
    {
        DateTime reference = (date ?? DateTime.Today).Date;
        int year = PC.GetYear(reference);
        int month = PC.GetMonth(reference);
        int quarterStartMonth = ((month - 1) / 3) * 3 + 1;
        return (FirstDayOfMonth(year, quarterStartMonth), reference);
    }

    /// <summary>
    /// Gets the first <paramref name="days"/> days of the current Persian month, capped at
    /// today so a report cannot claim days that have not happened yet.
    /// </summary>
    public static (DateTime From, DateTime To) FirstDaysOfCurrentMonth(int days, DateTime? date = null)
    {
        DateTime reference = (date ?? DateTime.Today).Date;
        int year = PC.GetYear(reference);
        int month = PC.GetMonth(reference);
        int monthDays = PC.GetDaysInMonth(year, month);
        int lastDay = Math.Clamp(days, 1, monthDays);
        DateTime through = PC.ToDateTime(year, month, lastDay, 0, 0, 0, 0);
        return (FirstDayOfMonth(year, month), reference < through ? reference : through);
    }

    /// <summary>
    /// Gets a rolling set of complete/current Persian months ending today. With <c>2</c>, the
    /// result begins on day one of the previous Persian month and ends today.
    /// </summary>
    public static (DateTime From, DateTime To) LastPersianMonthsToDate(int months, DateTime? date = null)
    {
        DateTime reference = (date ?? DateTime.Today).Date;
        int year = PC.GetYear(reference);
        int month = PC.GetMonth(reference);
        int offset = Math.Max(1, months) - 1;

        while (offset-- > 0)
        {
            month--;
            if (month != 0) continue;
            month = 12;
            year--;
        }

        return (FirstDayOfMonth(year, month), reference);
    }

    /// <summary>Returns the Persian-calendar year, month, and day for a Gregorian date.</summary>
    public static (int Year, int Month, int Day) GetParts(DateTime date)
    {
        DateTime source = date.Date;
        return (PC.GetYear(source), PC.GetMonth(source), PC.GetDayOfMonth(source));
    }

    /// <summary>Returns the number of days in a Persian-calendar month.</summary>
    public static int GetDaysInMonth(int year, int month) => PC.GetDaysInMonth(year, month);

    /// <summary>Converts a Persian-calendar date to a midnight Gregorian <see cref="DateTime"/>.</summary>
    public static DateTime ToGregorianDate(int year, int month, int day)
        => PC.ToDateTime(year, month, day, 0, 0, 0, 0).Date;

    /// <summary>Gets the complete Gregorian range represented by a Persian calendar month.</summary>
    public static (DateTime From, DateTime To) GetMonthRange(int year, int month)
    {
        int days = GetDaysInMonth(year, month);
        return (ToGregorianDate(year, month, 1), ToGregorianDate(year, month, days));
    }

    /// <summary>
    /// Offers a useful rolling list of Persian months for selectors. The current month is always
    /// included, and the list is ordered newest first so recurring attendance entry starts where
    /// managers normally need it.
    /// </summary>
    public static IReadOnlyList<ShamsiMonth> GetSelectableMonths(int previousMonths = 60, int futureMonths = 12)
    {
        var (year, month, _) = GetParts(DateTime.Today);
        var months = new List<ShamsiMonth>();
        for (int offset = -Math.Max(0, previousMonths); offset <= Math.Max(0, futureMonths); offset++)
        {
            int candidateYear = year;
            int candidateMonth = month + offset;
            while (candidateMonth < 1) { candidateMonth += 12; candidateYear--; }
            while (candidateMonth > 12) { candidateMonth -= 12; candidateYear++; }
            months.Add(new ShamsiMonth(candidateYear, candidateMonth));
        }
        return months.OrderByDescending(item => item.Year).ThenByDescending(item => item.Month).ToList();
    }

    private static DateTime FirstDayOfMonth(int year, int month)
        => ToGregorianDate(year, month, 1);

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

    /// <summary>Full Shamsi date with day and month name: "شنبه، ۲۸ تیر ۱۴۰۵"</summary>
    public static string ToShamsiLong(DateTime date)
    {
        try
        {
            if (date.Year < 622) return "";
            int y = PC.GetYear(date);
            int m = PC.GetMonth(date);
            int d = PC.GetDayOfMonth(date);
            return PersianDigits.ToPersian($"{GetDayName(date)}، {d} {GetMonthName(m)} {y}");
        }
        catch { return ""; }
    }
}

/// <summary>A strongly typed Persian month used by attendance views and Excel workflows.</summary>
public readonly record struct ShamsiMonth(int Year, int Month)
{
    public int DaysInMonth => ShamsiDate.GetDaysInMonth(Year, Month);
    public DateTime FirstDay => ShamsiDate.ToGregorianDate(Year, Month, 1);
    public DateTime LastDay => ShamsiDate.ToGregorianDate(Year, Month, DaysInMonth);
    public string Display => $"{ShamsiDate.GetMonthName(Month)} {PersianDigits.ToPersian(Year.ToString())}";
    public override string ToString() => Display;
}
