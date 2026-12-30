namespace Orux.Application.RunManagement;

internal sealed class ExecutionRecovery(
    IDispatchReader dispatch, IExecutionReader execution)
{
    internal bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || dispatch.ReadLocalUncertain(run) != null ||
        execution.HasAmbiguousEffects(run);

    internal bool PendingDelegation(string run) =>
        dispatch.GetKeyByRun(run) != null &&
        dispatch.GetValueByRun(run) is not string;
}
