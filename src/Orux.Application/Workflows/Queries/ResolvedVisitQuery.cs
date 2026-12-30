namespace Orux.Application.Workflows.Queries;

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
    IInvocationReader invocationData,
    IInteractionReader questions)
{
    internal string? Read(ResolvedVisitQuery message)
    {
        return message.Visits.FirstOrDefault(
            v => invocationData.IsWaiting(message.Run, v)
                && !invocationData.HasPendingChildren(message.Run, v) ||
            questions.ReadResolvedVisit(v, message.Run) != null);
    }
}
