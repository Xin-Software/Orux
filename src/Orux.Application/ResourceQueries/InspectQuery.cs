using Orux.Core;

namespace Orux.Application.ResourceQueries;

internal sealed record InspectQuery(string Run, string Section)
    : IQuery<object>;

internal sealed class InspectHandler(
    IRunReader runs,
    IExecutionReader executionReader,
    SnapshotReader snapshots,
    OccurrencesReader occurrences,
    ToolInvocationsReader tools,
    MetricsReader metrics,
    HistoryReader history)
    : ISyncQueryHandler<InspectQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(InspectQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        string section = message.Section;
        string owner = executionReader.GetOwnerById(run) ?? throw new ApiError(
            404,
            "unknown_run");
        Evidence snapshot = snapshots.Read(new(run));
        object records = section switch
        {
            "trace" => occurrences.Read(new(owner, run, Limit: 16)),
            "tools" => tools.Read(new(owner, run, null, 50)),
            "metrics" => metrics.Read(new(owner, run)),
            "usage" => snapshot.Usage,
            "budget" => snapshot.RemainingCalls,
            "history" => history.Read(new(owner, runs.RequireRun(owner, run).Workflow, 8)),
            _ => throw new ApiError(422, "unknown_evidence_section")
        };
        return Result<object>.Success(
            new { snapshot.RecordRevision, snapshot.Incomplete, section, records });
    }
}
