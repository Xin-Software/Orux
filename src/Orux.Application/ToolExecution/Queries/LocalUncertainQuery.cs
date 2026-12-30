namespace Orux.Application.ToolExecution.Queries;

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

/// <summary>Dispatches LocalUncertain requests.</summary>
public static class LocalUncertainQueryExtensions
{
    /// <summary>Reads the LocalUncertain projection.</summary>
    public static bool LocalUncertain(this IQueryBus queries, string run) =>
        queries.Get<LocalUncertainQuery, bool>(new(run)).Require();
}
