using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>The words a customer sees for each booking status.</summary>
public static class BookingText
{
    public static string Label(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "Pending",
        ReservationStatus.Confirmed => "Confirmed",
        ReservationStatus.Completed => "Completed",
        ReservationStatus.Cancelled => "Cancelled",
        ReservationStatus.Rejected => "Rejected",
        _ => status.ToString(),
    };

    public static string Explain(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "Our staff are reviewing your request. It does not hold the van until it is confirmed.",
        ReservationStatus.Confirmed => "Your booking is confirmed, and the van is held for your dates.",
        ReservationStatus.Completed => "This rental is finished. Thank you for choosing us.",
        ReservationStatus.Cancelled => "This booking was cancelled.",
        ReservationStatus.Rejected => "We could not accept this request.",
        _ => string.Empty,
    };

    /// <summary>Customers can only cancel their own booking while it is pending.</summary>
    public static bool CanCancel(ReservationStatus status) => StatusFlow.CustomerCanCancel(status);
}
