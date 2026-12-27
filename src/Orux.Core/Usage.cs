namespace Orux.Core;

/// <summary>Represents the resource usage recorded for provider calls.</summary>
/// <param name="Calls">The number of calls.</param>
/// <param name="ReservedInput">The reserved input token count.</param>
/// <param name="ReservedOutput">The reserved output token count.</param>
/// <param name="ReportedInput">The input token count reported by providers.</param>
/// <param name="ReportedOutput">The output token count reported by providers.</param>
/// <param name="Unsettled">The number of calls with unsettled usage.</param>
/// <param name="ReportedCachedInput">The cached input token count reported by providers.</param>
/// <param name="ReportedReasoning">The reasoning token count reported by providers.</param>
public sealed record Usage(
    long Calls,
    long ReservedInput,
    long ReservedOutput,
    long ReportedInput,
    long ReportedOutput,
    long Unsettled,
    long ReportedCachedInput,
    long ReportedReasoning);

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
