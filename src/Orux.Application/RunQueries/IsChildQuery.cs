namespace Orux.Application.RunQueries;

internal sealed record IsChildQuery(string Run)
    : IQuery<bool>;

internal sealed class IsChildHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<IsChildQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsChildQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(executionReader.HasChild(run));
    }
}
