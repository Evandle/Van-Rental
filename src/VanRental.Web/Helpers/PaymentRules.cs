using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>What an admin typed into the "record a payment" form.</summary>
public sealed record PaymentDraft(
    PaymentKind Kind,
    PaymentMethod Method,
    decimal? Amount,
    DateOnly? PaidAt,
    string? ReferenceNo,
    string? Notes);

/// <summary>
/// Rules for recording and voiding payments. The database checks the amount is positive and the lengths; these
/// add the checks that need context (a refund cannot exceed what was paid, no payment dated in the future).
/// Field names: amount, date, reference, notes.
/// </summary>
public static class PaymentRules
{
    public const decimal MaxMoney = 99_999_999.99m;
    public const int MaxReference = 100;
    public const int MaxNotes = 1000;

    public static IReadOnlyList<FieldError> Validate(PaymentDraft draft, decimal amountPaidSoFar, DateOnly today)
    {
        var errors = new List<FieldError>();

        if (draft.Amount is null)
        {
            errors.Add(new("amount", "Please enter the amount."));
        }
        else if (draft.Amount <= 0)
        {
            errors.Add(new("amount", "The amount must be more than 0."));
        }
        else if (draft.Amount > MaxMoney)
        {
            errors.Add(new("amount", "The amount is too large."));
        }
        else if (decimal.Round(draft.Amount.Value, 2) != draft.Amount.Value)
        {
            errors.Add(new("amount", "The amount can have at most 2 decimal places."));
        }
        else if (draft.Kind == PaymentKind.Refund && draft.Amount > Math.Max(0m, amountPaidSoFar))
        {
            errors.Add(new("amount", "A refund cannot be more than the amount paid so far."));
        }

        if (draft.PaidAt is null) errors.Add(new("date", "Please enter the payment date."));
        else if (draft.PaidAt > today) errors.Add(new("date", "The payment date cannot be in the future."));

        if (Clean(draft.ReferenceNo) is { Length: > MaxReference })
            errors.Add(new("reference", $"The reference can be at most {MaxReference} characters."));

        if (Clean(draft.Notes) is { Length: > MaxNotes })
            errors.Add(new("notes", $"Notes can be at most {MaxNotes} characters."));

        return errors;
    }

    /// <summary>The balance due after adding this payment (a refund pushes it back up).</summary>
    public static decimal BalanceAfter(decimal total, decimal paidSoFar, PaymentKind kind, decimal amount) =>
        PaymentMath.BalanceDue(total, paidSoFar + (kind == PaymentKind.Refund ? -amount : amount));

    /// <summary>
    /// The note stored on a payment when it is voided: whatever was there, then "Voided on 2026-12-04" and the reason.
    /// A voided payment stays on record; only its status and this note change.
    /// </summary>
    public static string VoidNote(string? existing, string? reason, DateOnly today)
    {
        var parts = new List<string>();
        if (Clean(existing) is { } before) parts.Add(before);

        var stamp = $"Voided on {today.ToDb()}";
        parts.Add(Clean(reason) is { } why ? $"{stamp}: {why}" : stamp);

        var note = string.Join(" | ", parts);
        return note.Length <= MaxNotes ? note : note[^MaxNotes..];   // keep the newest part, which is the void
    }

    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
