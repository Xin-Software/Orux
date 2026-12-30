namespace Orux.Application.Runs;

internal sealed class ExecutionRecovery(
    IDispatchReader dispatch, IInvocationReader invocationData)
{
    internal bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || dispatch.ReadLocalUncertain(run) != null ||
        invocationData.HasAmbiguousEffects(run);

    internal bool PendingDelegation(string run) =>
        dispatch.GetKeyByRun(run) != null &&
        dispatch.GetValueByRun(run) is not string;
}
