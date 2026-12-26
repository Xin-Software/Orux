namespace Orux.Persistence.Sqlite;

internal sealed class CheckpointStore(SqliteWriteContext db)
{
    private ExecutionCheckpointsMap ExecutionCheckpoints { get; } = new(db);
    private OperationReceiptsMap OperationReceipts { get; } = new(db);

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
