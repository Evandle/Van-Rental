using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace VanRental.Web.Models;

/// <summary>What an admin sends when recording a payment. Status starts as "recorded" by default.</summary>
[Table("payments")]
public sealed class PaymentInsert : BaseModel
{
    [Column("reservation_id")] public Guid ReservationId { get; set; }
    [Column("amount")] public decimal Amount { get; set; }
    [Column("kind")] public PaymentKind Kind { get; set; }
    [Column("method")] public PaymentMethod Method { get; set; }
    [Column("reference_no")] public string? ReferenceNo { get; set; }
    [Column("paid_at")] public DateOnly PaidAt { get; set; }
    [Column("notes")] public string? Notes { get; set; }

    /// <summary>Must be the signed-in admin's own id; the database refuses anything else.</summary>
    [Column("recorded_by")] public Guid RecordedBy { get; set; }
}
