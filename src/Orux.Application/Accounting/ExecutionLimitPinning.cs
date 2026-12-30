using Orux.Core;

namespace Orux.Application.Accounting;

internal sealed class ExecutionLimitPinning(
    IExecutionStore executionData,
    ExecutionLimits Limits)
{
    internal void PinExecutionLimits(string run) =>
        executionData.PinExecutionLimits(
                                run,
                                Limits.Calls,
                                Limits.Tools,
                                Limits.Activities);
}
