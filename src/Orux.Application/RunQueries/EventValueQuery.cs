namespace Orux.Application.RunQueries;

internal sealed record EventValueQuery(string Run)
    : IQuery<string>;

internal sealed class EventValueHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<EventValueQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(EventValueQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string>.Success(executionReader.GetValueByRun(run)
            ?? throw new InvalidOperationException("Missing event receipt"));
    }
}
