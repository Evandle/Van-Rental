namespace VanRental.Web.Models;

/// <summary>Values from the "App" section of wwwroot/appsettings.json.</summary>
public sealed record AppSettings(string CurrencyCode = "PHP", string CurrencySymbol = "₱");
