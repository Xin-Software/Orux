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
        string root = executionData.GetRootByChild(run) ?? run;
        if (usageData.HasRoot(root))
            return true;
        string stimulus =
            brainData.ReadAdmitOperating(root) ?? "run:" + root;
        long period = Period();
        if (!Admitted(stimulus) && !ReadBalance(period).AllowsNewWork(policy))
            return false;
        usageData.AdmitOperating(root, stimulus, period);
        return true;
    }

    internal bool Admitted(string stimulus) =>
        usageData.IsAdmitted(stimulus);

    internal bool OpenForNewWork() => Limits.Weekly is not { Operating: true } policy
        || ReadBalance(Period()).AllowsNewWork(policy);

    internal bool CanDiscover(string item) => Limits.Weekly is not { } policy
        || (ReadBalance(Period()).Ceiling(policy) == null
            && (Admitted("discovery:" + item) || OpenForNewWork()));

    /// <inheritdoc />
    public object HeldWork() => new
    {
        executions = usageData.ReadHeldWork(),
        stimuli = brainData.ReadHeldWorkCount(),
        reviewsAtRisk = brainData.ReadHeldWork(),
    };
}

public sealed partial class BudgetPolicy
{
    internal const string HeldReason = "operating_allowance_exhausted";

    internal void RefreshStimuli(BrainConfig config)
    {
        if (!brainData.HasQueuedStimuli())
            return;
        bool hold = !accounting.OpenForNewWork() && NeedsInference(config.Active.Version, []);
        if (brainData.NeedsHoldChange(hold))
            _ = commands.Send<RefreshStimuliCommand, int>(
            new RefreshStimuliCommand(hold)).Require();
    }

    // Check active duplicates per authenticated grant before consuming its input allowance.
    internal void CheckSource(BrainMessage message, string grant)
    {
        if (brainData.HasPendingMessage(message.ConversationId, message.Text))
            throw new ApiError(429, "duplicate_pending_message");
        if (brainData.AtGrantCapacity(grant))
            throw new ApiError(429, "integration_backpressure");
    }

    internal bool ReleaseExecution(Run run)
    {
        if (run.State != "queued")
            return true;
        if (Limits.Weekly is { Operating: true } && NeedsInference(run.WorkflowVersion, [])
            && !accounting.AdmitOperating(run.RunId))
        {
            usageData.HoldExecution(run.RunId);
            executionChanges.Changed(run.RunId);
            return false;
        }
        usageData.ReleaseExecution(run.RunId, Now());
        return true;
    }

    // Persist initial holds before the execution can age in an offline queue.
    /// <inheritdoc />
    public void QueueObjective(string id, string version)
    {
        if (!accounting.OpenForNewWork() && NeedsInference(version, []))
            usageData.HoldObjective(id);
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
