using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public enum StatTone { Neutral, Attention, Warning }

/// <summary>The numbers on the admin dashboard.</summary>
public sealed record AdminStats(
    DateOnly AsOf,
    int PendingRequests,
    int? OldestPendingDays,
    int ActiveRentals,
    int PickUpsToday,
    int ReturnsToday,
    int UpcomingConfirmed,
    int NeedsClosing,
    int VansAvailable,
    int VansInMaintenance,
    int VansArchived,
    int Customers);

/// <summary>
/// Works out the dashboard numbers from plain lists. Pure logic with no Supabase types. "Today" is the
/// Philippine date. Only pending and confirmed reservations are counted, so passing in other statuses is harmless.
/// </summary>
public static class AdminStatsCalculator
{
    public static AdminStats Calculate(
        IEnumerable<Reservation> reservations,
        IEnumerable<Vehicle> vans,
        int customers,
        DateOnly today)
    {
        var all = reservations.ToList();
        var pending = all.Where(r => r.Status == ReservationStatus.Pending).ToList();
        var confirmed = all.Where(r => r.Status == ReservationStatus.Confirmed).ToList();

        int? oldestPendingDays = null;
        if (pending.Count > 0)
        {
            var oldest = pending.Min(r => r.CreatedAt);
            oldestPendingDays = Math.Max(0, today.DayNumber - PhilippineTime.Today(oldest).DayNumber);
        }

        var vanList = vans.ToList();

        return new AdminStats(
            AsOf: today,
            PendingRequests: pending.Count,
            OldestPendingDays: oldestPendingDays,
            ActiveRentals: confirmed.Count(r => r.StartDate <= today && r.EndDate >= today),
            PickUpsToday: confirmed.Count(r => r.StartDate == today),
            ReturnsToday: confirmed.Count(r => r.EndDate == today),
            UpcomingConfirmed: confirmed.Count(r => r.StartDate > today),
            NeedsClosing: confirmed.Count(r => r.EndDate < today),
            VansAvailable: vanList.Count(v => v.Status == VehicleStatus.Available),
            VansInMaintenance: vanList.Count(v => v.Status == VehicleStatus.Maintenance),
            VansArchived: vanList.Count(v => v.Status == VehicleStatus.Archived),
            Customers: customers);
    }
}

/// <summary>Words for the dashboard cards.</summary>
public static class AdminStatsText
{
    public static string OldestPending(int? days) => days switch
    {
        null => "Nothing is waiting",
        0 => "The oldest request came in today",
        1 => "The oldest request is 1 day old",
        _ => $"The oldest request is {days} days old",
    };

    public static string VanBreakdown(AdminStats stats) =>
        $"{stats.VansInMaintenance} in maintenance, {stats.VansArchived} archived";
}
