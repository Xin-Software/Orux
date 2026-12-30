namespace Orux.Contracts;

/// <summary>Represents a metric observation.</summary>
/// <param name="Name">The metric name.</param>
/// <param name="Value">The observed value.</param>
/// <param name="Sequence">The observation's sequence number.</param>
public sealed record Metric(string Name, double Value, long Sequence);
