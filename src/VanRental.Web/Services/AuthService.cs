using Microsoft.JSInterop;
using VanRental.Web.Helpers;

namespace VanRental.Web.Services;

public sealed record AuthResult(
    bool Success,
    string? Message = null,
    string? Detail = null,
    bool NeedsEmailConfirmation = false)
{
    public static AuthResult Ok() => new(true);
    public static AuthResult ConfirmEmail() => new(true, NeedsEmailConfirmation: true);
    public static AuthResult Fail(string message, string? detail = null) => new(false, message, detail);
}

public interface IAuthService
{
    bool IsSignedIn { get; }
    string? CurrentEmail { get; }
    string? CurrentUserId { get; }

    /// <summary>Raised after a successful sign-in, sign-up (when it signs the user in), sign-out or lost session.</summary>
    event Action? Changed;

    Task<AuthResult> SignInAsync(string email, string password);
    Task<AuthResult> SignUpAsync(string fullName, string phone, string email, string password);
    Task<AuthResult> SignOutAsync();

    /// <summary>The server no longer accepts this session: sign out locally and forget the saved session.</summary>
    Task HandleSessionLostAsync();
}

public sealed class AuthService(Supabase.Client client, IJSRuntime js) : IAuthService
{
    public event Action? Changed;

    public bool IsSignedIn => !string.IsNullOrEmpty(client.Auth.CurrentSession?.AccessToken);

    public string? CurrentEmail => client.Auth.CurrentUser?.Email;

    public string? CurrentUserId => client.Auth.CurrentUser?.Id;

    public async Task<AuthResult> SignInAsync(string email, string password)
    {
        try
        {
            await client.Auth.SignIn(email.Trim(), password);
            if (!IsSignedIn)
            {
                return AuthResult.Fail("Sign-in did not complete. Please try again.");
            }

            Changed?.Invoke();
            return AuthResult.Ok();
        }
        catch (Exception ex)
        {
            return Failed("Sign-in", ex);
        }
    }

    public async Task<AuthResult> SignUpAsync(string fullName, string phone, string email, string password)
    {
        try
        {
            // The database trigger copies full_name and phone into the new profile.
            // The role is always "customer"; nothing sent from here can change that.
            var options = new Supabase.Gotrue.SignUpOptions
            {
                Data = new Dictionary<string, object>
                {
                    ["full_name"] = fullName.Trim(),
                    ["phone"] = phone.Trim(),
                }
            };

            await client.Auth.SignUp(email.Trim(), password, options);

            // With "Confirm email" on, there is no session yet.
            if (!IsSignedIn)
            {
                return AuthResult.ConfirmEmail();
            }

            Changed?.Invoke();
            return AuthResult.Ok();
        }
        catch (Exception ex)
        {
            return Failed("Sign-up", ex);
        }
    }

    public async Task<AuthResult> SignOutAsync()
    {
        try
        {
            await client.Auth.SignOut();
            Changed?.Invoke();
            return AuthResult.Ok();
        }
        catch (Exception ex)
        {
            return Failed("Sign-out", ex);
        }
    }

    public async Task HandleSessionLostAsync()
    {
        try
        {
            await client.Auth.SignOut();
        }
        catch (Exception ex)
        {
            // The server may already consider the session invalid, which is exactly why we are here.
            Console.WriteLine($"Sign-out after a lost session failed ({ex.GetType().Name}); clearing the saved session anyway.");
        }

        try
        {
            await js.InvokeVoidAsync("localStorage.removeItem", LocalStorageSessionHandler.StorageKey);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not clear the saved session ({ex.GetType().Name}).");
        }

        Changed?.Invoke();
    }

    private static AuthResult Failed(string action, Exception ex)
    {
        // Real details go to the browser console (never tokens) so problems can be diagnosed.
        Console.WriteLine($"{action} failed: {ex.GetType().Name}: {ex.Message}");
        return AuthResult.Fail(AuthErrorMessages.Describe(ex), $"{ex.GetType().Name}: {ex.Message}");
    }
}
