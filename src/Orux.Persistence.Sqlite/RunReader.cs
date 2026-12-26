using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class RunReader(SqliteWriteContext writer, SessionCheckouts checkouts)
{
    /// <summary>Finds an existing run with the same admission key and fingerprint.</summary>
    internal Run? Prior(string owner, string key, string fingerprint)
    {
        lock (writer.Sync)
        {
            (string Run, string Fingerprint) prior =
                writer.Execution.Runs.Prior(owner, key)
                    .Select(r => (Run: r.Id, Fingerprint: r.Fingerprint)).SingleOrDefault();
            if (prior.Run == null)
                return null;
            if (prior.Fingerprint != fingerprint)
                throw new ApiError(409, "idempotency_conflict");
            return Get(owner, prior.Run);
        }
    }

    /// <summary>Gets the requested run owned by the caller.</summary>
    internal Run Get(string owner, string id)
    {
        lock (writer.Sync)
        {
            Run run =
                writer.Execution.Runs.Get(id, owner)
                    .Select(ReadRun).SingleOrDefault() ?? throw new ApiError(404, "unknown_run");
            return run with
            {
                Checkout = checkouts.Status(id),
                Reason = writer.Execution.Runs.CompletionReason(id, run.State),
            };
        }
    }
}
