using System.Globalization;
using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>Shows money with the one currency setting (PHP, ₱), the same way whatever the browser language.</summary>
public static class MoneyFormat
{
    /// <summary>1234.5 becomes "₱1,234.50"; -50 becomes "-₱50.00".</summary>
    public static string Format(decimal amount, AppSettings settings)
    {
        var sign = amount < 0 ? "-" : string.Empty;
        return sign + settings.CurrencySymbol + Math.Abs(amount).ToString("N2", CultureInfo.InvariantCulture);
    }
}
