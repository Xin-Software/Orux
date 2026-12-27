namespace Orux.Contracts;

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
