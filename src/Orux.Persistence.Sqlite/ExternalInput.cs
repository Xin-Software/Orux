using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Resolves the remote identifier of an eligible suspended run.</summary>
    public string ExternalInputTarget(string run, string revision)
    {
        lock (writer.Sync)
            return writer.Scalar(
                "SELECT remote FROM external JOIN runs ON runs.id=external.run " +
                "WHERE run=$0 AND revision=$1 AND runs.state='suspended'",
                run,
                revision
            ) as string ?? throw new ApiError(409, "external_input_unavailable");
    }

    /// <summary>Reads the prior outcome for a matching idempotent external decision.</summary>
    public string? ExternalDecision(string run, string key, string checkpoint, string digest)
    {
        lock (writer.Sync)
        {
            (string Checkpoint, string Digest, string Outcome) existing = writer.Rows(
                "SELECT checkpoint,digest,outcome FROM external_decisions WHERE run=$0 AND key=$1",
                r => (Checkpoint: r.GetString(0), Digest: r.GetString(1), Outcome: r.GetString(2)),
                run,
                key
            ).SingleOrDefault();
            if (existing.Outcome != null
                && (existing.Checkpoint != checkpoint || existing.Digest != digest))
                throw new ApiError(409, "idempotency_conflict");
            return existing.Outcome;
        }
    }

    /// <summary>Claims a new external decision or returns its existing outcome.</summary>
    public (string Operation, string? Existing) ExternalDecisionIntent(
        string run,
        string key,
        string checkpoint,
        string digest,
        string actor
    ) =>
        writer.Write<(string, string?)>(
            () =>
        {
            string? existing = ExternalDecision(run, key, checkpoint, digest);
            if (existing != null)
                return ("", existing);
            string operation = Guid.NewGuid().ToString("N");
            if (Convert.ToInt64(
                writer.Scalar(
                "SELECT count(*) FROM external_decisions WHERE run=$0",
                run
            )
            ) >= 16)
                throw new ApiError(429, "external_input_capacity");
            if (writer.Exec(
                "INSERT OR IGNORE INTO external_decisions " +
                "SELECT id,$1,$2,$3,$4,'pending' FROM runs WHERE id=$0 AND state='suspended'",
                run,
                key,
                checkpoint,
                digest,
                operation
            ) != 1)
                throw new ApiError(409, "checkpoint_claimed");
            writer.Changed(run);
            return (operation, null);
        }
        );

    /// <summary>Records the decision outcome and schedules an immediate status poll.</summary>
    public void ExternalDecisionOutcome(
        string run,
        string key,
        string outcome
    ) => writer.Write(
        () =>
    {
        writer.Exec(
            "UPDATE external_decisions SET outcome=$2 WHERE run=$0 AND key=$1",
            run,
            key,
            outcome
        );
        writer.Exec("UPDATE external SET due=$1 WHERE run=$0", run, Now());
        writer.Changed(run);
        return 0;
    }
    );
}
