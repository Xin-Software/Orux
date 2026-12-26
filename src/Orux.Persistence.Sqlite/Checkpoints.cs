using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore : ICheckpoints
{
    private void InitializeCheckpoints() =>
        writer.Execute(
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

    void ICheckpoints.Complete(string run, string visit, string body) =>
        writer.Write(
            () =>
        {
            int inserted = writer.Checkpoint.OperationReceipts.InsertReceipt(run, visit, body);
            if (inserted == 1 && writer.Execution.Runs.GetStateById(run) is "suspended")
                Change(run, "resuming");
            return inserted;
        });

    string? ICheckpoints.Receipt(string run, string visit) =>
        writer.Checkpoint.Receipt(run, visit);

    string? ICheckpoints.Read(string run) => writer.Checkpoint.Read(run);

    void ICheckpoints.Save(string run, long expected, string body, bool observed) =>
        writer.Checkpoint.Save(run, expected, body, observed);
}
