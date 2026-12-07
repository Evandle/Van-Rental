using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>Which vans the admin vehicle list shows (unlike the customer catalog, archived vans are included).</summary>
public static class VanAdminList
{
    /// <summary>Filters by status (null = all) and by search words, which must all appear in the name or plate number.</summary>
    public static IReadOnlyList<Vehicle> Apply(IEnumerable<Vehicle> vans, VehicleStatus? status, string? search)
    {
        var terms = string.IsNullOrWhiteSpace(search)
            ? []
            : search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return vans
            .Where(v => status is null || v.Status == status)
            .Where(v => terms.All(t =>
                v.Name.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                v.PlateNumber.Contains(t, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(v => Order(v.Status))
            .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>How many vans have this status (null = all).</summary>
    public static int Count(IEnumerable<Vehicle> vans, VehicleStatus? status) =>
        vans.Count(v => status is null || v.Status == status);

    private static int Order(VehicleStatus status) => status switch
    {
        VehicleStatus.Available => 0,
        VehicleStatus.Maintenance => 1,
        _ => 2,
    };
}
