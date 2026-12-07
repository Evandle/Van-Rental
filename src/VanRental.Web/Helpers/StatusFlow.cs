using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>
/// Which reservation status changes are allowed. Mirrors the database trigger, and tells the admin
/// screens which buttons to show.
/// pending -> confirmed | rejected | cancelled;  confirmed -> completed | cancelled;  nothing else.
/// </summary>
public static class StatusFlow
{
    public static IReadOnlyList<ReservationStatus> NextStatuses(ReservationStatus from) => from switch
    {
        ReservationStatus.Pending => new[] { ReservationStatus.Confirmed, ReservationStatus.Rejected, ReservationStatus.Cancelled },
        ReservationStatus.Confirmed => new[] { ReservationStatus.Completed, ReservationStatus.Cancelled },
        _ => Array.Empty<ReservationStatus>(),
    };

    public static bool CanChange(ReservationStatus from, ReservationStatus to) =>
        NextStatuses(from).Contains(to);

    public static bool IsFinal(ReservationStatus status) => NextStatuses(status).Count == 0;

    /// <summary>Customers can only cancel their own reservation while it is pending.</summary>
    public static bool CustomerCanCancel(ReservationStatus status) => status == ReservationStatus.Pending;

    /// <summary>The database refuses to reject a request without a reason.</summary>
    public static bool RequiresReason(ReservationStatus to) => to == ReservationStatus.Rejected;

    /// <summary>Van and dates can only change while the reservation is pending or confirmed.</summary>
    public static bool CanChangeVanOrDates(ReservationStatus status) =>
        status is ReservationStatus.Pending or ReservationStatus.Confirmed;
}
