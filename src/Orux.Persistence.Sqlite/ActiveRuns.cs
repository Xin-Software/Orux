using Orux.Core;

namespace Orux.Persistence.Sqlite;

/// <summary>Persists workflow runs and their execution state in SQLite.</summary>
public sealed partial class RunStore
{
    /// <summary>Returns the remaining execution time under the root run's age limit.</summary>
    public TimeSpan RemainingAge(Run run)
    {
        lock (writer.Sync)
        {
            string created =
                writer.Execution.Runs.ReadRemainingAge(run.RunId) as string ?? run.CreatedAt;
            return DateTimeOffset.Parse(created).AddSeconds(Limits.RunAgeSeconds) -
                DateTimeOffset.UtcNow;
        }
    }

    /// <summary>Checks whether the run is in the cancelling state.</summary>
    public bool IsCancelling(string run)
    {
        lock (writer.Sync)
            return writer.Execution.Runs.GetStateById(run) as string ==
                "cancelling";
    }

    /// <summary>Checks for unsettled effects associated with a run operation.</summary>
    public bool OperationUncertain(string run, string visit)
    {
        lock (writer.Sync)
        {
            if (PendingDelegation(run))
                return true;
            return writer.Dispatch.LocalIntents.ReadOperationUncertain(run)
                    != null ||
                writer.Dispatch.LocalCalls.ReadOperationUncertain(run, visit) != null ||
                writer.Usage.Attempts.ReadOperationUncertain(run, visit) != null ||
                HasUnsettledChildren(run, visit);
        }
    }

    /// <summary>Checks whether the run or a descendant has an uncertain outcome.</summary>
    public bool Ambiguous(string run)
    {
        lock (writer.Sync)
            return HasOpenAttempt(run) || AmbiguousEffects(run);
    }

    private bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || LocalUncertain(run) ||
        writer.Execution.Invocations.ReadAmbiguousEffects(run) != null;

    private bool PendingDelegation(string run) =>
        HasExternalIntent(run) && !HasDelegatedResult(run);
}
