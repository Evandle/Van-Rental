using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace VanRental.Web.Models;

/// <summary>Read model for public.payments. Updates may only change status, notes, reference_no.</summary>
[Table("payments")]
public sealed class Payment : BaseModel
{
    [PrimaryKey("id")] public Guid Id { get; set; }
    [Column("reservation_id")] public Guid ReservationId { get; set; }
    [Column("amount")] public decimal Amount { get; set; }
    [Column("kind")] public PaymentKind Kind { get; set; }
    [Column("method")] public PaymentMethod Method { get; set; }
    [Column("reference_no")] public string? ReferenceNo { get; set; }
    [Column("paid_at")] public DateOnly PaidAt { get; set; }
    [Column("notes")] public string? Notes { get; set; }
    [Column("status")] public PaymentStatus Status { get; set; }
    [Column("recorded_by")] public Guid RecordedBy { get; set; }
    [Column("created_at")] public DateTimeOffset CreatedAt { get; set; }
    [Column("updated_at")] public DateTimeOffset UpdatedAt { get; set; }
}
