using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EventCommands
{
    /// <summary>Records a changed checkpoint for a delegated run.</summary>
    public void ObserveCheckpoint(string run, string? checkpoint) => writer.Write(
        () =>
        {
            string? prior = writer.Execution.Runs.GetCheckpointByRun(run) as string;
            if (prior == checkpoint)
                return 0;

            writer.Execution.Runs.SetRemoteCheckpoint(run, checkpoint);
            writer.Changed(run);
            return 0;
        });

    /// <summary>Gets the external operation status visible to the run owner.</summary>
    public object ExternalStatus(string owner, string run)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            return writer.Dispatch.External.ExternalStatus(run).Select(r => (object)new
            {
                externalId = r.Remote,
                contractRevision = r.Revision,
                polls = r.Polls,
                humanOnlyCheckpoint = r.Checkpoint,
                historyComplete = false
            }).SingleOrDefault() ?? throw new ApiError(404, "unknown_external_operation");
        }
    }

    /// <summary>Records an external operation intent and returns its unique key.</summary>
    public string CreateExternalIntent(string run, string revision) => writer.Write(
        () =>
        {
            string key = Guid.NewGuid().ToString("N");
            if (writer.Dispatch.External.InsertCreateExternalIntent(run, key, revision, Now()) != 1)
                throw new InvalidOperationException("ambiguous_external_create");

            writer.Changed(run);
            return key;
        });

    /// <summary>Returns whether the run has a recorded external operation intent.</summary>
    public bool HasExternalIntent(string run)
    {
        lock (writer.Sync)
            return writer.Dispatch.External.GetKeyByRun(run) != null;
    }

    /// <summary>Records the external operation identifier returned on acceptance.</summary>
    public void ExternalAccepted(string run, string id) => writer.Write(
        () =>
        {
            writer.Dispatch.External.UpdateExternalAccepted(run, id);
            writer.Changed(run);
            return 0;
        });

    /// <summary>Claims the next external operation due for a status poll.</summary>
    public (Run Run, string Id, string Revision)? DueExternal() =>
        writer.Write<(Run, string, string)?>(
            () =>
            {
                (Run Run, string Id, string Revision, int Polls) work =
                    writer.Execution.Runs.DueExternal(Now()).Select(r => (
                        Run: ReadRun(r),
                        Id: r.ExternalId,
                        Revision: r.ExternalRevision,
                        Polls: r.ExternalPolls
    )).SingleOrDefault();

                if (work.Run == null)
                    return null;

                if (work.Polls >= 120
                    || DateTimeOffset.Parse(work.Run.CreatedAt)
                        < DateTimeOffset.UtcNow.AddHours(-1))
                {
                    Runs.Change(work.Run.RunId, "uncertain");
                    return null;
                }

                double delay = Math.Min(30, 1 + work.Polls) + Random.Shared.NextDouble();
                writer.Dispatch.External.UpdateDueExternal(
                    work.Run.RunId,
                    DateTimeOffset.UtcNow.AddSeconds(delay).ToString("O"));
                return (work.Run, work.Id, work.Revision);
            });

    /// <summary>Records external cancellation and starts cancelling a suspended run.</summary>
    public void ExternalCancelled(string run) => writer.Write(
        () =>
        {
            if (writer.Execution.Runs.GetStateById(run) as string != "suspended")
                return 0;

            writer.Execution.Runs.MarkRemoteCancelled(run);
            writer.Changed(run);
            Runs.Change(run, "cancelling");
            return 0;
        });

    /// <summary>Resolves the run cancellation outcome from remote evidence.</summary>
    public string CancellationOutcome(string run)
    {
        lock (writer.Sync)
        {
            if (KnownRemoteFailure(run))
                return "failed";

            if (writer.Execution.Runs.HasRemoteCancellations(run) != null)
                return "cancelled";

            return Runs.Ambiguous(run) ? "uncertain" : "cancelled";
        }
    }

    /// <summary>Records an external failure and starts cancelling a suspended run.</summary>
    public void ExternalFailed(string run) => writer.Write(
        () =>
        {
            if (writer.Execution.Runs.GetStateById(run) as string != "suspended")
                return 0;

            writer.Execution.Runs.MarkExternalFailure(run);
            Runs.Change(run, "cancelling");
            return 0;
        });

    /// <summary>Returns whether a remote failure is recorded for the run.</summary>
    public bool KnownRemoteFailure(string run)
    {
        lock (writer.Sync)
            return writer.Execution.Runs.HasExternalFailures(run) != null;
    }

    /// <summary>Persists a delegated result and marks a suspended run ready to resume.</summary>
    public void ExternalReady(string run, string value) => writer.Write(
        () =>
        {
            if (writer.Execution.Runs.GetStateById(run) as string != "suspended")
                return 0;

            writer.Dispatch.External.UpdateExternalReady(run, value);
            Runs.Change(run, "resuming");
            return 0;
        });

    /// <summary>Returns whether the run has a persisted delegated result.</summary>
    public bool HasDelegatedResult(string run)
    {
        lock (writer.Sync)
            return writer.Dispatch.External.GetValueByRun(run) is string;
    }

    /// <summary>Reads the persisted delegated result for the run.</summary>
    public string DelegatedResult(string run)
    {
        lock (writer.Sync)
            return writer.Dispatch.External.GetValueByRun(run) as string
                ?? throw new InvalidOperationException("missing_external_result");
    }
}
