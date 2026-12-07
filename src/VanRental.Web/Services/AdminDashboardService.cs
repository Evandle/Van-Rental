using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Operator = Supabase.Postgrest.Constants.Operator;

namespace VanRental.Web.Services;

public interface IAdminDashboardService
{
    /// <summary>The dashboard numbers as of today (Philippine date). Only admins can read all of this data.</summary>
    Task<AdminStats> GetStatsAsync();
}

public sealed class AdminDashboardService(Supabase.Client client, IDbCall db, TimeProvider clock)
    : IAdminDashboardService
{
    public async Task<AdminStats> GetStatsAsync()
    {
        var today = PhilippineTime.Today(clock);

        // Four small reads, one after the other, so a lost session is handled once and in order.
        // Each is well under the API's 1000-row limit for a fleet of this size.
        var vans = await db.ExecuteAsync<IReadOnlyList<Vehicle>>(async () =>
            (await client.From<Vehicle>().Get()).Models);

        var pending = await ReservationsWithStatusAsync(ReservationStatus.Pending);
        var confirmed = await ReservationsWithStatusAsync(ReservationStatus.Confirmed);

        var customers = await db.ExecuteAsync<int>(async () =>
            (await client.From<Profile>()
                .Filter("role", Operator.Equals, UserRole.Customer.ToDb())
                .Get()).Models.Count);

        return AdminStatsCalculator.Calculate(pending.Concat(confirmed), vans, customers, today);
    }

    private Task<IReadOnlyList<Reservation>> ReservationsWithStatusAsync(ReservationStatus status) =>
        db.ExecuteAsync<IReadOnlyList<Reservation>>(async () =>
            (await client.From<Reservation>()
                .Filter("status", Operator.Equals, status.ToDb())
                .Get()).Models);
}
