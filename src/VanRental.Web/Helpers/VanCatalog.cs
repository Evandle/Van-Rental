using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>What a visitor has asked for in the catalog. Empty fields mean "no restriction".</summary>
public sealed record VanFilter(
    string? SearchText = null,
    int? MinSeats = null,
    TransmissionType? Transmission = null,
    decimal? MinDailyRate = null,
    decimal? MaxDailyRate = null)
{
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(SearchText) &&
        MinSeats is null &&
        Transmission is null &&
        MinDailyRate is null &&
        MaxDailyRate is null;

    /// <summary>True when both prices are set and the minimum is higher than the maximum (nothing can match).</summary>
    public bool HasConflictingPrices =>
        MinDailyRate is { } low && MaxDailyRate is { } high && low > high;
}

/// <summary>Pure catalog logic: which vans are listed, and how filters narrow them.</summary>
public static class VanCatalog
{
    /// <summary>
    /// The vans the catalog lists: everything except archived, cheapest first. Vans in maintenance
    /// stay in the list (shown as unavailable). A signed-in customer can read an archived van they
    /// once booked, so archived vans must be removed here as well as by the database.
    /// </summary>
    public static IReadOnlyList<Vehicle> Visible(IEnumerable<Vehicle> vans) =>
        vans
            .Where(v => v.Status != VehicleStatus.Archived)
            .OrderBy(v => v.DailyRate)
            .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Applies the filter, keeping the incoming order. Search words must all appear in the name.</summary>
    public static IReadOnlyList<Vehicle> Apply(IEnumerable<Vehicle> vans, VanFilter filter)
    {
        var terms = SearchTerms(filter.SearchText);
        var minSeats = filter.MinSeats;
        var transmission = filter.Transmission;
        var minRate = filter.MinDailyRate;
        var maxRate = filter.MaxDailyRate;

        return vans
            .Where(v => terms.All(t => v.Name.Contains(t, StringComparison.OrdinalIgnoreCase)))
            .Where(v => minSeats is null || v.Seats >= minSeats.Value)
            .Where(v => transmission is null || v.Transmission == transmission.Value)
            .Where(v => minRate is null || v.DailyRate >= minRate.Value)
            .Where(v => maxRate is null || v.DailyRate <= maxRate.Value)
            .ToList();
    }

    /// <summary>The seat counts that exist in the fleet, smallest first, for the "N or more seats" choices.</summary>
    public static IReadOnlyList<int> SeatChoices(IEnumerable<Vehicle> vans) =>
        vans.Select(v => v.Seats).Distinct().Order().ToList();

    private static string[] SearchTerms(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
