namespace Orux.Application.WorkflowQueries;

internal sealed record ResolvedVisitQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<string?>;

internal sealed class ResolvedVisitHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<ResolvedVisitQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ResolvedVisitQuery message, CancellationToken cancellation)
    {
        return Result<string?>.Success(message.Visits.FirstOrDefault(
            v => executionReader.IsWaiting(message.Run, v)
                && !executionReader.Ready(message.Run, v) ||
            executionReader.ReadResolvedVisit(v, message.Run) != null));
    }
}
