using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace VanRental.Web.Models;

/// <summary>
/// Read model for public.reservations. Never send this whole object back to the database:
/// rental_days is generated, and price/status/decision columns are filled by the server.
/// Writes use small purpose-built models (added in Phase 3).
/// </summary>
[Table("reservations")]
public sealed class Reservation : BaseModel
{
    [PrimaryKey("id")] public Guid Id { get; set; }
    [Column("customer_id")] public Guid CustomerId { get; set; }
    [Column("vehicle_id")] public Guid VehicleId { get; set; }
    [Column("start_date")] public DateOnly StartDate { get; set; }
    [Column("end_date")] public DateOnly EndDate { get; set; }
    [Column("rental_days")] public int RentalDays { get; set; }
    [Column("daily_rate_at_booking")] public decimal DailyRateAtBooking { get; set; }
    [Column("total_amount")] public decimal TotalAmount { get; set; }
    [Column("status")] public ReservationStatus Status { get; set; }
    [Column("contact_phone")] public string ContactPhone { get; set; } = string.Empty;
    [Column("customer_notes")] public string? CustomerNotes { get; set; }
    [Column("admin_notes")] public string? AdminNotes { get; set; }
    [Column("decided_by")] public Guid? DecidedBy { get; set; }
    [Column("decided_at")] public DateTimeOffset? DecidedAt { get; set; }
    [Column("created_at")] public DateTimeOffset CreatedAt { get; set; }
    [Column("updated_at")] public DateTimeOffset UpdatedAt { get; set; }
}
