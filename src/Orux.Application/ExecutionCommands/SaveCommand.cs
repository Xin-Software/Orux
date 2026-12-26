namespace Orux.Application.ExecutionCommands;

internal sealed record SaveCommand(
    string Run,
    long Expected,
    string Body,
    bool Observed)
    : ICommand<int>;

internal sealed class SaveHandler(
    ExecutionTables executionTables,
    LedgerStorage db,
    CheckpointStore ledger)
    : ICommandHandler<SaveCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SaveCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        int count = message.Expected == 0
            ? ledger.ExecutionCheckpoints.CreateCheckpoint(run, message.Body)
            : ledger.ExecutionCheckpoints.ReplaceCheckpoint(run, message.Body, message.Expected);
        if (count != 1)
            throw new InvalidDataException("Concurrent workflow checkpoint.");
        if (message.Observed)
        {
            executionTables.Runs.ReplaceCheckpoint(run, DateTimeOffset.UtcNow.ToString("O"));
            db.Changed(run);
        }
        return Result<int>.Success(count);
    }
}
