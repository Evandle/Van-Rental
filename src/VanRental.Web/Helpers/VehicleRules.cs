using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>What an admin typed into the van form.</summary>
public sealed record VehicleDraft(
    string? Name,
    string? PlateNumber,
    int? Seats,
    TransmissionType Transmission,
    FuelType FuelType,
    string? Description,
    string? ImageUrl,
    decimal? DailyRate,
    decimal? DepositAmount,
    VehicleStatus Status);

/// <summary>
/// The rules for the van form, mirroring the database checks so the screen explains a problem before the
/// database has to refuse it. Field names: name, plate, seats, rate, deposit, description, image.
/// </summary>
public static class VehicleRules
{
    public const int MaxName = 100;
    public const int MaxPlate = 20;
    public const int MaxSeats = 30;
    public const int MaxDescription = 2000;
    public const int MaxImageUrl = 500;
    public const decimal MaxMoney = 99_999_999.99m;

    public static IReadOnlyList<FieldError> Validate(VehicleDraft draft)
    {
        var errors = new List<FieldError>();

        var name = Clean(draft.Name);
        if (name is null) errors.Add(new("name", "Please enter the van's name."));
        else if (name.Length > MaxName) errors.Add(new("name", $"The name can be at most {MaxName} characters."));

        var plate = Clean(draft.PlateNumber);
        if (plate is null) errors.Add(new("plate", "Please enter the plate number."));
        else if (plate.Length > MaxPlate) errors.Add(new("plate", $"The plate number can be at most {MaxPlate} characters."));

        if (draft.Seats is null or < 1 or > MaxSeats)
            errors.Add(new("seats", $"Seats must be a whole number from 1 to {MaxSeats}."));

        CheckMoney(errors, "rate", "daily rate", draft.DailyRate, mustBePositive: true);
        CheckMoney(errors, "deposit", "deposit", draft.DepositAmount, mustBePositive: false);

        var description = Clean(draft.Description);
        if (description is { Length: > MaxDescription })
            errors.Add(new("description", $"The description can be at most {MaxDescription} characters."));

        var image = Clean(draft.ImageUrl);
        if (image is not null)
        {
            if (image.Length > MaxImageUrl)
                errors.Add(new("image", $"The photo address can be at most {MaxImageUrl} characters."));
            else if (!IsWebAddress(image))
                errors.Add(new("image", "The photo address must start with http:// or https://."));
        }

        return errors;
    }

    /// <summary>The text without spaces at the ends, or null when it is empty.</summary>
    public static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public static bool IsWebAddress(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static void CheckMoney(List<FieldError> errors, string field, string label, decimal? value, bool mustBePositive)
    {
        if (value is null)
        {
            errors.Add(new(field, $"Please enter the {label}."));
            return;
        }

        if (mustBePositive && value <= 0) errors.Add(new(field, $"The {label} must be more than 0."));
        else if (!mustBePositive && value < 0) errors.Add(new(field, $"The {label} cannot be negative."));
        else if (value > MaxMoney) errors.Add(new(field, $"The {label} is too large."));
        else if (decimal.Round(value.Value, 2) != value.Value) errors.Add(new(field, $"The {label} can have at most 2 decimal places."));
    }
}
