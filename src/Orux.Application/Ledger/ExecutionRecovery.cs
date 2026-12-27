namespace Orux.Application.Ledger;

internal sealed class ExecutionRecovery(
    LedgerSession writer)
{
    internal bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || writer.Dispatch.ReadLocalUncertain(run) != null ||
        writer.Execution.HasAmbiguousEffects(run);

    internal bool PendingDelegation(string run) =>
        writer.Dispatch.GetKeyByRun(run) != null &&
        writer.Dispatch.GetValueByRun(run) is not string;
}
