using System.Text.Json;
using Microsoft.JSInterop;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;

namespace VanRental.Web.Services;

/// <summary>
/// Keeps the Supabase session in the browser's local storage, so refreshing the page does not
/// sign the user out. The SDK requires these three methods to be synchronous, hence the
/// in-process JavaScript runtime (available in Blazor WebAssembly).
/// Never log the session: it contains the user's access and refresh tokens.
/// </summary>
public sealed class LocalStorageSessionHandler(IJSInProcessRuntime js) : IGotrueSessionPersistence<Session>
{
    public const string StorageKey = "vanrental.supabase.session";

    public void SaveSession(Session session)
    {
        try
        {
            js.InvokeVoid("localStorage.setItem", StorageKey, JsonSerializer.Serialize(session));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not save the session to local storage ({ex.GetType().Name}).");
        }
    }

    public void DestroySession()
    {
        try
        {
            js.InvokeVoid("localStorage.removeItem", StorageKey);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not remove the session from local storage ({ex.GetType().Name}).");
        }
    }

    public Session? LoadSession()
    {
        try
        {
            var json = js.Invoke<string?>("localStorage.getItem", StorageKey);
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<Session>(json);
        }
        catch (Exception ex)
        {
            // Unreadable or corrupt data: start signed out rather than crash.
            Console.WriteLine($"Could not read the saved session ({ex.GetType().Name}). Starting signed out.");
            return null;
        }
    }
}
