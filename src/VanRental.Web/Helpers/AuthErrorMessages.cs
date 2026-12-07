namespace VanRental.Web.Helpers;

/// <summary>Turns sign-in and sign-up failures into plain-language messages.</summary>
public static class AuthErrorMessages
{
    public static string Describe(Exception ex)
    {
        var text = ex.Message ?? string.Empty;

        if (Has(text, "invalid login credentials") || Has(text, "invalid_credentials"))
            return "The email or password is incorrect.";

        if (Has(text, "email not confirmed") || Has(text, "email_not_confirmed"))
            return "Please confirm your email address first. Check your inbox for our message.";

        if (Has(text, "user already registered") || Has(text, "already been registered") || Has(text, "user_already_exists"))
            return "An account with this email already exists. Try signing in instead.";

        if (Has(text, "password should be at least") || Has(text, "weak_password"))
            return "That password is too weak. Use at least 8 characters with letters and numbers.";

        if (Has(text, "rate limit") || Has(text, "over_email_send_rate_limit") || Has(text, "429"))
            return "Too many attempts. Please wait a few minutes and try again.";

        if (Has(text, "signup_disabled") || Has(text, "signups not allowed"))
            return "Sign-up is turned off right now.";

        if (ex is HttpRequestException || Has(text, "failed to fetch"))
            return "We could not reach the server. Check your internet connection and try again.";

        return "Something went wrong. Please try again.";
    }

    private static bool Has(string text, string part) =>
        text.Contains(part, StringComparison.OrdinalIgnoreCase);
}
