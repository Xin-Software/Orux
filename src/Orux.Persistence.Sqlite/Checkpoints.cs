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
            )
            """
        );

    string? ICheckpoints.Read(string run)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT body FROM execution_checkpoints WHERE run=$0", run)
                as string;
    }

    void ICheckpoints.Save(string run, long expected, string body) =>
        writer.Write(() =>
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
            return count;
        });
}
