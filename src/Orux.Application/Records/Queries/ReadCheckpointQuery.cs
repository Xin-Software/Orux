namespace Orux.Application.Records.Queries;

internal sealed record ReadCheckpointQuery(string Run)
    : IQuery<string?>;

internal sealed class ReadCheckpointHandler(
    ICheckpointReader ledger)
    : ISyncQueryHandler<ReadCheckpointQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ReadCheckpointQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string?>.Success(ledger.GetBodyByRun(run));
    }
}
