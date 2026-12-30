namespace Orux.Application.Runs.Queries;

internal sealed record IsChildQuery(string Run)
    : IQuery<bool>;

internal sealed class IsChildHandler(
    IInvocationReader invocationData)
    : ISyncQueryHandler<IsChildQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsChildQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(invocationData.HasChild(run));
    }
}
