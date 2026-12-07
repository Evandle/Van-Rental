using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public enum PaymentFilter { Recorded, Voided, All }

/// <summary>Which payments the admin list shows, in what order, and what they add up to. Pure logic.</summary>
public static class AdminPaymentList
{
    public static PaymentFilter ParseFilter(string? text) => text?.Trim().ToLowerInvariant() switch
    {
        "voided" => PaymentFilter.Voided,
        "all" => PaymentFilter.All,
        _ => PaymentFilter.Recorded,
    };

    public static string ToQuery(PaymentFilter filter) => filter.ToString().ToLowerInvariant();

    public static IReadOnlyList<AdminPayment> Apply(IEnumerable<AdminPayment> items, PaymentFilter filter, string? search)
    {
        var terms = string.IsNullOrWhiteSpace(search)
            ? []
            : search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return items
            .Where(p => Matches(p.Payment.Status, filter))
            .Where(p => terms.All(t => SearchText(p).Contains(t, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(p => p.Payment.PaidAt)
            .ThenByDescending(p => p.Payment.CreatedAt)
            .ToList();
    }

    public static int Count(IEnumerable<AdminPayment> items, PaymentFilter filter) =>
        items.Count(p => Matches(p.Payment.Status, filter));

    /// <summary>Money in minus money out for recorded payments only (voided ones never count).</summary>
    public static decimal NetRecorded(IEnumerable<AdminPayment> items) =>
        items.Where(p => p.Payment.Status == PaymentStatus.Recorded).Sum(p => PaymentText.Signed(p.Payment));

    private static bool Matches(PaymentStatus status, PaymentFilter filter) => filter switch
    {
        PaymentFilter.Recorded => status == PaymentStatus.Recorded,
        PaymentFilter.Voided => status == PaymentStatus.Voided,
        _ => true,
    };

    private static string SearchText(AdminPayment p) =>
        string.Join(' ',
            p.Booking is null ? null : BookingReference.Of(p.Booking.Reservation.Id),
            p.Booking?.CustomerName, p.Booking?.VanName,
            p.Payment.ReferenceNo, p.Payment.Notes,
            PaymentText.Of(p.Payment.Kind), PaymentText.Of(p.Payment.Method));
}
