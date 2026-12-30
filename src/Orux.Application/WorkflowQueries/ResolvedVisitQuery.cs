namespace Orux.Application.WorkflowQueries;

internal sealed record ResolvedVisitQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<string?>;

internal sealed class ResolvedVisitHandler(VisitResolutionReader reader)
    : ISyncQueryHandler<ResolvedVisitQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ResolvedVisitQuery message, CancellationToken cancellation)
        => Result<string?>.Success(reader.Read(message));
}

internal sealed class VisitResolutionReader(
    IExecutionReader executionReader)
{
    internal string? Read(ResolvedVisitQuery message)
    {
        return message.Visits.FirstOrDefault(
            v => executionReader.IsWaiting(message.Run, v)
                && !executionReader.Ready(message.Run, v) ||
            executionReader.ReadResolvedVisit(v, message.Run) != null);
    }
}
