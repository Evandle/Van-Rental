using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public enum BookingTab { All, Active, Past }

/// <summary>Which bookings each tab shows, and in what order. Pure logic, no Supabase types.</summary>
public static class BookingList
{
    /// <summary>Pending and confirmed bookings are active; everything else is history.</summary>
    public static bool IsActive(ReservationStatus status) =>
        status is ReservationStatus.Pending or ReservationStatus.Confirmed;

    public static IReadOnlyList<BookingView> Apply(IEnumerable<BookingView> bookings, BookingTab tab) => tab switch
    {
        // Active: the soonest trip first.
        BookingTab.Active => bookings
            .Where(b => IsActive(b.Reservation.Status))
            .OrderBy(b => b.Reservation.StartDate)
            .ThenBy(b => b.Reservation.CreatedAt)
            .ToList(),

        // Past: the most recent first.
        BookingTab.Past => bookings
            .Where(b => !IsActive(b.Reservation.Status))
            .OrderByDescending(b => b.Reservation.EndDate)
            .ThenByDescending(b => b.Reservation.CreatedAt)
            .ToList(),

        // All: newest request first.
        _ => bookings
            .OrderByDescending(b => b.Reservation.CreatedAt)
            .ToList(),
    };

    public static int Count(IEnumerable<BookingView> bookings, BookingTab tab) => Apply(bookings, tab).Count;
}
