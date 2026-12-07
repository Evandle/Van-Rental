using System.Globalization;
using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public sealed record VanUtilizationRow(Vehicle Van, int Bookings, int DaysBooked, int DaysInPeriod, decimal Percent);

public sealed record RentalRow(AdminBooking Booking, int DaysInPeriod);

public sealed record RevenueRow(PaymentMethod Method, decimal Collected, decimal Refunded, decimal Net);

public sealed record BalanceRow(AdminBooking Booking, decimal AmountPaid, decimal BalanceDue, PaymentState State);

/// <summary>Everything the reports page shows for one period.</summary>
public sealed record ReportData(
    DateRange Period,
    DateOnly AsOf,
    IReadOnlyList<VanUtilizationRow> Utilization,
    decimal OverallUtilizationPercent,
    int TotalDaysBooked,
    IReadOnlyList<RentalRow> Rentals,
    IReadOnlyList<RevenueRow> Revenue,
    decimal RevenueNet,
    IReadOnlyList<BalanceRow> Outstanding,
    decimal OutstandingTotal);

/// <summary>
/// The rental reports, worked out from plain lists. Pure logic with no Supabase types.
/// A day counts as "booked" when a confirmed or completed reservation covers it (the same reservations that
/// block a van). Revenue is the recorded payments dated inside the period, refunds taken off. Outstanding
/// balances are confirmed and completed bookings that still owe money, as of today.
/// </summary>
public static class ReportCalculator
{
    public static ReportData Build(
        DateRange period,
        DateOnly today,
        IEnumerable<Vehicle> vans,
        IEnumerable<AdminBooking> bookings,
        IEnumerable<Payment> payments)
    {
        var agreed = bookings.Where(b => AvailabilityRules.Blocks(b.Reservation.Status)).ToList();
        var recorded = payments.Where(p => p.Status == PaymentStatus.Recorded).ToList();

        // ---- van utilization ----
        var rows = new List<VanUtilizationRow>();
        foreach (var van in vans)
        {
            var mine = agreed.Where(b => b.Reservation.VehicleId == van.Id).ToList();
            var days = 0;
            var count = 0;
            foreach (var b in mine)
            {
                if (Overlap(period, b.Reservation) is { } shared)
                {
                    days += shared.Days;
                    count++;
                }
            }

            // An archived van only appears if it was actually rented in this period.
            if (van.Status == VehicleStatus.Archived && count == 0) continue;

            rows.Add(new VanUtilizationRow(van, count, days, period.Days, Percent(days, period.Days)));
        }

        var ordered = rows
            .OrderByDescending(r => r.Percent)
            .ThenBy(r => r.Van.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var totalDays = ordered.Sum(r => r.DaysBooked);
        var overall = Percent(totalDays, ordered.Count * period.Days);

        // ---- rentals in the period ----
        var rentals = agreed
            .Select(b => (Booking: b, Shared: Overlap(period, b.Reservation)))
            .Where(x => x.Shared is not null)
            .OrderBy(x => x.Booking.Reservation.StartDate)
            .ThenBy(x => x.Booking.Reservation.CreatedAt)
            .Select(x => new RentalRow(x.Booking, x.Shared!.Value.Days))
            .ToList();

        // ---- revenue collected (payments dated inside the period) ----
        var revenue = recorded
            .Where(p => period.Contains(p.PaidAt))
            .GroupBy(p => p.Method)
            .Select(g =>
            {
                var collected = g.Where(p => p.Kind != PaymentKind.Refund).Sum(p => p.Amount);
                var refunded = g.Where(p => p.Kind == PaymentKind.Refund).Sum(p => p.Amount);
                return new RevenueRow(g.Key, collected, refunded, collected - refunded);
            })
            .OrderByDescending(r => r.Net)
            .ThenBy(r => r.Method)
            .ToList();

        // ---- outstanding balances (all time, as of today) ----
        var paidByReservation = recorded
            .GroupBy(p => p.ReservationId)
            .ToDictionary(
                g => g.Key,
                g => PaymentMath.AmountPaid(g.Select(p => new PaymentEntry(p.Kind, p.Amount, p.Status))));

        var outstanding = agreed
            .Select(b =>
            {
                var paid = paidByReservation.GetValueOrDefault(b.Reservation.Id);
                var balance = PaymentMath.BalanceDue(b.Reservation.TotalAmount, paid);
                return new BalanceRow(b, paid, balance, PaymentMath.StateOf(b.Reservation.TotalAmount, paid));
            })
            .Where(r => r.BalanceDue > 0)
            .OrderByDescending(r => r.BalanceDue)
            .ThenBy(r => r.Booking.Reservation.StartDate)
            .ToList();

        return new ReportData(
            period, today, ordered, overall, totalDays, rentals,
            revenue, revenue.Sum(r => r.Net),
            outstanding, outstanding.Sum(r => r.BalanceDue));
    }

    /// <summary>Percentage rounded to one decimal place; 0 when there is nothing to divide by.</summary>
    public static decimal Percent(int part, int whole) =>
        whole <= 0 ? 0m : decimal.Round(part * 100m / whole, 1, MidpointRounding.AwayFromZero);

    private static DateRange? Overlap(DateRange period, Reservation r) =>
        new DateRange(r.StartDate, r.EndDate).Intersect(period);
}

/// <summary>Choosing the period for a report.</summary>
public static class ReportRanges
{
    public const int MaxDays = 366;

    public static DateRange ThisMonth(DateOnly today)
    {
        var first = new DateOnly(today.Year, today.Month, 1);
        return new DateRange(first, first.AddMonths(1).AddDays(-1));
    }

    public static DateRange LastMonth(DateOnly today)
    {
        var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        return new DateRange(first, first.AddMonths(1).AddDays(-1));
    }

    public static DateRange Last30Days(DateOnly today) => new(today.AddDays(-29), today);

    /// <summary>
    /// Reads ?from= and ?to= (yyyy-MM-dd). Neither given means this month. A problem comes back as a plain sentence,
    /// together with this month as the period to fall back to.
    /// </summary>
    public static (DateRange Period, string? Error) Resolve(string? from, string? to, DateOnly today)
    {
        var fallback = ThisMonth(today);
        if (string.IsNullOrWhiteSpace(from) && string.IsNullOrWhiteSpace(to)) return (fallback, null);

        if (!TryParse(from, out var start) || !TryParse(to, out var end))
            return (fallback, "Please choose both a start date and an end date.");
        if (end < start)
            return (fallback, "The end date must be on or after the start date.");

        var period = new DateRange(start, end);
        if (period.Days > MaxDays)
            return (fallback, $"Please choose a period of at most {MaxDays} days.");

        return (period, null);
    }

    private static bool TryParse(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}

public static class ReportText
{
    /// <summary>62.5 becomes "62.5%".</summary>
    public static string Percent(decimal value) =>
        value.ToString("0.0", CultureInfo.InvariantCulture) + "%";
}
