namespace Orux.Application.Resources.Queries;

/// <summary>Reads metrics.</summary>
public sealed record MetricsQuery(string Owner, string Run)
    : IQuery<List<Metric>>;

internal sealed class MetricsHandler(MetricsReader reader)
    : ISyncQueryHandler<MetricsQuery, List<Metric>>
{
    /// <inheritdoc />
    public Result<List<Metric>> Handle(
        MetricsQuery message,
        CancellationToken cancellation) =>
        Result<List<Metric>>.Success(reader.Read(message));
}

internal sealed class MetricsReader(
    IRunReader runs,
    IRunRecordReader recordData)
{
    internal List<Metric> Read(MetricsQuery message)
    {
        runs.RequireRun(message.Owner, message.Run);
        return recordData.Metrics(message.Run)
            .Select(r => new Metric(r.Name, r.Value, r.Seq)).ToList();
    }
}
