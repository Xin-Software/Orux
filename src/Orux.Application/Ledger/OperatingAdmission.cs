using Orux.Core;
using static Orux.Application.Ledger.BrainPolicy;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerAccounting
{
    // Lifetime roots separate delegated work from synchronous calls, unlike BudgetRoot.
    internal bool AdmitOperating(string run)
    {
        if (Limits.Weekly is not { Operating: true } policy)
            return true;
        string root = writer.Execution.GetRootByChild(run) ?? run;
        if (writer.Usage.HasRoot(root))
            return true;
        string stimulus =
            writer.Brain.ReadAdmitOperating(root) ?? "run:" + root;
        long period = Period();
        if (!Admitted(stimulus) && !ReadBalance(period).AllowsNewWork(policy))
            return false;
        writer.Usage.AdmitOperating(root, stimulus, period);
        return true;
    }

    internal bool Admitted(string stimulus) =>
        writer.Usage.IsAdmitted(stimulus);

    internal bool OpenForNewWork() => Limits.Weekly is not { Operating: true } policy
        || ReadBalance(Period()).AllowsNewWork(policy);

    internal bool CanDiscover(string item) => Limits.Weekly is not { } policy
        || (ReadBalance(Period()).Ceiling(policy) == null
            && (Admitted("discovery:" + item) || OpenForNewWork()));

    /// <inheritdoc />
    public object HeldWork() => new
    {
        executions = writer.Usage.ReadHeldWork(),
        stimuli = writer.Brain.ReadHeldWorkCount(),
        reviewsAtRisk = writer.Brain.ReadHeldWork(),
    };
}

public sealed partial class BudgetPolicy
{
    internal const string HeldReason = "operating_allowance_exhausted";

    internal void RefreshStimuli(BrainConfig config)
    {
        if (!writer.Brain.HasQueuedStimuli())
            return;
        bool hold = !accounting.OpenForNewWork() && NeedsInference(config.Active.Version, []);
        if (writer.Brain.NeedsHoldChange(hold))
            _ = writer.Commands.Send<RefreshStimuliCommand, int>(
            new RefreshStimuliCommand(hold)).Require();
    }

    // Check active duplicates per authenticated grant before consuming its input allowance.
    internal void CheckSource(BrainMessage message, string grant)
    {
        if (writer.Brain.HasPendingMessage(message.ConversationId, message.Text))
            throw new ApiError(429, "duplicate_pending_message");
        if (writer.Brain.AtGrantCapacity(grant))
            throw new ApiError(429, "integration_backpressure");
    }

    internal bool ReleaseExecution(Run run)
    {
        if (run.State != "queued")
            return true;
        if (Limits.Weekly is { Operating: true } && NeedsInference(run.WorkflowVersion, [])
            && !accounting.AdmitOperating(run.RunId))
        {
            writer.Usage.HoldExecution(run.RunId);
            writer.Changed(run.RunId);
            return false;
        }
        writer.Usage.ReleaseExecution(run.RunId, Now());
        return true;
    }

    // Persist initial holds before the execution can age in an offline queue.
    /// <inheritdoc />
    public void QueueObjective(string id, string version)
    {
        if (!accounting.OpenForNewWork() && NeedsInference(version, []))
            writer.Usage.HoldObjective(id);
    }

    internal bool NeedsInference(string revision, HashSet<string> visited)
    {
        if (!visited.Add(revision))
            return false;
        foreach (WorkflowRow row in Catalog.DesignFor(revision)?.Rows ?? [])
        {
            if (row.IsAi)
                return true;
            if (row.Kind == "Delegate workflow")
                continue;
            foreach (string key in Bindings(row))
                if (Catalog.TryCallable(key, out CallableWorkflow? target)
                    && NeedsInference(target.Version, visited))
                    return true;
        }
        return false;
    }
}
