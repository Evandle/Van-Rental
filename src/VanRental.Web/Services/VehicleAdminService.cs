using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Operator = Supabase.Postgrest.Constants.Operator;

namespace VanRental.Web.Services;

public interface IVehicleAdminService
{
    /// <summary>Every van, archived ones included (only admins can read those), A to Z.</summary>
    Task<IReadOnlyList<Vehicle>> GetAllAsync();

    Task<Vehicle?> GetAsync(Guid id);

    /// <summary>How many reservations point at this van. A van with any can only be archived, never deleted.</summary>
    Task<int> CountReservationsAsync(Guid id);

    Task CreateAsync(VehicleDraft draft);

    Task UpdateAsync(Guid id, VehicleDraft draft);

    Task DeleteAsync(Guid id);
}

public sealed class VehicleAdminService(Supabase.Client client, IDbCall db, IVehicleService vehicles) : IVehicleAdminService
{
    public Task<IReadOnlyList<Vehicle>> GetAllAsync() => vehicles.GetAllReadableAsync();

    public Task<Vehicle?> GetAsync(Guid id) => vehicles.GetReadableAsync(id);

    public Task<int> CountReservationsAsync(Guid id) =>
        db.ExecuteAsync<int>(async () =>
            (await client.From<Reservation>()
                .Filter("vehicle_id", Operator.Equals, id.ToString())
                .Get()).Models.Count);

    public async Task CreateAsync(VehicleDraft draft)
    {
        EnsureValid(draft);

        try
        {
            await db.ExecuteAsync(async () =>
            {
                await client.From<VehicleInsert>().Insert(new VehicleInsert
                {
                    Name = VehicleRules.Clean(draft.Name)!,
                    PlateNumber = VehicleRules.Clean(draft.PlateNumber)!,
                    Seats = draft.Seats!.Value,
                    Transmission = draft.Transmission,
                    FuelType = draft.FuelType,
                    Description = VehicleRules.Clean(draft.Description),
                    ImageUrl = VehicleRules.Clean(draft.ImageUrl),
                    DailyRate = draft.DailyRate!.Value,
                    DepositAmount = draft.DepositAmount!.Value,
                    Status = draft.Status,
                });
            });
        }
        catch (UserFacingException ex) when (ex.Error.Code == "23505")
        {
            throw DuplicatePlate(ex);
        }
    }

    public async Task UpdateAsync(Guid id, VehicleDraft draft)
    {
        EnsureValid(draft);

        try
        {
            var rows = await db.ExecuteAsync<int>(async () =>
            {
                var response = await client.From<Vehicle>()
                    .Filter("id", Operator.Equals, id.ToString())
                    .Set(x => x.Name, VehicleRules.Clean(draft.Name)!)
                    .Set(x => x.PlateNumber, VehicleRules.Clean(draft.PlateNumber)!)
                    .Set(x => x.Seats, draft.Seats!.Value)
                    .Set(x => x.Transmission, draft.Transmission)
                    .Set(x => x.FuelType, draft.FuelType)
                    .Set(x => x.Description!, VehicleRules.Clean(draft.Description))
                    .Set(x => x.ImageUrl!, VehicleRules.Clean(draft.ImageUrl))
                    .Set(x => x.DailyRate, draft.DailyRate!.Value)
                    .Set(x => x.DepositAmount, draft.DepositAmount!.Value)
                    .Set(x => x.Status, draft.Status)
                    .Update();
                return response.Models.Count;
            });

            if (rows == 0) throw NothingChanged();
        }
        catch (UserFacingException ex) when (ex.Error.Code == "23505")
        {
            throw DuplicatePlate(ex);
        }
    }

    public async Task DeleteAsync(Guid id)
    {
        var rows = await db.ExecuteAsync<int>(async () =>
            (await client.From<Vehicle>()
                .Filter("id", Operator.Equals, id.ToString())
                .Delete()).Models.Count);

        // A delete that matches nothing is not an error to the database, so check it here.
        if (rows == 0) throw NothingChanged();
    }

    private static void EnsureValid(VehicleDraft draft)
    {
        var errors = VehicleRules.Validate(draft);
        if (errors.Count > 0)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Validation, errors[0].Message));
        }
    }

    private static UserFacingException DuplicatePlate(UserFacingException inner) =>
        new(new UserFacingError(DbErrorKind.Conflict, "A van with this plate number already exists.", inner.Error.Code), inner);

    private static UserFacingException NothingChanged() =>
        new(new UserFacingError(DbErrorKind.NotFound,
            "Nothing was changed. The van may have been removed, or you may not have permission."));
}
