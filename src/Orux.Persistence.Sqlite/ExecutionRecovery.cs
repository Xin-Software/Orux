using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class ExecutionRecovery(
    SqliteWriteContext writer,
    ExecutionLimits limits,
    SqliteAccounting accounting)
{
    /// <summary>Returns the remaining execution time under the root run's age limit.</summary>
    internal TimeSpan RemainingAge(Run run)
    {
        lock (writer.Sync)
        {
            string created =
                writer.Execution.Runs.ReadRemainingAge(run.RunId) as string ?? run.CreatedAt;
            return DateTimeOffset.Parse(created).AddSeconds(limits.RunAgeSeconds) -
                DateTimeOffset.UtcNow;
        }
    }

    /// <summary>Checks whether the run is in the cancelling state.</summary>
    internal bool IsCancelling(string run)
    {
        lock (writer.Sync)
            return writer.Execution.Runs.GetStateById(run) as string ==
                "cancelling";
    }

    /// <summary>Checks for unsettled effects associated with a run operation.</summary>
    internal bool OperationUncertain(string run, string visit)
    {
        lock (writer.Sync)
        {
            if (PendingDelegation(run))
                return true;
            return writer.Dispatch.LocalIntents.ReadOperationUncertain(run)
                    != null ||
                writer.Dispatch.LocalCalls.ReadOperationUncertain(run, visit) != null ||
                writer.Usage.Attempts.ReadOperationUncertain(run, visit) != null ||
                writer.Execution.Invocations.ReadHasUnsettledChildren(run, visit) != null;
        }
    }

    /// <summary>Checks whether the run or a descendant has an uncertain outcome.</summary>
    internal bool Ambiguous(string run)
    {
        lock (writer.Sync)
            return accounting.HasOpenAttempt(run) || AmbiguousEffects(run);
    }

    internal bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || writer.Dispatch.LocalIntents.ReadLocalUncertain(run) != null ||
        writer.Execution.Invocations.ReadAmbiguousEffects(run) != null;

    private bool PendingDelegation(string run) =>
        writer.Dispatch.External.GetKeyByRun(run) != null &&
        writer.Dispatch.External.GetValueByRun(run) is not string;
}
