namespace Orux.Application.Runs.Queries;

internal sealed record DelegatedResultQuery(string Run)
    : IQuery<string>;

internal sealed class DelegatedResultHandler(
    IDispatchReader dispatchReader)
    : ISyncQueryHandler<DelegatedResultQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(DelegatedResultQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string>.Success(dispatchReader.GetValueByRun(run)
            ?? throw new InvalidOperationException("missing_external_result"));
    }
}
