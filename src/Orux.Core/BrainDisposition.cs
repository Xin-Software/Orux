using System.Text.Json;

namespace Orux.Core;

internal sealed record BrainDisposition(
    string State,
    string? Reply = null,
    string? Reason = null,
    string? Wake = null
)
{
    internal static BrainDisposition Read(string value)
    {
        if (value.Length > 32768 || string.IsNullOrWhiteSpace(value))
            throw new ApiError(422, "invalid_brain_reply");
        if (!value.TrimStart().StartsWith('{'))
            return new("handled", value);
        JsonElement body;
        try
        {
            body = JsonSerializer.Deserialize<JsonElement>(value);
        }
        catch (JsonException)
        {
            throw new ApiError(422, "invalid_brain_disposition");
        }
        if (!body.TryGetProperty("disposition", out _))
            return new("handled", value);
        Fields.Object(body, "disposition", "reason", "reply", "wake");
        string? reason = Fields.Text(body, "reason", 512);
        string? reply = Fields.Text(body, "reply", 32768);
        string? wake = Fields.Text(body, "wake", 64);
        return Fields.Text(body, "disposition", 16) switch
        {
            "handled" when !string.IsNullOrWhiteSpace(reply) && wake == null =>
                new("handled", reply, reason),
            "ignored" when !string.IsNullOrWhiteSpace(reason) && reply == null && wake == null =>
                new("ignored", Reason: reason),
            "deferred" when !string.IsNullOrWhiteSpace(reason) && reply == null =>
                new("deferred", Reason: reason, Wake: Deadline(wake)),
            _ => throw new ApiError(422, "invalid_brain_disposition"),
        };
    }

    private static string Deadline(string? value)
    {
        if (!DateTimeOffset.TryParse(value, out DateTimeOffset when)
            || when <= DateTimeOffset.UtcNow)
            throw new ApiError(422, "invalid_brain_deadline");
        return when.ToUniversalTime().ToString("O");
    }
}
