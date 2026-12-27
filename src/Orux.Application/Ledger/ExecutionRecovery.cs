namespace Orux.Application.Ledger;

internal sealed class ExecutionRecovery(
    LedgerSession writer)
{
    internal bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || writer.Dispatch.ReadLocalUncertain(run) != null ||
        writer.Execution.ReadAmbiguousEffects(run) != null;

    internal bool PendingDelegation(string run) =>
        writer.Dispatch.GetKeyByRun(run) != null &&
        writer.Dispatch.GetValueByRun(run) is not string;
}
