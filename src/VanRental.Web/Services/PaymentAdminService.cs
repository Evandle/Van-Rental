using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Operator = Supabase.Postgrest.Constants.Operator;

namespace VanRental.Web.Services;

public interface IPaymentAdminService
{
    /// <summary>Every payment with its booking (voided ones included). Filtering happens on the screen.</summary>
    Task<IReadOnlyList<AdminPayment>> GetAllAsync();

    /// <summary>One reservation with all its payments, or null if the reservation does not exist.</summary>
    Task<ReservationPaymentsData?> GetForReservationAsync(Guid reservationId);

    /// <summary>Records a payment by hand against a reservation, as the signed-in admin.</summary>
    Task RecordAsync(Guid reservationId, PaymentDraft draft);

    /// <summary>Voids a payment. It stays on record; payments are never deleted.</summary>
    Task VoidAsync(Guid paymentId, string? reason);
}

public sealed class PaymentAdminService(
    Supabase.Client client,
    IDbCall db,
    IReservationAdminService reservations,
    TimeProvider clock) : IPaymentAdminService
{
    public async Task<IReadOnlyList<AdminPayment>> GetAllAsync()
    {
        var payments = await db.ExecuteAsync<IReadOnlyList<Payment>>(async () =>
            (await client.From<Payment>().Get()).Models);
        if (payments.Count == 0) return [];

        var bookings = (await reservations.GetAllAsync()).ToDictionary(b => b.Reservation.Id);
        return payments
            .Select(p => new AdminPayment(p, bookings.GetValueOrDefault(p.ReservationId)))
            .ToList();
    }

    public async Task<ReservationPaymentsData?> GetForReservationAsync(Guid reservationId)
    {
        var detail = await reservations.GetAsync(reservationId);
        if (detail is null) return null;

        var payments = await db.ExecuteAsync<IReadOnlyList<Payment>>(async () =>
            (await client.From<Payment>()
                .Filter("reservation_id", Operator.Equals, reservationId.ToString())
                .Get()).Models);

        var ordered = payments
            .OrderByDescending(p => p.PaidAt)
            .ThenByDescending(p => p.CreatedAt)
            .ToList();

        return new ReservationPaymentsData(detail.Booking, ordered);
    }

    public async Task RecordAsync(Guid reservationId, PaymentDraft draft)
    {
        var data = await GetForReservationAsync(reservationId)
                   ?? throw NotFound("That reservation could not be found.");

        // The refund check uses the freshly loaded payments, not whatever the screen showed a minute ago.
        var errors = PaymentRules.Validate(draft, data.AmountPaid, PhilippineTime.Today(clock));
        if (errors.Count > 0)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Validation, errors[0].Message));
        }

        // The database only accepts a payment recorded under the signed-in admin's own id.
        if (!Guid.TryParse(client.Auth.CurrentUser?.Id, out var me))
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Permission, "Please sign in again."));
        }

        await db.ExecuteAsync(async () =>
        {
            await client.From<PaymentInsert>().Insert(new PaymentInsert
            {
                ReservationId = reservationId,
                Amount = draft.Amount!.Value,
                Kind = draft.Kind,
                Method = draft.Method,
                ReferenceNo = PaymentRules.Clean(draft.ReferenceNo),
                PaidAt = draft.PaidAt!.Value,
                Notes = PaymentRules.Clean(draft.Notes),
                RecordedBy = me,
            });
        });
    }

    public async Task VoidAsync(Guid paymentId, string? reason)
    {
        var payment = await db.ExecuteAsync<Payment?>(async () =>
            (await client.From<Payment>()
                .Filter("id", Operator.Equals, paymentId.ToString())
                .Get()).Models.FirstOrDefault())
            ?? throw NotFound("That payment could not be found.");

        if (payment.Status == PaymentStatus.Voided)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Conflict, "This payment is already voided."));
        }

        var note = PaymentRules.VoidNote(payment.Notes, reason, PhilippineTime.Today(clock));

        var rows = await db.ExecuteAsync<int>(async () =>
            (await client.From<Payment>()
                .Filter("id", Operator.Equals, paymentId.ToString())
                .Set(x => x.Status, PaymentStatus.Voided)
                .Set(x => x.Notes!, note)
                .Update()).Models.Count);

        if (rows == 0)
        {
            throw NotFound("Nothing was changed. The payment may have been removed, or you may not have permission.");
        }
    }

    private static UserFacingException NotFound(string message) =>
        new(new UserFacingError(DbErrorKind.NotFound, message));
}
