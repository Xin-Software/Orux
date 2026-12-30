namespace Orux.Application.Runs.Queries;

internal sealed record HasDelegatedResultQuery(string Run)
    : IQuery<bool>;

internal sealed class HasDelegatedResultHandler(
    IDispatchReader dispatchReader)
    : ISyncQueryHandler<HasDelegatedResultQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasDelegatedResultQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(dispatchReader.GetValueByRun(run) is string);
    }
}
