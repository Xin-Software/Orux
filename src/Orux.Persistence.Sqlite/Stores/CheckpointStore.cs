using Orux.Application;
namespace Orux.Persistence.Sqlite;

internal sealed class CheckpointStore(SqliteWriteContext db)
{
    internal ExecutionCheckpointsMap ExecutionCheckpoints { get; } = new(db);
    internal OperationReceiptsMap OperationReceipts { get; } = new(db);

    internal string? Receipt(string run, string visit) =>
        db.Queries.Get<ReceiptQuery, string?>(
            new ReceiptQuery(run, visit)).Value;

    internal string? Read(string run) =>
        db.Queries.Get<ReadCheckpointQuery, string?>(
            new ReadCheckpointQuery(run)).Value;

    internal void Save(string run, long expected, string body, bool observed) =>
        _ = db.Commands.Send<SaveCommand, int>(
            new SaveCommand(run, expected, body, observed)).Value;

    internal void Initialize() =>
        db.Execute(
            """
            CREATE TABLE IF NOT EXISTS execution_checkpoints(
              run TEXT PRIMARY KEY REFERENCES runs(id) ON DELETE CASCADE,
              revision INTEGER NOT NULL,
              body TEXT NOT NULL CHECK(json_valid(body))
            );
            CREATE TABLE IF NOT EXISTS operation_receipts(
              run TEXT REFERENCES runs(id) ON DELETE CASCADE,
              visit TEXT NOT NULL,
              body TEXT NOT NULL CHECK(json_valid(body)),
              PRIMARY KEY(run,visit)
            )
            """);

    internal bool RecordReceipt(string run, string visit, string body) =>
        OperationReceipts.InsertReceipt(run, visit, body) == 1;
}

internal sealed record ReceiptQuery(string Run, string Visit)
    : IQuery<string?>;

internal sealed class ReceiptHandler(
    SqliteWriteContext db,
    CheckpointStore ledger)
    : QueryHandler<ReceiptQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(ReceiptQuery message)
    {
        lock (db.Sync)
            return ledger.OperationReceipts.GetReceipt(message.Run, message.Visit) as string;
    }
}

internal sealed record ReadCheckpointQuery(string Run)
    : IQuery<string?>;

internal sealed class ReadCheckpointHandler(
    SqliteWriteContext db,
    CheckpointStore ledger)
    : QueryHandler<ReadCheckpointQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(ReadCheckpointQuery message)
    {
        string run = message.Run;
        lock (db.Sync)
            return ledger.ExecutionCheckpoints.GetBodyByRun(run)
                as string;
    }
}

internal sealed record SaveCommand(
    string Run,
    long Expected,
    string Body,
    bool Observed)
    : ICommand<int>;

internal sealed class SaveHandler(
    SqliteWriteContext db,
    CheckpointStore ledger)
    : CommandHandler<SaveCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(SaveCommand message)
    {
        string run = message.Run;
        int count = message.Expected == 0
            ? ledger.ExecutionCheckpoints.CreateCheckpoint(run, message.Body)
            : ledger.ExecutionCheckpoints.ReplaceCheckpoint(run, message.Body, message.Expected);
        if (count != 1)
            throw new InvalidDataException("Concurrent workflow checkpoint.");
        if (message.Observed)
        {
            db.Execution.Runs.ReplaceCheckpoint(run, DateTimeOffset.UtcNow.ToString("O"));
            db.Changed(run);
        }
        return count;
    }
}
