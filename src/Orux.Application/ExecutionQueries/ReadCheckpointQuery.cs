namespace Orux.Application.ExecutionQueries;

internal sealed record ReadCheckpointQuery(string Run)
    : IQuery<string?>;

internal sealed class ReadCheckpointHandler(
    LedgerStorage db,
    CheckpointStore ledger)
    : IQueryHandler<ReadCheckpointQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ReadCheckpointQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (db.Sync)
            return Result<string?>.Success(ledger.ExecutionCheckpoints.GetBodyByRun(run)
                as string);
    }
}
