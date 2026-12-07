namespace VanRental.Web.Helpers;

/// <summary>A date problem and the form field it belongs to ("start" or "end").</summary>
public readonly record struct DateProblem(string Field, string Message);

/// <summary>
/// The date rules for a rental, written once. They use the same sentences, in the same order, as the
/// database trigger, so the screen and the database never disagree.
/// </summary>
public static class RentalDates
{
    public const int MaxRentalDays = 365;

    /// <summary>The first problem found, with the field it belongs to, or null if the dates are fine.</summary>
    /// <param name="today">The Philippine date. Pass <see cref="DateOnly.MinValue"/> to skip the past-date rule.</param>
    public static DateProblem? Check(DateOnly start, DateOnly end, DateOnly today)
    {
        if (end < start) return new("end", "The return date must be on or after the pick-up date.");
        if (start < today) return new("start", "The pick-up date cannot be in the past.");
        if (end.DayNumber - start.DayNumber + 1 > MaxRentalDays) return new("end", "A rental can be at most 365 days.");
        return null;
    }

    /// <summary>Returns a plain-language reason if the dates cannot be rented, or null if they are fine.</summary>
    public static string? Validate(DateOnly start, DateOnly end, DateOnly today) =>
        Check(start, end, today)?.Message;
}
