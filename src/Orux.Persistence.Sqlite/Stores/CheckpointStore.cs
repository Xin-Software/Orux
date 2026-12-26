namespace Orux.Persistence.Sqlite;

internal sealed class CheckpointStore(SqliteWriteContext db)
{
    private ExecutionCheckpointsMap ExecutionCheckpoints { get; } = new(db);
    internal OperationReceiptsMap OperationReceipts { get; } = new(db);

    internal string? Receipt(string run, string visit)
    {
        lock (db.Sync)
            return OperationReceipts.GetReceipt(run, visit) as string;
    }

    internal string? Read(string run)
    {
        lock (db.Sync)
            return ExecutionCheckpoints.GetBodyByRun(run)
                as string;
    }

    internal void Save(string run, long expected, string body, bool observed) =>
        db.Write(
            () =>
        {
            int count = expected == 0
                ? ExecutionCheckpoints.CreateCheckpoint(run, body)
                : ExecutionCheckpoints.ReplaceCheckpoint(run, body, expected);
            if (count != 1)
                throw new InvalidDataException("Concurrent workflow checkpoint.");
            if (observed)
            {
                db.Execution.Runs.ReplaceCheckpoint(run, DateTimeOffset.UtcNow.ToString("O"));
                db.Changed(run);
            }
            return count;
        });
}
