namespace Orux.Application.Runs.Queries;

internal sealed record ReadyQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class ReadyHandler(
    IInvocationReader invocationData)
    : ISyncQueryHandler<ReadyQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(ReadyQuery message, CancellationToken cancellation)
    {
        return Result<bool>.Success(invocationData.CanConsume(
            message.Parent,
            message.Visit));
    }
}

internal static class InvocationReadiness
{
    internal static bool CanConsume(this IInvocationReader reader, string parent, string visit) =>
        reader.IsWaiting(parent, visit) && !reader.HasPendingChildren(parent, visit);
}
