using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Operator = Supabase.Postgrest.Constants.Operator;

namespace VanRental.Web.Services;

public interface IVehicleService
{
    /// <summary>The vans listed in the catalog: not archived, cheapest first.</summary>
    Task<IReadOnlyList<Vehicle>> GetCatalogAsync();

    /// <summary>One van by id, or null if it does not exist or is archived. For booking.</summary>
    Task<Vehicle?> GetAsync(Guid id);

    /// <summary>
    /// Every van the signed-in user is allowed to read, including an archived van they once booked.
    /// For showing van names on bookings; never use it to list vans for booking.
    /// </summary>
    Task<IReadOnlyList<Vehicle>> GetAllReadableAsync();

    /// <summary>One van the user may read, archived or not, or null. For showing a booking.</summary>
    Task<Vehicle?> GetReadableAsync(Guid id);
}

public sealed class VehicleService(Supabase.Client client, IDbCall db) : IVehicleService
{
    public Task<IReadOnlyList<Vehicle>> GetCatalogAsync() =>
        db.ExecuteAsync<IReadOnlyList<Vehicle>>(async () =>
        {
            var vans = (await client.From<Vehicle>().Get()).Models;
            return VanCatalog.Visible(vans);
        });

    public async Task<Vehicle?> GetAsync(Guid id)
    {
        var van = await GetReadableAsync(id);

        // A customer may still read an archived van they once booked; it can never be reserved or listed.
        return van is { Status: not VehicleStatus.Archived } ? van : null;
    }

    public Task<IReadOnlyList<Vehicle>> GetAllReadableAsync() =>
        db.ExecuteAsync<IReadOnlyList<Vehicle>>(async () =>
            (await client.From<Vehicle>().Get()).Models
                .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                .ToList());

    public Task<Vehicle?> GetReadableAsync(Guid id) =>
        db.ExecuteAsync<Vehicle?>(async () =>
            (await client.From<Vehicle>()
                .Filter("id", Operator.Equals, id.ToString())
                .Get()).Models.FirstOrDefault());
}
