namespace VanRental.Web.Models;

/// <summary>Values from the "Supabase" section of wwwroot/appsettings.json.</summary>
public sealed record SupabaseSettings(string Url, string PublishableKey)
{
    /// <summary>Throws a plain-language error if the settings are missing or look unsafe.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Url) || !Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            Url.Contains("YOUR-PROJECT-REF", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Supabase:Url must be your project URL, starting with https:// (put it in wwwroot/appsettings.Development.json).");
        }

        if (string.IsNullOrWhiteSpace(PublishableKey) ||
            PublishableKey.Contains("PASTE_", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Supabase:PublishableKey is still the placeholder. " +
                "Paste your publishable key (it starts with sb_publishable_) into wwwroot/appsettings.Development.json.");
        }

        if (PublishableKey.StartsWith("sb_secret_", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "That is a SECRET key. Remove it right now. " +
                "The browser app may only use the publishable key.");
        }

        if (!PublishableKey.StartsWith("sb_publishable_", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Supabase:PublishableKey must start with sb_publishable_. " +
                "If you only have an older 'anon' key, ask before using it.");
        }
    }
}
