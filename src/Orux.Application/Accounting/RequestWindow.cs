using Orux.Core;

namespace Orux.Application.Accounting;

internal sealed class RequestWindow(
    IExecutionStore executionData,
    IUsageStore usageData)
{
    // Update the current activity in the admission transaction. No prompt text is required.
    internal void RecordWindow(string run, string? visit, string attempt, OutputLimit output)
    {
        if (output.Sections is { } report)
            usageData.RecordWindow(
                attempt,
                System.Text.Json.JsonSerializer.Serialize(report));
        if (visit == null || output.Context is not { } context)
            return;
        executionData.RecordWindow(
            run,
            visit,
            attempt,
            context.Estimate,
            context.Window);
    }
}
