namespace VanRental.Web.Helpers;

public sealed record FieldError(string Field, string Message);

/// <summary>All the rules for the reservation form in one place. Field names: start, end, phone, notes.</summary>
public static class ReservationRules
{
    public const int MaxNotesLength = 1000;

    public static IReadOnlyList<FieldError> Validate(
        DateOnly? start, DateOnly? end, string? phone, string? notes, DateOnly today)
    {
        var errors = new List<FieldError>();

        if (start is null) errors.Add(new("start", "Please choose a pick-up date."));
        if (end is null) errors.Add(new("end", "Please choose a return date."));
        if (start is { } s && end is { } e && RentalDates.Check(s, e, today) is { } problem)
        {
            errors.Add(new(problem.Field, problem.Message));
        }

        if (ContactRules.NormalizePhone(phone) is null)
        {
            errors.Add(new("phone", "Please enter a contact phone number."));
        }
        else if (!ContactRules.IsValidPhone(phone))
        {
            errors.Add(new("phone", ContactRules.PhoneMessage));
        }

        if (NormalizeNotes(notes) is { Length: > MaxNotesLength })
        {
            errors.Add(new("notes", $"Notes can be at most {MaxNotesLength} characters."));
        }

        return errors;
    }

    /// <summary>The notes without spaces at the ends, or null when empty.</summary>
    public static string? NormalizeNotes(string? notes) =>
        string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
}
