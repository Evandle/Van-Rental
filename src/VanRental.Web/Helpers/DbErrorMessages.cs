using System.Text.Json;
using System.Text.RegularExpressions;

namespace VanRental.Web.Helpers;

public enum DbErrorKind
{
    Network,
    SessionExpired,
    Permission,
    NotFound,
    Conflict,
    Validation,
    TooManyRequests,
    Server,
    Unknown,
}

/// <summary>A failure described in words a customer or admin can act on.</summary>
public sealed record UserFacingError(DbErrorKind Kind, string Message, string? Code = null);

/// <summary>The only kind of error services throw at pages. Pages show <see cref="Error"/>.Message.</summary>
public sealed class UserFacingException(UserFacingError error, Exception? inner = null)
    : Exception(error.Message, inner)
{
    public UserFacingError Error { get; } = error;
}

/// <summary>
/// Turns database, network and server failures into plain-language messages. Pure functions,
/// no Supabase types, so they can be unit tested. Postgres and PostgREST error codes are
/// documented at postgresql.org/docs/current/errcodes-appendix.html and postgrest.org.
/// </summary>
public static class DbErrorMessages
{
    public const string GenericMessage = "Something went wrong. Please try again.";

    private static readonly Regex CodePattern = new("\"code\"\\s*:\\s*\"(?<v>[^\"]+)\"", RegexOptions.CultureInvariant);
    private static readonly Regex MessagePattern = new("\"message\"\\s*:\\s*\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant);
    private static readonly Regex ServerStatusPattern = new(@"\b(500|502|503|504)\b", RegexOptions.CultureInvariant);

    public static UserFacingError Classify(Exception ex)
    {
        if (ex is UserFacingException already)
        {
            return already.Error;
        }

        return Classify(ex.Message ?? string.Empty, isNetworkFailure: ex is HttpRequestException);
    }

    public static UserFacingError Classify(string text, bool isNetworkFailure = false)
    {
        var lower = text.ToLowerInvariant();
        ReadErrorFields(text, out var code, out var message);

        if (isNetworkFailure || lower.Contains("failed to fetch") || lower.Contains("networkerror") || lower.Contains("load failed"))
        {
            return new(DbErrorKind.Network, "We could not reach the server. Check your internet connection and try again.");
        }

        if (code is "PGRST301" or "PGRST303" ||
            lower.Contains("jwt expired") || lower.Contains("invalid jwt") ||
            lower.Contains("refresh_token_not_found") || lower.Contains("invalid refresh token"))
        {
            return new(DbErrorKind.SessionExpired, "Your session has expired. Please sign in again.", code);
        }

        switch (code)
        {
            case "P0001":   // our own rules (RAISE EXCEPTION in the database): already plain language
                return new(DbErrorKind.Validation, Clean(message), code);
            case "28000":
                return new(DbErrorKind.Permission, string.IsNullOrWhiteSpace(message) ? "Please sign in to continue." : Clean(message), code);
            case "23P01":
                return new(DbErrorKind.Conflict, "Those dates are already booked for this van.", code);
            case "23505":
                return new(DbErrorKind.Conflict, "Something with the same details already exists.", code);
            case "23503":
                return new(DbErrorKind.Conflict,
                    "This is linked to other records, so it cannot be changed this way. A van that has reservations should be archived instead.", code);
            case "23502":
                return new(DbErrorKind.Validation, "A required value is missing.", code);
            case "23514":
                return new(DbErrorKind.Validation, "One of the values is outside the allowed range.", code);
            case "22P02" or "22007" or "22008" or "22003" or "22001":
                return new(DbErrorKind.Validation, "One of the values is not valid. Please check what you entered.", code);
            case "42501":
                return new(DbErrorKind.Permission, "You do not have permission to do that.", code);
            case "PGRST116":
                return new(DbErrorKind.NotFound, "We could not find that record.", code);
        }

        if (lower.Contains("429") || lower.Contains("rate limit") || lower.Contains("too many requests"))
        {
            return new(DbErrorKind.TooManyRequests, "Too many requests. Please wait a moment and try again.", code);
        }

        if (code is null && ServerStatusPattern.IsMatch(text))
        {
            return new(DbErrorKind.Server, "The server had a problem. Please try again in a few minutes.");
        }

        return new(DbErrorKind.Unknown, GenericMessage, code);
    }

    private static string Clean(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return GenericMessage;
        var text = message.Trim();
        return text.Length <= 300 ? text : text[..300] + "...";
    }

    // PostgREST errors look like {"code":"23505","details":...,"hint":...,"message":"..."}.
    private static void ReadErrorFields(string text, out string? code, out string? message)
    {
        code = null;
        message = null;

        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            try
            {
                using var doc = JsonDocument.Parse(text[start..(end + 1)]);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (doc.RootElement.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String)
                        code = c.GetString();
                    if (doc.RootElement.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                        message = m.GetString();
                    if (code is not null || message is not null) return;
                }
            }
            catch (JsonException)
            {
                // Fall through to the pattern search below (the text may be cut off).
            }
        }

        var codeMatch = CodePattern.Match(text);
        if (codeMatch.Success) code = codeMatch.Groups["v"].Value;

        var messageMatch = MessagePattern.Match(text);
        if (messageMatch.Success)
        {
            try
            {
                message = JsonSerializer.Deserialize<string>("\"" + messageMatch.Groups["v"].Value + "\"");
            }
            catch (JsonException)
            {
                message = messageMatch.Groups["v"].Value;
            }
        }
    }
}
