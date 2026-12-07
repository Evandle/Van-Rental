using System.Text.RegularExpressions;

namespace VanRental.Web.Helpers;

/// <summary>What counts as a usable contact phone number. The database only requires 1 to 30 characters.</summary>
public static class ContactRules
{
    public const string PhonePattern = @"^[0-9+()\-\s]{7,30}$";
    public const string PhoneMessage = "Use digits, spaces, + ( ) or -, 7 to 30 characters.";

    /// <summary>The number without spaces at the ends, or null when nothing was entered.</summary>
    public static string? NormalizePhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    public static bool IsValidPhone(string? phone) =>
        NormalizePhone(phone) is { } number &&
        Regex.IsMatch(number, PhonePattern, RegexOptions.CultureInvariant);
}
