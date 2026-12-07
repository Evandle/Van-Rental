namespace VanRental.Web.Helpers;

public static class BookingReference
{
    /// <summary>A short code a customer can quote, for example "3F2A9C1B" (the first 8 characters of the booking id).</summary>
    public static string Of(Guid id) => id.ToString("N")[..8].ToUpperInvariant();
}
