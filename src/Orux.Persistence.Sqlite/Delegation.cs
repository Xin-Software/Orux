using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Records a changed checkpoint for a delegated run.</summary>
    public void ObserveCheckpoint(string run, string? checkpoint) => writer.Write(
        () =>
        {
            string? prior = writer.Scalar(
                "SELECT checkpoint FROM remote_checkpoints WHERE run=$0",
                run
            ) as string;
            if (prior == checkpoint)
                return 0;

            writer.Exec(
                "INSERT INTO remote_checkpoints VALUES($0,$1) " +
                "ON CONFLICT(run) DO UPDATE SET checkpoint=excluded.checkpoint",
                run,
                checkpoint
            );
            writer.Changed(run);
            return 0;
        }
    );

    /// <summary>Gets the external operation status visible to the run owner.</summary>
    public object ExternalStatus(string owner, string run)
    {
        lock (writer.Sync)
        {
            Get(owner, run);
            return writer.Rows<object>(
                "SELECT remote,revision,polls,checkpoint FROM external " +
                "LEFT JOIN remote_checkpoints USING(run) WHERE run=$0",
                r => new
                {
                    externalId = r.IsDBNull(0) ? null : r.GetString(0),
                    contractRevision = r.GetString(1),
                    polls = r.GetInt32(2),
                    humanOnlyCheckpoint = r.IsDBNull(3) ? null : r.GetString(3),
                    historyComplete = false
                },
                run
            ).SingleOrDefault() ?? throw new ApiError(404, "unknown_external_operation");
        }
    }

    /// <summary>Records an external operation intent and returns its unique key.</summary>
    public string CreateExternalIntent(string run, string revision) => writer.Write(
        () =>
        {
            string key = Guid.NewGuid().ToString("N");
            if (writer.Exec(
                "INSERT OR IGNORE INTO external(run,key,revision,polls,due) " +
                "SELECT id,$1,$2,0,$3 FROM runs WHERE id=$0 AND state='running'",
                run,
                key,
                revision,
                Now()
            ) != 1)
                throw new InvalidOperationException("ambiguous_external_create");

            writer.Changed(run);
            return key;
        }
    );

    /// <summary>Returns whether the run has a recorded external operation intent.</summary>
    public bool HasExternalIntent(string run)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT key FROM external WHERE run=$0", run) != null;
    }

    /// <summary>Records the external operation identifier returned on acceptance.</summary>
    public void ExternalAccepted(string run, string id) => writer.Write(
        () =>
        {
            writer.Exec("UPDATE external SET remote=$1 WHERE run=$0", run, id);
            writer.Changed(run);
            return 0;
        }
    );

    /// <summary>Claims the next external operation due for a status poll.</summary>
    public (Run Run, string Id, string Revision)? DueExternal() =>
        writer.Write<(Run, string, string)?>(
            () =>
            {
                (Run Run, string Id, string Revision, int Polls) work = writer.Rows(
                    $"SELECT {Columns},remote AS externalId,x.revision AS externalRevision," +
                    "polls AS externalPolls FROM runs JOIN external x ON x.run=runs.id " +
                    "WHERE state='suspended' AND due<=$0 ORDER BY due LIMIT 1",
                    r => (
                        Run: ReadRun(r),
                        Id: r.GetString(r.GetOrdinal("externalId")),
                        Revision: r.GetString(r.GetOrdinal("externalRevision")),
                        Polls: r.GetInt32(r.GetOrdinal("externalPolls"))
                    ),
                    Now()
                ).SingleOrDefault();

                if (work.Run == null)
                    return null;

                if (work.Polls >= 120
                    || DateTimeOffset.Parse(work.Run.CreatedAt)
                        < DateTimeOffset.UtcNow.AddHours(-1))
                {
                    Change(work.Run.RunId, "uncertain");
                    return null;
                }

                double delay = Math.Min(30, 1 + work.Polls) + Random.Shared.NextDouble();
                writer.Exec(
                    "UPDATE external SET polls=polls+1,due=$1 WHERE run=$0",
                    work.Run.RunId,
                    DateTimeOffset.UtcNow.AddSeconds(delay).ToString("O")
                );
                return (work.Run, work.Id, work.Revision);
            }
        );

    /// <summary>Records external cancellation and starts cancelling a suspended run.</summary>
    public void ExternalCancelled(string run) => writer.Write(
        () =>
        {
            if (writer.Scalar("SELECT state FROM runs WHERE id=$0", run) as string != "suspended")
                return 0;

            writer.Exec("INSERT OR IGNORE INTO remote_cancellations VALUES($0)", run);
            writer.Changed(run);
            Change(run, "cancelling");
            return 0;
        }
    );

    /// <summary>Resolves the run cancellation outcome from remote evidence.</summary>
    public string CancellationOutcome(string run)
    {
        lock (writer.Sync)
        {
            if (KnownRemoteFailure(run))
                return "failed";

            if (writer.Scalar("SELECT run FROM remote_cancellations WHERE run=$0", run) != null)
                return "cancelled";

            return Ambiguous(run) ? "uncertain" : "cancelled";
        }
    }

    /// <summary>Records an external failure and starts cancelling a suspended run.</summary>
    public void ExternalFailed(string run) => writer.Write(
        () =>
        {
            if (writer.Scalar("SELECT state FROM runs WHERE id=$0", run) as string != "suspended")
                return 0;

            writer.Exec("INSERT OR IGNORE INTO external_failures VALUES($0)", run);
            Change(run, "cancelling");
            return 0;
        }
    );

    /// <summary>Returns whether a remote failure is recorded for the run.</summary>
    public bool KnownRemoteFailure(string run)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT run FROM external_failures WHERE run=$0", run) != null;
    }

    /// <summary>Persists a delegated result and marks a suspended run ready to resume.</summary>
    public void ExternalReady(string run, string value) => writer.Write(
        () =>
        {
            if (writer.Scalar("SELECT state FROM runs WHERE id=$0", run) as string != "suspended")
                return 0;

            writer.Exec("UPDATE external SET value=$1 WHERE run=$0", run, value);
            Change(run, "resuming");
            return 0;
        }
    );

    /// <summary>Returns whether the run has a persisted delegated result.</summary>
    public bool HasDelegatedResult(string run)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT value FROM external WHERE run=$0", run) is string;
    }

    /// <summary>Reads the persisted delegated result for the run.</summary>
    public string DelegatedResult(string run)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT value FROM external WHERE run=$0", run) as string
                ?? throw new InvalidOperationException("missing_external_result");
    }
}
