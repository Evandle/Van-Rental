using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace VanRental.Web.Models;

/// <summary>Read model for the view public.reservation_balances (admins only get rows).</summary>
[Table("reservation_balances")]
public sealed class ReservationBalance : BaseModel
{
    [PrimaryKey("reservation_id")] public Guid ReservationId { get; set; }
    [Column("total_amount")] public decimal TotalAmount { get; set; }
    [Column("amount_paid")] public decimal AmountPaid { get; set; }
    [Column("balance_due")] public decimal BalanceDue { get; set; }

    /// <summary>"unpaid", "partial" or "paid". Plain text in the view, not a Postgres enum.</summary>
    [Column("payment_state")] public string PaymentState { get; set; } = string.Empty;
}
