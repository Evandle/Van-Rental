using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public static class BookingTiming
{
    /// <summary>"Starts today", "Starts tomorrow" or "Starts in 5 days" for a pending or confirmed booking that has not started yet; otherwise null.</summary>
    public static string? Upcoming(ReservationStatus status, DateOnly start, DateOnly today)
    {
        if (!BookingList.IsActive(status)) return null;

        var days = start.DayNumber - today.DayNumber;
        return days switch
        {
            < 0 => null,
            0 => "Starts today",
            1 => "Starts tomorrow",
            _ => $"Starts in {days} days",
        };
    }
}
