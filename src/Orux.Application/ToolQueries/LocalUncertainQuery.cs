namespace Orux.Application.ToolQueries;

internal sealed record LocalUncertainQuery(string Run)
    : IQuery<bool>;

internal sealed class LocalUncertainHandler(
    IDispatchReader dispatchReader)
    : ISyncQueryHandler<LocalUncertainQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(LocalUncertainQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(
            dispatchReader.ReadLocalUncertain(run) != null);
    }
}
