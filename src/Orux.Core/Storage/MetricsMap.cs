namespace Orux.Core.Storage;

internal abstract class MetricsMap
{
    internal sealed class MetricsRow
    {
        internal string Name { get; init; } = null!;
        internal double Value { get; init; }
        internal long Seq { get; init; }
    }

    internal abstract object? CountRun(string run);
    internal abstract List<MetricsRow> Metrics(string run);
    internal abstract object? ReadRecordMetric(string run);
    internal abstract int InsertRecordMetric(string run, string name, double value, long seq);
}
