using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Operator = Supabase.Postgrest.Constants.Operator;

namespace VanRental.Web.Services;

/// <summary>What a customer asks for. Everything else (customer, status, price) is decided by the database.</summary>
public sealed record NewReservation(Guid VehicleId, DateOnly Start, DateOnly End, string ContactPhone, string? Notes);

public interface IReservationService
{
    /// <summary>
    /// Sends a reservation request (it starts as pending). Returns the saved reservation as the
    /// database stored it, or null if it was saved but could not be read back.
    /// </summary>
    Task<Reservation?> CreateAsync(NewReservation request);

    /// <summary>The signed-in user's own reservations, newest first.</summary>
    Task<IReadOnlyList<Reservation>> GetMineAsync();

    /// <summary>The signed-in user's own bookings with their vans, newest first.</summary>
    Task<IReadOnlyList<BookingView>> GetMyBookingsAsync();

    /// <summary>One of the signed-in user's own bookings, or null if it does not exist or belongs to someone else.</summary>
    Task<BookingView?> GetMyBookingAsync(Guid id);

    /// <summary>Cancels one of the user's own pending reservations. The database refuses anything else.</summary>
    Task CancelMineAsync(Guid id);
}

public sealed class ReservationService(
    Supabase.Client client,
    IDbCall db,
    TimeProvider clock,
    IVehicleService vehicles) : IReservationService
{
    public async Task<Reservation?> CreateAsync(NewReservation request)
    {
        var errors = ReservationRules.Validate(
            request.Start, request.End, request.ContactPhone, request.Notes, PhilippineTime.Today(clock));
        if (errors.Count > 0)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Validation, errors[0].Message));
        }

        // Only the columns a customer may choose are sent. The database sets the customer, the
        // status (pending), the rate and the total, whatever the browser says.
        await db.ExecuteAsync(async () =>
        {
            await client.From<ReservationInsert>().Insert(new ReservationInsert
            {
                VehicleId = request.VehicleId,
                StartDate = request.Start,
                EndDate = request.End,
                ContactPhone = ContactRules.NormalizePhone(request.ContactPhone)!,
                CustomerNotes = ReservationRules.NormalizeNotes(request.Notes),
            });
        });

        // Show the numbers the database stored, not the ones we previewed.
        try
        {
            var mine = await GetMineAsync();
            return ReservationLookup.FindNewest(mine, request.VehicleId, request.Start, request.End);
        }
        catch (UserFacingException)
        {
            return null;   // saved, but the read-back failed
        }
    }

    public Task<IReadOnlyList<Reservation>> GetMineAsync()
    {
        var userId = RequireUserId();

        return db.ExecuteAsync<IReadOnlyList<Reservation>>(async () =>
        {
            // Filtered by customer so that an admin also sees only their own here.
            var rows = (await client.From<Reservation>()
                .Filter("customer_id", Operator.Equals, userId)
                .Get()).Models;
            return rows.OrderByDescending(r => r.CreatedAt).ToList();
        });
    }

    public async Task<IReadOnlyList<BookingView>> GetMyBookingsAsync()
    {
        var reservations = await GetMineAsync();
        if (reservations.Count == 0) return [];

        var vans = (await vehicles.GetAllReadableAsync()).ToDictionary(v => v.Id);
        return reservations
            .Select(r => new BookingView(r, vans.GetValueOrDefault(r.VehicleId)))
            .ToList();
    }

    public async Task<BookingView?> GetMyBookingAsync(Guid id)
    {
        var userId = RequireUserId();

        var reservation = await db.ExecuteAsync<Reservation?>(async () =>
            (await client.From<Reservation>()
                .Filter("id", Operator.Equals, id.ToString())
                .Filter("customer_id", Operator.Equals, userId)
                .Get()).Models.FirstOrDefault());

        if (reservation is null) return null;

        var van = await vehicles.GetReadableAsync(reservation.VehicleId);
        return new BookingView(reservation, van);
    }

    public Task CancelMineAsync(Guid id)
    {
        RequireUserId();

        // The database function checks that the booking is the caller's own and still pending.
        return db.ExecuteAsync(async () =>
        {
            await client.Rpc("cancel_my_reservation", new Dictionary<string, object> { ["p_id"] = id.ToString() });
        });
    }

    private string RequireUserId()
    {
        var userId = client.Auth.CurrentUser?.Id;
        if (string.IsNullOrEmpty(userId))
        {
            throw new UserFacingException(
                new UserFacingError(DbErrorKind.Permission, "Please sign in to see your bookings."));
        }

        return userId;
    }
}
