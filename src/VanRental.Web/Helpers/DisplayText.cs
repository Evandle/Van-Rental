using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>Words shown to people for enum values (the database labels are not meant for reading).</summary>
public static class DisplayText
{
    public static string Of(TransmissionType value) => value switch
    {
        TransmissionType.Manual => "Manual",
        TransmissionType.Automatic => "Automatic",
        _ => value.ToString(),
    };

    public static string Of(FuelType value) => value switch
    {
        FuelType.Gasoline => "Gasoline",
        FuelType.Diesel => "Diesel",
        FuelType.Hybrid => "Hybrid",
        FuelType.Electric => "Electric",
        _ => value.ToString(),
    };
}
