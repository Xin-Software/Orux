namespace Orux.Application.Ledger;

internal sealed class CheckpointStore(LedgerSession db)
{
    internal ExecutionCheckpointsMap ExecutionCheckpoints =>
        db.Storage.Checkpoint.ExecutionCheckpoints;
    internal OperationReceiptsMap OperationReceipts => db.Storage.Checkpoint.OperationReceipts;

    internal string? Receipt(string run, string visit) =>
        db.Queries.Get<ReceiptQuery, string?>(
            new ReceiptQuery(run, visit)).Value;

    internal string? Read(string run) =>
        db.Queries.Get<ReadCheckpointQuery, string?>(
            new ReadCheckpointQuery(run)).Value;

    internal void Save(string run, long expected, string body, bool observed) =>
        _ = db.Commands.Send<SaveCommand, int>(
            new SaveCommand(run, expected, body, observed)).Value;

    internal bool RecordReceipt(string run, string visit, string body) =>
        OperationReceipts.InsertReceipt(run, visit, body) == 1;
}
