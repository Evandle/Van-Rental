using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public enum PaymentState { Unpaid, Partial, Paid }

public readonly record struct PaymentEntry(PaymentKind Kind, decimal Amount, PaymentStatus Status);

/// <summary>
/// Same maths as the reservation_balances view: amount paid = deposits + rental payments - refunds,
/// ignoring voided rows; balance due = total - amount paid (negative means overpaid).
/// </summary>
public static class PaymentMath
{
    public static decimal AmountPaid(IEnumerable<PaymentEntry> payments) =>
        payments
            .Where(p => p.Status == PaymentStatus.Recorded)
            .Sum(p => p.Kind == PaymentKind.Refund ? -p.Amount : p.Amount);

    public static decimal BalanceDue(decimal total, decimal amountPaid) => total - amountPaid;

    public static PaymentState StateOf(decimal total, decimal amountPaid) =>
        amountPaid <= 0 ? PaymentState.Unpaid
        : amountPaid < total ? PaymentState.Partial
        : PaymentState.Paid;

    /// <summary>Reads the view's payment_state text ("unpaid", "partial", "paid").</summary>
    public static PaymentState Parse(string? databaseText) => databaseText?.Trim().ToLowerInvariant() switch
    {
        "paid" => PaymentState.Paid,
        "partial" => PaymentState.Partial,
        _ => PaymentState.Unpaid,
    };
}
