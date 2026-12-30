using System.Text.Json;

namespace Orux.Application.Resources;

/// <summary>Tracks protected strings for credential redaction and input validation.</summary>
public sealed class ProtectedValues
{
    private volatile string[] Values = [];
    private readonly Lock registration = new();
    /// <summary>Adds a non-empty protected string, longest first, to the redaction set.</summary>
    public void Register(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return;
        lock (registration)
        {
            if (Values.Contains(value))
                return;
            // Replace longer secrets before shorter ones they contain.
            Values = [.. Values.Append(value).OrderByDescending(secret => secret.Length)];
        }
    }

    /// <summary>Removes sensitive values.</summary>
    public string Redact(string value)
    {
        foreach (string secret in Values)
            value = value.Replace(secret, "[redacted]", StringComparison.Ordinal);
        return value;
    }

    /// <summary>Builds a preview.</summary>
    public string Preview(string value)
    {
        // Never publish a suffix that may be the beginning of a credential split across chunks.
        int end = value.Length;
        foreach (string secret in Values)
        {
            int start = Math.Max(0, value.Length - secret.Length + 1);
            for (int i = value.IndexOf(secret[0], start);
                i >= 0;
                i = value.IndexOf(secret[0], i + 1))
                if (secret.AsSpan().StartsWith(value.AsSpan(i), StringComparison.Ordinal))
                {
                    end = Math.Min(end, i);
                    break;
                }
        }
        return Redact(value[..end]);
    }

    // Redact decoded strings and keys before escaping them for display as JSON.
    /// <summary>Removes sensitive values.</summary>
    public object? Redact(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return Redact(value.GetString()!);
            case JsonValueKind.Array:
                return value.EnumerateArray().Select(Redact).ToArray();
            case JsonValueKind.Object:
                var fields = new Dictionary<string, object?>();
                foreach (JsonProperty item in value.EnumerateObject())
                    fields[Redact(item.Name)] = Redact(item.Value);
                return fields;
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                // A scalar cannot contain a partial mask without changing its JSON type.
                return ContainsSecret(value.GetRawText()) ? "[redacted]" : value;
            case JsonValueKind.Undefined:
            default:
                return value;
        }
    }

    private bool ContainsSecret(string input) =>
        Values.Any(secret => input.Contains(secret, StringComparison.Ordinal));

    /// <summary>Rejects input containing a registered protected string.</summary>
    public void Reject(string input)
    {
        if (ContainsSecret(input))
            throw new ApiError(422, "credential_input_rejected");
    }
}
