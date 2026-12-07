using System.Globalization;
using System.Text.Json;

namespace VanRental.Web.Helpers;

/// <summary>
/// The ONE place where C# values become database text. Use these for every filter value and
/// RPC parameter, so a date never depends on the browser's culture and an enum always uses
/// its database label.
/// </summary>
public static class DbFormat
{
    /// <summary>"2026-11-01"</summary>
    public static string ToDb(this DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>The Postgres label of an enum value, e.g. PaymentKind.RentalPayment becomes "rental_payment".</summary>
    public static string ToDb<TEnum>(this TEnum value) where TEnum : struct, Enum =>
        JsonSerializer.Serialize(value).Trim('"');

    /// <summary>"1234.50", always with a dot, whatever the browser language.</summary>
    public static string ToDb(this decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);
}
