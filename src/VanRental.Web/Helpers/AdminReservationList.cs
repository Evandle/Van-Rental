using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public enum ReservationFilter { Pending, Confirmed, Completed, Cancelled, Rejected, All }

/// <summary>Which reservations each admin tab shows, in what order, and how a search narrows them. Pure logic.</summary>
public static class AdminReservationList
{
    /// <summary>Reads ?status= from the address. Anything unknown, or nothing, means Pending (the queue to work through).</summary>
    public static ReservationFilter ParseFilter(string? text) => text?.Trim().ToLowerInvariant() switch
    {
        "confirmed" => ReservationFilter.Confirmed,
        "completed" => ReservationFilter.Completed,
        "cancelled" => ReservationFilter.Cancelled,
        "rejected" => ReservationFilter.Rejected,
        "all" => ReservationFilter.All,
        _ => ReservationFilter.Pending,
    };

    public static string ToQuery(ReservationFilter filter) => filter.ToString().ToLowerInvariant();

    public static IReadOnlyList<AdminBooking> Apply(IEnumerable<AdminBooking> items, ReservationFilter filter, string? search)
    {
        var terms = string.IsNullOrWhiteSpace(search)
            ? []
            : search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var matching = items
            .Where(b => Matches(b.Reservation.Status, filter))
            .Where(b => terms.All(t => SearchText(b).Contains(t, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        return filter switch
        {
            // The queue is first come, first served: the oldest request first.
            ReservationFilter.Pending => matching.OrderBy(b => b.Reservation.CreatedAt).ToList(),
            // Confirmed: the soonest trip first.
            ReservationFilter.Confirmed => matching.OrderBy(b => b.Reservation.StartDate).ThenBy(b => b.Reservation.CreatedAt).ToList(),
            // History and "all": newest first.
            _ => matching.OrderByDescending(b => b.Reservation.CreatedAt).ToList(),
        };
    }

    public static int Count(IEnumerable<AdminBooking> items, ReservationFilter filter) =>
        items.Count(b => Matches(b.Reservation.Status, filter));

    private static bool Matches(ReservationStatus status, ReservationFilter filter) => filter switch
    {
        ReservationFilter.Pending => status == ReservationStatus.Pending,
        ReservationFilter.Confirmed => status == ReservationStatus.Confirmed,
        ReservationFilter.Completed => status == ReservationStatus.Completed,
        ReservationFilter.Cancelled => status == ReservationStatus.Cancelled,
        ReservationFilter.Rejected => status == ReservationStatus.Rejected,
        _ => true,
    };

    // Customer name, email, phone, van name, plate and the booking reference are all searchable.
    private static string SearchText(AdminBooking b) =>
        string.Join(' ',
            b.Customer?.FullName, b.Customer?.Email, b.Customer?.Phone, b.Reservation.ContactPhone,
            b.Van?.Name, b.Van?.PlateNumber, BookingReference.Of(b.Reservation.Id));
}
