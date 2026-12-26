using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EventCommands
{
    /// <summary>Resolves the remote identifier of an eligible suspended run.</summary>
    public string ExternalInputTarget(string run, string revision)
    {
        lock (writer.Sync)
            return writer.Dispatch.External.ReadExternalInputTarget(run, revision) as string
                ?? throw new ApiError(409, "external_input_unavailable");
    }

    /// <summary>Reads the prior outcome for a matching idempotent external decision.</summary>
    public string? ExternalDecision(string run, string key, string checkpoint, string digest)
    {
        lock (writer.Sync)
        {
            (string Checkpoint, string Digest, string Outcome) existing =
                writer.Dispatch.ExternalDecisions.ExternalDecision(run, key)
                    .Select(r => (Checkpoint: r.Checkpoint, Digest: r.Digest, Outcome: r.Outcome))
                        .SingleOrDefault();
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
        string digest) =>
        writer.Write<(string, string?)>(
            () =>
        {
            string? existing = ExternalDecision(run, key, checkpoint, digest);
            if (existing != null)
                return ("", existing);
            string operation = Guid.NewGuid().ToString("N");
            if (Convert.ToInt64(
                writer.Dispatch.ExternalDecisions.CountRun(run)) >= 16)
                throw new ApiError(429, "external_input_capacity");
            if (writer.Dispatch.ExternalDecisions.InsertExternalDecisionIntent(
                    run,
                    key,
                    checkpoint,
                    digest,
                    operation) != 1)
                throw new ApiError(409, "checkpoint_claimed");
            writer.Changed(run);
            return (operation, null);
        });

    /// <summary>Records the decision outcome and schedules an immediate status poll.</summary>
    public void ExternalDecisionOutcome(
        string run,
        string key,
        string outcome) => writer.Write(
            () =>
    {
        writer.Dispatch.ExternalDecisions.UpdateExternalDecisionOutcome(run, key, outcome);
        writer.Dispatch.External.UpdateExternalDecisionOutcome(run, Now());
        writer.Changed(run);
        return 0;
    });
}
