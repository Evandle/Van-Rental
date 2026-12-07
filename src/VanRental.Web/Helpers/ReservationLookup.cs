using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public static class ReservationLookup
{
    /// <summary>The newest reservation for this van and these exact dates, or null if there is none.</summary>
    public static Reservation? FindNewest(IEnumerable<Reservation> mine, Guid vehicleId, DateOnly start, DateOnly end) =>
        mine
            .Where(r => r.VehicleId == vehicleId && r.StartDate == start && r.EndDate == end)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefault();
}
