using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Operator = Supabase.Postgrest.Constants.Operator;

namespace VanRental.Web.Services;

/// <summary>One reservation for the admin detail page, with the other reservations that compete for the same van and days.</summary>
public sealed record AdminBookingDetail(AdminBooking Booking, IReadOnlyList<Reservation> Competing);

public interface IReservationAdminService
{
    /// <summary>Every reservation with its customer and van. Filtering and searching happen on the screen.</summary>
    Task<IReadOnlyList<AdminBooking>> GetAllAsync();

    Task<AdminBookingDetail?> GetAsync(Guid id);

    /// <summary>
    /// Moves a reservation to a new status, with an optional note for the customer (required when rejecting).
    /// The database enforces the status flow and refuses a confirmation that overlaps another booking.
    /// </summary>
    Task SetStatusAsync(Guid id, ReservationStatus to, string? note);
}

public sealed class ReservationAdminService(Supabase.Client client, IDbCall db) : IReservationAdminService
{
    public async Task<IReadOnlyList<AdminBooking>> GetAllAsync()
    {
        var reservations = await db.ExecuteAsync<IReadOnlyList<Reservation>>(async () =>
            (await client.From<Reservation>().Get()).Models);
        if (reservations.Count == 0) return [];

        var vans = (await db.ExecuteAsync<IReadOnlyList<Vehicle>>(async () =>
            (await client.From<Vehicle>().Get()).Models)).ToDictionary(v => v.Id);

        var customers = (await db.ExecuteAsync<IReadOnlyList<Profile>>(async () =>
            (await client.From<Profile>().Get()).Models)).ToDictionary(p => p.Id);

        return reservations
            .Select(r => new AdminBooking(r, customers.GetValueOrDefault(r.CustomerId), vans.GetValueOrDefault(r.VehicleId)))
            .ToList();
    }

    public async Task<AdminBookingDetail?> GetAsync(Guid id)
    {
        var reservation = await db.ExecuteAsync<Reservation?>(async () =>
            (await client.From<Reservation>()
                .Filter("id", Operator.Equals, id.ToString())
                .Get()).Models.FirstOrDefault());
        if (reservation is null) return null;

        var customer = await db.ExecuteAsync<Profile?>(async () =>
            (await client.From<Profile>()
                .Filter("id", Operator.Equals, reservation.CustomerId.ToString())
                .Get()).Models.FirstOrDefault());

        var van = await db.ExecuteAsync<Vehicle?>(async () =>
            (await client.From<Vehicle>()
                .Filter("id", Operator.Equals, reservation.VehicleId.ToString())
                .Get()).Models.FirstOrDefault());

        var sameVan = await db.ExecuteAsync<IReadOnlyList<Reservation>>(async () =>
            (await client.From<Reservation>()
                .Filter("vehicle_id", Operator.Equals, reservation.VehicleId.ToString())
                .Get()).Models);

        return new AdminBookingDetail(
            new AdminBooking(reservation, customer, van),
            ReservationOverlap.Competing(reservation, sameVan));
    }

    public async Task SetStatusAsync(Guid id, ReservationStatus to, string? note)
    {
        var action = ReservationActions.Describe(to);
        var noteProblem = ReservationActions.ValidateNote(action, note);
        if (noteProblem is not null)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Validation, noteProblem));
        }

        var cleanNote = ReservationRules.NormalizeNotes(note);

        var rows = await db.ExecuteAsync<int>(async () =>
        {
            var update = client.From<Reservation>()
                .Filter("id", Operator.Equals, id.ToString())
                .Set(x => x.Status, to);

            // Only touch the note when the admin wrote one; otherwise keep what is there.
            if (cleanNote is not null)
            {
                update = update.Set(x => x.AdminNotes!, cleanNote);
            }

            return (await update.Update()).Models.Count;
        });

        if (rows == 0)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.NotFound,
                "Nothing was changed. The reservation may have been removed, or you may not have permission."));
        }
    }
}
