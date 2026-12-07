namespace VanRental.Web.Models;

/// <summary>A reservation with its customer and van, for the admin screens. Either may be null if it cannot be read.</summary>
public sealed record AdminBooking(Reservation Reservation, Profile? Customer, Vehicle? Van)
{
    public string CustomerName =>
        !string.IsNullOrWhiteSpace(Customer?.FullName) ? Customer!.FullName
        : !string.IsNullOrWhiteSpace(Customer?.Email) ? Customer!.Email
        : "Unknown customer";

    public string VanName => Van?.Name ?? "Unknown van";
}
