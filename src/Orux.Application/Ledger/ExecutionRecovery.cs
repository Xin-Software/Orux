namespace Orux.Application.Ledger;

internal sealed class ExecutionRecovery(
    LedgerSession writer)
{
    internal bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || writer.Dispatch.LocalIntents.ReadLocalUncertain(run) != null ||
        writer.Execution.Invocations.ReadAmbiguousEffects(run) != null;

    internal bool PendingDelegation(string run) =>
        writer.Dispatch.External.GetKeyByRun(run) != null &&
        writer.Dispatch.External.GetValueByRun(run) is not string;
}
