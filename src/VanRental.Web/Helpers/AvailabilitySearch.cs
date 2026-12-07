using System.Text.Json;
using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public sealed record AvailableVan(Vehicle Van, int Days, decimal Total);

public sealed record AvailabilityResult(DateRange Range, IReadOnlyList<AvailableVan> Available, int UnavailableCount)
{
    public int Days => RentalPricing.RentalDays(Range.Start, Range.End);
}

/// <summary>Joins the database's list of free vans to the catalog and prices each one. No Supabase types here.</summary>
public static class AvailabilitySearch
{
    /// <summary>
    /// Reads the ids from the get_available_vehicles answer (a JSON list of van objects).
    /// An empty answer means no vans; an answer that is not a list throws <see cref="FormatException"/>.
    /// </summary>
    public static IReadOnlySet<Guid> ParseIds(string? json)
    {
        var ids = new HashSet<Guid>();
        if (string.IsNullOrWhiteSpace(json)) return ids;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("The availability answer was not a list.");
            }

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object &&
                    item.TryGetProperty("id", out var idProperty) &&
                    idProperty.ValueKind == JsonValueKind.String &&
                    Guid.TryParse(idProperty.GetString(), out var id))
                {
                    ids.Add(id);
                }
            }
        }
        catch (JsonException ex)
        {
            throw new FormatException("The availability answer could not be read.", ex);
        }

        return ids;
    }

    /// <summary>
    /// The catalog vans the database says are free, each with its total for the period, in the
    /// catalog's order. A van in maintenance is never listed as free, even if its id is in the answer.
    /// <see cref="AvailabilityResult.UnavailableCount"/> counts the other listed vans.
    /// </summary>
    public static AvailabilityResult Build(IEnumerable<Vehicle> catalog, IReadOnlySet<Guid> freeIds, DateRange range)
    {
        var days = RentalPricing.RentalDays(range.Start, range.End);
        var listed = catalog.Where(v => v.Status != VehicleStatus.Archived).ToList();

        var available = listed
            .Where(v => v.Status == VehicleStatus.Available && freeIds.Contains(v.Id))
            .Select(v => new AvailableVan(v, days, RentalPricing.Total(days, v.DailyRate)))
            .ToList();

        return new AvailabilityResult(range, available, listed.Count - available.Count);
    }
}
