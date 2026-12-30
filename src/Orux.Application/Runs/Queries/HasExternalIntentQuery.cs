namespace Orux.Application.Runs.Queries;

internal sealed record HasExternalIntentQuery(string Run)
    : IQuery<bool>;

internal sealed class HasExternalIntentHandler(
    IDispatchReader dispatchReader)
    : ISyncQueryHandler<HasExternalIntentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasExternalIntentQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(dispatchReader.GetKeyByRun(run) != null);
    }
}

/// <summary>Dispatches HasExternalIntent requests.</summary>
public static class HasExternalIntentQueryExtensions
{
    /// <summary>Reads the HasExternalIntent projection.</summary>
    public static bool HasExternalIntent(this IQueryBus queries, string run) =>
        queries.Get<HasExternalIntentQuery, bool>(new(run)).Require();
}
