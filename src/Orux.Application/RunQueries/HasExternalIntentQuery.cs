namespace Orux.Application.RunQueries;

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
