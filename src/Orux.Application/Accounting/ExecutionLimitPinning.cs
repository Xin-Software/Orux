namespace Orux.Application.Accounting;

internal sealed class ExecutionLimitPinning(
    IRunMetadataStore metadata,
    ExecutionLimits Limits)
{
    internal void PinExecutionLimits(string run) =>
        metadata.PinExecutionLimits(
                                run,
                                Limits.Calls,
                                Limits.Tools,
                                Limits.Activities);
}
