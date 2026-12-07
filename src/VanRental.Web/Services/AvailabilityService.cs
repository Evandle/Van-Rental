using VanRental.Web.Helpers;

namespace VanRental.Web.Services;

public interface IAvailabilityService
{
    /// <summary>The listed vans that are free for every day from start to end (both days count), with their totals.</summary>
    Task<AvailabilityResult> CheckAsync(DateOnly start, DateOnly end);

    /// <summary>Is this one van free for every day from start to end?</summary>
    Task<bool> IsFreeAsync(Guid vehicleId, DateOnly start, DateOnly end);
}

public sealed class AvailabilityService(
    Supabase.Client client,
    IDbCall db,
    IVehicleService vehicles,
    TimeProvider clock) : IAvailabilityService
{
    public async Task<AvailabilityResult> CheckAsync(DateOnly start, DateOnly end)
    {
        EnsureValid(start, end);

        var catalog = await vehicles.GetCatalogAsync();
        var freeIds = await FreeIdsAsync(start, end);
        return AvailabilitySearch.Build(catalog, freeIds, new DateRange(start, end));
    }

    public async Task<bool> IsFreeAsync(Guid vehicleId, DateOnly start, DateOnly end)
    {
        EnsureValid(start, end);

        var freeIds = await FreeIdsAsync(start, end);
        return freeIds.Contains(vehicleId);
    }

    private void EnsureValid(DateOnly start, DateOnly end)
    {
        var problem = RentalDates.Validate(start, end, PhilippineTime.Today(clock));
        if (problem is not null)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Validation, problem));
        }
    }

    // The function runs with the database's own rules: only confirmed or completed reservations
    // block a van, and vans in maintenance or archived are never returned.
    private async Task<IReadOnlySet<Guid>> FreeIdsAsync(DateOnly start, DateOnly end)
    {
        var json = await db.ExecuteAsync(async () =>
        {
            var response = await client.Rpc("get_available_vehicles", new Dictionary<string, object>
            {
                ["p_start"] = start.ToDb(),
                ["p_end"] = end.ToDb(),
            });
            return response.Content ?? "[]";
        });

        return AvailabilitySearch.ParseIds(json);
    }
}
