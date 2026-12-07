using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace VanRental.Web.Models;

/// <summary>Read model for public.vehicles.</summary>
[Table("vehicles")]
public sealed class Vehicle : BaseModel
{
    [PrimaryKey("id")] public Guid Id { get; set; }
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
    [Column("created_at")] public DateTimeOffset CreatedAt { get; set; }
    [Column("updated_at")] public DateTimeOffset UpdatedAt { get; set; }
}
