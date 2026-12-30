using System.Text.Json;

namespace Orux.Application.Brain;

/// <summary>Carries brain disposition data.</summary>
public sealed record BrainDisposition(
    string State,
    string? Reply = null,
    string? Reason = null,
    string? Wake = null,
    BrainPromise? Promise = null,
    string? ResolvePromise = null,
    Obligation[]? Obligations = null,
    string? Evaluation = null)
{
    /// <summary>Reads the current state.</summary>
    public static BrainDisposition Read(string value, DateTimeOffset? at = null)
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
        string? state = Fields.Text(body, "disposition", 16);
        if (state == "handled")
            return Handled(body);
        Fields.Object(body, "disposition", "reason", "wake");
        string? reason = Fields.Text(body, "reason", 512);
        string? wake = Fields.Text(body, "wake", 64);
        return state switch
        {
            "ignored" when !string.IsNullOrWhiteSpace(reason) && wake == null =>
                new("ignored", Reason: reason),
            "failed" when !string.IsNullOrWhiteSpace(reason) && wake == null =>
                new("failed", Reason: reason),
            "deferred" when !string.IsNullOrWhiteSpace(reason) =>
                new("deferred", Reason: reason, Wake: Deadline(wake, at ?? DateTimeOffset.UtcNow)),
            _ => throw new ApiError(422, "invalid_brain_disposition"),
        };
    }

    private static BrainDisposition Handled(JsonElement body)
    {
        Fields.Object(
            body,
            "disposition",
            "reason",
            "reply",
            "promise",
            "resolvePromise",
            "obligations",
            "evaluation");
        string? reply = Fields.Text(body, "reply", 32768);
        if (string.IsNullOrWhiteSpace(reply))
            throw new ApiError(422, "invalid_brain_disposition");
        string? resolve = Fields.Text(body, "resolvePromise", 128);
        return new(
            "handled",
            reply,
            Fields.Text(body, "reason", 512),
            Promise: body.TryGetProperty("promise", out JsonElement promise)
                ? BrainPromise.Read(promise) : null,
            ResolvePromise: resolve == null ? null : Fields.Key(resolve),
            Obligations: body.TryGetProperty("obligations", out JsonElement items)
                ? Obligation.Read(items) : null,
            Evaluation: Fields.Text(body, "evaluation", 16));
    }

    private static string Deadline(string? value, DateTimeOffset at)
    {
        if (!DateTimeOffset.TryParse(value, out DateTimeOffset when)
            || when <= at)
            throw new ApiError(422, "invalid_brain_deadline");
        return when.ToUniversalTime().ToString("O");
    }
}
