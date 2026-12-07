namespace VanRental.Web.Helpers;

public sealed record PriceQuote(bool IsValid, string? Error, int Days, decimal DailyRate, decimal Total)
{
    public static PriceQuote Invalid(string error) => new(false, error, 0, 0m, 0m);
}

/// <summary>
/// Rental days and price, exactly as the database computes them: days = end - start + 1 (both days
/// count, minimum 1) and total = days x the van's daily rate. The database stores the real values
/// when a reservation is created; this is for showing the customer the price beforehand.
/// </summary>
public static class RentalPricing
{
    public const int MaxRentalDays = RentalDates.MaxRentalDays;

    public static int RentalDays(DateOnly start, DateOnly end) => end.DayNumber - start.DayNumber + 1;

    public static decimal Total(int days, decimal dailyRate) =>
        decimal.Round(days * dailyRate, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Validates the dates and prices the rental. The checks run in the same order as the database
    /// and use the same sentences. Pass <see cref="DateOnly.MinValue"/> as today to skip the
    /// past-date rule (for example when an admin moves an existing booking).
    /// </summary>
    public static PriceQuote Quote(DateOnly start, DateOnly end, decimal dailyRate, DateOnly today)
    {
        var error = RentalDates.Validate(start, end, today);
        if (error is not null) return PriceQuote.Invalid(error);
        if (dailyRate <= 0) return PriceQuote.Invalid("This van does not have a valid daily rate.");

        var days = RentalDays(start, end);
        return new PriceQuote(true, null, days, dailyRate, Total(days, dailyRate));
    }
}
