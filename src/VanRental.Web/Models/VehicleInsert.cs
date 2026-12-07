using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace VanRental.Web.Models;

/// <summary>What an admin sends when adding a van. The id and timestamps are filled in by the database.</summary>
[Table("vehicles")]
public sealed class VehicleInsert : BaseModel
{
    [Column("name")] public string Name { get; set; } = string.Empty;
    [Column("plate_number")] public string PlateNumber { get; set; } = string.Empty;
    [Column("seats")] public int Seats { get; set; }
    [Column("transmission")] public TransmissionType Transmission { get; set; }
    [Column("fuel_type")] public FuelType FuelType { get; set; }
    [Column("description")] public string? Description { get; set; }
    [Column("image_url")] public string? ImageUrl { get; set; }
    [Column("daily_rate")] public decimal DailyRate { get; set; }
    [Column("deposit_amount")] public decimal DepositAmount { get; set; }
    [Column("status")] public VehicleStatus Status { get; set; }
}
