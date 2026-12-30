namespace Orux.Application.Runs.Queries;

internal sealed record EventValueQuery(string Run)
    : IQuery<string>;

internal sealed class EventValueHandler(
    IExternalOperationReader externalData)
    : ISyncQueryHandler<EventValueQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(EventValueQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string>.Success(externalData.GetValueByRun(run)
            ?? throw new InvalidOperationException("Missing event receipt"));
    }
}
