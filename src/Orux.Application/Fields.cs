using System.Text.Json;

namespace Orux.Application;

/// <summary>Validates and reads fields from JSON request objects.</summary>
public static class Fields
{
    /// <summary>Requires an object with only the allowed fields and no duplicate keys.</summary>
    public static void Object(JsonElement data, params string[] allowed)
    {
        if (data.ValueKind != JsonValueKind.Object)
            throw new ApiError(422, "expected_object");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonProperty field in data.EnumerateObject())
            if (!allowed.Contains(field.Name) || !seen.Add(field.Name))
                throw new ApiError(422, "unexpected_field");
    }

    /// <summary>Validates an idempotency key and returns its original value.</summary>
    public static string Key(
        string? key) => key is { Length: > 0 and <= 128 } && key.All(
        c => c is >= '!' and <= '~')
        ? key : throw new ApiError(422, "invalid_idempotency_key");

    /// <summary>Reads an optional string field and validates its length.</summary>
    public static string? Text(JsonElement data, string name, int max)
    {
        if (!data.TryGetProperty(name, out JsonElement field))
            return null;
        if (field.ValueKind != JsonValueKind.String
            || field.GetString() is not { } value
            || value.Length > max)
            throw new ApiError(422, "invalid_" + name);
        return value;
    }

    /// <summary>Reads a nonnegative integer field or returns the supplied fallback.</summary>
    public static long Number(JsonElement data, string name, long fallback)
    {
        if (!data.TryGetProperty(name, out JsonElement field))
            return fallback;
        if (field.ValueKind != JsonValueKind.Number
            || !field.TryGetInt64(out long value)
            || value < 0)
            throw new ApiError(
            422,
            "invalid_" + name);
        return value;
    }
}
