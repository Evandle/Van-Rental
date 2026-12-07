namespace VanRental.Web.Helpers;

/// <summary>
/// "Today" for rental rules is the date in the Philippines (UTC+8, no daylight saving), the same
/// as the database's Asia/Manila date. Never use the browser's own date for these rules.
/// </summary>
public static class PhilippineTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(8);

    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime.Add(Offset));

    public static DateOnly Today(TimeProvider clock) => Today(clock.GetUtcNow());
}
