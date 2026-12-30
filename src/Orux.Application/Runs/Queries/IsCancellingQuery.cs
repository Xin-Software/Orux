namespace Orux.Application.Runs.Queries;

internal sealed record IsCancellingQuery(string Run)
    : IQuery<bool>;

internal sealed class IsCancellingHandler(
    IRunMetadataReader metadata)
    : ISyncQueryHandler<IsCancellingQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsCancellingQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(metadata.GetStateById(run) ==
            "cancelling");
    }
}

/// <summary>Dispatches IsCancelling requests.</summary>
public static class IsCancellingQueryExtensions
{
    /// <summary>Reads the IsCancelling projection.</summary>
    public static bool IsCancelling(this IQueryBus queries, string run) =>
        queries.Get<IsCancellingQuery, bool>(new(run)).Require();
}
