using VanRental.Web.Helpers;

namespace VanRental.Web.Models;

/// <summary>A payment with the booking it belongs to, for the admin payments list. The booking is null if it cannot be read.</summary>
public sealed record AdminPayment(Payment Payment, AdminBooking? Booking);

/// <summary>One reservation with all its payments and the money worked out from them.</summary>
public sealed record ReservationPaymentsData(AdminBooking Booking, IReadOnlyList<Payment> Payments)
{
    /// <summary>Deposits plus rental payments minus refunds, ignoring voided rows (the same maths as the database view).</summary>
    public decimal AmountPaid =>
        PaymentMath.AmountPaid(Payments.Select(p => new PaymentEntry(p.Kind, p.Amount, p.Status)));

    /// <summary>Total minus amount paid. Negative means overpaid.</summary>
    public decimal BalanceDue => PaymentMath.BalanceDue(Booking.Reservation.TotalAmount, AmountPaid);

    public PaymentState State => PaymentMath.StateOf(Booking.Reservation.TotalAmount, AmountPaid);
}
