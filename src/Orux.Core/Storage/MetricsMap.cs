namespace Orux.Core.Storage;

/// <summary>Defines storage operations for metrics.</summary>
public abstract class MetricsMap
{
    /// <summary>Projects metrics data from metrics.</summary>
    public sealed class MetricsRow
    {
        /// <summary>Gets the name.</summary>
        public string Name { get; init; } = null!;
        /// <summary>Gets the value.</summary>
        public double Value { get; init; }
        /// <summary>Gets the sequence number.</summary>
        public long Seq { get; init; }
    }

    /// <summary>Counts run.</summary>
    public abstract object? CountRun(string run);
    /// <summary>Returns metrics for metrics.</summary>
    public abstract List<MetricsRow> Metrics(string run);
    /// <summary>Reads metrics data for record metric.</summary>
    public abstract object? ReadRecordMetric(string run);
    /// <summary>Inserts metrics data for record metric.</summary>
    public abstract int InsertRecordMetric(string run, string name, double value, long seq);
}
