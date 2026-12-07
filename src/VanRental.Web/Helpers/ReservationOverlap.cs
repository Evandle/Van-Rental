using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>Other reservations for the same van on the same days, to help an admin decide.</summary>
public static class ReservationOverlap
{
    /// <summary>Pending, confirmed and completed reservations for the same van that share at least one day (both days count).</summary>
    public static IReadOnlyList<Reservation> Competing(Reservation target, IEnumerable<Reservation> others)
    {
        var range = new DateRange(target.StartDate, target.EndDate);
        return others
            .Where(o => o.Id != target.Id
                        && o.VehicleId == target.VehicleId
                        && (BookingList.IsActive(o.Status) || o.Status == ReservationStatus.Completed)
                        && new DateRange(o.StartDate, o.EndDate).Overlaps(range))
            .OrderBy(o => o.StartDate)
            .ThenBy(o => o.CreatedAt)
            .ToList();
    }

    /// <summary>True if one of them is already confirmed or completed, so the database will refuse to confirm this one.</summary>
    public static bool HasBlockingConflict(Reservation target, IEnumerable<Reservation> others) =>
        Competing(target, others).Any(o => AvailabilityRules.Blocks(o.Status));
}
