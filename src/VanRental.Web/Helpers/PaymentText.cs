using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>Words shown to staff for payment values (the database labels are not meant for reading).</summary>
public static class PaymentText
{
    public static string Of(PaymentKind kind) => kind switch
    {
        PaymentKind.Deposit => "Deposit",
        PaymentKind.RentalPayment => "Rental payment",
        PaymentKind.Refund => "Refund",
        _ => kind.ToString(),
    };

    public static string Of(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Cash",
        PaymentMethod.BankTransfer => "Bank transfer",
        PaymentMethod.EWallet => "E-wallet",
        PaymentMethod.Other => "Other",
        _ => method.ToString(),
    };

    public static string Of(PaymentStatus status) => status switch
    {
        PaymentStatus.Recorded => "Recorded",
        PaymentStatus.Voided => "Voided",
        _ => status.ToString(),
    };

    public static string Of(PaymentState state) => state switch
    {
        PaymentState.Unpaid => "Unpaid",
        PaymentState.Partial => "Partly paid",
        PaymentState.Paid => "Paid",
        _ => state.ToString(),
    };

    /// <summary>The amount with its direction: a refund is money going back out, so it is shown as negative.</summary>
    public static decimal Signed(Payment payment) =>
        payment.Kind == PaymentKind.Refund ? -payment.Amount : payment.Amount;
}
