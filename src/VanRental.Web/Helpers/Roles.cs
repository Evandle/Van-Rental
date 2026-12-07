namespace VanRental.Web.Helpers;

/// <summary>Role names used in claims and in [Authorize(Roles = ...)]. They match the database enum labels.</summary>
public static class Roles
{
    public const string Admin = "admin";
    public const string Customer = "customer";
}
