namespace VanRental.Web.Models;

/// <summary>A reservation together with its van. The van is null if it can no longer be read.</summary>
public sealed record BookingView(Reservation Reservation, Vehicle? Van)
{
    public string VanName => Van?.Name ?? "Van no longer available";
}
