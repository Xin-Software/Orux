using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.BrainPolicy;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteAccounting
{
    // Lifetime roots separate delegated work from synchronous calls, unlike BudgetRoot.
    internal bool AdmitOperating(string run)
    {
        if (Limits.Weekly is not { Operating: true } policy)
            return true;
        string root = writer.Execution.Invocations.GetRootByChild(run) as string ?? run;
        if (writer.Usage.OperatingAdmissions.HasRoot(root) != null)
            return true;
        string stimulus =
            writer.Brain.BrainOrigins.ReadAdmitOperating(root) as string ?? "run:" + root;
        long period = Period();
        if (!Admitted(stimulus) && !ReadBalance(period).AllowsNewWork(policy))
            return false;
        writer.Usage.OperatingAdmissions.InsertAdmitOperating(root, stimulus, period);
        return true;
    }

    internal bool Admitted(string stimulus) =>
        writer.Usage.OperatingAdmissions.ReadAdmitted(stimulus) != null;

    internal bool OpenForNewWork() => Limits.Weekly is not { Operating: true } policy
        || ReadBalance(Period()).AllowsNewWork(policy);

    internal bool CanDiscover(string item) => Limits.Weekly is not { } policy
        || (ReadBalance(Period()).Ceiling(policy) == null
            && (Admitted("discovery:" + item) || OpenForNewWork()));

    internal object HeldWork() => new
    {
        executions = writer.Usage.OperatingHolds.ReadHeldWork(),
        stimuli = writer.Brain.BrainInbox.ReadHeldWorkCount(),
        reviewsAtRisk = writer.Brain.BrainInbox.ReadHeldWork(),
    };
}

internal sealed partial class BudgetPolicy
{
    internal const string HeldReason = "operating_allowance_exhausted";

    internal void RefreshStimuli(BrainConfig config)
    {
        if (writer.Brain.BrainInbox.ReadRefreshStimuliState() == null)
            return;
        bool hold = !accounting.OpenForNewWork() && NeedsInference(config.Active.Version, []);
        if (writer.Brain.BrainInbox.ReadRefreshStimuli(hold) != null)
            _ = writer.Commands.Send<RefreshStimuliCommand, int>(
            new RefreshStimuliCommand(hold)).Value;
    }

    // Check active duplicates per authenticated grant before consuming its input allowance.
    internal void CheckSource(BrainMessage message, string grant)
    {
        if (writer.Brain.BrainInbox.ReadCheckSourceThread(message.ConversationId, message.Text)
            != null)
            throw new ApiError(429, "duplicate_pending_message");
        if (writer.Brain.BrainInbox.ReadCheckSource(grant) != null)
            throw new ApiError(429, "integration_backpressure");
    }

    internal bool ReleaseExecution(Run run)
    {
        if (run.State != "queued")
            return true;
        if (Limits.Weekly is { Operating: true } && NeedsInference(run.WorkflowVersion, [])
            && !accounting.AdmitOperating(run.RunId))
        {
            writer.Usage.OperatingHolds.InsertReleaseExecution(run.RunId);
            writer.Changed(run.RunId);
            return false;
        }
        writer.Usage.OperatingHolds.UpdateReleaseExecution(run.RunId, Now());
        return true;
    }

    // Persist initial holds before the execution can age in an offline queue.
    /// <inheritdoc />
    public void QueueObjective(Run run)
    {
        if (!accounting.OpenForNewWork() && NeedsInference(run.WorkflowVersion, []))
            writer.Usage.OperatingHolds.InsertQueueObjective(run.RunId);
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

internal sealed record RefreshStimuliCommand(bool Hold)
    : ICommand<int>;

internal sealed class RefreshStimuliHandler(SqliteWriteContext writer)
    : CommandHandler<RefreshStimuliCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RefreshStimuliCommand message)
    {
        bool hold = message.Hold;
        return writer.Brain.BrainInbox.UpdateRefreshStimuli(hold);
    }
}
