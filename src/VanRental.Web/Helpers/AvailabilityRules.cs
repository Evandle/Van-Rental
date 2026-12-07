using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public readonly record struct BookedPeriod(ReservationStatus Status, DateRange Range);

/// <summary>
/// Which reservations block a van. Mirrors the database: confirmed and completed reservations block
/// the van; pending, cancelled and rejected ones never do, so several customers can request the
/// same dates. The database also refuses to confirm an overlapping booking.
/// </summary>
public static class AvailabilityRules
{
    public static bool Blocks(ReservationStatus status) =>
        status is ReservationStatus.Confirmed or ReservationStatus.Completed;

    public static bool HasBlockingOverlap(IEnumerable<BookedPeriod> existing, DateRange requested) =>
        existing.Any(p => Blocks(p.Status) && p.Range.Overlaps(requested));

    /// <summary>Vans in maintenance or archived never show as available.</summary>
    public static bool IsBookable(VehicleStatus status) => status == VehicleStatus.Available;

    public static bool IsAvailable(VehicleStatus vanStatus, IEnumerable<BookedPeriod> existing, DateRange requested) =>
        IsBookable(vanStatus) && !HasBlockingOverlap(existing, requested);
}
