using Orux.Core;
using static Orux.Application.Brain.BrainPolicy;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.Accounting;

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
