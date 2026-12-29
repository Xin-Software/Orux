namespace Orux.Application.RunQueries;

internal sealed record ReadyQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class ReadyHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<ReadyQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(ReadyQuery message, CancellationToken cancellation)
    {
        return Result<bool>.Success(executionReader.IsWaiting(message.Parent, message.Visit)
            && !executionReader.Ready(message.Parent, message.Visit));
    }
}
