namespace Orux.Application.Runs.Queries;

internal sealed record WaitingQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class WaitingHandler(
    IInvocationReader invocationData)
    : ISyncQueryHandler<WaitingQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(WaitingQuery message, CancellationToken cancellation)
    {
        return Result<bool>.Success(
            invocationData.IsWaiting(message.Parent, message.Visit));
    }
}
