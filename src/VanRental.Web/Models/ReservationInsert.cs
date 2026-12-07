using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace VanRental.Web.Models;

/// <summary>
/// What a customer sends when requesting a reservation. Only these columns: customer, status,
/// price and decision fields are filled in by the database and can never be chosen by the browser.
/// </summary>
[Table("reservations")]
public sealed class ReservationInsert : BaseModel
{
    [Column("vehicle_id")] public Guid VehicleId { get; set; }
    [Column("start_date")] public DateOnly StartDate { get; set; }
    [Column("end_date")] public DateOnly EndDate { get; set; }
    [Column("contact_phone")] public string ContactPhone { get; set; } = string.Empty;
    [Column("customer_notes")] public string? CustomerNotes { get; set; }
}
