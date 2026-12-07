using VanRental.Web.Helpers;
using VanRental.Web.Models;

namespace VanRental.Web.Services;

public interface IReportService
{
    /// <summary>The rental reports for a period (both days count). Outstanding balances are always as of today.</summary>
    Task<ReportData> GetAsync(DateRange period);
}

public sealed class ReportService(
    Supabase.Client client,
    IDbCall db,
    IReservationAdminService reservations,
    IVehicleAdminService vans,
    TimeProvider clock) : IReportService
{
    public async Task<ReportData> GetAsync(DateRange period)
    {
        if (!period.IsValid || period.Days > ReportRanges.MaxDays)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Validation,
                $"Please choose a period of 1 to {ReportRanges.MaxDays} days."));
        }

        var bookings = await reservations.GetAllAsync();
        var fleet = await vans.GetAllAsync();
        var payments = await db.ExecuteAsync<IReadOnlyList<Payment>>(async () =>
            (await client.From<Payment>().Get()).Models);

        return ReportCalculator.Build(period, PhilippineTime.Today(clock), fleet, bookings, payments);
    }
}
