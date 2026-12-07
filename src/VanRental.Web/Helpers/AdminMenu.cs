namespace VanRental.Web.Helpers;

/// <summary>One entry in the admin side menu. A page that is not built yet is listed but not clickable.</summary>
public sealed record AdminMenuItem(string Label, string Path, bool Available, bool ExactMatch = false);

/// <summary>
/// The admin menu in one place. When a new admin screen is finished, change its Available flag to
/// true: the side menu and every dashboard card that links to it start working together.
/// </summary>
public static class AdminMenu
{
    public static IReadOnlyList<AdminMenuItem> Items { get; } =
    [
        new("Dashboard", "admin", Available: true, ExactMatch: true),
        new("Vehicles", "admin/vehicles", Available: true),
        new("Customers", "admin/customers", Available: true),
        new("Reservations", "admin/reservations", Available: true),
        new("Payments", "admin/payments", Available: true),
        new("Reports", "admin/reports", Available: true),
    ];

    /// <summary>The address to link to (with an optional query such as "?status=pending"), or null while that page is not built.</summary>
    public static string? LinkIfAvailable(string path, string query = "") =>
        LinkIfAvailable(Items, path, query);

    public static string? LinkIfAvailable(IEnumerable<AdminMenuItem> items, string path, string query = "") =>
        items.FirstOrDefault(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase)) is { Available: true } item
            ? item.Path + query
            : null;
}
