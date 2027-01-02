using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Application.Brain;

/// <summary>Configures a preferred input size for brain requests.</summary>
/// <param name="PreferredTokens">Preferred input tokens including declarations.</param>
/// <param name="PreferredPercent">Preferred percentage of the model window.</param>
public sealed record ContextSections(
    int? PreferredTokens = null,
    int? PreferredPercent = null)
{
    /// <summary>Accepts obsolete allocation data from installed workflows on read only.</summary>
    [JsonPropertyName("shares")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? LegacyShares
    {
        get => null;
        init { }
    }

    /// <summary>Checks that the size preference is within bounds.</summary>
    public bool Valid()
    {
        if (PreferredTokens is <= 0 || PreferredPercent is < 1 or > 100)
            return false;
        return PreferredTokens == null || PreferredPercent == null;
    }

    /// <summary>Resolves the supplied references.</summary>
    public ContextSections Resolve(ContextSections? profile, int? window)
    {
        ContextSections size = PreferredTokens == null && PreferredPercent == null
            ? profile ?? this : this;
        int? percent = size.PreferredPercent;
        if (percent == null && window >= 1000000)
            percent = 25;
        int? tokens = size.PreferredTokens;
        if (tokens == null && percent != null && window != null)
            tokens = Math.Max(1, (int)((long)window.Value * percent.Value / 100));
        return new(tokens);
    }
}
