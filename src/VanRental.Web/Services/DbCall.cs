using VanRental.Web.Helpers;

namespace VanRental.Web.Services;

/// <summary>
/// Wraps every call to Supabase. If the server rejects an expired login, it refreshes the session
/// and retries once; if that fails it signs the user out and goes to sign-in. Any other failure
/// becomes a <see cref="UserFacingException"/> with a plain-language message.
/// </summary>
public interface IDbCall
{
    Task<T> ExecuteAsync<T>(Func<Task<T>> call);
    Task ExecuteAsync(Func<Task> call);
}

public sealed class DbCall(Supabase.Client client, ISessionExpiredHandler expired) : IDbCall
{
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception first)
        {
            if (!IsExpired(first)) throw ToUserFacing(first);
            if (!await TryRefreshAsync()) throw await ExpiredAsync(first);

            // A request rejected for an expired token never ran, so retrying a write is safe.
            try
            {
                return await call();
            }
            catch (Exception second)
            {
                throw IsExpired(second) ? await ExpiredAsync(second) : ToUserFacing(second);
            }
        }
    }

    public async Task ExecuteAsync(Func<Task> call) =>
        await ExecuteAsync<object?>(async () =>
        {
            await call();
            return null;
        });

    private static bool IsExpired(Exception ex) =>
        DbErrorMessages.Classify(ex).Kind == DbErrorKind.SessionExpired;

    private async Task<bool> TryRefreshAsync()
    {
        try
        {
            var session = await client.Auth.RefreshSession();
            return !string.IsNullOrEmpty(session?.AccessToken);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Refreshing the session failed ({ex.GetType().Name}).");
            return false;
        }
    }

    private async Task<UserFacingException> ExpiredAsync(Exception ex)
    {
        await expired.HandleAsync();
        return ToUserFacing(ex);
    }

    private static UserFacingException ToUserFacing(Exception ex)
    {
        var error = DbErrorMessages.Classify(ex);
        var raw = ex.Message ?? string.Empty;
        Console.WriteLine($"Database call failed ({error.Kind}, code {error.Code ?? "none"}): {(raw.Length <= 300 ? raw : raw[..300] + "...")}");
        return new UserFacingException(error, ex);
    }
}
