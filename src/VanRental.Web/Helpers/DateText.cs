using System.Globalization;

namespace VanRental.Web.Helpers;

/// <summary>Dates and day counts as people read them, the same way whatever the browser language.</summary>
public static class DateText
{
    /// <summary>"Fri 20 Nov 2026"</summary>
    public static string Short(DateOnly date) =>
        date.ToString("ddd d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>"Fri 20 Nov 2026 to Sun 22 Nov 2026", or one date when both ends are the same day.</summary>
    public static string Range(DateRange range) =>
        range.Start == range.End ? Short(range.Start) : $"{Short(range.Start)} to {Short(range.End)}";

    /// <summary>"1 day" or "3 days"</summary>
    public static string Days(int days) => days == 1 ? "1 day" : $"{days} days";

    /// <summary>A moment in Philippine time: "21 Nov 2026, 3:45 PM (Philippine time)".</summary>
    public static string Stamp(DateTimeOffset when) =>
        when.ToOffset(PhilippineTime.Offset).ToString("d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture)
        + " (Philippine time)";
}
