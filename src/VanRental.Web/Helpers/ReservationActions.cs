using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

public enum ReservationActionKind { Approve, Reject, Complete, Cancel }

/// <summary>One thing an admin can do to a reservation right now.</summary>
public sealed record ReservationAction(
    ReservationActionKind Kind,
    string Label,
    ReservationStatus To,
    bool NeedsReason,
    string Explanation);

/// <summary>Which buttons the admin sees for a reservation, taken from the status flow so they never disagree with the database.</summary>
public static class ReservationActions
{
    public const int MaxNoteLength = 1000;

    public static IReadOnlyList<ReservationAction> For(ReservationStatus status) =>
        StatusFlow.NextStatuses(status).Select(Describe).ToList();

    public static ReservationAction Describe(ReservationStatus to) => to switch
    {
        ReservationStatus.Confirmed => new(ReservationActionKind.Approve, "Approve request", to, false,
            "The van will be held for these dates, and no one else can be confirmed for them."),
        ReservationStatus.Rejected => new(ReservationActionKind.Reject, "Reject request", to, true,
            "The customer sees your reason. Please explain why the request cannot be accepted."),
        ReservationStatus.Completed => new(ReservationActionKind.Complete, "Mark as completed", to, false,
            "Use this once the van has been returned."),
        _ => new(ReservationActionKind.Cancel, "Cancel booking", to, false,
            "The dates are freed. You can add a note for the customer."),
    };

    /// <summary>A plain-language problem with the note for this action, or null if it is fine.</summary>
    public static string? ValidateNote(ReservationAction action, string? note)
    {
        var clean = ReservationRules.NormalizeNotes(note);
        if (action.NeedsReason && clean is null) return "Please give a reason before rejecting a request.";
        if (clean is { Length: > MaxNoteLength }) return $"The note can be at most {MaxNoteLength} characters.";
        return null;
    }
}
