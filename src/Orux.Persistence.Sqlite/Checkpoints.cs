using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore : ICheckpoints
{
    private void InitializeCheckpoints() =>
        writer.Exec(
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
            """
        );

    void ICheckpoints.Complete(string run, string visit, string body) =>
        writer.Write(
            () =>
        {
            int inserted = writer.Exec(
                "INSERT OR IGNORE INTO operation_receipts VALUES($0,$1,$2)",
                run,
                visit,
                body
            );
            if (inserted == 1 && writer.Scalar(
                "SELECT state FROM runs WHERE id=$0",
                run
            ) is "suspended")
                Change(run, "resuming");
            return inserted;
        }
        );

    string? ICheckpoints.Receipt(string run, string visit)
    {
        lock (writer.Sync)
            return writer.Scalar(
                "SELECT body FROM operation_receipts WHERE run=$0 AND visit=$1",
                run,
                visit
            ) as string;
    }

    string? ICheckpoints.Read(string run)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT body FROM execution_checkpoints WHERE run=$0", run)
                as string;
    }

    void ICheckpoints.Save(string run, long expected, string body, bool observed) =>
        writer.Write(
            () =>
        {
            int count = expected == 0
                ? writer.Exec(
                    "INSERT OR IGNORE INTO execution_checkpoints VALUES ($0,1,$1)",
                    run,
                    body
                )
                : writer.Exec(
                    """
                    UPDATE execution_checkpoints SET revision=revision+1,body=$1
                    WHERE run=$0 AND revision=$2
                    """,
                    run,
                    body,
                    expected
                );
            if (count != 1)
                throw new InvalidDataException("Concurrent workflow checkpoint.");
            if (observed)
            {
                writer.Exec("UPDATE runs SET checkpoint_at=$1 WHERE id=$0", run, Now());
                writer.Changed(run);
            }
            return count;
        }
        );
}
