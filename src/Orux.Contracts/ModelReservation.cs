namespace Orux.Contracts;

/// <summary>Identifies the output constraint. Null delegates to the provider.</summary>
/// <param name="Tokens">The maximum output count, when constrained.</param>
/// <param name="Source">The constraint that selected the count.</param>
public sealed record OutputLimit(int? Tokens, string Source)
{
    // Preserve the request estimate separately from any guaranteed billing bound.
    /// <summary>Gets the sections.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public SectionReport? Sections { get; init; }
    /// <summary>Gets the context.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public (int Estimate, int? Window)? Context { get; init; }

    /// <summary>Applies a stricter ceiling when available.</summary>
    public OutputLimit Narrow(int? ceiling, string source) =>
        ceiling is { } cap && (Tokens == null || cap < Tokens) ? this with
        {
            Tokens = cap,
            Source = source,
        } : this;
}

/// <summary>Records the effective limit reserved for one model call.</summary>
/// <param name="Attempt">The attempt identifier.</param>
/// <param name="Output">The effective output limit.</param>
public sealed record ModelReservation(string Attempt, OutputLimit Output);
