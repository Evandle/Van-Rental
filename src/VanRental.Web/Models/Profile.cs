using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace VanRental.Web.Models;

/// <summary>Read model for public.profiles. Updates may only change full_name, phone, address.</summary>
[Table("profiles")]
public sealed class Profile : BaseModel
{
    [PrimaryKey("id")] public Guid Id { get; set; }
    [Column("full_name")] public string FullName { get; set; } = string.Empty;
    [Column("email")] public string Email { get; set; } = string.Empty;
    [Column("phone")] public string? Phone { get; set; }
    [Column("address")] public string? Address { get; set; }
    [Column("role")] public UserRole Role { get; set; }
    [Column("created_at")] public DateTimeOffset CreatedAt { get; set; }
    [Column("updated_at")] public DateTimeOffset UpdatedAt { get; set; }
}
